using System;
using System.Collections.Generic;
using RhythmHunter.RhythmDemo;
using UnityEngine;

namespace RhythmHunter.FightDemo
{
    public sealed partial class FightCombatController
    {
        [Header("Automatic Skills / Fever Migration")]
        [Tooltip("Keep A rhythm feedback, but do not spend MP or start the old Team Skill/Fever.")]
        [SerializeField] private bool suspendFeverActivation = true;
        [Tooltip("Normal melee impact and Aimed bullet arrival share this song-beat delay from the accepted call.")]
        [SerializeField, Min(.01f)] private float normalAttackImpactBeats = .4f;
        private sealed class NormalImpact
        {
            public int roster;
            public double progress;
            public FightUnitSlot actor, target;
            public Action resolve;
            public PulseCall call;
            public Action onCancelled;
            public float delayBeats;
            public GameObject projectile;
            public Vector3 origin;
        }
        private readonly List<NormalImpact> normalImpacts = new();
        private int normalImpactLastMs;
        private bool hasNormalImpactTime;
        public event Action<FightUnitSlot, bool, int> AimedShotHit;
        // Contact includes lethal shots, which cannot apply a mark.
        public event Action<bool> AimedProjectileContact;

        private FightUnitSlot FindAimedTarget(FightUnitSlot owner, bool goldOnly)
        {
            foreach (var enemy in fightScene2Enemies)
                if (enemy != null && enemy.AimedOwner == owner && (!goldOnly || enemy.HasGoldAimed)) return enemy;
            return null;
        }

        private bool IsAttackCall(FightCharacterDefinition.AbilityBehavior behavior) => behavior == FightCharacterDefinition.AbilityBehavior.DamageFront ||
            behavior == FightCharacterDefinition.AbilityBehavior.DamageAll || behavior == FightCharacterDefinition.AbilityBehavior.GuardAndDamageFront;

        private void TriggerAimedFollowUp(FightUnitSlot caller)
        {
            if (WaveTransitionActive || caller == null || caller.NormalAbilityBehavior == FightCharacterDefinition.AbilityBehavior.AimedShot) return;
            // Called once at the successful command boundary, never by damage/animation events.
            foreach (var hero in new[] { frontHero, secondHero, thirdHero })
            {
                var shooter = hero?.UnitSlot;
                if (shooter == null || shooter == caller || !shooter.HasCharacter || shooter.CharacterDefinition == null ||
                    !shooter.CharacterDefinition.EnableAimedFollowUp) continue;
                var target = FindAimedTarget(shooter, true);
                if (target == null) continue;
                LaunchAimedShot(shooter, target, shooter.CharacterDefinition.AimedFollowUpDamage, true);
                if (TailwindActive)
                    ScheduleNormalImpact(shooter, target, () => LaunchAimedShot(shooter, target, 1, true, true),
                        delayBeats: .5f);
            }
        }

