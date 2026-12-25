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

        FightUnitSlot lancer;
        int lanceStatus;
        readonly Sprite[] lanceIcons = new Sprite[10];
        public void SetLance(FightUnitSlot actor, int status)
        {
            lanceStatus = Mathf.Clamp(status, -2, 7);
            lancer = lanceStatus == 0 ? null : actor;
        }

        Sprite LanceIcon(int status)
        {
            int index = status + 2;
            if (lanceIcons[index]) return lanceIcons[index];
            var t = Canvas(17);
            Color metal = status < 0 ? new Color32(150, 168, 198, 255) : Gold;
            Color gleam = status < 0 ? new Color32(209, 222, 231, 255) : new Color(1, .97f, .69f);
            // White star for indefinite readiness, otherwise beats remaining.
            string glyph = Mathf.Abs(status) switch
            {
                1 => "010110010010111", 2 => "111001111100111",
                3 => "111001111001111", 4 => "101101111001001",
                5 => "111100111001111", 6 => "111100111101111",
                _ => "010010111010010"
            };
            for (int pass = 1; pass >= 0; pass--)
            {
                void Pixel(int x, int y, Color c)
                {
                    for (int dx = -pass; dx <= pass; dx++)
                        for (int dy = -pass; dy <= pass; dy++)
                            t.SetPixel(x+dx, y+dy, pass == 1 ? Ink : c);
                }
                for (int y = 1; y <= 15; y++)
                {
                    int half = y == 7 ? 4 : y >= 9 ? Mathf.Min(2, (16-y)/2) : 0;
                    for (int x = -half; x <= half; x++)
                        Pixel(6+x, y, x == 0 && y >= 8 ? gleam : metal);
                }
                Pixel(3, 8, metal);
                Pixel(9, 8, metal);
                Pixel(6, 7, new Color32(104, 208, 255, 255));
                for (int i = 0; i < glyph.Length; i++)
                    if (glyph[i] == '1') Pixel(12+i%3, 8-i/3, status == 7 ? gleam : Color.white);
            }
            t.Apply(false, true);
            return lanceIcons[index] = Make(t, 17);
        }

        void DrawLance()
        {
            if (!lancer || !lancer.HasCharacter || !lancer.HeadAnchor || lanceStatus == 0) return;
            float pulse = Mathf.Pow(1 - Mathf.Repeat(phase, 1), 3);
            var p = At(lancer.HeadAnchor.position, 0, .38f + .06f*pulse);
            if (lanceStatus > 0)
            {
                Color aura = Gold;
                aura.a = (lanceStatus == 7 ? .3f : .55f) + .28f*pulse;
                Stamp(At(p, -.05f, .04f), aura, .54f, .64f, sprite:glow, order:119);
            }
            Stamp(p, Color.white, .42f, .42f, sprite:LanceIcon(lanceStatus), order:120);
        }
        FightUnitSlot cleric;
        int blessingBeats;
        Sprite blessingCross;

        public void SetBlessing(FightUnitSlot unit, int beats)
        {
            blessingBeats = Mathf.Clamp(beats, 0, 4);
            cleric = blessingBeats > 0 ? unit : null;
        }

        Sprite BlessingCross()
        {
            if (blessingCross) return blessingCross;
            var t = Canvas(13);
            for (int x = -6; x <= 6; x++)
                for (int y = -6; y <= 6; y++)
                {
                    int dx = Mathf.Abs(x), dy = Mathf.Abs(y-1);
                    if (dx > 3 && (dy > 3 || dx > 5)) continue;
                    Color c = dx == 3 && dy >= 3 || dx == 5 || Mathf.Abs(y) == 6 ? Ink :
                        dx <= 1 || dy <= 1 ? Color.white : Gold;
                    t.SetPixel(6+x, 6+y, c);
                }
            t.Apply(false, true);
            return blessingCross = Make(t, 13);
        }

        void DrawBlessing()
        {
            if (!cleric || !cleric.HasCharacter || !cleric.HeadAnchor || blessingBeats == 0) return;
            float pulse = Mathf.Pow(1 - Mathf.Repeat(phase, 1), 3);
            var p = At(cleric.HeadAnchor.position, 0, .43f + .06f*pulse);
            float size = .30f + .04f*pulse;
            Stamp(p, new Color(1, .85f, .33f, .46f + .35f*pulse), .62f, .62f, sprite:glow, order:119);
            Stamp(p, Color.white, size, size, sprite:BlessingCross(), order:120);
            Stamp(At(p, 0, -.21f), Ink, .38f, .08f, order:120);
            for (int i = 0; i < 4; i++)
                Stamp(At(p, (i-1.5f)*.09f, -.21f), i < blessingBeats ? Gold : Color.gray, .07f, .04f, order:121);
        }

        FightUnitSlot meteorCaster, meteorTarget;
        int meteorCount;
        bool meteorFalling;
        float meteorAge;
        Sprite meteorArt;

        public void SetMeteor(FightUnitSlot actor, int count, int nextBeats, FightUnitSlot target)
        {
            bool falling = actor && count > 0 && nextBeats == 1;
            if (!falling || !meteorFalling || actor != meteorCaster) meteorAge = 0;
            meteorFalling = falling;
            meteorCount = Mathf.Clamp(count, 0, 3);
            meteorCaster = meteorCount > 0 ? actor : null;
            meteorTarget = falling ? target : null;
        }

        Sprite MeteorArt()
        {
            if (meteorArt) return meteorArt;
            var t = Canvas(15);
            for (int y = -7; y <= 7; y++)
                for (int x = -7; x <= 7; x++)
                {
                    int r = x*x + y*y;
                    if (r > 50) continue;
                    int hot = (x-1)*(x-1) + (y-2)*(y-2);
                    Color c = r > 38 ? Ink : hot > 32 ? Gold : hot > 22 ? new Color(1,.29f,.1f) :
                        y > 2 ? new Color(.65f,.2f,.26f) : new Color(.31f,.13f,.26f);
                    if (r <= 38 && (hot >= 46 || y == Mathf.Abs(x)-3 && x > -3)) c = Color.white;
                    t.SetPixel(7+x, 7+y, c);
                }
            t.Apply(false, true);
            return meteorArt = Make(t, 15);
        }

        void DrawMeteor()
        {
            if (!meteorCaster || !meteorCaster.HasCharacter || !meteorCaster.HeadAnchor) return;
            float pulse = Mathf.Pow(1 - Mathf.Repeat(phase, 1), 3);
            for (int i = 0; i < meteorCount; i++)
            {
                var p = At(meteorCaster.HeadAnchor.position, (i-(meteorCount-1)*.5f)*.25f, .4f+.055f*pulse);
                Stamp(p, Gold, .43f, .43f, sprite:glow, order:119);
                Stamp(p, Ink, .175f, .175f, 45, order:120);
                Stamp(p, Gold, .13f, .13f, 45, order:121);
                Stamp(p, Color.white, .045f, .20f, order:122);
                Stamp(p, Color.white, .20f, .045f, order:122);
            }
            if (!meteorFalling || !meteorTarget || !meteorTarget.HasCharacter || meteorTarget.CurrentHp <= 0) return;
            float left = 1 - meteorAge * (.45f + .55f*meteorAge);
            var head = At(Body(meteorTarget), 2.4f*left, 6*left);
            Stamp(head, new Color(1,.34f,.09f,.8f), 1.6f, 1.6f, sprite:glow, order:112);
            for (int i = 1; i <= 10; i++)
            {
                float size = .56f - .04f*i;
                var point = At(head, .08f*i, .2f*i);
                Stamp(point, new Color(1,.21f,.09f,1-i*.085f), size, size, order:113);
                Stamp(point, new Color(1,.78f,.21f,1-i*.10f), size*.55f, size*.83f, order:114);
            }
            Stamp(head, Color.white, .68f, .68f, sprite:MeteorArt(), order:115);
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
        FightUnitSlot jumper;
        Transform jumpVisual;
        Vector3 jumpGround;
        int jumpRemaining;
        float jumpPhase;

        public void SetJump(FightUnitSlot actor, int remaining)
        {
            var sprite = actor && actor.CombatAnimator ? actor.CombatAnimator.TargetRenderer : null;
            // Only shift the nested art. Keep the slot, anchors and actor root grounded.
            var visual = sprite && actor.ActorInstance && sprite.transform != actor.ActorInstance.transform &&
                sprite.transform.IsChildOf(actor.ActorInstance.transform) ? sprite.transform : null;
            if (remaining <= 0 || !visual || visual != jumpVisual)
            {
                if (jumpVisual) jumpVisual.localPosition = jumpGround;
                jumper = null;
                jumpVisual = null;
                jumpRemaining = 0;
                if (remaining <= 0 || !visual) return;
                jumper = actor;
                jumpVisual = visual;
                jumpGround = visual.localPosition;
            }
            remaining = Mathf.Min(remaining, 2);
            if (remaining != jumpRemaining) jumpPhase = 0;
            jumpRemaining = remaining;
            AdvanceJump(0);
        }

        void AdvanceJump(float beats)
        {
            if (jumpRemaining == 0) return;
            if (!jumper || !jumper.HasCharacter || !jumpVisual || !jumpVisual.parent ||
                !jumper.ActorInstance || !jumpVisual.IsChildOf(jumper.ActorInstance.transform))
            {
                SetJump(null, 0);
                return;
            }
            jumpPhase = Mathf.Clamp01(jumpPhase + beats);
            float t = 2 - jumpRemaining + jumpPhase;
            var up = camera ? camera.transform.up : Vector3.up;
            jumpVisual.localPosition = jumpGround + jumpVisual.parent.InverseTransformVector(up * (1.25f * t * (2 - t)));
        }

        void AdvanceExpansion(float delta)
        {
            AdvanceJump(delta);
            if (meteorFalling) meteorAge = Mathf.Clamp01(meteorAge + delta);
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
            DrawLance();
            DrawBlessing();
            DrawMeteor();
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
