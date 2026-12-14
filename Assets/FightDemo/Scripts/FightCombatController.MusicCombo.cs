using System;
using RhythmHunter.RhythmDemo;
using UnityEngine;

namespace RhythmHunter.FightDemo
{
    public sealed partial class FightCombatController
    {
        [Header("Combo Music Progression")]
        [SerializeField] private bool comboMusicEnabled = true;
        [SerializeField] private BattleMusicVersion musicVersion = BattleMusicVersion.Original;
        [Tooltip("Load saved version/volume/transitions. Turn off to use authored Inspector settings for this session.")]
        [SerializeField] private bool useSavedMusicSettings = true;
        private FightMusicPreferences.Settings lastSavedMusicSettings;
        public enum MusicTestMode { Automatic, ManualStage, FeverPreview }
        [SerializeField] private MusicTestMode musicTestMode;
        [SerializeField, Range(1,5)] private int manualMusicStage = 1;
        [SerializeField, Range(0,1)] private float battleMusicVolume = .673f;
        public BattleMusicVersion MusicVersion { get => musicVersion; set { musicVersion = value; manualMusicStage = Mathf.Clamp(manualMusicStage,1,MusicStageCount); } }
        public MusicTestMode MusicTesting { get => musicTestMode; set => musicTestMode = value; }
        public int ManualMusicStage { get => Mathf.Clamp(manualMusicStage,1,MusicStageCount); set => manualMusicStage = Mathf.Clamp(value, 1, MusicStageCount); }
        public float BattleMusicVolume { get => battleMusicVolume; set => battleMusicVolume = Mathf.Clamp01(value); }
        [SerializeField] private int[] comboMusicThresholds = { 4, 8, 12, 16 };
        [SerializeField, Min(.1f)] private float comboMusicRiseBeats = 2;
        [SerializeField, Min(.1f)] private float comboMusicFallBeats = 4;
        [Tooltip("V3 adds one instrument at 4 / 8 / 16 total successful beats; damage does not remove unlocks.")]
        [SerializeField, Min(.1f)] private float rewardMusicRiseBeats = 1;
        public bool UsesRewardMusic => musicVersion == BattleMusicVersion.LayeredV3;
        public int MusicStageCount => UsesRewardMusic ? 4 : 5;
        public int MusicSuccessCount => musicCombo.TotalSuccesses;
        public int UnlockedMusicStage => MusicSuccessCount >= 16 ? 4 : MusicSuccessCount >= 8 ? 3 : MusicSuccessCount >= 4 ? 2 : 1;
        public int SuccessesUntilMusicUnlock => Mathf.Max(0,(UnlockedMusicStage == 1 ? 4 : UnlockedMusicStage == 2 ? 8 : 16) - MusicSuccessCount);
        public int PresentedMusicStage { get; private set; } = 1;
        public float MusicRiseBeats { get => UsesRewardMusic ? rewardMusicRiseBeats : comboMusicRiseBeats; set { if(UsesRewardMusic) rewardMusicRiseBeats = Mathf.Clamp(value,.1f,16); else comboMusicRiseBeats = Mathf.Clamp(value,.1f,16); } }
        public float MusicFallBeats { get => comboMusicFallBeats; set => comboMusicFallBeats = Mathf.Clamp(value,.1f,16); }
        public void ResetMusicTestSettings()
        {
            comboMusicEnabled = true; musicVersion = BattleMusicVersion.Original;
            musicTestMode = MusicTestMode.Automatic; manualMusicStage = 1;
            battleMusicVolume = .673f; comboMusicRiseBeats = 2; rewardMusicRiseBeats = 1; comboMusicFallBeats = 4;
            SaveMusicSettings();
        }
        private void LoadMusicSettings()
        {
            var settings = useSavedMusicSettings ? FightMusicPreferences.Load() : null;
            if (settings != null)
            {
                musicVersion = settings.version; battleMusicVolume = settings.volume;
                comboMusicRiseBeats = settings.riseBeats; comboMusicFallBeats = settings.fallBeats;
                rewardMusicRiseBeats = settings.rewardRiseBeats;
            }
        }
        public void SaveMusicSettings()
        {
            if (!useSavedMusicSettings) return;
            if (lastSavedMusicSettings!=null && lastSavedMusicSettings.version==musicVersion &&
                Mathf.Approximately(lastSavedMusicSettings.volume,Mathf.Clamp01(battleMusicVolume)) &&
                Mathf.Approximately(lastSavedMusicSettings.riseBeats,Mathf.Clamp(comboMusicRiseBeats,.1f,16)) &&
                Mathf.Approximately(lastSavedMusicSettings.rewardRiseBeats,Mathf.Clamp(rewardMusicRiseBeats,.1f,16)) &&
                Mathf.Approximately(lastSavedMusicSettings.fallBeats,Mathf.Clamp(comboMusicFallBeats,.1f,16))) return;
            var settings = new FightMusicPreferences.Settings { version=musicVersion, volume=Mathf.Clamp01(battleMusicVolume),
                riseBeats=Mathf.Clamp(comboMusicRiseBeats,.1f,16), rewardRiseBeats=Mathf.Clamp(rewardMusicRiseBeats,.1f,16), fallBeats=Mathf.Clamp(comboMusicFallBeats,.1f,16) };
            FightMusicPreferences.Save(settings); lastSavedMusicSettings = settings;
        }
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
            musicCombo.SetEligible(ComboInputEligible);
            if (!ComboInputEligible) return;
            if (result.Judgement == FmodRhythmJudge.Grade.Miss) musicCombo.Miss();
            else if (result.Judgement == FmodRhythmJudge.Grade.Perfect && musicCombo.Accept(result.NearestBeat.GlobalBeat))
                MusicComboIncreased?.Invoke(musicCombo.Count, Math.Ceiling(now));
        }

