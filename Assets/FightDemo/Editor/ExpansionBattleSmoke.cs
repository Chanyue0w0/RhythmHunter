using System;
using System.IO;
using System.Linq;
using System.Reflection;
using RhythmHunter.FightDemo;
using RhythmHunter.RhythmDemo;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Command = RhythmHunter.FightDemo.FightInputRouter.HeroCommand;

namespace RhythmHunter.FightDemoEditor
{
    // Temp/ExpansionSmoke.request: one team per line, IDs in front/middle/back order,
    // optional repeating call pattern (F/M/B or - to rest), e.g.
    // Minotaur,Dwarf,Alchemist MMMFBFFF
    // LongswordWarrior,SkeletonGunner,Bard BMMFF
    // Windblade,SkeletonGunner,Bard BMMFFFFF
    // Lancer,Windblade,Drummer FBBBBMBMBMBMFBMB Killer
    // Killer or Giant skips the first normal goblin in Cave A/B before measurement.
    // Real enemy AI, timeline and HP. Perfect injected inputs do not test latency.
    [InitializeOnLoad]
    static class ExpansionBattleSmoke
    {
        const string Key = "RhythmHunter.ExpansionSmoke";
        const string Request = "Temp/ExpansionSmoke.request";
        const string Report = "Temp/ExpansionSmoke.log";
        const string Done = "Temp/ExpansionSmoke.done";
        const int Beats = 16;
        static readonly MethodInfo Judge = typeof(FightCombatController).GetMethod(
            "ApplyHeroJudgement", BindingFlags.Instance | BindingFlags.NonPublic);
        static string[] teams, ids;
        static string pattern;
        static string expectedId;
        static int stageIndex, peakScheduled;
        static long skipBeat;
        static FightChapterDefinition chapter;
        static FightCombatController previous, fight;
        static FightUnitSlot enemy;
        static int index, calls, attacks, blocks, hits, failures, issued;
        static float initialHp, initialEnemy;
        static long firstBeat;
        static double deadline;
        static bool Active => SessionState.GetBool(Key, false);

        static ExpansionBattleSmoke() => EditorApplication.update += Tick;
        static void Log(string text) => File.AppendAllText(Report, text + Environment.NewLine);
        static void Require(bool ok, string msg) { if (!ok) throw new InvalidOperationException(msg); }

        static void Setup()
        {
            if (Active)
            {
                var path = SessionState.GetString(Key+".scene", "");
                EditorSceneManager.playModeStartScene = path.Length == 0 ? null : AssetDatabase.LoadAssetAtPath<SceneAsset>(path);
                Application.runInBackground = SessionState.GetBool(Key+".background", false);
                var result = SessionState.GetString(Key+".result", "FAIL interrupted");
                SessionState.EraseBool(Key);
                SessionState.EraseString(Key+".scene");
                SessionState.EraseString(Key+".teams");
                SessionState.EraseString(Key+".result");
                SessionState.EraseBool(Key+".background");
                Log(result + " | restored");
                File.WriteAllText(Done, result);
                return;
            }
            if (!File.Exists(Request) || SessionState.GetBool("RhythmHunter.PulseVerify", false) ||
                File.Exists("Temp/PulseVerify.request") || File.Exists("Temp/HeroDemo.request")) return;
            string lines = File.ReadAllText(Request).Trim();
            File.Delete(Request);
            File.Delete(Done);
            for (int i = 0; i < SceneManager.sceneCount; i++)
                Require(!SceneManager.GetSceneAt(i).isDirty, "Save open scenes before testing");
            Require(lines.Length > 0, "No teams requested");
            var scene = AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/FightDemo/Scenes/Art2_FightScene.unity");
            Require(scene, "Missing Art2_FightScene");
            File.WriteAllText(Report, $"Expansion smoke {DateTime.Now:O} | Ch2 | {Beats} active beats | perfect judgement injected\n");
            SessionState.SetString(Key+".scene", AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene) ?? "");
            SessionState.SetBool(Key+".background", Application.runInBackground);
            SessionState.SetString(Key+".teams", lines);
            SessionState.SetBool(Key, true);
            teams = null;
            EditorSceneManager.playModeStartScene = scene;
            EditorApplication.isPlaying = true;
        }

        static void Finish(string message)
        {
            Detach();
            SessionState.SetString(Key+".result", message);
            EditorApplication.isPlaying = false;
        }

