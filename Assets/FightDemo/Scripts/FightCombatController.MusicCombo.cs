using System;
using RhythmHunter.RhythmDemo;
using UnityEngine;

namespace RhythmHunter.FightDemo
{
    public sealed partial class FightCombatController
    {
        [Header("Combo Music Progression")]
        [SerializeField] private bool comboMusicEnabled = true;
        [SerializeField] private int[] comboMusicThresholds = { 8, 16, 32, 48 };
        [SerializeField, Min(.1f)] private float comboMusicRiseBeats = 2;
        [SerializeField, Min(.1f)] private float comboMusicFallBeats = 4;
        private readonly FightMusicCombo musicCombo = new();
        public int MusicComboCount => musicCombo.Count;
        public event Action<int, double> MusicComboIncreased;
        public float ComboMusicIntensity { get; private set; }
        private float comboMusicTarget, comboMusicFrom;
        private double comboMusicStart = double.NaN;

        private bool ComboInputEligible => UsesEqualBeats && !battleEnded && !AwaitingBattleStart &&
            !BattleEntranceRunning && !WaveTransitionActive && !FeverBattleSuspended &&
            !TeamSkillRunning && !TeamUltimateRunning && !BossPhaseTwoActive && !DefeatSlowMotionActive &&
            !TimingCalibrationActive && !IsPaused && latestCombatBeat > resumeAfterCalibrationBeat &&
            GetComponent<FightTutorialController>()?.Reading != true;

        public bool TryGetMusicBeatPosition(out double position)
        {
            position = 0;
            if (beatClock == null || !beatClock.IsPlaying || !beatClock.HasTimingAnchor ||
                beatClock.MillisecondsPerBeat <= 0 || !beatClock.TryGetTimelinePositionMs(out int ms)) return false;
            var anchor = beatClock.LatestBeat;
            position = anchor.GlobalBeat + (ms - anchor.TimelinePositionMs) / beatClock.MillisecondsPerBeat;
            return true;
        }

        private void TrackMusicCombo(FmodRhythmJudge.Result result)
        {
            if (!TryGetMusicBeatPosition(out double now)) return;
            musicCombo.SetEligible(ComboInputEligible, now);
            if (!ComboInputEligible || result.DuplicateBeat) return;
            if (result.Judgement == FmodRhythmJudge.Grade.Miss) musicCombo.Miss();
            else if (result.Judgement == FmodRhythmJudge.Grade.Perfect && musicCombo.Accept(result.NearestBeat.GlobalBeat))
                MusicComboIncreased?.Invoke(musicCombo.Count, Math.Ceiling(now));
        }

        private float NormalComboMusicTarget()
        {
            int stage = 0;
            if (comboMusicThresholds == null || comboMusicThresholds.Length == 0) return 1;
            foreach (int threshold in comboMusicThresholds)
                if (musicCombo.Count >= Math.Max(1, threshold)) stage++;
            return (float)stage / comboMusicThresholds.Length;
        }

        private void UpdateMusicCombo()
        {
            if (beatClock == null) return;
            if (!UsesEqualBeats || !comboMusicEnabled)
            {
                beatClock.SetMusicProgression(1, false);
                if (!UsesEqualBeats) return;
            }
            if (TimingCalibrationActive) { musicCombo.SetEligible(false, 0); return; }
            if (IsPaused) return;
            if (!TryGetMusicBeatPosition(out double now)) return;
            musicCombo.SetEligible(ComboInputEligible, now);
            if (rhythmJudge != null)
                musicCombo.Advance(now, Math.Max(0, rhythmJudge.PerfectWindowMs - rhythmJudge.JudgementOffsetMs + resolutionSafetyMs)
                    / beatClock.MillisecondsPerBeat);
            float target = NormalComboMusicTarget();
            var fever = GetComponent<FightFeverController>();
            if (BossPhaseTwoActive || FeverPerformanceRunning || fever != null && fever.CurrentPhase == FightFeverController.Phase.Released)
                target = 1;
            else if (FeverBattleSuspended) target = comboMusicTarget;
            if (float.IsNaN(comboMusicTarget) || !Mathf.Approximately(target, comboMusicTarget))
            {
                comboMusicFrom = ComboMusicIntensity; comboMusicTarget = target;
                comboMusicStart = Math.Ceiling(now);
            }
            if (!double.IsNaN(comboMusicStart))
            {
                float duration = comboMusicTarget >= comboMusicFrom ? comboMusicRiseBeats : comboMusicFallBeats;
                float t = Mathf.Clamp01((float)(now - comboMusicStart) / Mathf.Max(.1f, duration));
                ComboMusicIntensity = Mathf.Lerp(comboMusicFrom, comboMusicTarget, Mathf.SmoothStep(0, 1, t));
            }
            beatClock.SetMusicProgression(ComboMusicIntensity, comboMusicEnabled);
        }

        private void ResetMusicCombo()
        {
            musicCombo.Reset(); ComboMusicIntensity = comboMusicTarget = comboMusicFrom = 0;
            comboMusicStart = double.NaN;
            if (beatClock != null) beatClock.SetMusicProgression(0, comboMusicEnabled && UsesEqualBeats);
        }
    }
}
