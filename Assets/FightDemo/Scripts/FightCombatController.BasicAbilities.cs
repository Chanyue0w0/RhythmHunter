using RhythmHunter.RhythmDemo;
using UnityEngine;

namespace RhythmHunter.FightDemo
{
    public sealed partial class FightCombatController
    {
        private FightUnitSlot aimedShotActor;
        private int aimedShotProgress;
        private long lastAimedShotBeat = long.MinValue;

        public int GetAimedShotProgress(FightUnitSlot actor) => actor != null && actor == aimedShotActor ? aimedShotProgress : 0;
        public bool GuardingCurrentBeat => UsesEqualBeats && guardedBeats.Contains(latestCombatBeat);

        /// <summary>Also used by battle/wave teardown; never modifies shared MP.</summary>
        public void ResetBasicAbilityProgress()
        {
            var animator = aimedShotActor != null ? aimedShotActor.CombatAnimator : null;
            if (animator != null && animator.IsPlaying && animator.ActiveAnimation == FightCharacterCombatAnimator.CombatAnimation.Aim)
                animator.InterruptPlayback();
            aimedShotActor = null;
            aimedShotProgress = 0;
            lastAimedShotBeat = long.MinValue;
        }

        private void TrackAimedShotJudgement(FightUnitSlot actor, FmodRhythmJudge.Result result)
        {
            if (!UsesEqualBeats || TeamSkillRunning || aimedShotProgress == 0) return;
            // A duplicate is not another beat. Ignore it, rather than advancing or
            // destroying already accepted preparation on that same musical beat.
            if (result.DuplicateBeat) return;
            // A later miss can break Combo without cancelling an accepted Swift pair.
            if (swiftActor == aimedShotActor && swiftCallBeat == lastAimedShotBeat) return;
            if (result.Judgement == FmodRhythmJudge.Grade.Miss && actor == aimedShotActor)
                ResetBasicAbilityProgress();
            else if (result.Judgement == FmodRhythmJudge.Grade.Perfect && actor != aimedShotActor &&
                     result.NearestBeat.GlobalBeat > lastAimedShotBeat)
                ResetBasicAbilityProgress(); // The existing shared judge gave this beat to another hero.
        }

