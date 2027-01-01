using System;
using System.IO;
using System.Linq;
using RhythmHunter.RhythmDemo;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

using RhythmHunter.FightDemo;

namespace RhythmHunter.FightDemoEditor
{
    // Play Mode only. Load the same chapter and command path as the pause menu.
    [InitializeOnLoad]
    static partial class PulseVerifyCheck
    {
        const string Root = "Assets/FightDemo/Levels/";
        const string Request = "Temp/PulseVerify.request";
        const string LogPath = "Temp/PulseVerify.log";
        const string Session = "RhythmHunter.PulseVerify";
        enum Test { Normal, Counters, Early, Overtime, Rules, Practice, PracticeBoundary, PracticeTiming, Party, Crafting, HeroDemo }
        static bool IsPractice => test == Test.Practice || test == Test.PracticeBoundary || test == Test.PracticeTiming;
        static Test test;
        static int index, step, ticks, mask;
        static double start, pausedAt;
        static long frozen, lastTick;
        static Gamepad pad;
        static FightBossRhythmChart.Note[] holds;
        static FightChapterDefinition chapter;
        static bool Active => SessionState.GetBool(Session, false);

        static PulseVerifyCheck() => EditorApplication.update += Tick;

        [MenuItem("Rhythm Hunter/Diagnostics/Pulse battles/Rules")]
        static void Rules() => RequestTest(Test.Rules);
        [MenuItem("Rhythm Hunter/Diagnostics/Pulse battles/Normal turns")]
        static void Normal() => RequestTest(Test.Normal);
        [MenuItem("Rhythm Hunter/Diagnostics/Pulse battles/Counter finishers")]
        static void Counters() => RequestTest(Test.Counters);
        [MenuItem("Rhythm Hunter/Diagnostics/Pulse battles/Early clear")]
        static void Early() => RequestTest(Test.Early);
        [MenuItem("Rhythm Hunter/Diagnostics/Pulse battles/Overtime clear")]
        static void Overtime() => RequestTest(Test.Overtime);

        static void RequestTest(Test kind)
        {
            if (!Active && !EditorApplication.isPlayingOrWillChangePlaymode)
                File.WriteAllText(Request, kind.ToString());
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void RunInBackground()
        {
            if (Active) Application.runInBackground = true;
        }

        static void Log(string line) => File.AppendAllText(LogPath, line + "\n");
        static void Require(bool ok, string message)
        {
            if (!ok) throw new InvalidOperationException(message);
        }

        static void Setup()
        {
            if (Active)
            {
                string old = SessionState.GetString(Session + ".scene", "");
                EditorSceneManager.playModeStartScene = string.IsNullOrEmpty(old) ? null :
                    AssetDatabase.LoadAssetAtPath<SceneAsset>(old);
                SessionState.EraseBool(Session);
                Log("Restored");
                if (SessionState.GetInt(Session + ".kind", -1) == (int)Test.HeroDemo)
                    CompleteHeroDemo();
                return;
            }
            Test kind;
            if (File.Exists(HeroRequest))
            {
                if (!ReadHeroDemo()) return;
                kind = Test.HeroDemo;
            }
            else
            {
                if (!File.Exists(Request)) return;
                string mode = File.ReadAllText(Request).Trim();
                File.Delete(Request);
                if (!Enum.TryParse(mode, out kind) || !Enum.IsDefined(typeof(Test), kind) || kind == Test.HeroDemo) return;
            }
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty)
                {
                    Debug.LogWarning("Save open scenes before running pulse tests.");
                    if (kind == Test.HeroDemo) File.WriteAllText(HeroDone, "FAIL Unsaved scene");
                    return;
                }
            var scene = AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/FightDemo/Scenes/Art2_FightScene.unity");
            if (!scene)
            {
                if (kind == Test.HeroDemo) File.WriteAllText(HeroDone, "FAIL Missing fight scene");
                return;
            }
            SessionState.SetString(Session + ".scene", AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene) ?? "");
            SessionState.SetInt(Session + ".kind", (int)kind);
            SessionState.SetBool(Session, true);
            EditorSceneManager.playModeStartScene = scene;
            start = 0;
            EditorApplication.isPlaying = true;
        }

