using System;
using UnityEngine;

namespace RhythmHunter.FightDemo
{
    public sealed partial class FightCombatController
    {
        public enum OvertimeRule { Poison, OriginalRage, PoisonAndRage, Disabled }
        [Header("Overtime / 加時毒霧")]
        [SerializeField] private OvertimeRule overtimeRule = OvertimeRule.Poison;
        [SerializeField, Min(4), Tooltip("每階段的戰鬥拍數，向上取至 4 的倍數。標準 16，快速 8。")]
        private int poisonStageBeats = 16;
        [SerializeField, Range(0,1)] private float poisonFogOpacity = .84f;
        [SerializeField, Range(0,1)] private float poisonVolume = .32f;
        private OvertimeRule activeRule;
        private int stageLength = 16;
        private long poisonBeats, lastPoisonSongBeat;
        private int pendingPoison;
        private bool poisonTest;
        public bool PoisonActive => (StageOvertimeActive || poisonTest) && !battleEnded && !BossPhaseTwoActive &&
            !DefeatSlowMotionActive && (activeRule == OvertimeRule.Poison || activeRule == OvertimeRule.PoisonAndRage);
        private bool EndlessRage => StageOvertimeActive &&
            (activeRule == OvertimeRule.OriginalRage || activeRule == OvertimeRule.PoisonAndRage);
        private bool DeadlineLocksFever => StageTimeExpired && !PoisonActive;
        public int PoisonStage => PoisonActive ? (int)Math.Min(5,1+poisonBeats/stageLength) : 0;
        public int PoisonInterval => PoisonStage == 1 ? 4 : PoisonStage == 2 ? 2 : 1;
        public long PoisonBeats => poisonBeats;
        public int NextPoisonDamage => PoisonActive ? (int)Math.Min(int.MaxValue, Math.Max(1,poisonBeats/stageLength-1)) : 0;
        public float PoisonIntensity => PoisonActive ? Mathf.Clamp01((float)poisonBeats/(4*stageLength)) : 0;
        public float PoisonFogOpacity => poisonFogOpacity;
        public bool PoisonFrozen => IsPaused || TimingCalibrationActive || FeverBattleSuspended || TeamSkillRunning ||
            TeamUltimateRunning || EnemyActionsPaused || WaveTransitionActive;
        public event Action PoisonTick;
        internal bool ApplyingPoison { get; private set; }

        private void ResetPoison()
        {
            poisonTest = false;
            poisonBeats = pendingPoison = 0;
            stageLength = Mathf.Clamp((poisonStageBeats + 3) / 4,1,2500) * 4;
            lastPoisonSongBeat = beatClock != null ? beatClock.LatestBeat.GlobalBeat : latestCombatBeat;
        }
        // Preview uses the real damage path but never seeks FMOD or forces a wave clear.
        internal bool CanTestPoison => HealthSystemEnabled && UsesEqualBeats && rosterManager && !rosterManager.IsTutorialStage &&
            !AwaitingBattleStart && !WaveTransitionActive && !BossPhaseTwoActive && !battleEnded && !DefeatSlowMotionActive &&
            !TeamSkillRunning && !TeamUltimateRunning && !FeverBattleSuspended && !StageOvertimeActive;
        internal void CyclePoisonTest()
        {
            if (!CanTestPoison) return;
            int next = PoisonStage + 1;
            ResetPoison();
            if (next > 5) return;
            poisonTest = true;
            activeRule = OvertimeRule.Poison;
            poisonBeats = (next - 1) * stageLength;
        }
        private void QueuePoisonBeat(long songBeat)
        {
            if (!PoisonActive || PoisonFrozen || songBeat <= lastPoisonSongBeat) return;
            lastPoisonSongBeat = songBeat;
            // Use the outgoing interval and damage on the last beat of a stage.
            int interval = PoisonInterval, damage = NextPoisonDamage;
            if (++poisonBeats % interval == 0) pendingPoison += damage;
        }
        // Resolve after attacks and status effects so a same-frame clear wins.
        private void ResolvePoison()
        {
            if (!PoisonActive) { pendingPoison = 0; return; }
            if (pendingPoison == 0 || PoisonFrozen) return;
            int amount = pendingPoison;
            pendingPoison = 0;
            if (!HealthSystemEnabled || partyHp <= 0 || FindFrontLivingEnemy() == null ||
                (IsBossMusicStage && BossPhaseOneSucceeded())) return;
            float loss = Mathf.Min(partyHp,amount);
            partyHp -= loss;
            ApplyingPoison = true;
            try { PartyDamageTaken?.Invoke(0,loss); }
            finally { ApplyingPoison = false; }
            PoisonTick?.Invoke();
            if (Application.isPlaying) AudioPlayer.PlayPoison(poisonVolume, PoisonStage);
            PartyHealthChanged?.Invoke(partyHp,maxPartyHp);
            if (endBattleOnZeroHp && partyHp <= 0) FinishBattle(false);
        }
    }
}
