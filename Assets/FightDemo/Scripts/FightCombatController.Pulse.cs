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
        [Tooltip("Align early Swift middle attacks with FMOD. Defensive actions remain immediate.")]
        public bool SyncSwiftAttacks = true;
        [SerializeField, Range(.15f, .4f)] private float swiftImpactBeats = .26f;
        private bool waitingForSwiftDownbeat;
        private double swiftInputDelta;

        private bool IsSwiftAttack(FightUnitSlot actor) =>
            IsSwiftMiddle(actor) && SyncSwiftAttacks &&
            (UsesSwordAttack(actor, actor.NormalAbilityBehavior) ||
             actor.NormalAbilityBehavior == FightCharacterDefinition.AbilityBehavior.AimedShot);

        // Input acknowledgement, Combo and MP stay on the input frame.
        // Only defer an early physical attack. The second call retains its original half beat.
        private string StartBasicCall(HeroBeatSettings hero, long beat, double delta, bool duplicate)
        {
            var actor = hero.UnitSlot;
            if (!duplicate && IsSwiftAttack(actor) && beat >= lastNormalBattleBeat &&
                TryGetMusicBeatPosition(out double now) && now < beat)
            {
                QueueSwiftCall(actor, beat);
                waitingForSwiftDownbeat = true;
                swiftInputDelta = delta;
                return "Swift attack queued";
            }
            string result = PerformBasicCall(hero, beat, false, delta);
            if (!duplicate) QueueSwiftCall(actor, beat);
            return result;
        }

        private void PollSwiftDownbeat()
        {
            if (!waitingForSwiftDownbeat) return;
            if (!swiftActor || swiftCallBeat == long.MinValue) { waitingForSwiftDownbeat = false; return; }
            if (!IsSwiftMiddle(swiftActor) || !IsCurrentHero(swiftRoster, swiftActor))
            {
                waitingForSwiftDownbeat = false;
                swiftCallBeat = long.MinValue;
                swiftActor = null;
                return;
            }
            if (!TryGetMusicBeatPosition(out double now) || now < swiftCallBeat) return;
            waitingForSwiftDownbeat = false;
            PerformBasicCall(secondHero, swiftCallBeat, false, swiftInputDelta);
        }

        private float PrimaryContactDelay(FightUnitSlot actor)
        {
            if (currentCall.actor != actor || !currentCall.syncAttack ||
                !TryGetMusicBeatPosition(out double now)) return normalAttackImpactBeats;
            // Keep some travel on late inputs, but resolve the first sword charge before the repeat.
            return Mathf.Clamp((float)(currentCall.targetBeat + swiftImpactBeats - now), .08f, swiftImpactBeats);
        }

        internal void SetBattlePulse(BattlePulse value)
        {
            ResetPulseActions();
            Pulse = value;
            ClearPulseFeedback();
        }

        private void ResetPulseActions()
        {
            waitingForSwiftDownbeat = false;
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
            if (turn <= 0) return false;
            if (!SongAccents || !beatClock) return (turn & 1) == 0;
            // The measured Heavy loop starts on source beat 120 and spans 32 beats.
            long source = (long)Math.Round(RhythmDemo.PulseTrack.Heavy.Beat(beatClock.LatestRawBeatMs / 1000d));
            return ((source + songBeat - beatClock.LatestBeat.GlobalBeat) & 1) == 0;
        }

        private bool IsSwiftMiddle(FightUnitSlot actor) =>
            Pulse == BattlePulse.Swift && actor && actor == secondHero.UnitSlot &&
            NormalCallEligible && !EnemyActionsPaused;

        private void QueueSwiftCall(FightUnitSlot actor, long beat)
        {
            if (!IsSwiftMiddle(actor) || beat < lastNormalBattleBeat) return;
            waitingForSwiftDownbeat = false;
            swiftActor = actor;
            swiftCallBeat = beat;
            swiftRoster = rosterVersion;
        }

        private void ResolveSwiftCall(long beat)
        {
            if (swiftCallBeat != beat) return;
            // A frame stall can deliver a beat callback before the next Update.
            if (waitingForSwiftDownbeat) PollSwiftDownbeat();
            if (swiftCallBeat != beat || waitingForSwiftDownbeat) return;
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
            if (!TryGrantExtraCharge(receiver)) return;
            lastResonanceBeat = NormalBattleBeatCount;
            AstralChargeReceived?.Invoke(source, receiver);
        }

        private bool TryGrantExtraCharge(FightUnitSlot receiver)
        {
            // Forge and Astral share this entry point. Granted units never emit OnHeroCharged.
            if (!receiver || !receiver.HasCharacter) return false;
            if (receiver.NormalAbilityBehavior == FightCharacterDefinition.AbilityBehavior.ResonanceMonk)
                return GainInnerPower(receiver);
            if (UsesSwordAttack(receiver, receiver.NormalAbilityBehavior))
                return TryGainSwordCharge(SwordState(receiver));
            // Only explicit charge mechanics qualify. Aim, brewing and cooldowns are independent.
            return false;
        }
    }
}
