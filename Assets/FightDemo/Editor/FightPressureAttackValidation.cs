using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using RhythmHunter.FightDemo;
using RhythmHunter.RhythmDemo;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace RhythmHunter.FightDemoEditor
{
    [InitializeOnLoad]
    public static class FightPressureAttackValidation
    {
        const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;
        static object Get(object o, string name) => o.GetType().GetField(name, Flags).GetValue(o);
        static void Set(object o, string name, object value) => o.GetType().GetField(name, Flags).SetValue(o, value);
        static object Call(object o, string name, params object[] args) => o.GetType().GetMethod(name, Flags).Invoke(o, args);
        static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
        static FightPressureAttackValidation() => EditorApplication.update += Poll;
        static void Poll()
        {
            const string request = "Temp/PressureAttackValidation.request";
            if (!File.Exists(request) || EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode ||
                EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            try { File.Delete(request); } catch (IOException) { return; }
            try { Run(); }
            catch (Exception e) { File.WriteAllText("Temp/PressureAttackValidation.result", "FAIL: " + e); Debug.LogException(e); }
        }
        [MenuItem("Rhythm Hunter/Levels/Validate Pressure Attacks")]
        public static void Run()
        {
            if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode) throw new Exception("Stop Play first.");
            var report = new List<string>();
            foreach (int rest in new[] { 1, 2 }) Validate(true, rest, report);
            Validate(false, 2, report);
            Validate(false, 2, report, true);
            Validate(true, 2, report, true);
            File.WriteAllText("Temp/PressureAttackValidation.result", "PASS\n" + string.Join("\n", report));
            Debug.Log("Pressure attack validation PASS\n" + string.Join("\n", report));
        }
        static void Validate(bool enabled, int recovery, List<string> report, bool pairedNormals = false)
        {
            var scene = EditorSceneManager.OpenPreviewScene("Assets/FightDemo/Scenes/Art2_FightScene.unity");
            FightStageDefinition stage = null;
            try
            {
                var fight = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<FightCombatController>(true)).Single();
                var roster = fight.RosterManager;
                // Preview scenes have no FMOD runtime. Preserve VFX/frame events, mute only this test copy.
                Set(fight.GetComponent<FightAudioPlayer>(), "soundEnabled", false);
                // Use a regular encounter. Boss introductions defer spawning until the cinematic ends.
                stage = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<FightStageDefinition>("Assets/FightDemo/Levels/Chapter02_Cave_A.asset"));
                var waves = (List<FightStageDefinition.Wave>)Get(stage, "waves");
                waves[0].front = AssetDatabase.LoadAssetAtPath<FightCharacterDefinition>("Assets/FightDemo/Prefabs/ArtBattle/Goblin_Normal.prefab");
                waves[0].middle = AssetDatabase.LoadAssetAtPath<FightCharacterDefinition>("Assets/FightDemo/Prefabs/ArtBattle/Goblin_Killer.prefab");
                waves[0].back = AssetDatabase.LoadAssetAtPath<FightCharacterDefinition>("Assets/FightDemo/Prefabs/ArtBattle/Goblin_Giant.prefab");
                if (pairedNormals)
                {
                    waves[0].middle = waves[0].front;
                    waves[0].back = null;
                }
                waves[0].pressure = new FightEnemyPressureSettings { enablePressurePhase = enabled, recoveryBeats = recovery };
                Check(roster.TryConfigureStage(stage, out var error), error);
                roster.SpawnConfiguredRoster(); Call(fight, "RebuildRosterAndResetCombat");
                Set(fight, "beatClock", null); Set(fight, "waveEntrance", null); Set(fight, "endBattleOnZeroHp", false);
                Check(fight.TryBeginBattle(), "Cannot start battle");
                var enemies = roster.ActiveEnemies.ToArray();
                Check(enemies.Length == (pairedNormals ? 2 : 3), "Preview roster did not spawn");
                var starts = enemies.ToDictionary(e => e, _ => new List<long>());
                var seenHits = new HashSet<object>();
                long global = -1;
                void Tick()
                {
                    global++;
                    Check(global < 120, $"Preview stalled at wave beat {fight.WaveCombatBeatCount}, battle ended={fight.BattleEnded}, paused={fight.EnemyActionsPaused}");
                    foreach (var enemy in enemies) Call(enemy.CombatAnimator, "AdvancePlayback", .5f);
                    Set(fight, "latestCombatBeat", global);
                    var beat = new FmodBeatClock.BeatSnapshot(global, (int)global / 4 + 1, (int)global % 4 + 1, (int)global * 500, 120, 4, 4);
                    Call(fight, "AdvanceNormalBattleBeat", beat);
                    Call(fight, "StartAuthoredEnemyTurns", global);
                    var newSources = new HashSet<FightUnitSlot>();
                    foreach (var hit in (IEnumerable)Get(fight, "enemyHits"))
                        if (seenHits.Add(hit)) newSources.Add((FightUnitSlot)hit.GetType().GetField("source").GetValue(hit));
                    foreach (var enemy in newSources) starts[enemy].Add(fight.WaveCombatBeatCount);
                    int count = fight.ScheduledEnemyHitCount;
                    Call(fight, "StartAuthoredEnemyTurns", global);
                    Check(count == fight.ScheduledEnemyHitCount, "Duplicate callback spawned another attack");
                    Call(fight, "ResolveEnemyCombatWork", (int)global * 500 + 250);
                }
                while (fight.WaveCombatBeatCount < 20) Tick();
                if (enabled)
                {
                    int hits = fight.ScheduledEnemyHitCount;
                    var frames = enemies.Select(e => e.CombatAnimator.ActiveFrame).ToArray();
                    Call(fight, "BeginEnemyPause");
                    for (int i = 0; i < 5; i++) Tick();
                    Check(fight.WaveCombatBeatCount == 20 && fight.ScheduledEnemyHitCount == hits &&
                        enemies.Select(e => e.CombatAnimator.ActiveFrame).SequenceEqual(frames), "Pause consumed cadence/animation");
                    Call(fight, "EndEnemyPause", true);
                }
                while (fight.WaveCombatBeatCount < (enabled ? 90 : 70)) Tick();
                if (pairedNormals)
                {
                    var first = starts[enemies[0]];
                    var second = starts[enemies[1]];
                    report.Add($"Paired normals pressure={enabled}: {string.Join(",", first)} / {string.Join(",", second)}");
                    Check(!first.Intersect(second).Any(), "Normal goblins attacked on the same beat");
                    if (enabled)
                        Check(starts.Values.All(s => s.Count(b => b >= 20 && b < 40) >= 2 && s.Any(b => b >= 80)),
                            "Pressure suppressed a paired goblin");
                    else
                    {
                        int interval = enemies[0].AttackIntervalBeats;
                        var expected = new List<long>();
                        for (int beat = interval; beat <= 70; beat += interval)
                        {
                            expected.Add(beat);
                            if (beat + interval / 2 <= 70) expected.Add(beat + interval / 2);
                        }
                        Check(first.Concat(second).OrderBy(b => b).SequenceEqual(expected), "Expected alternating normal goblin attacks");
                    }
                    return;
                }
                foreach (var enemy in enemies)
                {
                    var pressureStarts = starts[enemy].Where(b => b >= 20 && b < 40).ToArray();
                    if (enabled)
                    {
                        Check(pressureStarts.Length >= 2, enemy.DisplayName + " did not repeat during pressure");
                        var sequence = enemy.CombatAnimator.FindSequence(FightCharacterCombatAnimator.CombatAnimation.NormalAttack);
                        double duration = Enumerable.Range(0, sequence.Frames.Count).Sum(i => (double)sequence.GetFrameBeats(i));
                        for (int i = 1; i < pressureStarts.Length; i++)
                        {
                            long interval = pressureStarts[i] - pressureStarts[i - 1];
                            Check(interval >= Math.Ceiling(duration + recovery - .00001) && interval <= Math.Ceiling(duration + recovery - .00001) + 1,
                                enemy.DisplayName + " recovery did not use full animation + rest: " + interval);
                        }
                        Check(!starts[enemy].Any(b => b >= 40 && b < 60), "Exit caught up an old normal attack");
                        Check(starts[enemy].Any(b => b >= 80 && b < 90), "Repeat pressure did not resume");
                    }
                    else Check(starts[enemy].SequenceEqual(Enumerable.Range(1, 70 / enemy.AttackIntervalBeats).Select(n => (long)n * enemy.AttackIntervalBeats)), "Disabled pressure changed ordinary intervals for " + enemy.DisplayName + ": " + string.Join(",", starts[enemy]));
                    report.Add($"enabled={enabled} rest={recovery} {enemy.DisplayName}: starts {string.Join(",", starts[enemy])}");
                }
                if (enabled)
                {
                    // Cancel the middle enemy independently, preserving the other active attacks.
                    Call(fight, "ClearEnemyScheduledActions");
                    foreach (var enemy in enemies) enemy.CombatAnimator.InterruptPlayback();
                    Call(fight, "TryStartAuthoredEnemyAttack", enemies[1]);
                    Call(fight, "StartIndependentEnemyAttack", enemies[0]);
                    int before = fight.ScheduledEnemyHitCount;
                    Check(fight.TryInterruptEnemyAttack(enemies[1]) && fight.ScheduledEnemyHitCount == before - 2 && enemies[0].CombatAnimator.IsPlaying,
                        "Interruption failed or canceled another enemy");
                    enemies[1].ApplyStun(4);
                    int middleStarts = starts[enemies[1]].Count;
                    Tick(); Tick();
                    Check(starts[enemies[1]].Count == middleStarts, "Stunned enemy restarted");
                    Call(fight, "ClearEnemyScheduledActions");
                    Check(((IDictionary)Get(fight, "enemyCadences")).Count == 0, "Wave/teardown retained cooldowns");
                }
            }
            finally { if (stage != null) UnityEngine.Object.DestroyImmediate(stage); EditorSceneManager.ClosePreviewScene(scene); }
        }
    }
}