        private string PerformAimedShot(FightUnitSlot actor, float power, long beat, bool swiftRepeat)
        {
            if (FindFrontLivingEnemy() == null && !WaveTransitionActive)
            {
                ResetBasicAbilityProgress();
                return "Aimed Shot found no target";
            }
            // Swift middle calls always start an aim and finish it on that beat's offbeat.
            bool sameTurn = swiftRepeat && actor == aimedShotActor && beat == lastAimedShotBeat;
            if (swiftRepeat && !sameTurn) return "Swift aim no longer active";
            bool swiftAim = !swiftRepeat && IsSwiftMiddle(actor);
            if (!sameTurn && actor == aimedShotActor && beat <= lastAimedShotBeat)
                return "Aimed Shot already accepted this beat";
            if (!sameTurn && (swiftAim || actor != aimedShotActor || beat != lastAimedShotBeat + 1))
                ResetBasicAbilityProgress();
            aimedShotActor = actor;
            lastAimedShotBeat = beat;
            aimedShotProgress++;
            int required = actor.CharacterDefinition != null ? actor.CharacterDefinition.ConsecutiveInputBeats : 3;
            if (aimedShotProgress < required)
            {
                var data = actor.CharacterDefinition;
                if (data != null && data.EnableAimedFollowUp)
                {
                    if (aimedShotProgress == 1 && !WaveTransitionActive)
                        AudioPlayer.Play("event:/SoundEffects/InCombat/Ranger_Spin_A04", 0.9f, transform.position);
                    if (data.AimedPreparationEffect != null)
                        actor.EffectPlayer.SpawnConfiguredAbility(data.AimedPreparationEffect, actor.CastEffectAnchor,
                            data.AimedPreparationEffectLifetime, FightAttackEffect.VisualStyle.Skill, Color.yellow);
                    if (!WaveTransitionActive && data.AimedApplication == FightCharacterDefinition.AimedApplicationMode.GreenOnPreparation)
                        FindFrontLivingEnemy()?.ApplyAimed(actor, false);
                }
                bool animated = actor.PlayCombatAnimation(FightCharacterCombatAnimator.CombatAnimation.Aim, null, null, null,
                    effect => { if (effect.location == FightCharacterCombatAnimator.EffectLocation.Self) actor.PlayFrameEffect(effect); });
                if (!animated) actor.PlayAttackFrameWarning(false);
                return swiftAim ? "Swift — aim, then fire on the offbeat" : $"Aimed Shot {aimedShotProgress}/{required} — aim; input again next beat";
            }

            ResetBasicAbilityProgress();
            if (actor.CharacterDefinition != null && actor.CharacterDefinition.EnableAimedFollowUp)
                return FireAimedArrow(actor, power);
            // Reacquire on the final input; never retain a target from preparation.
            var target = FindFrontLivingEnemy();
            if (target == null)
            {
                PlayTransitionAttackWithoutTarget(actor, FightCharacterCombatAnimator.CombatAnimation.NormalAttack);
                return "Aimed Shot — no target during transition";
            }
            bool interrupted = !WaveTransitionActive && actor.CharacterDefinition != null && !actor.CharacterDefinition.BasicAppliesBleeding && actor.CharacterDefinition.BasicInterruptsEnemy &&
                TryInterruptEnemyAttack(target);
            if (interrupted && enableCharacterPassives) power += actor.CharacterDefinition.SuccessfulInterruptDamageBonus;
            if (actor.CharacterDefinition != null && !WaveTransitionActive)
                ApplyBossBreak(actor.CharacterDefinition.BasicBreakPower, beat);
            float previousHp = target.CurrentHp;
            int version = rosterVersion;
            PlayAnimatedHeroAction(actor, target, ActionType.LightAttack, power);
            if (IsCurrentHeroAction(version, actor, target) && target.CurrentHp < previousHp &&
                actor.CharacterDefinition != null && actor.CharacterDefinition.BasicAppliesBleeding)
                target.ApplyBleeding(actor.CharacterDefinition.BleedDamage, actor.CharacterDefinition.BleedBeats);
            return $"Aimed Shot fires for {power:0.#} base damage" + (interrupted ? " — INTERRUPTED" : "");
        }

        private string FireAimedArrow(FightUnitSlot actor, float power)
        {
            var target = actor.CharacterDefinition.AimedApplication == FightCharacterDefinition.AimedApplicationMode.GreenOnPreparation
                ? FindAimedTarget(actor, false) : FindFrontLivingEnemy();
            if (target != null && !WaveTransitionActive) LaunchAimedShot(actor, target, power, false);
            else PlayTransitionAttackWithoutTarget(actor, FightCharacterCombatAnimator.CombatAnimation.NormalAttack);
            return "Golden shot — applies Aimed on hit, including blocked hits";
        }

        private void UpdateBasicAbilityProgress()
        {
            if (aimedShotProgress == 0) return;
            if (battleEnded || aimedShotActor == null || !aimedShotActor.HasCharacter || (FindFrontLivingEnemy() == null && !WaveTransitionActive))
            {
                ResetBasicAbilityProgress();
                return;
            }
            if (TeamSkillRunning || EnemyActionsPaused || TimingCalibrationActive || IsPaused) return;
            if (beatClock != null && beatClock.TryGetTimelinePositionMs(out int timelineMs))
                ExpireAimedShotWindow(timelineMs);
        }

        private void ExpireAimedShotWindow(double timelineMs)
        {
            if (aimedShotProgress == 0 || TeamSkillRunning || EnemyActionsPaused || TimingCalibrationActive || IsPaused ||
                rhythmJudge == null || beatClock == null || !beatClock.HasTimingAnchor) return;
            // Derive the expected beat from the one FMOD anchor, including calibration.
            // Do not clear at OnBeat: a valid late input is still possible after it.
            var anchor = beatClock.LatestBeat;
            double expectedMs = anchor.TimelinePositionMs +
                (lastAimedShotBeat + 1 - anchor.GlobalBeat) * beatClock.MillisecondsPerBeat;
            double deadline = expectedMs + rhythmJudge.PerfectWindowMs - rhythmJudge.JudgementOffsetMs + resolutionSafetyMs;
            if (timelineMs > deadline) ResetBasicAbilityProgress();
        }
    }
}
