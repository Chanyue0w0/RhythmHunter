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
        FightUnitSlot musician;
        int parts, wind;
        FightUnitSlot dancer;
        int relayBonus;
        readonly Sprite[] relayRings = new Sprite[2];

        public void SetRelay(FightUnitSlot actor, int bonus)
        {
            relayBonus = Mathf.Clamp(bonus, 0, 2);
            dancer = relayBonus > 0 ? actor : null;
        }

        Sprite RelayRing(int bonus)
        {
            if (relayRings[bonus - 1]) return relayRings[bonus - 1];
            var t = Canvas(13);
            Color rim = bonus == 2 ? Mint : Gold;
            for (int y = -6; y <= 6; y++)
                for (int x = -6; x <= 6; x++)
                {
                    int radiusSq = x*x + y*y;
                    if (radiusSq > 40) continue;
                    Color c = radiusSq >= 16 && radiusSq <= 29 ? rim : Ink;
                    if (radiusSq >= 20 && radiusSq <= 29 && x < -1 && y > 1) c = Color.white;
                    t.SetPixel(x+6, y+6, c);
                }
            string numeral = bonus == 2 ? "111001111100111" : "010110010010111";
            for (int i = 0; i < numeral.Length; i++)
                if (numeral[i] == '1') t.SetPixel(5+i%3, 8-i/3, Color.white);
            t.Apply(false, true);
            return relayRings[bonus - 1] = Make(t, 13);
        }

        void DrawRelay()
        {
            if (!dancer || !dancer.HasCharacter || !dancer.HeadAnchor || relayBonus == 0) return;
            float pulse = Mathf.Pow(1 - Mathf.Repeat(phase, 1), 3);
            var p = At(dancer.HeadAnchor.position, 0, .37f + .07f*pulse);
            Color aura = relayBonus == 2 ? Mint : Gold;
            aura.a = .45f + .35f*pulse;
            float size = .32f + .05f*pulse;
            Stamp(p, aura, size*2, size*2, sprite:glow, order:119);
            Stamp(p, Color.white, size, size, sprite:RelayRing(relayBonus), order:120);
        }
        public void SetSong(FightUnitSlot unit, int progress, int beats)
        {
            musician = unit; parts = progress; wind = beats;
        }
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
            DrawRelay();
            if (musician && musician.HeadAnchor)
            {
                var center = musician.HeadAnchor.position;
                for (int i=0; i<2; i++)
                {
                    var at = At(center,.18f*i-.09f,.27f);
                    Stamp(at,Ink,.14f,.14f,45);
                    Stamp(at,i<parts ? Gold : Color.gray,.095f,.095f,45);
                }
                if(wind>0)
                {
                    Stamp(At(center,0,.46f),Ink,.68f,.09f);
                    Stamp(At(center,.04f*wind-.32f,.46f),Mint,.08f*wind,.05f);
                    for(int i=0;i<3;i++)
                    {
                        float t=Mathf.Repeat(phase+i/3f,1);
                        var p=At(Body(musician),.65f-t*1.3f,-.36f+i*.16f+.08f*t);
                        Stamp(p,new Color(.2f,1,.72f,.7f*Mathf.Sin(t*Mathf.PI)),.29f,.032f,12);
                    }
                }
            }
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
