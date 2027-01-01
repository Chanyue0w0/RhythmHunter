using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using RhythmHunter.FightDemo;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace RhythmHunter.FightDemoEditor
{
    [InitializeOnLoad]
    internal static class FightBossRhythmValidation
    {
        const string Request = "Temp/BossRhythmValidation.request";
        const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;
        static double deadline;
        static int step;
        static string mode, progress;
        static FightBossRhythmChart chart;
        static readonly HashSet<(FightBossRhythmChart.Note, int)> submittedNotes = new();
        static HashSet<int> submitted = new();
        static bool captured, pauseChecked;
        static double pauseUntil;
        static double pausedBeat;
        static float initialArmor, initialHp;
        static FightBossRhythmValidation() => EditorApplication.update += Tick;
        static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
        static void Set(object target, string field, object value) => target.GetType().GetField(field, Flags).SetValue(target, value);
        static void Tick()
        {
            if (!File.Exists(Request) || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            if (!EditorApplication.isPlaying)
            { if (!EditorApplication.isPlayingOrWillChangePlaymode) EditorApplication.isPlaying = true; return; }
            try
            {
                Application.runInBackground = true;
                if (deadline == 0) { deadline = EditorApplication.timeSinceStartup + 160; mode = File.ReadAllText(Request).Trim(); }
                Check(EditorApplication.timeSinceStartup < deadline, "Timeout: " + progress);
                var fight = UnityEngine.Object.FindFirstObjectByType<FightCombatController>();
                if (!fight) return;
                if (mode == "arc" || mode=="throw" || mode == "volley" || mode.StartsWith("relay") || mode.StartsWith("team-"))
                {
                    var planner = fight.GetComponent<FightLevelPlanner>();
                    if (planner && planner.SelectedStage && !planner.SelectedStage.BossStage)
                    {
                        if (progress == "loading boss") return;
                        var stage = AssetDatabase.LoadAssetAtPath<FightStageDefinition>("Assets/FightDemo/Levels/Chapter02_Stage03_Boss.asset");
                        var chapter = planner.SelectableChapters.FirstOrDefault(c => c && c.Stages.Contains(stage));
                        Check(stage && chapter, "Goblin King stage unavailable");
                        if(mode=="relay-alt")
                        {
                            var team = new[]{"Dwarf","Alchemist","Minotaur"}.Select(id =>
                                AssetDatabase.LoadAssetAtPath<GameObject>("Assets/FightDemo/Prefabs/ArtBattle/"+id+".prefab")
                                .GetComponent<FightCharacterDefinition>()).ToArray();
                            typeof(BarParty).GetField("confirmed",BindingFlags.Static|BindingFlags.NonPublic).SetValue(null,team);
                        }
                        progress = "loading boss";
                        Check(fight.GetComponent<FightPauseController>().TryLoadStage(chapter,
                            chapter.Stages.ToList().IndexOf(stage), out string error), error);
                        return;
                    }
                    if (mode=="relay" && !fight.BossPhaseTwoActive && planner && planner.ActiveStage && planner.ActiveStage.BossStage)
                    {
                        if(progress!="ESC preview")
                        {
                            var menu=fight.GetComponent<FightPauseController>();
                            menu.SetPaused(true);
                            var button=(UnityEngine.UI.Button)typeof(FightPauseController).GetField("bossAction",Flags).GetValue(menu);
                            Check(button && button.interactable,"Phase two shortcut not available");
                            button.onClick.Invoke();
                            progress="ESC preview";
                        }
                        return;
                    }
                    if(mode=="relay" && fight.BossPhaseTwoActive)
                        Check(!fight.BattleEntranceRunning && fight.GetComponent<FightBossPhaseTwoTransition>().Ready,"Opening animation not skipped");
                    if (fight.AwaitingBattleStart) { fight.TryBeginBattle(); return; }
                    ValidateArc(fight);
                    return;
                }
                if (fight.AwaitingBattleStart) return;
                var battle = fight.BossRhythm;
                Check(battle, "Boss rhythm component missing");
                progress = $"{mode} step={step}, beat={battle.CurrentBeat:F2}, hits={battle.Hits}, missed={battle.MissedNotes}, ended={fight.BattleEnded}, HP={fight.PartyHp}, chart={battle.ChartError}";
                File.WriteAllText("Temp/BossRhythmValidation.progress", progress);
                if (step == 0)
                {
                    // Automated damage/defeat assertions explicitly use production damage rules.
                    Set(battle, "preventPlayerDeathForTesting", false);
                    chart = AssetDatabase.LoadAssetAtPath<FightBossRhythmChart>("Assets/FightDemo/Levels/GoblinKing_PhaseTwo_Chart.asset");
                    if (mode == "audio") { chart = ScriptableObject.CreateInstance<FightBossRhythmChart>(); chart.GeneratePrototype(); Set(battle, "chart", chart); }
                    Check(chart && chart.Validate(out _), "Chart invalid");
                    double chartMs = fight.BeatClock.MillisecondsPerBeat;
                    if (chartMs <= 0) chartMs = 60000d / 121; // Ritual Slam before FMOD's first timing anchor.
                    Check(chart.ValidateTiming(chartMs, 0, 0, 0, out _), "Simultaneous notes");
                    var duplicate = UnityEngine.Object.Instantiate(chart); duplicate.notes.Add(duplicate.notes[0]);
                    Check(!duplicate.Validate(out _), "Duplicate beat allowed"); UnityEngine.Object.Destroy(duplicate);
                    if (mode == "offset")
                    {
                        chart = UnityEngine.Object.Instantiate(chart); // Never modify the user's asset.
                        double ms = fight.BeatClock.MillisecondsPerBeat;
                        for (int i = 0; i < chart.notes.Count; i++)
                        {
                            var n = chart.notes[i];
                            if (n.counter) continue;
                            n.offsetMs = i < 4 ? (i % 2 == 0 ? 180 : -180) : (i % 2 == 0 ? 50 : -50);
                            if (i % 3 == 0) { n.useFreeTime = true; n.timeSeconds = n.arrivalBeat * ms / 1000; }
                            chart.notes[i] = n;
                        }
                        Check(chart.ValidateTiming(ms, 0, 0, fight.BossRhythmJudge.PerfectWindowMs, out _), "Offset/free chart invalid");
                        Set(battle, "chart", chart);
                    }
                    Set(fight, "endBattleOnZeroHp", true);
                    fight.GetComponent<FightBossStageDebug>().RequestPhaseTwoSkip();
                    step = 1;
                }
                else if (step == 1 && fight.GetComponent<FightBossPhaseTwoTransition>().Ready)
                {
                    Check(string.IsNullOrEmpty(battle.ChartError), battle.ChartError);
                    Check(battle.SkippedTransitionNotes == 0, "Default chart started before transition completed");
                    Check(battle.CurrentBeat < chart.notes[0].arrivalBeat - chart.travelBeats, "No reaction time for first note");
                    var presenter = UnityEngine.Object.FindFirstObjectByType<FightScenePresenter>();
                    var timeline = (RectTransform)typeof(FightScenePresenter).GetField("timelineRoot", Flags).GetValue(presenter);
                    Check(timeline && !timeline.gameObject.activeSelf, "Gem/BeatUI not hidden");
                    var bar = (UnityEngine.UI.Image)typeof(FightScenePresenter).GetField("stageCountdownFill", Flags).GetValue(presenter);
                    Check(bar && bar.color.r > .9f && bar.color.g < .3f, "Boss timer is not red");
                    if (mode == "lose") { Set(fight, "partyArmor", 0f); Set(fight, "partyHp", 1f); }
                    initialArmor = fight.PartyArmor; initialHp = fight.PartyHp;
                    step = 2;
                }
                else if (step == 2)
                {
                    if (!pauseChecked && battle.CurrentBeat > 12 && battle.CurrentBeat < 15)
                    {
                        if (pauseUntil == 0) { fight.BeatClock.SetPaused(true); pauseUntil = EditorApplication.timeSinceStartup + .6; }
                        if (EditorApplication.timeSinceStartup < pauseUntil - .3) pausedBeat = battle.CurrentBeat;
                        if (EditorApplication.timeSinceStartup >= pauseUntil)
                        { Check(Math.Abs(battle.CurrentBeat - pausedBeat) < .01, "Chart advanced during pause"); fight.BeatClock.SetPaused(false); pauseChecked = true; }
                        return;
                    }
                    if (mode != "lose" && battle.Running)
                    {
                        // First note deliberately missed; every later note uses the production command/judge route.
                        fight.BeatClock.TryGetRawTimelinePositionMs(out int raw);
                        fight.BeatClock.TryGetMarkerPosition("Normal_End", out int start);
                        foreach (var note in chart.notes.Skip(1))
                        {
                            if (mode == "counter-miss" && note.counter) continue;
                            double target = note.EffectiveBeat(fight.BeatClock.MillisecondsPerBeat, battle.CurrentBeat, raw - start);
                            for (int tick = 0; tick < note.TickCount; tick++, target += FightBossRhythmChart.CounterIntervalBeats)
                                if (battle.CurrentBeat >= target - .14 && battle.CurrentBeat < target + .15 && submittedNotes.Add((note, tick)))
                                    fight.SubmitHeroCommand((FightInputRouter.HeroCommand)note.lane);
                        }
                        if (battle.CurrentBeat >= 14 && battle.CurrentBeat < 14.2 && !submitted.Contains(-1))
                        {
                            submitted.Add(-1); fight.SubmitHeroCommand(FightInputRouter.HeroCommand.Middle);
                            Check(battle.BadInputs == 1, "Empty timing did not apply Miss");
                            fight.SubmitHeroCommand(FightInputRouter.HeroCommand.Back);
                            Check(battle.BadInputs == 1, "Miss lock did not suppress repeated input");
                        }
                    }
                    if (!captured && battle.CurrentBeat > 22 && battle.CurrentBeat < 23)
                    { ScreenCapture.CaptureScreenshot("Temp/BossRhythmGameplay.png"); captured = true; }
                    if (mode == "audio" && battle.Hits >= 3)
                    {
                        Check(battle.InputSampleCount >= 3, "Successful input diagnostics missing");
                        Check(fight.AudioPlayer.ScheduledBeatSounds + fight.AudioPlayer.ImmediateBeatSounds >= 3, "Hit sound route missing");
                        Check(fight.BossHitSoundPath == "event:/SoundEffects/BeatTapping", "Wrong successful-input sound");
                        File.WriteAllText("Temp/BossRhythmValidation_audio.result", "PASS: production input route, successful-hit sound, diagnostics, pause/resume; scratch chart only. " + progress);
                        Finish(); return;
                    }
                    if (!fight.BattleEnded) return;
                    var results = UnityEngine.Object.FindFirstObjectByType<FightStageResults>();
                    Check(results.Completed, "Results did not complete");
                    if (mode == "lose")
                    { Check(!fight.BattleWon && fight.PartyHp == 0 && battle.MissedNotes == 1, "Miss did not cause existing defeat sequence"); }
                    else
                    {
                        Check(fight.BattleWon, "Survival did not win");
                        int counters = chart.notes.Where(n => n.counter).Sum(n => n.TickCount);
                        int missedCounters = mode == "counter-miss" ? counters : 0;
                        Check(battle.CounterMisses == missedCounters && battle.CounterHits == counters - missedCounters, "Wrong counter totals");
                        Check(battle.MissedNotes == 1 && battle.Hits == chart.notes.Sum(n => n.TickCount) - 1 - missedCounters, "Wrong hit/miss totals: " + progress);
                        Check(Math.Abs(fight.PartyArmor - Math.Max(0, initialArmor - 1)) < .001 &&
                              Math.Abs(fight.PartyHp - (initialHp - Math.Max(0, 1 - initialArmor))) < .001,
                              "Only the ordinary miss should cost one point");
                        Check(fight.RosterManager.ActiveEnemies.All(x => !x || x.ActorInstance == null), "Boss not removed after outro");
                        Check(battle.CreatedVisuals <= 16, "Visual pool grew unexpectedly");
                    }
                    File.WriteAllText("Temp/BossRhythmValidation_" + mode + ".result", "PASS: " + progress + "; actual native FMOD chart, calibrated input route, unique arrivals, pause, hidden gem/BeatUI, red timer, shared damage, pooled effects, result panel.");
                    Finish();
                }
            }
            catch (Exception e) { File.WriteAllText("Temp/BossRhythmValidation_" + mode + ".result", "FAIL: " + e); Finish(); }
        }
        static Mesh sharedArc;
        static MeshRenderer trackedArc;
        static void ValidateArc(FightCombatController fight)
        {
            var battle = fight.BossRhythm;
            if (battle && mode=="throw" && step==0)
            {
                Set(battle,"throwChance",1f);
                // First eligible launch targets the front lane at beat 60.
                Set(battle,"throwStartFraction",.55f);
            }
            if (!battle || !fight.GetComponent<FightBossPhaseTwoTransition>().Ready)
            {
                fight.GetComponent<FightBossStageDebug>().RequestPhaseTwoSkip();
                return;
            }
            var beat = battle.CurrentBeat;
            if(mode=="relay-alt" && step==0)
                Check(fight.RosterManager.ActiveHeroes.Any(h => h.CharacterDefinition.CharacterId=="Dwarf"),"Alternate party not configured");
            if (mode.StartsWith("relay"))
            {
                ValidateRelay(fight, battle, beat);
                return;
            }
            if (mode.StartsWith("team-"))
            {
                ValidateTeamCounters(fight,battle,beat);
                return;
            }
            if (mode == "volley" || mode=="throw")
            {
                if (!battle.Running) return;
                if (!chart) chart = (FightBossRhythmChart)typeof(FightBossRhythmBattle).GetField("chart", Flags).GetValue(battle);
                fight.BeatClock.TryGetRawTimelinePositionMs(out int raw);
                fight.BeatClock.TryGetMarkerPosition("Normal_End", out int start);
                foreach (var n in chart.notes)
                {
                    double at = n.EffectiveBeat(fight.BeatClock.ChartBeatMilliseconds, beat, raw - start);
                    if (!n.counter && !n.teamCounter && beat >= at - .08 && submittedNotes.Add((n, 0)))
                        fight.SubmitHeroCommand((FightInputRouter.HeroCommand)n.lane);
                }
                if(mode=="throw")
                {
                    if(beat<51)Check(battle.GoblinCounters==0,"Goblin before midpoint");
                    if(step<4 && beat>57+step*.75 && beat<60)
                        ScreenCapture.CaptureScreenshot($"Temp/BossThrow{step++}.png");
                    if(battle.GoblinCounters>0 && !captured && beat>60.25)
                    {
                        ScreenCapture.CaptureScreenshot("Temp/BossDefeatGoblin.png");captured=true;
                    }
                    if(beat>83)
                    {
                        Check(captured && step>0 && battle.GoblinCounters==2 && battle.MissedNotes==0,"Throws "+battle.GoblinCounters+" misses "+battle.MissedNotes);
                        File.WriteAllText("Temp/BossRhythmValidation_throw.result","PASS: two thrown goblins, zero missed notes.");
                        Finish();
                    }
                    return;
                }
                if (beat > 48 && beat < 55 && step < 4 && beat > 48.08 + step * 2)
                {
                    ScreenCapture.CaptureScreenshot($"Temp/BossVolley{step++}.png");
                }
                if (beat > 58.5)
                {
                    Check(step == 4 && battle.MissedNotes == 0 && battle.BadInputs == 0 &&
                        battle.Hits == submittedNotes.Count, $"Volleys: {step} captures, {battle.Hits} hits, {battle.MissedNotes} misses, {battle.BadInputs} bad inputs");
                    File.WriteAllText("Temp/BossRhythmValidation_volley.result", $"PASS: {battle.Hits} blocks including four half-beat volleys.");
                    Finish();
                }
                return;
            }
            if (battle.LaunchedNotes > 0 && step == 0)
            {
                chart = (FightBossRhythmChart)typeof(FightBossRhythmBattle).GetField("chart", Flags).GetValue(battle);
                fight.BeatClock.TryGetRawTimelinePositionMs(out int raw);
                fight.BeatClock.TryGetMarkerPosition("Normal_End", out int start);
                firstArrival = chart.notes.Select(n => n.EffectiveBeat(fight.BeatClock.ChartBeatMilliseconds, beat, raw - start))
                    .OrderBy(at => at).ElementAt(battle.SkippedTransitionNotes);
            }
            if (!captured && step > 0 && beat >= firstArrival)
            {
                ScreenCapture.CaptureScreenshot("Temp/BossGuideArrival.png");
                captured = true;
            }
            var shards = battle.GetComponentsInChildren<MeshRenderer>().FirstOrDefault(r => r.name == "BossArcShards");
            Check(shards && shards.sortingOrder < 0, "Missing shard renderer behind heroes");
            if (battle.Hits == 0) Check(!shards.enabled, "Miss triggered block shards");
            if (submitted.Count == 6 && battle.MissedNotes >= 3)
            {
                chart = (FightBossRhythmChart)typeof(FightBossRhythmBattle).GetField("chart", Flags).GetValue(battle);
                fight.BeatClock.TryGetRawTimelinePositionMs(out int raw);
                fight.BeatClock.TryGetMarkerPosition("Normal_End", out int start);
                var ordered = chart.notes.Where(n=>!n.teamCounter).Select(n => (n.lane, at: n.EffectiveBeat(fight.BeatClock.MillisecondsPerBeat, beat, raw - start)))
                    .OrderBy(n => n.at).Skip(battle.SkippedTransitionNotes).ToArray();
                if (battle.Hits < 4)
                {
                    var note = ordered[3 + battle.Hits];
                    Check(battle.MissedNotes == 3, $"Expected block at {note.at} lane {note.lane}, beat {beat}, hits {battle.Hits}, bad {battle.BadInputs}");
                    if (beat >= note.at - .09 && step != 4 + battle.Hits)
                    {
                        step = 4 + battle.Hits;
                        fight.SubmitHeroCommand((FightInputRouter.HeroCommand)note.lane);
                    }
                }
                if (battle.Hits > 0 && beat > ordered[2 + battle.Hits].at + .24 && progress != "block" + battle.Hits)
                {
                    Check(shards.enabled && shards.isVisible, "No visible shards after block");
                    progress = "block" + battle.Hits;
                    ScreenCapture.CaptureScreenshot($"Temp/BossBlock{battle.Hits}.png");
                }
                if (battle.Hits == 4 && !shards.enabled)
                {
                    Check(progress == "block4", "Missing final burst");
                    File.WriteAllText("Temp/BossRhythmValidation_arc.result", "PASS: three misses without shards, four blocks with visible shards, burst cleanup.");
                    Finish();
                }
                return;
            }
            // Full-width parries have no BossPixelArc mesh to photograph.
            int index = chart ? chart.notes.OrderBy(n=>n.useFreeTime ? n.timeSeconds*1000 :
                    n.arrivalBeat*fight.BeatClock.ChartBeatMilliseconds+n.offsetMs)
                .Skip(battle.SkippedTransitionNotes).Take(battle.LaunchedNotes)
                .Count(n=>!n.teamCounter && !n.counter) : 0;
            // The third arc is now in a dense phrase. Track the same object until impact.
            index=Math.Min(3,index);
            if (index < 1 || submitted.Contains(index)) return;
            if (step != index)
            {
                trackedArc=battle.GetComponentsInChildren<MeshRenderer>().FirstOrDefault(r => r.name=="BossPixelArc" && r.enabled);
                if(!trackedArc)return;
                step = index; pausedBeat = beat;
                ScreenCapture.CaptureScreenshot($"Temp/BossArc{index}-start.png");
            }
            if (beat - pausedBeat < .52) return;
            if (submitted.Add(-index))
            {
                ScreenCapture.CaptureScreenshot($"Temp/BossArc{index}.png");
                return;
            }
            if (beat - pausedBeat < 1.5) return;
            if (beat - pausedBeat < 2.5)
            {
                if (progress != "middle" + index)
                {
                    progress = "middle" + index;
                    ScreenCapture.CaptureScreenshot($"Temp/BossArc{index}-middle.png");
                }
                return;
            }
            var renderer=trackedArc;
            Check(renderer && renderer.isVisible && renderer.sharedMaterial.shader.isSupported && renderer.sortingOrder < 0, "Arc visibility or sorting");
            var mesh = renderer.GetComponent<MeshFilter>().sharedMesh;
            if (index == 1) sharedArc = mesh;
            Check(mesh && mesh == sharedArc && mesh.bounds.size.z > 0, "Missing shared arc geometry");
            ScreenCapture.CaptureScreenshot($"Temp/BossArc{index}-end.png");
            submitted.Add(index);
        }
        static float parryPeak;
        static void MeasureParry()
        {
            if (FMODUnity.RuntimeManager.StudioSystem.getEvent("event:/SoundEffects/InCombat/Paladin_NormalParry",out var desc)!=FMOD.RESULT.OK ||
                desc.getInstanceList(out var voices)!=FMOD.RESULT.OK) return;
            foreach(var voice in voices)
            {
                if(voice.getChannelGroup(out var group)!=FMOD.RESULT.OK ||
                    group.getDSP((int)FMOD.CHANNELCONTROL_DSP_INDEX.HEAD,out var dsp)!=FMOD.RESULT.OK) continue;
                dsp.setMeteringEnabled(false,true);
                if(dsp.getMeteringInfo(IntPtr.Zero,out var meter)==FMOD.RESULT.OK)
                    for(int c=0;c<meter.numchannels;c++)parryPeak=Mathf.Max(parryPeak,meter.rmslevel[c]);
            }
        }
        static Gamepad teamPad;
        static string parryTrace;
        static void ValidateTeamCounters(FightCombatController fight,FightBossRhythmBattle battle,double beat)
        {
            if(mode=="team-film" && step>0 && beat>=96)
            {
                ValidateRelay(fight,battle,beat);
                return;
            }
            if(!battle.Running)return;
            if(step==0)
            {
                Resources.FindObjectsOfTypeAll<EditorWindow>().FirstOrDefault(w=>w.GetType().Name=="GameView")?.Focus();
                chart=(FightBossRhythmChart)typeof(FightBossRhythmBattle).GetField("chart",Flags).GetValue(battle);
                Check(chart.notes.Count(n=>n.teamCounter)==4,"Expected four team parries");
                parryTrace="";
                if(mode=="team-hit")fight.ApplyPartyDamage(3,0);
                relayKeyboard=InputSystem.AddDevice<Keyboard>();
                teamPad=InputSystem.AddDevice<Gamepad>();
                initialHp=fight.PartyHp;
                step=1;
            }
            fight.BeatClock.TryGetRawTimelinePositionMs(out int raw);
            fight.BeatClock.TryGetMarkerPosition("Normal_End",out int start);
            bool skip=mode=="team-miss",key=false,pad=false;
            foreach(var n in chart.notes)
            {
                if(n.counter)continue;
                double at=n.EffectiveBeat(fight.BeatClock.ChartBeatMilliseconds,beat,raw-start);
                if(n.teamCounter)
                {
                    // Editor keyboard events are routed to the focused tab. Refocus before injection,
                    // as for ValidateRelay. Never resubmit a missed press.
                    if(beat>=at-1.5 && beat<at+.35 && EditorWindow.focusedWindow?.GetType().Name!="GameView")
                        Resources.FindObjectsOfTypeAll<EditorWindow>().FirstOrDefault(w=>w.GetType().Name=="GameView")?.Focus();
                    if(beat>=at+.6 && submitted.Add(-1000-(int)n.arrivalBeat))
                        parryTrace+=$" {n.arrivalBeat}:{battle.TeamParries}/{battle.TeamParryMisses}@{fight.PartyHp}";
                    if(skip) { key|=beat>=at-1 && beat<at+.5; continue; }
                    // Simulate one physical tap (~100 ms), not a one-editor-tick pulse.
                    double pressAt=at+(n.arrivalBeat==62?.12:-.12);
                    if(beat>=pressAt && beat<pressAt+.22)
                    {
                        if(n.arrivalBeat==62 || n.arrivalBeat==80)pad=true;
                        else key=true;
                    }
                }
                else if(beat>=at-.1 && submittedNotes.Add((n,0)))
                    fight.SubmitHeroCommand((FightInputRouter.HeroCommand)n.lane);
            }
            InputSystem.QueueStateEvent(relayKeyboard,key?new KeyboardState(Key.R):new KeyboardState());
            InputSystem.QueueStateEvent(teamPad,pad?new GamepadState().WithButton(GamepadButton.South):new GamepadState());
            if(mode=="team-hit")
                Check(fight.PartyHp==Mathf.Min(fight.MaxPartyHp,initialHp+2*battle.TeamParries),"Incorrect team healing "+fight.PartyHp);
            Check(battle.TeamStrikes==3*battle.TeamParries,"Team strikes were not simultaneous");
            if(!skip && mode!="team-film")
            {
                void Shot(double at,string name)
                {
                    if(beat>=at && beat<at+.35 && submitted.Add((int)(at*10)))
                        ScreenCapture.CaptureScreenshot("Temp/BossTeam"+name+".png");
                }
                // Disk captures just before an injected press can delay the editor input update.
                Shot(80.24,"Together");
            }
            if(beat<96)return;
            string report=$"parries={battle.TeamParries} skipped={battle.TeamParryMisses} strikes={battle.TeamStrikes} hits={battle.Hits} normalMiss={battle.MissedNotes} bad={battle.BadInputs} HP={fight.PartyHp}/{initialHp} trace={parryTrace}";
            Check(battle.TeamParries==(skip?0:4) && battle.TeamParryMisses==(skip?4:0) &&
                battle.TeamStrikes==(skip?0:12) && battle.Hits==(skip?58:62) && battle.BadInputs==0 &&
                battle.MissedNotes==0 && fight.PartyHp==(skip?initialHp:fight.MaxPartyHp) && battle.CounterHits==0 && battle.ChargePulses==0,report);
            File.WriteAllText("Temp/BossRhythmValidation_"+mode+".result","PASS: "+report);
            Finish();
        }
        static Keyboard relayKeyboard;
        static double firstArrival;
        static float rearSign;
        static void ValidateRelay(FightCombatController fight, FightBossRhythmBattle battle, double beat)
        {
            if (step == 0)
            {
                typeof(FightBossRhythmBattle).GetProperty("CounterPreviewRequested", Flags).SetValue(battle,true);
                // Keyboard input is routed to the editor UI if the Game view is unfocused.
                Resources.FindObjectsOfTypeAll<EditorWindow>().FirstOrDefault(w=>w.GetType().Name=="GameView")?.Focus();
                rearSign=Mathf.Sign(fight.ThirdHero.UnitSlot.ActorRoot.localScale.x);
                parryPeak=0;
                relayKeyboard = InputSystem.AddDevice<Keyboard>();
                if(mode=="relay-pad")teamPad=InputSystem.AddDevice<Gamepad>();
                initialHp = fight.PartyHp;
                step = 1;
                return;
            }
            Check(!GameObject.Find("BossPhaseTwoHealth"),"Top survival bar still visible");
            if(beat>=94.4 && beat<95.8 && submitted.Add(-800))
            {
                foreach(var slot in fight.RosterManager.ActiveHeroes)
                {
                    var foot=slot.ActorInstance.transform.Find("FootAnchor");
                    Check(foot && foot.position.y>=.065f, "Phase two foot clearance: "+slot.name);
                }
                ScreenCapture.CaptureScreenshot("Temp/BossFeet-"+mode+".png");
            }
            if(beat>=98 && beat<102)MeasureParry();
            if(beat<102)Check(battle.CounterHits==0,"Early automatic strike");
            if(mode=="team-film" && beat>=98.6)step=8;
            if (step==1 && beat>=98.6 && beat<100)
            {
                if(mode!="relay-pad")ScreenCapture.CaptureScreenshot("Temp/BossRedCharge.png");
                step++;
            }
            bool failedGuard=mode=="relay-miss" || mode=="relay-early";
            bool escape=failedGuard || mode=="relay" || mode=="relay-alt";
            if (escape && !battle.Running && !captured && (float)typeof(FightBossRhythmBattle).GetField("outroElapsed",Flags).GetValue(battle)>.46f)
            {
                var king=(FightUnitSlot)typeof(FightBossRhythmBattle).GetField("boss",Flags).GetValue(battle);
                var camera=(Camera)typeof(FightBossRhythmBattle).GetField("view",Flags).GetValue(battle);
                Check(king.CurrentHp>0 && !king.DeathPresentationPending &&
                    !(bool)typeof(FightBossRhythmBattle).GetField("deathStarted",Flags).GetValue(battle) &&
                    camera.WorldToViewportPoint(king.ActorRoot.position).y>1,"Boss failed to escape alive");
                ScreenCapture.CaptureScreenshot("Temp/BossEscaped.png");
                captured=true;
            }
            // Never press lane keys. Test sustained resistance, one tap and a wrong key.
            if(beat>=97.1)
            {
                if(beat<107.65 && EditorWindow.focusedWindow?.GetType().Name!="GameView")
                    Resources.FindObjectsOfTypeAll<EditorWindow>().FirstOrDefault(w=>w.GetType().Name=="GameView")?.Focus();
                bool tap=mode=="relay-alt" && beat>=100.15 && !pauseChecked;
                if(tap)pauseChecked=true;
                var state=mode=="relay-miss" ? new KeyboardState(Key.A) :
                    tap || mode=="relay" || ((mode=="relay-perfect" || mode=="team-film") && (beat<101 || beat>=107.08)) || (mode=="relay-early" && beat<99.7) ? new KeyboardState(Key.R) : new KeyboardState();
                InputSystem.QueueStateEvent(relayKeyboard,state);
                if(mode=="relay-pad")
                    InputSystem.QueueStateEvent(teamPad,beat<101 || beat>=107.31?
                        new GamepadState().WithButton(GamepadButton.South):new GamepadState());
            }
            if (!failedGuard && mode!="team-film")
            {
                if(step==2 && beat>=100.58){ScreenCapture.CaptureScreenshot("Temp/BossChargeTail.png");step++;}
                if(beat>=101.22 && submitted.Add(-801))ScreenCapture.CaptureScreenshot("Temp/BossLeap-"+mode+".png");
                if(beat>=107.16 && battle.FinishGrade==3 && submitted.Add(-802))ScreenCapture.CaptureScreenshot("Temp/BossPerfect.png");
                if(beat>=107.53 && submitted.Add(-803))ScreenCapture.CaptureScreenshot("Temp/BossUnited-"+mode+".png");
                if(beat>=105.83 && submitted.Add(-804))ScreenCapture.CaptureScreenshot("Temp/BossFocus-"+mode+".png");
                if(beat>=104.95 && beat<106.95 && submitted.Add(-805))
                {
                    var camera=(Camera)typeof(FightBossRhythmBattle).GetField("view",Flags).GetValue(battle);
                    foreach(var h in fight.RosterManager.ActiveHeroes)
                    {
                        var foot=camera.WorldToViewportPoint(h.ActorInstance.transform.Find("FootAnchor").position);
                        if(h==fight.ThirdHero.UnitSlot)
                            Check(Mathf.Sign(h.ActorRoot.localScale.x)!=rearSign,"Rear dive not mirrored");
                        Check(foot.y>.04f && foot.y<.62f && foot.x>.05f && foot.x<.95f,"Invalid landing: "+h.name+" "+foot);
                    }
                }
                if(step==3 && beat>=102.32){ScreenCapture.CaptureScreenshot("Temp/BossFront.png");step++;}
                if(step==4 && beat>=103.34){ScreenCapture.CaptureScreenshot("Temp/BossMiddle.png");step++;}
                if(step==5 && beat>=104.42){ScreenCapture.CaptureScreenshot("Temp/BossBack.png");step++;}
                if(step==6 && !battle.Running && (float)typeof(FightBossRhythmBattle).GetField("outroElapsed",Flags).GetValue(battle)>.23f){ScreenCapture.CaptureScreenshot("Temp/BossSmallBurst.png");step++;}
                if(step==7 && !battle.Running && (float)typeof(FightBossRhythmBattle).GetField("outroElapsed",Flags).GetValue(battle)>.67f){ScreenCapture.CaptureScreenshot("Temp/BossBurst.png");step++;}
            }
            if (!fight.BattleEnded) return;
            if(mode!="team-film" && !failedGuard)
                Check(Mathf.Sign(fight.ThirdHero.UnitSlot.ActorRoot.localScale.x)==rearSign,"Rear stayed mirrored after finale");
            if(mode=="team-film")Check(battle.TeamParries==4 && battle.TeamStrikes==12 && battle.MissedNotes==0,
                $"Team counters {battle.TeamParries}/4, strikes {battle.TeamStrikes}/12, misses {battle.MissedNotes}");
            int hits = failedGuard ? 0 : 3;
            int damage=mode=="relay-miss"?3:mode=="relay-early"?1:mode=="relay-alt"?2:0;
            int pulses = mode=="relay-alt" ? 1 : mode=="relay-early" ? 4 : mode=="relay-miss" ? 0 : 6;
            string report = $"hits={battle.CounterHits}, misses={battle.CounterMisses}, charge={battle.ChargePulses}, parrySfx={battle.ChargeSounds}, peakRms={parryPeak:F5}, strikeSfx={battle.StrikeSounds}, grade={battle.FinishGrade}, deltaMs={battle.UnitedErrorMs:F1}, HP={fight.PartyHp}/{initialHp}, step={step}";
            Check(fight.BattleWon && battle.CounterHits == hits && battle.CounterMisses == 3-hits &&
                battle.ChargePulses==pulses && battle.ChargeSounds==pulses && battle.StrikeSounds==hits &&
                (escape ? captured && battle.FinishGrade==0 && double.IsNaN(battle.UnitedErrorMs) : (int)typeof(FightBossRhythmBattle).GetField("smallBlasts",Flags).GetValue(battle)==3 && parryPeak>.00001f && battle.FinishGrade==((mode=="relay-perfect" || mode=="team-film")?3:2) ) && fight.PartyHp == initialHp-damage, report);
            File.WriteAllText("Temp/BossRhythmValidation_" + mode + ".result", "PASS: " + report);
            Finish();
        }
        static void Finish()
        {
            if (relayKeyboard != null && relayKeyboard.added) InputSystem.RemoveDevice(relayKeyboard);
            relayKeyboard = null;
            if(teamPad!=null && teamPad.added)InputSystem.RemoveDevice(teamPad);
            teamPad=null;
            File.Delete(Request); progress = null; step = 0; deadline = pauseUntil = 0; captured = pauseChecked = false; submitted.Clear(); submittedNotes.Clear();
            EditorApplication.isPlaying = false;
        }
    }
}

namespace RhythmHunter.FightDemoEditor
{
    [InitializeOnLoad]
    internal static class FightBossChartAuthoringValidation
    {
        const string Request = "Temp/BossChartAuthoring.request";
        const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;
        static FightBossRhythmChartWindow window;
        static FightBossRhythmChart scratch;
        static int step;
        static double next, before, previewDeadline;
        static object Get(string name) => typeof(FightBossRhythmChartWindow).GetField(name, Flags).GetValue(window);
        static void Set(string name, object value) => typeof(FightBossRhythmChartWindow).GetField(name, Flags).SetValue(window, value);
        static void Call(string name, params object[] args) => typeof(FightBossRhythmChartWindow).GetMethod(name, Flags).Invoke(window, args);
        static void Check(bool value, string message) { if (!value) throw new Exception(message); }
        static FightBossChartAuthoringValidation() => EditorApplication.update += Tick;
        static void Tick()
        {
            if (!File.Exists(Request) || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.timeSinceStartup < next) return;
            try
            {
                if (step == 0)
                {
                    scratch = ScriptableObject.CreateInstance<FightBossRhythmChart>();
                    scratch.GeneratePrototype();
                    Check(scratch.ValidateTiming(60000d/121, 0, 0, 120, out _), "Legacy chart invalid");
                    scratch.notes.Clear();
                    scratch.notes.Add(new FightBossRhythmChart.Note { arrivalBeat=20, offsetMs=100 });
                    scratch.notes.Add(new FightBossRhythmChart.Note { useFreeTime=true, timeSeconds=20*60d/121+.1 });
                    Check(!scratch.ValidateTiming(60000d/121, 0, 0, 120, out _), "Mixed-mode collision not detected");
                    scratch.notes.Clear();
                    window = EditorWindow.GetWindow<FightBossRhythmChartWindow>();
                    Set("chart", scratch); Call("LoadSong");
                    Check((double)Get("tempo") > 0, "No FMOD tempo");
                    Set("cursor", 10d); Set("snap", false); Call("Play"); next = EditorApplication.timeSinceStartup + 1; previewDeadline = next + 10; step++;
                }
                else if (step == 1)
                {
                    Call("Tick");
                    var previewDebug=(FMOD.Studio.EventInstance)Get("preview");
                    previewDebug.getTimelinePosition(out int rawDebug); previewDebug.getPlaybackState(out var stateDebug);
                    if ((double)Get("cursor") <= 10 && EditorApplication.timeSinceStartup < previewDeadline) return;
                    Check((double)Get("cursor") > 10, $"Native preview did not advance: cursor={Get("cursor")}, raw={rawDebug}, state={stateDebug}, valid={previewDebug.isValid()}, start={Get("startMs")}");
                    Call("Record", 0); Check(scratch.notes.Count == 1 && scratch.notes[0].useFreeTime, "Free recording failed");
                    Call("Play"); next = EditorApplication.timeSinceStartup + .4; step++;
                }
                else if (step == 2)
                { Call("Tick"); before = (double)Get("cursor"); next = EditorApplication.timeSinceStartup + .4; step++; }
                else if (step == 3)
                {
                    Call("Tick"); Check(Math.Abs((double)Get("cursor") - before) < .01, "Preview pause advanced");
                    var instance=(FMOD.Studio.EventInstance)Get("preview");
                    instance.setTimelinePosition((int)Get("startMs") + 15000); next=EditorApplication.timeSinceStartup+.3; step++;
                }
                else if (step == 4)
                {
                    Call("Tick"); Check(Math.Abs((double)Get("cursor") - 15) < .02, "Preview seek failed");
                    Set("snap", true); Call("Play"); next = EditorApplication.timeSinceStartup + .3; step++;
                }
                else
                {
                    Call("Tick"); Call("Record", 2);
                    Check(scratch.notes.Count == 2 && !scratch.notes[1].useFreeTime, "Snapped recording failed");
                    Call("Stop"); Check(!((FMOD.Studio.EventInstance)Get("preview")).isValid(), "Preview handle leaked");
                    File.WriteAllText("Temp/BossChartAuthoring.result", "PASS: legacy timing; mixed-mode overlap rejection; native FMOD preview/play/pause/seek; free and snapped recording; stop/release.");
                    Finish();
                }
            }
            catch(Exception e) { File.WriteAllText("Temp/BossChartAuthoring.result", "FAIL: " + e); Finish(); }
        }
        static void Finish()
        {
            if(window) { Call("Stop"); window.Close(); }
            if(scratch) UnityEngine.Object.DestroyImmediate(scratch);
            step=0; next=0; File.Delete(Request);
        }
    }
}

namespace RhythmHunter.FightDemoEditor
{
    [InitializeOnLoad]
    internal static class FightBossDenseJudgementValidation
    {
        static FightBossDenseJudgementValidation() => EditorApplication.update += Tick;
        static void Check(bool pass, string message) { if (!pass) throw new Exception(message); }
        static void Tick()
        {
            const string request="Temp/BossDenseJudgement.request";
            if(!File.Exists(request) || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            GameObject go=null; FightBossRhythmChart chart=null;
            try
            {
                chart=ScriptableObject.CreateInstance<FightBossRhythmChart>();
                chart.notes.Add(new FightBossRhythmChart.Note { useFreeTime=true,timeSeconds=10,lane=FightBossRhythmChart.Lane.Left });
                chart.notes.Add(new FightBossRhythmChart.Note { useFreeTime=true,timeSeconds=10.1,lane=FightBossRhythmChart.Lane.Left });
                chart.notes.Add(new FightBossRhythmChart.Note { useFreeTime=true,timeSeconds=10.15,lane=FightBossRhythmChart.Lane.Right });
                Check(chart.ValidateTiming(500,0,0,120,out _),"Dense chart rejected");
                var user=AssetDatabase.LoadAssetAtPath<FightBossRhythmChart>("Assets/FightDemo/Levels/GoblinKing_PhaseTwo_Chart.asset");
                Check(user.Validate(out _),"Current user chart rejected");
                go=new GameObject("DenseJudgeValidation"); var battle=go.AddComponent<FightBossRhythmBattle>();
                var type=typeof(FightBossRhythmBattle);
                const BindingFlags flags=BindingFlags.NonPublic|BindingFlags.Instance;
                var noteType=type.GetNestedType("Note",BindingFlags.NonPublic);
                var list=(System.Collections.IList)type.GetField("notes",flags).GetValue(battle);
                object Make(double beat,int lane)
                { var n=Activator.CreateInstance(noteType); noteType.GetField("beat").SetValue(n,beat); noteType.GetField("lane").SetValue(n,lane); list.Add(n); return n; }
                var first=Make(20,0); var second=Make(20.2,0); var right=Make(20.3,2);
                object Pick(int lane,double beat)=>type.GetMethod("FindNearestNote",flags).Invoke(battle,new object[]{lane,beat,.24d});
                Check(ReferenceEquals(Pick(0,20.18),second),"Nearest later note not selected");
                Check(ReferenceEquals(Pick(0,20.1),first),"Tie did not prefer earlier note");
                Check(ReferenceEquals(Pick(2,20.18),right),"Wrong lane selection");
                Check(Pick(1,20.18)==null,"Other lane consumed note");
                noteType.GetField("accepted").SetValue(second,true);
                Check(ReferenceEquals(Pick(0,20.18),first),"Accepted note consumed twice");
                noteType.GetField("resolved").SetValue(first,true);
                Check(Pick(0,20.18)==null,"Missed/resolved note was rescued");
                Check((float)type.GetField("missLockMilliseconds",flags).GetValue(battle)==80,"Wrong lock default");
                File.WriteAllText("Temp/BossDenseJudgement.result","PASS: user chart valid; 100ms/50ms overlaps allowed; nearest same-lane selection; earlier tie; no cross-lane/double consumption; missed notes excluded; 80ms default.");
            }
            catch(Exception e){File.WriteAllText("Temp/BossDenseJudgement.result","FAIL: "+e);}
            finally {if(go) UnityEngine.Object.DestroyImmediate(go); if(chart) UnityEngine.Object.DestroyImmediate(chart); File.Delete(request);}
        }
    }
}

namespace RhythmHunter.FightDemoEditor
{
    [InitializeOnLoad]
    internal static class FightBossAdvancedEditorValidation
    {
        static FightBossRhythmChartWindow window;
        static FightBossRhythmChart scratch;
        static double deadline;
        const BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic;
        static object Get(string n)=>typeof(FightBossRhythmChartWindow).GetField(n,Flags).GetValue(window);
        static void Set(string n,object v)=>typeof(FightBossRhythmChartWindow).GetField(n,Flags).SetValue(window,v);
        static object Call(string n,params object[] a)=>typeof(FightBossRhythmChartWindow).GetMethod(n,Flags).Invoke(window,a);
        static void Check(bool value,string message){if(!value)throw new Exception(message);}
        static FightBossAdvancedEditorValidation()=>EditorApplication.update+=Tick;
        static void Tick()
        {
            const string request="Temp/BossAdvancedEditor.request";
            if(!File.Exists(request)||EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling||EditorApplication.isUpdating)return;
            try
            {
                if(!window)
                {
                    scratch=ScriptableObject.CreateInstance<FightBossRhythmChart>();
                    scratch.notes.Add(new FightBossRhythmChart.Note{useFreeTime=true,timeSeconds=10});
                    scratch.notes.Add(new FightBossRhythmChart.Note{useFreeTime=true,timeSeconds=10.1,lane=FightBossRhythmChart.Lane.Middle});
                    scratch.notes.Add(new FightBossRhythmChart.Note{useFreeTime=true,timeSeconds=10.4,lane=FightBossRhythmChart.Lane.Right});
                    window=EditorWindow.GetWindow<FightBossRhythmChartWindow>(); Set("chart",scratch); Call("LoadSong"); deadline=EditorApplication.timeSinceStartup+25;return;
                }
                Call("PollWaveform");
                var peaks=(float[])Get("peaks");
                if(peaks==null && EditorApplication.timeSinceStartup<deadline)return;
                Check(peaks!=null && peaks.Length>10000 && peaks.Max()>.01f,"Waveform failed: "+Get("waveformStatus"));
                var original=new Dictionary<int,double>{{0,10},{1,10.1},{2,10.4}};
                Call("TranslateSelection",original,.25d);
                Check(Math.Abs(scratch.notes[0].timeSeconds-10.25)<1e-6 && Math.Abs(scratch.notes[1].timeSeconds-scratch.notes[0].timeSeconds-.1)<1e-6,"Translation changed gap");
                Call("TranslateSelection",original,-20d);
                Check(scratch.notes[0].timeSeconds==0 && Math.Abs(scratch.notes[2].timeSeconds-.4)<1e-6,"Group boundary changed gap");
                Call("TranslateSelection",original,0d);
                var selection=(HashSet<int>)Get("selection");selection.Clear();selection.UnionWith(new[]{0,1,2}); Set("spacingBeats",.5f);
                Call("SpaceSelection");
                double spacing=30000/(double)Get("tempo")/1000;
                Check(Math.Abs(scratch.notes[2].timeSeconds-(10+spacing*2))<1e-6,"Equal spacing incorrect");
                Undo.FlushUndoRecordObjects(); Undo.PerformUndo();
                Check(Math.Abs(scratch.notes[2].timeSeconds-10.4)<1e-6,"Spacing undo failed");
                File.WriteAllText("Temp/BossAdvancedEditor.result","PASS: original MP3 waveform decoded, nonzero 2ms peaks; rigid group translation; boundary clamp preserves spacing; half-beat equal spacing; Undo restores timestamps.");
                Finish(request);
            }
            catch(Exception e){File.WriteAllText("Temp/BossAdvancedEditor.result","FAIL: "+e);Finish(request);}
        }
        static void Finish(string request)
        {
            if(window){Set("chart",AssetDatabase.LoadAssetAtPath<FightBossRhythmChart>("Assets/FightDemo/Levels/GoblinKing_PhaseTwo_Chart.asset"));Set("selected",-1);((HashSet<int>)Get("selection")).Clear(); window.position=new Rect(220,90,1050,850);window.Repaint();}
            if(scratch)UnityEngine.Object.DestroyImmediate(scratch); window=null;scratch=null;File.Delete(request);
        }
    }
}
