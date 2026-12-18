#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using RhythmHunter.RhythmDemo;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.EventSystems;

namespace RhythmHunter.FightDemo
{
    // Runs in the actual Development Player as well as the Editor; no simulated music clock.
    public sealed partial class FightMusicRuntimeValidation : MonoBehaviour
    {
        const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;
        string mode, output;
        int step, phaseEntries, pauseStage, lastRaw, maxDrift, driftFrames;
        double started, at, pausedUntil, lastModeAt;
        long beats, lastBeat = -1;
        bool requestedReload, sawOvertime, sawFeverFull, sawOutput;
        float frozenIntensity;
        int frozenRaw;
        FightCombatController fight;
        FmodBeatClock clock;
        FightPauseController pause;
        Gamepad testPad;
        Keyboard testKeyboard;
        double releaseInputAt;
        readonly List<string> notes = new();
        readonly HashSet<FightBossRhythmChart.Note> submittedNotes = new();
        readonly HashSet<double> submitted = new();
        float[] openingMix;
        double nextOpeningSample;
        int openingFrames;
        bool useV3Validation;
        BattleMusicVersion TestVersion => useV3Validation ? BattleMusicVersion.LayeredV3 : BattleMusicVersion.LayeredV2;
        FMOD.Studio.EventInstance Original => Field<FMOD.Studio.EventInstance>(clock,"musicInstance");
        FMOD.Studio.EventInstance Layers => Field<FMOD.Studio.EventInstance>(clock,"layersInstance");
        static T Field<T>(object value,string name) => (T)value.GetType().GetField(name,Flags).GetValue(value);
        static void Set(object value,string name,object data) => value.GetType().GetField(name,Flags).SetValue(value,data);
        static void Check(bool valid,string message) { if (!valid) throw new Exception(message); }
        double Now => Time.realtimeSinceStartupAsDouble;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            string mode=null;
            var args=Environment.GetCommandLineArgs();
            int index=Array.IndexOf(args,"--music-validation");
            if(index>=0 && index+1<args.Length) mode=args[index+1];
#if UNITY_EDITOR
            if(File.Exists("Temp/MusicRuntimeValidation.request")) mode=File.ReadAllText("Temp/MusicRuntimeValidation.request").Trim();
#endif
            if(string.IsNullOrEmpty(mode)) return;
            var go=new GameObject("Music Runtime Validation"); DontDestroyOnLoad(go);
            var test=go.AddComponent<FightMusicRuntimeValidation>();
            test.useV3Validation=mode.StartsWith("v3") || mode.EndsWith("-v3");
            test.mode=mode.EndsWith("-v3") ? mode.Substring(0,mode.Length-3) : mode; test.started=Time.realtimeSinceStartupAsDouble;
            index=Array.IndexOf(args,"--music-report");
            test.output=index>=0 && index+1<args.Length ? args[index+1] : Path.GetFullPath(test.useV3Validation ? "output/audio/music-v3-runtime-validation-20261209" : "output/audio/combo-production-validation-20261208");
            Directory.CreateDirectory(test.output);
            test.Log("Start " + mode + "; " + Application.unityVersion + "; Editor=" + Application.isEditor);
        }