        private float NormalComboMusicTarget()
        {
            if (UsesRewardMusic) return (UnlockedMusicStage - 1) / 3f;
            int stage = 0;
            if (comboMusicThresholds == null || comboMusicThresholds.Length == 0) return 1;
            foreach (int threshold in comboMusicThresholds)
                if (musicCombo.Count >= Math.Max(1, threshold)) stage++;
            return (float)stage / comboMusicThresholds.Length;
        }

        private void UpdateMusicCombo()
        {
            if (beatClock == null) return;
            SaveMusicSettings();
            beatClock.SetMusicVolume(Mathf.Clamp01(battleMusicVolume));
            beatClock.SetBattleMusic(musicVersion, ComboMusicIntensity, comboMusicEnabled && UsesEqualBeats);
            if (!UsesEqualBeats || !comboMusicEnabled || musicVersion == BattleMusicVersion.Original)
            {
                // Original uses the full authored event. Keep Combo input and HUD independent.
                ComboMusicIntensity = 1;
                comboMusicTarget = float.NaN;
                comboMusicStart = double.NaN;
                PresentedMusicStage = 1;
                return;
            }
            if (TimingCalibrationActive) { musicCombo.SetEligible(false); return; }
            if (IsPaused) return;
            if (!TryGetMusicBeatPosition(out double now)) return;
            musicCombo.SetEligible(ComboInputEligible);
            float target = NormalComboMusicTarget();
            var fever = GetComponent<FightFeverController>();
            if (BossPhaseTwoActive || FeverPerformanceRunning || fever != null && fever.CurrentPhase == FightFeverController.Phase.Released)
                target = 1;
            else if (FeverBattleSuspended) target = float.IsNaN(comboMusicTarget) ? ComboMusicIntensity : comboMusicTarget;
            if (musicTestMode == MusicTestMode.ManualStage) target = (ManualMusicStage - 1) / (float)(MusicStageCount - 1);
            else if (musicTestMode == MusicTestMode.FeverPreview) target = 1;
            if (float.IsNaN(comboMusicTarget) || !Mathf.Approximately(target, comboMusicTarget))
            {
                comboMusicFrom = ComboMusicIntensity; comboMusicTarget = target;
                comboMusicStart = Math.Ceiling(now);
            }
            if (!double.IsNaN(comboMusicStart))
            {
                if (now >= comboMusicStart) PresentedMusicStage = 1 + Mathf.RoundToInt(comboMusicTarget * (MusicStageCount - 1));
                float duration = comboMusicTarget >= comboMusicFrom ? MusicRiseBeats : comboMusicFallBeats;
                float t = Mathf.Clamp01((float)(now - comboMusicStart) / Mathf.Max(.1f, duration));
                ComboMusicIntensity = Mathf.Lerp(comboMusicFrom, comboMusicTarget, Mathf.SmoothStep(0, 1, t));
            }
            beatClock.SetBattleMusic(musicVersion, ComboMusicIntensity, comboMusicEnabled);
        }

        private void ResetMusicCombo()
        {
            musicCombo.Reset(); ComboMusicIntensity = comboMusicTarget = comboMusicFrom = 0;
            PresentedMusicStage = 1;
            comboMusicStart = double.NaN;
            if (beatClock != null) beatClock.SetBattleMusic(musicVersion, 0, comboMusicEnabled && UsesEqualBeats);
        }
    }
}
