using System;
using System.Collections.Generic;
using RhythmHunter.RhythmDemo;
using UnityEngine;
namespace RhythmHunter.FightDemo
{
    public sealed partial class FightCombatController
    {
        private sealed class MageGuard
        {
            public FightUnitSlot actor, receiver;
            public long start, end;
            public int version;
            public bool blocked, suppressRetaliation;
            public bool blade, counterQueued;
            bool shown;
            public void ShowShield()
            {
                if (shown || !actor || !receiver) return;
                shown = true;
                actor.PlayGuardAt(false, receiver);
            }
        }
        private sealed class SlimeReduction
        { public FightUnitSlot target; public long until; public float amount, minimum; public GameObject visual; public Vector3 offset; public Transform foot; }
        private readonly List<MageGuard> mageGuards = new();
        private readonly List<SlimeReduction> slimeReductions = new();
        public event Action<FightUnitSlot> MageSlimeAttached;
        private void TrackMageGuard(FightUnitSlot actor, long beat)
        {
            if (!UsesEqualBeats || actor.CharacterDefinition == null || !actor.CharacterDefinition.EnableUnusedGuardSlime) return;
            if (mageGuards.Exists(g => g.actor == actor && g.start == beat)) return;
            AudioPlayer.Play("event:/SoundEffects/InCombat/Mage_Guard_M11", 1f, transform.position);
            mageGuards.Add(new MageGuard { actor = actor, receiver = tankSlot != null ? tankSlot : actor,
                suppressRetaliation = GetComponent<FightTutorialController>()?.SuppressMageRetaliation == true,
                start = beat, end = beat + actor.CharacterDefinition.BasicGuardBeats, version = rosterVersion });
        }
        private void RecordMageGuardBlock(long beat)
        {
            ConsumeBlessing();
            OnSpearBlock(beat);
            foreach (var guard in mageGuards)
                if (!guard.blocked && guard.version == rosterVersion && IsCurrentHero(guard.version, guard.actor) && beat >= guard.start && beat < guard.end)
                {
                    // Mark before launching so simultaneous blocked hits cannot fire twice.
                    guard.blocked = true;
                    if (guard.blade)
                    {
                        QueueBladeCounter(guard,.5f);
                        continue;
                    }
                    // The hit can resolve before the cast animation or its projectile arrives.
                    guard.ShowShield();
                    if (guard.suppressRetaliation) SpawnShieldLiquidEffect(guard.actor, guard.receiver, null, false);
                    else CastMageRetaliation(guard.actor, guard.receiver);
                }
        }
        private void ShiftMageGuards(long beats)
        { foreach (var guard in mageGuards) { guard.start += beats; guard.end += beats; } }
        private void UpdateMageAbility()
        {
            for (int i = slimeReductions.Count - 1; i >= 0; i--)
            {
                var state = slimeReductions[i];
                if (state.target == null || !state.target.HasCharacter || state.target.CurrentHp <= 0 || NormalBattleBeatCount >= state.until)
                { ReturnSkillVisual(state.visual); slimeReductions.RemoveAt(i); }
                else if (state.visual != null) state.visual.transform.position = MageSlimeFloorPosition(state);
            }
            if (TeamSkillRunning || EnemyActionsPaused || WaveTransitionActive || !TryGetQteBeat(out double now)) return;
            for (int i = mageGuards.Count - 1; i >= 0; i--)
            {
                var guard = mageGuards[i];
                if (guard.version != rosterVersion || guard.actor == null || !guard.actor.HasCharacter)
                { mageGuards.RemoveAt(i); continue; }
                if (now < guard.end) continue;
                // Resolve late-window hits first; one successful shield cast launches at most once.
                if (!guard.blocked && enemyHits.Exists(h => h.hitBeat >= guard.start && h.hitBeat < guard.end)) continue;
                if (!guard.blocked && pendingEnemyAttack && pendingAttackGlobalBeat >= guard.start && pendingAttackGlobalBeat < guard.end) continue;
                mageGuards.RemoveAt(i);
            }
        }
        private void CastMageRetaliation(FightUnitSlot actor, FightUnitSlot receiver)
        {
            int version = rosterVersion;
            var target = FindFrontLivingEnemy();
            if (!IsCurrentHero(version, receiver)) return;
            SpawnShieldLiquidEffect(actor, receiver, target, true);
        }
        private void ApplyMageSlime(FightUnitSlot actor, FightUnitSlot target)
        {
            var data = actor.CharacterDefinition;
            var state = slimeReductions.Find(s => s.target == target);
            if (state == null) { state = new SlimeReduction { target = target }; slimeReductions.Add(state); }
            state.until = NormalBattleBeatCount + data.SlimeAttackReductionBeats;
            state.amount = data.SlimeAttackReduction; state.minimum = data.SlimeMinimumAttackDamage;
            state.offset = data.RetaliationFloorOffset;
            state.foot = target.ActorInstance != null ? target.ActorInstance.transform.Find("FootAnchor") : null;
            if (state.visual == null)
            {
                state.visual = RentSkillVisual(data.SlimeFloorPrefab, MageSlimeFloorPosition(state));
                if (state.visual != null)
                {
                    state.visual.transform.rotation = Quaternion.Euler(90, 0, 0);
                    foreach (var sprite in state.visual.GetComponentsInChildren<SpriteRenderer>(true))
                    { var color = sprite.color; color.a *= data.RetaliationFloorOpacity; sprite.color = color; }
                }
            }
            MageSlimeAttached?.Invoke(target);
        }
        private Vector3 MageSlimeFloorPosition(SlimeReduction state)
        {
            if (state.target.VisualGroundPoint != state.target.transform)
                return state.target.VisualGroundPoint.position + state.offset;
            var position = state.foot != null ? state.foot.position : state.target.transform.position;
            // Ground decal: do not ride the animated sprite bounds or the enemy's hit-hop.
            position.y = state.target.transform.position.y;
            return position + state.offset;
        }
        internal GameObject ApplyFeverMageSlime(FightUnitSlot actor, FightUnitSlot target)
        {
            if (!actor || !target || !target.HasCharacter || target.CurrentHp <= 0) return null;
            ApplyMageSlime(actor, target);
            var state = slimeReductions.Find(s => s.target == target);
            state.until = NormalBattleBeatCount + 8;
            return state.visual;
        }
        public int MageWeakenBeatsRemaining(FightUnitSlot target)
        {
            var state = slimeReductions.Find(s => s.target == target);
            return state == null ? 0 : Mathf.Max(0, (int)(state.until - NormalBattleBeatCount));
        }
        public float GetSlimeReducedDamage(FightUnitSlot source, float damage)
        {
            var state = slimeReductions.Find(s => s.target == source && NormalBattleBeatCount < s.until);
            return state == null ? damage : Mathf.Min(damage, Mathf.Max(state.minimum, damage - state.amount));
        }
        public bool HasMageWeaken(FightUnitSlot target) => target != null && target.CurrentHp > 0 &&
            slimeReductions.Exists(s => s.target == target && NormalBattleBeatCount < s.until);
        private void ClearMageAbility()
        { mageGuards.Clear(); foreach (var state in slimeReductions) ReturnSkillVisual(state.visual); slimeReductions.Clear(); }
    }
}