        void Log(string text) { notes.Add((Now-started).ToString("F2")+"s: "+text); }
        void Update()
        {
            try
            {
                Application.runInBackground=true;
                if(releaseInputAt>0 && Now>=releaseInputAt)
                {
                    if(testPad!=null) InputSystem.QueueStateEvent(testPad,new GamepadState());
                    if(testKeyboard!=null) InputSystem.QueueStateEvent(testKeyboard,new KeyboardState());
                    releaseInputAt=0;
                }
                Check(Now-started<210,"Timeout step "+step);
                if (!fight)
                {
                    fight=FindFirstObjectByType<FightCombatController>(); if(!fight) return;
                    clock=fight.BeatClock; pause=fight.GetComponent<FightPauseController>();
                    lastBeat=-1; lastRaw=0;
                    Set(fight,"endBattleOnZeroHp",false);
                    fight.SetFrontHeroHealthSystemEnabled(false);
                    if(step!=7 && mode!="prefs")
                    {
                        fight.MusicVersion=TestVersion;
                        fight.MusicTesting=FightCombatController.MusicTestMode.Automatic;
                        fight.BattleMusicVolume=.673f;
                    }
                    var debug=fight.GetComponent<FightBossStageDebug>();
                    if(debug) { Set(debug,"completePhaseOneOnStart",false); Set(debug,"skipToPhaseTwoOnStart",false); }
                    if(mode=="v3-waves" && fight.WaveCount<2 && !requestedReload)
                    {
                        var planner=fight.GetComponent<FightLevelPlanner>();
                        var chapter=planner.SelectableChapters.First(c=>c && c.Stages.Any(s=>s && !s.BossStage && !s.Tutorial && s.Waves.Count>1));
                        int selected=Enumerable.Range(0,chapter.Stages.Count).First(i=>chapter.Stages[i] && !chapter.Stages[i].BossStage && !chapter.Stages[i].Tutorial && chapter.Stages[i].Waves.Count>1);
                        Check(planner.TrySelectForReload(chapter,selected,out string error),error);
                        requestedReload=true;pause.RestartBattle();fight=null;return;
                    }
                    if(mode.StartsWith("boss") && !fight.IsBossMusicStage)
                    {
                        var planner=fight.GetComponent<FightLevelPlanner>();
                        var chapter=planner.SelectableChapters.First(c=>c && c.Stages.Any(s=>s && s.BossStage));
                        int selected=Enumerable.Range(0,chapter.Stages.Count).First(i=>chapter.Stages[i] && chapter.Stages[i].BossStage);
                        Check(planner.TrySelectForReload(chapter,selected,out string error),error);
                        requestedReload=true; pause.RestartBattle(); fight=null; return;
                    }
                    clock.Beat += b => { if(lastBeat>=0 && b.GlobalBeat!=lastBeat+1) Log("Beat discontinuity: "+lastBeat+" -> "+b.GlobalBeat); lastBeat=b.GlobalBeat; beats++; };
                    fight.BossPhaseTwoStarted += ()=> {phaseEntries++;Log("Boss phase two entered");};
                }
                if(mode=="opening" && clock.IsPlaying && (openingFrames++<30 || Now>=nextOpeningSample))
                {
                    nextOpeningSample=Now+1;
                    Layers.getPlaybackState(out var layerState); Original.getPlaybackState(out var originalState);
                    Log("Opening sample: entrance="+fight.BattleEntranceRunning+" combo="+fight.MusicComboCount+
                        " intensity="+fight.ComboMusicIntensity+" state="+originalState+"/"+layerState+" mix="+string.Join(",",ReadMix()));
                    if(layerState==FMOD.Studio.PLAYBACK_STATE.PLAYING && fight.BattleEntranceRunning)
                        CheckOpeningMix(ReadMix());
                }
                if(fight.BattleEntranceRunning) return;
                if(fight.AwaitingBattleStart) { fight.TryBeginBattle(); return; }
                if(!clock.IsPlaying)
                {
                    if(mode=="boss-defeat" && fight.BattleEnded)
                    {
                        // Audio fade can finish before the combat presentation's final Update.
                        if(fight.DefeatSlowMotionActive) return;
                        Check(!fight.BattleWon && !clock.LayeredMusicAvailable && Time.timeScale==1,"Defeat cleanup failed");
                        Log("Boss defeat pitch/fade stopped both events; time restored");Finish(true);return;
                    }
                    if(mode.StartsWith("boss") && fight.CurrentBossMusicPhase==FightCombatController.BossMusicPhase.PhaseTwoMusicEnded)
                    {
                        Check(phaseEntries==1 && sawFeverFull && sawOutput,"Boss full music/output/transition missing");
                        Check(!clock.LayeredMusicAvailable,"Companion survived music stop");
                        Log("Boss_End stopped both events; phase entries="+phaseEntries); Finish(true); return;
                    }
                    return;
                }
                if(!clock.HasTimingAnchor) return;
                Check(clock.LayeredMusicAvailable,"V2 bank unavailable");
                Original.getDescription(out var description); description.getID(out var id);
                Check(id==FMOD.GUID.Parse("{6eee4bf1-1dfb-4dbe-a009-827539738fb6}"),"Authored event was replaced");
                clock.TryGetRawTimelinePositionMs(out int raw);
                Check(clock.TryGetLayerTimelinePositionMs(out int layerRaw),"Companion timeline unavailable");
                int drift=Math.Abs(raw-layerRaw);
                if(clock.OvertimeMusicEnabled) drift=Math.Min(drift,Math.Abs(drift-15868));
                // The audio thread may publish a new snapshot between two API reads.
                clock.TryGetRawTimelinePositionMs(out int rawAfter);
                if(!clock.BossSectionJumpInProgress && rawAfter==raw)
                {
                    maxDrift=Math.Max(maxDrift,drift);driftFrames=drift>3?driftFrames+1:0;
                    Check(drift<55 && driftFrames<5,"Sustained timeline drift "+raw+" / "+layerRaw);
                }
                if(raw<lastRaw-100 && clock.OvertimeMusicEnabled) Log("Native wrap "+lastRaw+" -> "+raw);
                lastRaw=raw;
                if(Layers.getChannelGroup(out var group)==FMOD.RESULT.OK && group.getDSP(0,out var dsp)==FMOD.RESULT.OK)
                {
                    dsp.setMeteringEnabled(false,true);
                    if(dsp.getMeteringInfo(IntPtr.Zero,out var meter)==FMOD.RESULT.OK)
                        for(int c=0;c<meter.numchannels;c++) sawOutput|=meter.rmslevel[c]>.00001f;
                }
                if(pausedUntil>0)
                {
                    if(Now<pausedUntil-.35) {frozenRaw=raw;frozenIntensity=fight.ComboMusicIntensity;}
                    if(Now<pausedUntil) return;
                    Check(Math.Abs(raw-frozenRaw)<3 && fight.ComboMusicIntensity==frozenIntensity,"Pause moved music/fade");
                    pause.SetPaused(false); pausedUntil=0; Log("Pause/resume passed"); return;
                }
                if(mode=="prefs")
                {
                    Check(fight.MusicVersion==TestVersion && Mathf.Abs(fight.BattleMusicVolume-.37f)<.001f &&
                        Mathf.Abs(fight.MusicRiseBeats-1.5f)<.001f && Mathf.Abs(fight.MusicFallBeats-3.5f)<.001f &&
                        fight.MusicTesting==FightCombatController.MusicTestMode.Automatic,"Saved profile not restored in fresh process");
                    Log("Saved version/volume/rise/fall restored in a new Player process; manual mode not persisted");Finish(true);
                }
                else if(mode.StartsWith("v3")) ValidateV3();
                else if(mode=="opening") Opening();
                else if(mode=="controls") Controls();
                else if(mode.StartsWith("boss")) Boss(raw); else Normal(raw);
                if(!enabled || !fight || !clock) return;
                File.WriteAllText(Path.Combine(output,mode+".progress"),$"step={step}, raw={raw}, layers={layerRaw}, loops={clock.CompletedMusicLoops}, beats={beats}, phase={fight.CurrentBossMusicPhase}");
            }
            catch(Exception e) {Log(e.ToString());Finish(false);}
        }
        void PauseCheck() { pause.SetPaused(true); pausedUntil=Now+.8; }
        float[] ReadMix()
        {
            var values=new float[7];
            string[] names={"OriginalGainDb","DrumsGainDb","BassGainDb","GuitarGainDb","TextureGainDb"};
            for(int i=0;i<names.Length;i++)
                Check(Layers.getParameterByName(names[i],out _,out values[i])==FMOD.RESULT.OK,"Missing "+names[i]);
            Original.getVolume(out _,out values[5]); Layers.getVolume(out _,out values[6]);
            return values;
        }
        void Opening()
        {
            if(step==0)
            {
                openingMix=ReadMix();
                CheckOpeningMix(openingMix);
                // Compare steady-state volume after FMOD finishes its initial ramp.
                if(Math.Abs(openingMix[6]-.673f)>.001f) return;
                Check(fight.MusicComboCount==0 && fight.ComboMusicIntensity==0,"Opening not zero");
                Log("Opening baseline="+string.Join(",",openingMix)); step=1;
            }
            if(step==1)
            {
                foreach(var enemy in fight.FeverEnemies) if(enemy) enemy.RestoreFullHealth();
                var judge=fight.GetComponent<FmodRhythmJudge>();
                if(!clock.TryGetTimelinePositionMs(out int ms) || !clock.TryGetNearestBeat(ms+judge.JudgementOffsetMs,out var beat)) return;
                if(Math.Abs(beat.DeltaMs)<35 && submitted.Add(beat.GlobalBeat))
                    fight.SubmitHeroCommand(FightInputRouter.HeroCommand.Middle);
                if(fight.MusicComboCount>=16) {step=2;at=Now;}
            }
            else if(step==2 && Now-at>2)
            {
                Check(fight.ComboMusicIntensity>.99f,"Did not rise");Log("Full="+string.Join(",",ReadMix()));
                fight.SetFrontHeroHealthSystemEnabled(true);
                fight.ApplyPartyDamage(1,clock.LatestBeat.GlobalBeat);
                fight.SetFrontHeroHealthSystemEnabled(false);
                Check(fight.MusicComboCount==0,"Damage did not break combo");step=3;at=Now;
            }
            else if(step==3 && Now-at>3)
            {
                Check(fight.ComboMusicIntensity==0,"Did not fall");var mix=ReadMix();
                Log("After damage="+string.Join(",",mix));
                for(int i=0;i<mix.Length;i++) Check(Math.Abs(mix[i]-openingMix[i])<.01f,"Opening/drop mismatch at "+i);
                Finish(true);
            }
        }
        void CheckOpeningMix(float[] mix)
        {
            float[] expected={-80,20*Mathf.Log10(.7f),20*Mathf.Log10(.35f),20*Mathf.Log10(.05f),20*Mathf.Log10(.15f),0,.673f};
            for(int i=0;i<6;i++)
                Check(Math.Abs(mix[i]-expected[i])<.01f,"Opening not low-stage at "+i+": "+mix[i]);
            // FMOD's startup volume ramp may still be settling during entrance.
            Check(mix[6]>=0 && mix[6]<=.674f,"Opening layer volume exceeded configured level");
        }
        void Pad(GamepadButton button) { InputSystem.QueueStateEvent(testPad,new GamepadState().WithButton(button)); releaseInputAt=Now+.08;at=Now; }
        void KeyPress(Key key) { InputSystem.QueueStateEvent(testKeyboard,new KeyboardState(key)); releaseInputAt=Now+.08;at=Now; }
        void Controls()
        {
            if(step>0 && Now-at<.3) return;
            string selected=EventSystem.current?.currentSelectedGameObject?.name;
            switch(step)
            {
                case 0: testPad=InputSystem.AddDevice<Gamepad>();testKeyboard=InputSystem.AddDevice<Keyboard>();Pad(GamepadButton.Start);step=1;break;
                case 1: Check(pause.IsPaused,"START did not pause");Pad(GamepadButton.DpadRight);step=2;break;
                case 2: Pad(GamepadButton.DpadRight);step=3;break;
                case 3: Check(selected=="音樂版本 / 試聽","D-pad navigation missed music menu: "+selected);Pad(GamepadButton.South);step=4;break;
                case 4: Check(Field<bool>(pause,"musicPageOpen"),"A did not open music page");Pad(GamepadButton.DpadRight);step=5;break;
                case 5: Pad(GamepadButton.DpadRight);step=6;break;
                case 6: Check(selected=="V2 分軌漸進版","D-pad missed V2: "+selected);Pad(GamepadButton.DpadRight);step=18;break;
                case 18: Check(selected=="V3 樂器解鎖版","D-pad missed V3: "+selected);Pad(GamepadButton.South);step=7;break;
                case 7: Check(fight.MusicVersion==BattleMusicVersion.LayeredV3,"A did not select V3");Pad(GamepadButton.DpadDown);step=8;break;
                case 8: Check(selected=="Fever 高潮試聽","D-pad missed Fever: "+selected);Pad(GamepadButton.South);step=9;break;
                case 9: Check(fight.MusicTesting==FightCombatController.MusicTestMode.FeverPreview,"Fever button not submitted");Pad(GamepadButton.East);step=10;break;
                case 10: Check(pause.IsPaused && !Field<bool>(pause,"musicPageOpen"),"B did not return to pause root");Pad(GamepadButton.East);step=11;break;
                case 11: Check(!pause.IsPaused && Time.timeScale==1,"B did not resume");KeyPress(Key.Escape);step=12;break;
                case 12: Check(pause.IsPaused,"ESC did not pause");KeyPress(Key.RightArrow);step=13;break;
                case 13: KeyPress(Key.RightArrow);step=14;break;
                case 14: Check(selected=="音樂版本 / 試聽","Keyboard navigation missed music menu");KeyPress(Key.Enter);step=15;break;
                case 15: Check(Field<bool>(pause,"musicPageOpen"),"Enter did not open music page");KeyPress(Key.Escape);step=16;break;
                case 16: Check(pause.IsPaused && !Field<bool>(pause,"musicPageOpen"),"ESC must return one page");KeyPress(Key.Escape);step=17;break;
                case 17: Check(!pause.IsPaused,"ESC must resume at root");Log("Input System virtual gamepad START/D-pad/A/B and keyboard ESC/arrows/Enter passed");Finish(true);break;
            }
        }
        void Normal(int raw)
        {
            Check(clock.OvertimeMusicEnabled,"Non-deadline normal stage did not arm native loop");
            Check(raw<63550,"Normal stage leaked into Boss music section");
            if(step==0)
            {
                Check(!fight.StageDeadlineEnabled,"Expected no-deadline normal stage");
                fight.MusicTesting=FightCombatController.MusicTestMode.ManualStage;
                fight.ManualMusicStage=5; step=1; at=Now; Log("Normal no-deadline loop armed");
            }
            if(step==1 && Now-at>3)
            {
                Check(fight.ComboMusicIntensity>.99f,"Full manual music");
                PauseCheck(); step=2;
            }
            if(step==2 && clock.CompletedMusicLoops>=1)
            {
                Check(raw>=47600 && raw<63472,"Wrong native loop region");
                fight.MusicVersion=BattleMusicVersion.Original; at=Now; step=3; Log("Loop 1: switching to real original");
            }
            if(step==3 && Now-at>.5)
            {
                Original.getVolume(out float original);Layers.getVolume(out float layer);
                Check(original>0 && layer==0,"Original routing");
                fight.MusicVersion=BattleMusicVersion.Filtered;at=Now;step=4;
            }
            if(step==4 && Now-at>.5)
            {
                Check(clock.MusicProgressionFilterAttached,"Filter unavailable");
                fight.MusicVersion=TestVersion;step=5;Log("Back to "+TestVersion+" without restart");
            }
            if(step==5 && clock.CompletedMusicLoops>=2) { PauseCheck();step=6; }
            if(step==6 && clock.CompletedMusicLoops>=3)
            {
                Check(beats>180 && sawOutput,"Beat/output not sustained through mute/loops");
                fight.BattleMusicVolume=.37f;fight.MusicRiseBeats=1.5f;fight.MusicFallBeats=3.5f;
                fight.SaveMusicSettings();PlayerPrefs.Save();
                var settings=FightMusicPreferences.Load();
                Check(settings!=null && settings.version==TestVersion && Math.Abs(settings.volume-.37f)<.001,"Settings save");
                Log("Three natural native wraps; settings saved; reloading scene");
                pause.SetPaused(true);pause.RestartBattle();fight=null;step=7;requestedReload=true;return;
            }
            if(step==7 && requestedReload)
            {
                // Initial assignment above deliberately exercises runtime controls; read persisted data separately.
                var settings=FightMusicPreferences.Load();
                Check(settings!=null && Math.Abs(settings.volume-.37f)<.001,"Settings lost on reload");
                Check(Time.timeScale==1 && !clock.IsPaused,"Reload left paused");
                Check(Math.Abs(fight.BattleMusicVolume-.37f)<.001 && Math.Abs(fight.MusicRiseBeats-1.5f)<.001 &&
                    fight.MusicTesting==FightCombatController.MusicTestMode.Automatic,"Saved settings not applied / manual mode leaked");
                Log("Reload, persisted profile, time and V2 playback passed");Finish(true);
            }
        }
        void Boss(int raw)
        {
            Check(fight.IsBossMusicStage,"Boss stage not loaded");
            var boss=fight.RosterManager.ActiveEnemies.FirstOrDefault(e=>e && e.BossPhaseOneProtected);
            if(step==0)
            {
                Check(clock.OvertimeMusicEnabled,"Boss native loop not prearmed");
                step=1;at=Now;Log("Boss phase one started");
                if(mode=="boss-early") {Check(boss.DebugCompleteBossPhaseOne(),"Early clear failed");Log("Early clear: wait for natural Normal_End");}
                if(mode=="boss-debug" || mode=="boss-defeat") fight.GetComponent<FightBossStageDebug>().RequestPhaseTwoSkip();
            }
            if(step==1 && pauseStage==0 && raw>10000) {pauseStage=1;PauseCheck();return;}
            if(fight.StageOvertimeActive && !sawOvertime)
            {
                sawOvertime=true;Log("Boss overtime active with native loop");
                if(mode=="boss-overtime") {Check(boss.DebugCompleteBossPhaseOne(),"Overtime clear failed");Log("Cleared during overtime");}
            }
            if(!fight.BossPhaseTwoActive || clock.BossSectionJumpInProgress) return;
            if(step==1)
            {
                Check(!clock.OvertimeMusicEnabled && !fight.StageOvertimeActive,"Loop/pressure leaked into phase two");
                if(mode=="boss-overtime") Check(sawOvertime,"Overtime path not exercised");
                step=2;at=Now;Log("Phase two native section + chart + finale running");
            }
            if(!clock.BossSectionJumpInProgress && Now-at>2)
            {Check(fight.ComboMusicIntensity>.99f,"Boss two must have full music");sawFeverFull=true;}
            var rhythm=fight.BossRhythm;
            Check(rhythm==null || string.IsNullOrEmpty(rhythm.ChartError),"Boss chart error: "+rhythm?.ChartError);
            if(mode=="boss-defeat" && step==2 && Now-at>4)
            {
                fight.SetFrontHeroHealthSystemEnabled(true);Set(fight,"endBattleOnZeroHp",true);
                Set(rhythm,"preventPlayerDeathForTesting",false);Set(fight,"partyArmor",0f);Set(fight,"partyHp",1f);
                fight.ApplyPartyDamage(1,clock.LatestBeat.GlobalBeat);step=8;Log("Actual lethal damage: testing defeat slowdown/fade");return;
            }
            if(mode=="boss-defeat" && fight.DefeatSlowMotionActive)
            {
                Original.getPitch(out float originalPitch);Layers.getPitch(out float layerPitch);
                Check(Math.Abs(originalPitch-layerPitch)<.001f && layerPitch<1,"Defeat pitch not mirrored");return;
            }
            if(step==2 && rhythm && rhythm.CurrentBeat>16)
            {PauseCheck();step=3;fight.MusicVersion=BattleMusicVersion.Original;lastModeAt=Now;return;}
            if(step==3 && Now-lastModeAt>1)
            {fight.MusicVersion=TestVersion;step=4;Log("Boss two original/"+TestVersion+" switch passed");}
            if(rhythm && rhythm.Running)
            {
                var chart=Field<FightBossRhythmChart>(rhythm,"chart");
                clock.TryGetMarkerPosition("Normal_End",out int start);
                foreach(var note in chart.notes)
                {
                    double target=note.EffectiveBeat(clock.MillisecondsPerBeat,rhythm.CurrentBeat,raw-start);
                    if(!submittedNotes.Contains(note) && rhythm.CurrentBeat>=target-.10 && rhythm.CurrentBeat<target+.12)
                    {submittedNotes.Add(note);fight.SubmitHeroCommand((FightInputRouter.HeroCommand)note.lane);}
                }
            }
            var finale=fight.GetComponent<FightBossGemFinale>();
            if(finale && finale.Active && !finale.Fired) finale.Press();
        }
        void Finish(bool passed)
        {
            Log((passed?"PASS":"FAIL")+$" {mode}; max original/V2 drift={maxDrift} ms; beats={beats}; audio={sawOutput}");
            File.WriteAllLines(Path.Combine(output,mode+".txt"),notes);
            enabled=false;
            if(testPad!=null) InputSystem.RemoveDevice(testPad);
            if(testKeyboard!=null) InputSystem.RemoveDevice(testKeyboard);
#if UNITY_EDITOR
            File.Delete("Temp/MusicRuntimeValidation.request");
            UnityEditor.EditorApplication.isPlaying=false;
#else
            Application.Quit(passed?0:1);
#endif
        }
    }
}
#endif