        static void Tick()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            if (!EditorApplication.isPlayingOrWillChangePlaymode) { Setup(); return; }
            if (!Active || !EditorApplication.isPlaying || Time.frameCount < 10) return;
            try
            {
                double now = EditorApplication.timeSinceStartup;
                if (start == 0)
                {
                    test = (Test)SessionState.GetInt(Session + ".kind", 0);
                    start = now;
                    step = index = 0;
                    chapter = AssetDatabase.LoadAssetAtPath<FightChapterDefinition>(Root + "PulseTests.asset");
                    Log("Running " + test);
                }
                Require(now - start < 300, $"Timeout stage {index} step {step}");
                if (SceneTransitionManager.Busy) return;
                if (test == Test.Party) { VerifyParty(); return; }
                if (test == Test.Crafting) { VerifyCrafting(); return; }
                if (test == Test.HeroDemo) { VerifyHeroDemo(); return; }
                var f = UnityEngine.Object.FindFirstObjectByType<FightCombatController>();
                if (!f) return;
                var pause = f.GetComponent<FightPauseController>();
                int slot = test == Test.Counters && index == 3 ? 7 : IsPractice ? 2 : test == Test.Rules ? RuleStages[index] : index + (test == Test.Normal ? 0 : 3);
                var stage = chapter.Stages[slot];
                if (step == 0)
                {
                    Require(!stage.IncludeInProgression && !stage.Tutorial && !stage.CaveEncounter &&
                        stage.BossStage == (test != Test.Normal && test != Test.Rules && !IsPractice), "Unexpected stage flags");
                    if (test == Test.Rules) ArrangeParty();
                    if (IsPractice) PracticeParty();
                    pause.SetPaused(true);
                    if (!pause.TryLoadStage(chapter, slot, out string error)) throw new Exception(error);
                    Log(stage.DisplayName);
                    step = 1;
                    return;
                }
                if (f.GetComponent<FightLevelPlanner>().ActiveStage != stage) return;
                if (f.AwaitingBattleStart && test!=Test.Counters)
                {
                    f.TryBeginBattle();
                    return;
                }
                var clock = f.BeatClock;
                if (step == 1 && test!=Test.Counters && (f.BattleEntranceRunning || f.WaveTransitionActive || !clock.HasTimingAnchor)) return;
                if (step == 1 && test!=Test.Counters)
                    Require(clock.HasSectionMarkers && clock.OvertimeMusicEnabled &&
                        clock.MusicEventPath == stage.MusicEventPath, "Track not armed");
                bool done = IsPractice ? Practice(f, pause, now) : test == Test.Rules ? TestRules(f) : test == Test.Normal ? TestTurns(f, pause, now) :
                    test == Test.Counters ? TestFinishers(f, pause, stage) : TestTransition(f);
                if (!done) return;
                step = 0;
                if (IsPractice || ++index == (test == Test.Rules ? RuleStages.Length : test == Test.Counters ? 4 : 3)) Finish("PASS " + test);
            }
            catch (Exception ex) { Finish("FAIL " + ex); }
        }

        static void Finish(string result)
        {
            if (test == Test.HeroDemo) result = EndHeroDemo(result);
            if (pad != null && pad.added) InputSystem.RemoveDevice(pad);
            pad = null;
            Log(result);
            if (result.StartsWith("FAIL")) Debug.LogError(result);
            else Debug.Log(result);
            EditorApplication.isPlaying = false;
        }

        static void OnEffect(long tick)
        {
            ticks++;
            if (lastTick != 0 && tick != lastTick + 1) ticks = -1000;
            lastTick = tick;
        }

        static bool TestTurns(FightCombatController f, FightPauseController pause, double now)
        {
            var clock = f.BeatClock;
            if (step == 1)
            {
                Log($"Turn {clock.MillisecondsPerBeat:F2}ms");
                Require(Math.Abs(clock.MillisecondsPerBeat - 490) < 35, "Turn period");
                Require(clock.TryGetNearestBeat(clock.LatestBeat.TimelinePositionMs + 490, out var nearest)
                    && Math.Abs(nearest.DeltaMs) < 35, "Off-grid command");
                ticks = 0;
                lastTick = 0;
                f.SwiftEffectTick += OnEffect;
                frozen = f.NormalBattleBeatCount;
                step = 2;
            }
            if (step == 2 && f.NormalBattleBeatCount >= frozen + 4)
            {
                Require(index == 2 ? ticks == 7 : ticks == 0, "Effect subdivisions " + ticks);
                f.SwiftEffectTick -= OnEffect;
                pause.SetPaused(true);
                frozen = f.NormalBattleBeatCount;
                pausedAt = now;
                step = 3;
            }
            if (step == 3 && now > pausedAt + .6)
            {
                Require(f.NormalBattleBeatCount == frozen, "Turn advanced during pause");
                pause.SetPaused(false);
                step = 4;
            }
            return step == 4 && f.NormalBattleBeatCount > frozen;
        }

        static bool TestFinishers(FightCombatController f, FightPauseController pause, FightStageDefinition stage)
        {
            var b = f.BossRhythm;
            if (step == 1)
            {
                var chart = stage.PulseChart ? stage.PulseChart :
                    AssetDatabase.LoadAssetAtPath<FightBossRhythmChart>(Root + "GoblinKing_PhaseTwo_Chart.asset");
                holds = chart.notes.Where(n => n.counter).ToArray();
                pause.SetPaused(true);
                UnityEngine.Object.FindObjectsByType<Button>(FindObjectsSortMode.None)
                    .First(x => x.GetComponentInChildren<Text>()?.text == "直達反擊前 4 拍").onClick.Invoke();
                step = 2;
                return false;
            }
            Require(string.IsNullOrEmpty(b.ChartError), b.ChartError);
            if (!f.BeatClock.HasTimingAnchor || f.BeatClock.BossSectionJumpInProgress) return false;
            double unit = 1d / f.BeatClock.MusicBeatsPerChartBeat;
            double charge = holds[0].arrivalBeat - 3 * unit;
            Require(holds.Length==3 && Math.Abs(holds[1].arrivalBeat-holds[0].arrivalBeat-unit)<.001 &&
                Math.Abs(holds[2].arrivalBeat-holds[1].arrivalBeat-unit)<.001,"Expected one music beat between finishers");
            if (step == 2)
            {
                if (!b.Running || b.CurrentBeat < charge - 4.1*unit ||
                    f.BeatClock.BossSectionJumpInProgress) return false;
                var chart = stage.PulseChart ? stage.PulseChart :
                    AssetDatabase.LoadAssetAtPath<FightBossRhythmChart>(Root + "GoblinKing_PhaseTwo_Chart.asset");
                Require(chart.ValidateTiming(f.BeatClock.ChartBeatMilliseconds,0,0,100,out string why),why);
                Require(b.CurrentBeat < charge - unit, "Counter lead-in");
                Require(!f.BattleEntranceRunning && f.GetComponent<FightBossPhaseTwoTransition>().Ready, "Preview not placed");
                pad = InputSystem.AddDevice<Gamepad>();
                mask = -1;
                step = 3;
            }
            if (!b.Running)
            {
                Log($"End {b.CurrentBeat:F3} hits {b.CounterHits} missed {b.CounterMisses} charge {b.ChargePulses} parrySfx {b.ChargeSounds} strikeSfx {b.StrikeSounds}");
                InputSystem.RemoveDevice(pad);
                pad = null;
                Require(b.CounterHits == 3 && b.CounterMisses == 0 && b.ChargePulses==6 && b.ChargeSounds==6 && b.StrikeSounds==3, "Counter total");
                return true;
            }
            if(step==3 && b.CurrentBeat>=charge+.6*unit && b.CurrentBeat<charge+3*unit)
            {
                Require(b.HoldingCounter && b.ChargePulses>=1,$"A not detected at {b.CurrentBeat:F2}, start={charge}, pad={pad.buttonSouth.isPressed}, active={b.CounterActive}, mask={mask}, hits={b.ChargePulses}");
                ScreenCapture.CaptureScreenshot($"Temp/BossPadHold{index}.png");
                step=4;
            }
            int buttons = b.CurrentBeat>=charge-.35*unit && b.CurrentBeat<charge+3*unit ? 8 : 0;
            if (buttons != mask)
            {
                mask = buttons;
                var state = new GamepadState();
                if ((buttons & 8) != 0) state = state.WithButton(GamepadButton.South);
                InputSystem.QueueStateEvent(pad, state);
            }
            return false;
        }

        static bool TestTransition(FightCombatController f)
        {
            var clock = f.BeatClock;
            if (!clock.TryGetRawTimelinePositionMs(out int raw)) return false;
            if (step == 1)
            {
                // Only this Play Mode instance may survive unattended enemy attacks.
                typeof(FightCombatController).GetField("endBattleOnZeroHp",
                    System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                    .SetValue(f, false);
                clock.SetPlaybackPitch(3);
                step = 2;
            }
            if (step == 2)
            {
                if (test == Test.Overtime && (!f.StageOvertimeActive || clock.CompletedMusicLoops < 1))
                    return false;
                Require(f.GetComponent<FightBossStageDebug>().CompletePhaseOne(), "Phase one clear");
                step = 3;
            }
            if (step == 3 && f.BossPhaseTwoActive && !clock.BossSectionJumpInProgress)
            {
                Require(!f.StageOvertimeActive && !clock.OvertimeMusicEnabled &&
                    clock.TryGetMarkerPosition("Normal_End", out int target) && Math.Abs(raw - target) < 2000,
                    "Boss transition at " + raw);
                Log($"Boss {raw}ms loops {clock.CompletedMusicLoops}");
                step = 4;
            }
            if (step != 4 || !f.BossRhythm.Running || f.BossRhythm.LaunchedNotes < 2) return false;
            Require(f.BossRhythm.SkippedTransitionNotes == 0, "Transition skipped a note");
            clock.SetPlaybackPitch(1);
            return true;
        }
    }
}