        private void LaunchAimedShot(FightUnitSlot actor, FightUnitSlot target, float damage, bool followUp, bool encore = false)
        {
            var data = actor.CharacterDefinition;
            // Play on launch. Follow-ups sit 5 dB below the marking shot.
            if (encore) HeroSound(actor, "Billy_Encore", .46f);
            else AudioPlayer.Play(followUp ? "event:/SoundEffects/InCombat/Ranger_Fire_S01"
                : "event:/SoundEffects/InCombat/Ranger_Fire_S03", followUp ? 0.56234f : 1f, transform.position);
            // Play sets the first shot sprite synchronously. Sample it before spawning, never the previous aim/idle.
            bool firing = actor.PlayCombatAnimation(FightCharacterCombatAnimator.CombatAnimation.NormalAttack, null, null, null,
                effect => { if (effect.location == FightCharacterCombatAnimator.EffectLocation.Self) actor.PlayFrameEffect(effect); });
            var prefab = data.AimedGoldProjectile != null ? data.AimedGoldProjectile : actor.NormalAttackEffectPrefab;
            GameObject visual = null;
            if (prefab != null)
            {
                var anchor = actor.CastEffectAnchor;
                Vector3 position;
                var animator = actor.CombatAnimator;
                if (!firing || !animator || animator.PlaybackPaused ||
                   !data.TryGetAimedMuzzle(animator.TargetRenderer, out position))
                {
                    var settings = prefab.GetComponent<FightEffectSettings>();
                    position = anchor.position + (target.ImpactEffectAnchor.position - anchor.position).normalized *
                        (settings != null ? settings.forwardSpawnDistance : .25f);
                }
                visual = Instantiate(prefab, position, anchor.rotation * Quaternion.Euler(0, 0, prefab.transform.eulerAngles.z));
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(visual, gameObject.scene);
                (visual.GetComponent<FightBattleEffect>() ?? visual.AddComponent<FightBattleEffect>()).Configure(this, false, 0, suppressCameraShake: true);
            }
            if (!followUp) damage += SpendForge(actor) + TakeRelay(actor);
            int version = rosterVersion;
            int issuedFrame = Time.frameCount;
            ScheduleNormalImpact(actor, target, () =>
            {
                // Contact and damage are distinct: armor/guard may make damage zero.
                // Entry invulnerability, death, and a different wave are not legal contacts.
                if (WaveTransitionActive || !IsCurrentHeroAction(version, actor, target) || target.CurrentHp <= 0) return;
                AimedProjectileContact?.Invoke(followUp);
                ApplyHeroDamage(version, actor, target, damage, false, followUp, suppressCameraShake: true);
                if (target.CurrentHp <= 0 || !IsCurrentHeroAction(version, actor, target)) return;
                if (!followUp)
                {
                    bool refreshed = target.HasGoldAimed && target.AimedOwner == actor;
                    bool applied = target.ApplyAimed(actor, true);
                    if (data.AimedTargetEffect != null)
                        actor.EffectPlayer.SpawnConfiguredAbility(data.AimedTargetEffect, target.ImpactEffectAnchor, 0,
                            FightAttackEffect.VisualStyle.Skill, Color.yellow, suppressCameraShake: true);
                    if (applied) AimedShotHit?.Invoke(actor, refreshed, issuedFrame);
                }
                else if (encore) { PulseAimedIcon(target); EncoreHits++; }
                else { PulseAimedIcon(target); AimedFollowUpHit?.Invoke(actor, target, issuedFrame); }
            }, visual);
        }

        private void ScheduleNormalImpact(FightUnitSlot actor, FightUnitSlot target, Action resolve, GameObject projectile = null,
            float delayBeats = -1, Action onCancelled = null)
        {
            if (normalImpacts.Count == 0 && beatClock != null)
                hasNormalImpactTime = beatClock.TryGetTimelinePositionMs(out normalImpactLastMs);
            normalImpacts.Add(new NormalImpact { roster = rosterVersion, actor = actor, target = target, resolve = resolve,
                call = delayBeats < 0 && currentCall.actor == actor ? currentCall : default,
                delayBeats = delayBeats < 0 ? PrimaryContactDelay(actor) : delayBeats, onCancelled = onCancelled,
                projectile = projectile, origin = projectile != null ? projectile.transform.position : Vector3.zero });
        }

        private void UpdateNormalImpacts()
        {
            if (beatClock == null || !beatClock.TryGetTimelinePositionMs(out int now)) return;
            double delta = hasNormalImpactTime ? Math.Max(0, now - normalImpactLastMs) / Math.Max(1d, beatClock.MillisecondsPerBeat) : 0;
            normalImpactLastMs = now; hasNormalImpactTime = true;
            if (IsPaused || TimingCalibrationActive || AwaitingBattleStart || FeverBattleSuspended) return;
            craftEffects?.Advance((float)delta);
            AdvanceNormalImpacts(delta);
        }

        private void AdvanceNormalImpacts(double beats)
        {
            for (int i = 0; i < normalImpacts.Count;)
            {
                var hit = normalImpacts[i];
                bool valid = !battleEnded && IsCurrentHeroAction(hit.roster, hit.actor, hit.target) && hit.target.CurrentHp > 0;
                hit.progress += beats;
                float progress = Mathf.Clamp01((float)(hit.progress / Mathf.Max(.01f, hit.delayBeats)));
                if (valid && hit.projectile != null) hit.projectile.transform.position = Vector3.Lerp(hit.origin, hit.target.ImpactEffectAnchor.position, progress);
                if (valid && progress < 1) { i++; continue; }
                normalImpacts.RemoveAt(i);
                if (hit.projectile != null) hit.projectile.GetComponent<FightBattleEffect>().Cancel();
                if (valid) ResolvePulseImpact(hit);
                else hit.onCancelled?.Invoke();
                // A lethal hit can synchronously clear/rebuild the wave and this list.
            }
        }

        private void ClearNormalImpacts()
        {
            foreach (var hit in normalImpacts)
                if (hit.projectile != null) hit.projectile.GetComponent<FightBattleEffect>().Cancel();
            normalImpacts.Clear(); hasNormalImpactTime = false;
        }
    }
}