        static void Tick()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            try
            {
                if (!EditorApplication.isPlayingOrWillChangePlaymode) { Setup(); return; }
                if (!Active || !EditorApplication.isPlaying || Time.frameCount < 10 ||
                    SessionState.GetString(Key+".result", "").Length > 0) return;
                if (teams == null)
                {
                    Application.runInBackground = true;
                    teams = SessionState.GetString(Key+".teams", "").Split(new[]{'\r','\n'}, StringSplitOptions.RemoveEmptyEntries);
                    index = failures = 0;
                    chapter = AssetDatabase.LoadAssetAtPath<FightChapterDefinition>("Assets/FightDemo/Levels/Chapter02.asset");
                    Require(chapter && chapter.Stages[0] && !chapter.Stages[0].Tutorial && !chapter.Stages[0].BossStage, "Expected Ch2-1");
                    Require(Judge != null, "Missing input entry");
                    previous = fight = null;
                    deadline = EditorApplication.timeSinceStartup + 60;
                }
                Require(EditorApplication.timeSinceStartup < deadline, $"Timeout on {teams[index]}");
                if (SceneTransitionManager.Busy) return;
                var f = fight ? fight : UnityEngine.Object.FindFirstObjectByType<FightCombatController>();
                if (!f) return;
                // A destroyed Unity object compares equal to null during reload.
                if (ReferenceEquals(previous, null)) { StartTeam(f); return; }
                if (f == previous || f.GetComponent<FightLevelPlanner>().ActiveStage != chapter.Stages[stageIndex]) return;
                if (f.AwaitingBattleStart) { f.TryBeginBattle(); return; }
                if (fight && (f.BattleEnded || !enemy || enemy.CurrentHp <= 0 || f.WaveTransitionActive)) { Summarize(); return; }
                if (f.BattleEntranceRunning || f.WaveTransitionActive || !f.BeatClock.HasTimingAnchor ||
                    f.NormalBattleBeatCount < 1 || !f.TryGetMusicBeatPosition(out _)) return;
                if (!fight && stageIndex != 0)
                {
                    if (f.CurrentWave == 1)
                    {
                        if (skipBeat < 0)
                        {
                            var ng = f.RosterManager.ActiveEnemies.Single(e => e && e.HasCharacter && e.CurrentHp > 0);
                            Require(ng.CharacterDefinition.CharacterId == "Goblin_Normal" && !ng.IsEndlessDummy, "Unexpected first wave");
                            Log("Setup only: clearing W1 normal goblin before elite measurement");
                            ng.TakeDamage(ng.CurrentHp);
                            Require(ng.CurrentHp <= 0, "Failed to clear W1");
                        }
                        skipBeat = f.NormalBattleBeatCount;
                        return;
                    }
                    Require(f.CurrentWave == 2, "Expected W2 elite");
                    if (f.NormalBattleBeatCount <= skipBeat) return;
                }
                if (!fight) Bind(f);
                long t = f.NormalBattleBeatCount - firstBeat;
                if (t < issued) return;
                if (t >= Beats) { Summarize(); return; }
                if (t > issued) Log($"WARN missed {t-issued} beat(s)");
                issued = (int)t + 1;
                peakScheduled = Math.Max(peakScheduled, f.ScheduledEnemyHitCount);
                Log($"  t={issued} beat={f.BeatClock.LatestBeat.GlobalBeat} scheduled={f.ScheduledEnemyHitCount} rage={f.DrumRageActive} extra={f.DrumStrikes} shift={f.TimeShifts} ready={f.LanceReady} potion={f.PotionAge} attacks={attacks} blocks={blocks}");
                char key = pattern[(int)t % pattern.Length];
                if (key == '-') return;
                var cmd = key == 'F' ? Command.Front : key == 'M' ? Command.Middle : Command.Back;
                var b = f.BeatClock.LatestBeat;
                var nearest = new FmodBeatClock.NearestBeat(b.GlobalBeat,b.Bar,b.Beat,b.TimelinePositionMs,0);
                var result = new FmodRhythmJudge.Result(FmodRhythmJudge.Grade.Perfect,0,b.TimelinePositionMs,b.TimelinePositionMs,nearest,false,"Expansion smoke");
                Judge.Invoke(f,new object[]{f.GetHeroForCommand(cmd),cmd,result});
            }
            catch (Exception e)
            {
                if (Active) Finish("FAIL " + e.GetBaseException());
                else File.WriteAllText(Done, "FAIL " + e.Message);
            }
        }

        static void StartTeam(FightCombatController f)
        {
            var row = teams[index].Split(new[]{' ','\t'},StringSplitOptions.RemoveEmptyEntries);
            ids = row[0].Split(',');
            pattern = row.Length > 1 ? row[1].ToUpperInvariant() : "FMB";
            Require(ids.Length == 3 && ids.Distinct().Count() == 3 && row.Length <= 3 && pattern.All(c => "FMB-".Contains(c)), "Invalid team " + teams[index]);
            stageIndex = row.Length < 3 ? 0 : row[2] == "Killer" ? 2 : row[2] == "Giant" ? 3 : -1;
            Require(stageIndex >= 0, "Expected Killer or Giant");
            var stage = chapter.Stages[stageIndex];
            Require(stage && !stage.Tutorial && !stage.BossStage, "Expected ordinary stage");
            expectedId = stageIndex == 0 ? "Goblin_Normal" : "Goblin_" + row[2];
            skipBeat = -1;
            var catalog = Resources.Load<BarHubCatalog>("BarHubCatalog");
            var party = new BarParty(catalog);
            for(int i=0;i<3;i++)
            {
                var hero = catalog.heroes.FirstOrDefault(h => h.prefab && h.prefab.CharacterId == ids[i] && !h.PreviewOnly);
                Require(hero != null, "Missing playable ID " + ids[i]);
                party.Set(i,hero);
            }
            Require(party.Confirm(), "Invalid party");
            Log($"Team {index+1} {teams[index]}");
            previous = f;
            var pause = f.GetComponent<FightPauseController>();
            pause.SetPaused(true);
            if (!pause.TryLoadStage(chapter,stageIndex,out string error)) throw new InvalidOperationException(error);
        }

        static void Bind(FightCombatController f)
        {
            var slots = new[]{ f.FrontHero.UnitSlot, f.SecondHero.UnitSlot, f.ThirdHero.UnitSlot };
            Require(slots.Select(h => h.CharacterDefinition.CharacterId).SequenceEqual(ids), "Team mismatch");
            enemy = f.RosterManager.ActiveEnemies.FirstOrDefault(e => e && e.HasCharacter && e.CurrentHp > 0);
            Require(enemy && !enemy.IsEndlessDummy && enemy.CharacterDefinition.CharacterId == expectedId, "Expected " + expectedId);
            fight = f;
            calls = attacks = blocks = hits = issued = peakScheduled = 0;
            initialHp = f.PartyHp;
            initialEnemy = enemy.CurrentHp;
            firstBeat = f.NormalBattleBeatCount;
            enemy.DamageConfirmed += Hit;
            f.HeroCalled += Call;
            f.EnemyAttackResolved += Attack;
            Log($"Start pulse={f.Pulse} enemy={enemy.CharacterDefinition.CharacterId} HP={initialEnemy} party={initialHp}");
        }

        static void Call(FightCombatController.HeroCallResult c) { calls++; Log($"  t={issued} {c.Command} {c.Message}"); }
        static void Hit(FightUnitSlot slot, FightUnitSlot.DamageKind kind) { hits++; Log($"  hit {kind} HP={slot.CurrentHp}"); }
        static void Attack(FightCombatController.EnemyAttackResult a)
        {
            attacks++;
            if (a.Blocked) blocks++;
            Log($"  attack beat={a.GlobalBeat} block={a.Blocked} damage={a.Damage} HP={a.PartyHp}");
        }
        static void Detach()
        {
            if (enemy) enemy.DamageConfirmed -= Hit;
            if (fight) { fight.HeroCalled -= Call; fight.EnemyAttackResolved -= Attack; }
            enemy = null;
            previous = fight = null;
        }
        static void Summarize()
        {
            var damage = initialEnemy - (enemy && enemy.HasCharacter ? enemy.CurrentHp : 0f);
            bool ok = calls > 0 && hits > 0 && damage > 0 && fight.PartyHp > 0;
            if (stageIndex != 0 && ids.Contains("Drummer"))
                ok &= fight.DrumStrikes > 0 && blocks > 0;
            if (teams[index] == "Chrono,Lancer,Alchemist MFMBFFFFMMMMMMMM")
                ok &= fight.TimeShifts == 5 && fight.PotionRefined && fight.LanceReady;
            if (!ok) failures++;
            Log($"{(ok?"PASS":"FAIL")} {teams[index]} beats={issued} calls={calls} hits={hits} damage={damage} HP={initialHp}->{fight.PartyHp} scheduledPeak={peakScheduled} attacks={attacks} blocks={blocks} drum={fight.DrumHits} extra={fight.DrumStrikes} lance={fight.LanceCounters} power={fight.InnerPower} trio={fight.TrioHits} encore={fight.EncoreHits} counters={fight.WindCounters}");
            Detach();
            if (++index == teams.Length) Finish($"{(failures==0?"PASS":"FAIL")} teams={teams.Length} failed={failures}");
            else deadline = EditorApplication.timeSinceStartup + 60;
        }
    }
}
