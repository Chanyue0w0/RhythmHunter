using UnityEngine;

namespace RhythmHunter.FightDemo
{
    internal sealed partial class FightCraftEffects
    {
        public void Strike(FightUnitSlot actor, FightUnitSlot receiver)
        {
            for (int i = bursts.Count - 1; i >= 0; i--)
                if (bursts[i].kind == Kind.Strike) bursts.RemoveAt(i);

            const FightCharacterCombatAnimator.CombatAnimation action =
                FightCharacterCombatAnimator.CombatAnimation.NormalAttack;
            var animator = actor.CombatAnimator;
            var sequence = animator ? animator.FindSequence(action) : null;
            if (sequence == null || sequence.Frames.Count < 3 || !animator.TargetRenderer) return;
            if (!actor.PlayCombatAnimation(action, null, null, null)) return;

            // Hammering frame 3 includes the anvil, swing and flash. Only draw the transfer to the ally.
            var hit = sequence.Frames[2];
            if (!hit) return;
            var surface = (new Vector2(128, 88) - hit.pivot) / hit.pixelsPerUnit;
            bursts.Add(new Burst
            {
                kind = Kind.Strike,
                contact = sequence.GetFrameBeats(0) + sequence.GetFrameBeats(1),
                point = animator.TargetRenderer.transform.TransformPoint(surface),
                end = Body(receiver)
            });
        }

        void Smith(Burst b)
        {
            if (b.time < b.contact) return;
            float u = b.impactShown ? Mathf.InverseLerp(b.contact, 1f, b.time) : 0f;
            b.impactShown = true;
            for (int i = 0; i < 5; i++)
            {
                float f = Mathf.Clamp01(u * 1.38f - i * .045f);
                var star = At(Vector3.Lerp(b.point, b.end, f), 0, 1.35f * Mathf.Sin(f * Mathf.PI));
                Star(star, (.2f - .027f * i) * (1 - u * u), i == 0 ? Color.white : Gold);
            }
        }
    }
}
