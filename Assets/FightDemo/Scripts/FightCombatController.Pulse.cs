using System;
using UnityEngine;

namespace RhythmHunter.FightDemo
{
    public enum BattlePulse { Standard, Heavy, Swift, Astral }

    public sealed partial class FightCombatController
    {
        [Header("Battle pulse")]
        [SerializeField] private bool limitAstralToOncePerBeat = true;
        public BattlePulse Pulse { get; private set; }
        public event Action<FightUnitSlot> SwiftCallExecuted;
        public event Action<FightUnitSlot, FightUnitSlot> AstralChargeReceived;
        private long swiftCallBeat = long.MinValue, lastResonanceBeat = long.MinValue;
        private FightUnitSlot swiftActor;
        private int swiftRoster;

        internal void SetBattlePulse(BattlePulse value)
        {
            ResetPulseActions();
            Pulse = value;
        }

        private void ResetPulseActions()
        {
            pendingSwiftBeat = swiftCallBeat = lastResonanceBeat = long.MinValue;
            swiftActor = null;
        }

        // Predict early inputs and HUD points from the same normal-turn counter.
        // Paused performance beats never advance this counter.
        public bool IsHeavyAccent(long songBeat)
        {
            if (Pulse != BattlePulse.Heavy || !UsesEqualBeats || TeamSkillRunning || TeamUltimateRunning ||
                EnemyActionsPaused || FeverBattleSuspended || BossPhaseTwoActive || WaveTransitionActive ||
                BattleEnded || AwaitingBattleStart || TimingCalibrationActive) return false;
            long turn = NormalBattleBeatCount + songBeat - latestCombatBeat;
            return turn > 0 && (turn & 1) == 0;
        }

        private bool IsSwiftMiddle(FightUnitSlot actor) =>
            Pulse == BattlePulse.Swift && actor && actor == secondHero.UnitSlot &&
            NormalCallEligible && !EnemyActionsPaused;

        private void QueueSwiftCall(FightUnitSlot actor, long beat)
        {
            if (!IsSwiftMiddle(actor) || beat < lastNormalBattleBeat) return;
            swiftActor = actor;
            swiftCallBeat = beat;
            swiftRoster = rosterVersion;
        }

        private void ResolveSwiftCall(long beat)
        {
            if (swiftCallBeat != beat) return;
            var actor = swiftActor;
            swiftCallBeat = long.MinValue;
            swiftActor = null;
            if (!IsSwiftMiddle(actor) || !IsCurrentHero(swiftRoster, actor) ||
                actor.NormalAbilityBehavior == FightCharacterDefinition.AbilityBehavior.Unavailable ||
                FindFrontLivingEnemy() == null) return;

            // Enter below the player judgement, combo, gauge and scheduling boundary.
            PerformBasicCall(secondHero, beat, true);
            SwiftCallExecuted?.Invoke(actor);
        }

        // Called only after an actual charge unit has been accepted by a hero.
        // Other charge types can report here without treating timers or Aim as charges.
        private void OnHeroCharged(FightUnitSlot source)
        {
            if (Pulse != BattlePulse.Astral || !NormalCallEligible || EnemyActionsPaused ||
                (limitAstralToOncePerBeat && lastResonanceBeat == NormalBattleBeatCount)) return;
            var receiver = thirdHero?.UnitSlot;
            if (!TryReceiveResonance(receiver)) return;
            lastResonanceBeat = NormalBattleBeatCount;
            AstralChargeReceived?.Invoke(source, receiver);
        }

        private bool TryReceiveResonance(FightUnitSlot receiver)
        {
            // Only the sword currently exposes actual charge units. Do not feed Aim,
            // guard duration, skill cooldowns or shared MP into the charge system.
            return receiver && receiver.HasCharacter && UsesSwordAttack(receiver, receiver.NormalAbilityBehavior)
                && TryGainSwordCharge(SwordState(receiver));
        }
    }
}
