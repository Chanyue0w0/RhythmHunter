#if DEVELOPMENT_BUILD && !UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using RhythmHunter.RhythmDemo;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RhythmHunter.FightDemo
{
    // Opt-in smoke test for the packaged FMOD bank and runtime marker data.
    public sealed class FightPulsePlayerCheck : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void StartCheck()
        {
            if (!Environment.GetCommandLineArgs().Contains("--pulse-check")) return;
            Application.runInBackground = true;
            var root = new GameObject("Pulse player check");
            DontDestroyOnLoad(root);
            root.AddComponent<FightPulsePlayerCheck>();
        }

        double deadline;
        void Update()
        {
            if (deadline > 0 && Time.realtimeSinceStartupAsDouble >= deadline)
            {
                Debug.LogError("[Pulse] Timeout");
                Application.Quit(1);
            }
        }

        IEnumerator Start()
        {
            deadline = Time.realtimeSinceStartupAsDouble + 180;
            if (SceneManager.GetActiveScene().name != "Art2_FightScene")
                yield return SceneManager.LoadSceneAsync("Art2_FightScene");
            yield return null;
            var catalog = FindFirstObjectByType<FightLevelPlanner>().SelectableChapters
                .Single(c => c && c.name == "PulseTests");
            for (int index = 0; index < catalog.Stages.Count; index++)
            {
                var stage = catalog.Stages[index];
                while (SceneTransitionManager.Busy) yield return null;
                var pause = FindFirstObjectByType<FightPauseController>();
                pause.SetPaused(true);
                if (!pause.TryLoadStage(catalog, index, out var error))
                {
                    Debug.LogError("[Pulse] " + error);
                    Application.Quit(1);
                    yield break;
                }
                yield return null;
                FightLevelPlanner planner;
                do
                {
                    yield return null;
                    planner = FindFirstObjectByType<FightLevelPlanner>();
                } while (!planner || planner.ActiveStage != stage || SceneTransitionManager.Busy);
                var fight = planner.GetComponent<FightCombatController>();
                if (fight.AwaitingBattleStart) fight.TryBeginBattle();
                var clock = fight.BeatClock;
                while (clock.ReceivedBeatCount < 3) yield return null;
                var track = PulseTrack.Find(stage.MusicEventPath);
                if (fight.Pulse != stage.Pulse || track == null || clock.BattleTrack != track || !clock.OvertimeMusicEnabled ||
                    !clock.TryGetMarkerPosition("Normal_End", out int ms) ||
                    Math.Abs(ms - 1000 * track.Seconds(track.BossBeat)) > 1 ||
                    (stage.BossStage && track != PulseTrack.Astral && !stage.PulseChart))
                {
                    Debug.LogError("[Pulse] Invalid runtime data " + stage.name);
                    Application.Quit(1);
                    yield break;
                }
                Debug.Log($"[Pulse] {stage.name} {clock.MillisecondsPerBeat:F2}ms boss={ms}");
            }
            Debug.Log("[Pulse] PASS");
            Application.Quit(0);
        }
    }
}
#endif
