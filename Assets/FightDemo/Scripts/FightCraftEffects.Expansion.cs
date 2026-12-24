using System.Collections.Generic;
using UnityEngine;

namespace RhythmHunter.FightDemo
{
    internal sealed partial class FightCraftEffects
    {
        struct Extra
        {
            public Sprite[] frames;
            public float age, width;
            public Vector3 point;
        }
        readonly List<Extra> extraBursts = new();
        FightUnitSlot monk;
        int power;
        public void SetPower(FightUnitSlot actor, int value) { monk = actor; power = value; }
        public void ExtraBurst(FightUnitSlot actor, FightUnitSlot target, bool skill)
        {
            var frames = actor.CharacterDefinition.ExpansionEffects;
            if (frames == null || frames.Length == 0 || !target) return;
            extraBursts.Add(new Extra { point = Body(target), frames = frames, width = skill ? 3.1f : 1.45f });
        }
        void AdvanceExpansion(float delta)
        {
            for (int i = extraBursts.Count - 1; i >= 0; i--)
            {
                var b = extraBursts[i];
                b.age += delta;
                if (b.age >= .55f) extraBursts.RemoveAt(i);
                else extraBursts[i] = b;
            }
        }
        void DrawExpansion()
        {
            foreach (var b in extraBursts)
            {
                var sprite = b.frames[Mathf.Min(b.frames.Length-1, (int)(b.age * b.frames.Length / .55f))];
                if (!sprite) continue;
                float scale = b.width / sprite.bounds.size.x;
                Stamp(b.point, Color.white, scale, scale, sprite:sprite, order:118);
            }
            if (!monk || !monk.HeadAnchor || power == 0) return;
            float jump = .06f * Mathf.Pow(1 - Mathf.Repeat(phase,1),3);
            for (int i = 0; i < 3; i++)
            {
                var p = At(monk.HeadAnchor.position,(i-1)*.18f,.37f + jump);
                Stamp(p,Ink,.15f,.15f,45);
                Stamp(p,i<power ? Gold : Color.gray,.105f,.105f,45);
                if (power==3) { Stamp(p,Gold,.35f,.35f,sprite:glow); Star(p,.085f,Color.white); }
            }
        }
    }
}
