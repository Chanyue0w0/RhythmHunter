using UnityEngine;

namespace RhythmHunter.FightDemo
{
    [DisallowMultipleComponent]
    public sealed class FightBossStageDebug : MonoBehaviour
    {
        [SerializeField] private FightCombatController fight;
        [Tooltip("Testing only: complete phase one once the opening has finished. No reward damage is recorded.")]
        [SerializeField] private bool completePhaseOneOnStart;
        [Tooltip("Testing only: after the opening, complete phase one and jump to Normal_End for phase-two music preview.")]
        [SerializeField] private bool skipToPhaseTwoOnStart;
        private bool applied, queued;
        internal bool DirectPreview { get; private set; }
        internal void QueuePhaseTwo() => DirectPreview = queued = true;
        public bool PhaseTwoSkipRequested { get; private set; }
        public string MusicPhase => fight != null ? fight.CurrentBossMusicPhase.ToString() : "No controller";
        public bool CanTest => Application.isPlaying && fight && !fight.AwaitingBattleStart &&
            fight.RosterManager && fight.RosterManager.IsBossStage && !fight.IsPaused;
        private void Update()
        {
            if (queued && fight && !fight.IsPaused && !fight.TimingCalibrationActive)
            {
                if (!fight.StartBossPreview()) return;
                if (CanTest && !fight.BattleEntranceRunning && !fight.WaveEntranceRunning)
                {
                    queued = false;
                    applied = true;
                    RequestPhaseTwoSkip();
                }
                return;
            }
            if(!CanTest || applied || (!completePhaseOneOnStart && !skipToPhaseTwoOnStart))return;
            if (skipToPhaseTwoOnStart) { RequestPhaseTwoSkip(); applied = true; return; }
            applied=CompletePhaseOne();
        }
        public bool CompletePhaseOne()
        {
            if(!CanTest)return false;
            bool completed=false;
            foreach(var enemy in fight.RosterManager.ActiveEnemies)
                if(enemy && enemy.BossPhaseOneProtected)completed|=enemy.DebugCompleteBossPhaseOne();
            return completed;
        }
        public void RequestPhaseTwoSkip()
        {
            if (!CanTest || fight.BossPhaseTwoActive) return;
            CompletePhaseOne();
            PhaseTwoSkipRequested=true;
        }
        public bool ConsumePhaseTwoSkipRequest()
        {
            bool requested=PhaseTwoSkipRequested;PhaseTwoSkipRequested=false;return requested;
        }
        private void OnDisable() { applied=queued=DirectPreview=PhaseTwoSkipRequested=false; }
    }
}
