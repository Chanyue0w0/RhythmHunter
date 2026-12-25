using System.Collections.Generic;
using UnityEngine;

namespace RhythmHunter.FightDemo
{
    internal sealed partial class FightCraftEffects
    {
        enum Kind { Strike, Hammer, Heal, Sparkle }
        sealed class Burst
        {
            public Kind kind;
            public Vector3 point, end;
            public float time;
            public bool refined, impactShown;
        }
        readonly Transform root;
        readonly Camera camera;
        readonly List<Burst> bursts = new();
        readonly List<SpriteRenderer> pool = new();
        int used;
        float phase;
        Quaternion rotation;
        Vector3 At(Vector3 origin, float x, float y) => origin + rotation * new Vector3(x, y, 0);
        static Vector3 Body(FightUnitSlot actor) => actor.ImpactEffectAnchor.position;
        public void Strike(FightUnitSlot actor, FightUnitSlot receiver)
        {
            for (int i = bursts.Count - 1; i >= 0; i--)
                if (bursts[i].kind == Kind.Strike) bursts.RemoveAt(i);
            PrepareHammer();
            BeginStrike(actor);
            bursts.Add(new Burst { kind = Kind.Strike, end = Body(receiver) });
        }
        const float HammerFadeEnd = .85f;
        const float HammerEnd = 1f;
        void PrepareHammer()
        {
            if (!hammer)
            {
                var texture = Resources.Load<Texture2D>("ForgeHammerV4");
                if (texture) hammer = Make(texture, texture.width / 4.2f, 382f / 1536);
            }
        }
        public void Hammer(FightUnitSlot target)
        {
            var foot = target.ActorInstance ? target.ActorInstance.transform.Find("FootAnchor") : null;
            bursts.Add(new Burst { kind = Kind.Hammer, point = foot ? foot.position : target.transform.position });
        }
        public void Sparkle(FightUnitSlot actor, bool refined) =>
            bursts.Add(new Burst { kind = Kind.Sparkle, point = actor.HeadAnchor ? actor.HeadAnchor.position : Body(actor), refined = refined });
        public void Heal(FightUnitSlot actor, bool refined)
        {
            var foot = actor.ActorInstance ? actor.ActorInstance.transform.Find("FootAnchor") : null;
            bursts.Add(new Burst { kind = Kind.Heal, point = Body(actor),
                end = foot ? foot.position : actor.transform.position, refined = refined });
        }

        public void Advance(float beats)
        {
            AdvanceExpansion(beats);
            phase = Mathf.Repeat(phase + beats, 12);
            for (int i = bursts.Count - 1; i >= 0; i--)
            {
                var b = bursts[i];
                b.time += beats;
                if ((b.kind == Kind.Hammer || b.kind == Kind.Strike) && !b.impactShown) continue;
                if (b.time >= (b.kind == Kind.Hammer ? HammerEnd : 1f))
                {
                    if (b.kind == Kind.Strike) EndStrike();
                    bursts.RemoveAt(i);
                }
            }
        }

        void Stamp(Vector3 at, Color color, float width, float height, float angle = 0, Sprite sprite = null, int order = 109)
        {
            if (used == pool.Count)
            {
                var added = new GameObject("Craft pixel").AddComponent<SpriteRenderer>();
                added.transform.SetParent(root, false);
                pool.Add(added);
            }
            var r = pool[used++];
            r.enabled = true;
            r.sprite = sprite ? sprite : dot;
            r.color = color;
            r.sortingOrder = order;
            r.transform.SetPositionAndRotation(at, rotation * Quaternion.Euler(0, 0, angle));
            r.transform.localScale = new Vector3(width, height, 1);
        }

        void Star(Vector3 pos, float size, Color color)
        {
            Stamp(pos, color, size, size * .26f);
            Stamp(pos, color, size * .26f, size);
        }

        public void Clear()
        {
            SetJump(null,0);
            extraBursts.Clear();
            EndStrike();
            bursts.Clear();
            foreach (var r in pool) r.enabled = false;
        }

        public void Draw(FightUnitSlot buff, int stacks, List<FightStatusIcon> icons, bool ready, bool refined)
        {
            used = 0;
            rotation = camera ? camera.transform.rotation : Quaternion.identity;
            DrawExpansion();
            if (buff && buff.HasCharacter)
            {
                Vector3 p = Body(buff);
                Stamp(p, new Color(1,.6f,.06f,.21f + .04f*stacks), 2, 2, sprite: glow);
                for (int i = 0; i < 8; i++)
                {
                    float t = Mathf.Repeat(phase * .75f + i/8f, 1);
                    Stamp(At(p, .68f*Mathf.Cos(i*2.4f), t*1.55f-.72f), i%3 == 0 ? Color.white : Gold, .04f,.1f);
                }
            }
            foreach (var icon in icons)
            {
                if (!icon || icon.Finishing) continue;
                Vector3 p = icon.transform.position;
                if (icon.Kind == 6 && stacks == FightCombatController.ForgeLimit)
                {
                    Stamp(p, new Color(1,.7f,.05f,.75f),1.45f,1.45f,sprite: glow,order:119);
                    Star(At(p, .31f, .3f), .16f + .07f*Mathf.Cos(phase*6.28f), Color.white);
                }
                if (icon.Kind != 7 || !ready) continue;
                float scale = icon.transform.localScale.x;
                Stamp(p,refined ? new Color(1,.74f,.18f,.48f) : new Color(.12f,1,.57f,.31f),
                    1.27f*scale,1.27f*scale,sprite:glow,order:119);
                for (int i = 0; i < 3; i++)
                {
                    float t = Mathf.Repeat(phase*.75f + i/3f,1);
                    var bubble = At(p, .08f*(i-1+.55f*Mathf.Sin(6*t+i)), .35f*scale+.29f*t);
                    float size = (.04f+.04f*Mathf.Sin(t*Mathf.PI))*(i==1 ? 1 : .75f);
                    Stamp(bubble,refined ? Gold : Mint,size,size,order:122);
                    Stamp(At(bubble,-size*.2f,size*.2f),Color.white,size*.4f,size*.4f,order:123);
                }
                if (refined)
                {
                    Star(At(p,.32f*scale,.2f*scale),.15f+.06f*Mathf.Cos(phase*6.28f),Gold);
                    Star(At(p,-.31f*scale,-.22f*scale),.12f-.06f*Mathf.Cos(phase*6.28f),Color.white);
                }
            }
            foreach (var b in bursts)
            {
                if (b.kind == Kind.Hammer)
                {
                    // Keep one impact frame even if a slow frame skipped the flash.
                    HammerImpact(b.point, b.impactShown ? Mathf.Max(.035f,b.time) : .035f);
                    b.impactShown = true;
                }
                else if (b.kind == Kind.Strike)
                {
                    // Show the exact contact pose once, even when a frame crosses the spark burst.
                    bool firstHit = !b.impactShown && b.time >= Contact;
                    Smith(b, firstHit ? Contact : b.time);
                    if (firstHit) b.impactShown = true;
                }
                else if (b.kind == Kind.Heal) DrawHeal(b);
                else
                {
                    float t = b.time;
                    Stamp(b.point, new Color(.1f,1,.52f,.52f*(1-t)),2,2,sprite:glow);
                    for (int i=0; i<8; i++)
                    {
                        var p = At(b.point, Mathf.Sin(4*i)*(.4f+t*.32f), t*1.4f-.6f+.28f*Mathf.Cos(i));
                        Star(p, (.11f+.1f*(i%2))*(1-t), b.refined && i%2 == 0 ? Gold : Mint);
                    }
                }
            }
            for (int i = used; i < pool.Count; i++) pool[i].enabled = false;
        }

        void DrawHeal(Burst b)
        {
            float t = b.time;
            float fade = 1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.48f,1,t));
            float open = 1-Mathf.Pow(1-Mathf.Clamp01(t/.4f),3);
            // Keep the projected ring on the slot floor, clear of the opaque 3D ground.
            Vector3 floor = b.end;
            if (camera)
            {
                Vector3 ray = camera.orthographic ? camera.transform.forward :
                    (floor-camera.transform.position).normalized;
                floor -= ray * 1.2f;
            }
            Color green = b.refined ? new Color(.08f,1,.82f,fade) : new Color(.24f,1,.46f,fade);
            Color amber = new Color(1,.78f,.2f,fade);
            float width = 1.02f + open*.66f;
            Stamp(floor,new Color(green.r,1,green.b,.59f*fade),width*1.4f,.86f,sprite:glow);
            Stamp(floor,green,width,width,sprite:healingRing);
            if (b.refined)
                Stamp(At(floor,0,.06f),amber,width+.34f,width+.34f,sprite:healingRing);

            // Keep the large crosses to either side of the face and below the status row.
            for (int side=-1; side<=1; side+=2)
            {
                float u = Mathf.Clamp01((t-(side>0 ? .12f : 0))/.88f);
                float x = side*(.72f+.13f*Mathf.Sin(u*Mathf.PI));
                Vector3 p = At(b.point,x,-.55f+1.64f*u);
                float size = (.32f+.18f*Mathf.Sin(u*Mathf.PI))*fade;
                Stamp(p,new Color(green.r,1,green.b,.62f*fade),size*2.5f,size*2.5f,sprite:glow);
                Stamp(p,Color.white,size,size,sprite:healingCross,order:110);
                for (int j=0; j<4; j++)
                {
                    float rise = Mathf.Repeat(t*1.12f+j*.27f,1);
                    var spark = At(floor,side*(.36f+j*.19f),rise*(1.26f+.24f*(j%2)));
                    var color = b.refined && j%2 == 0 ? amber : green;
                    float s = Mathf.Sin(rise*Mathf.PI)*fade;
                    Stamp(spark,color,.046f,.46f*s);
                    Star(At(spark,0,.23f*s),.17f*s,j%2 == 1 ? Color.white : color);
                }
            }
            if (b.refined)
            {
                var crest = At(b.point,0,.84f+.58f*t);
                Stamp(crest,amber,1.05f,1.05f,sprite:glow);
                Star(crest,.46f*fade,amber);
                Star(crest,.25f*fade,Color.white);
            }
        }

        void Sparks(Vector3 at, float t, float radius, float intensity = 1)
        {
            Stamp(at, new Color(1,.67f,.09f,.9f*intensity*(1-t)), radius*2*intensity, radius*2*intensity, sprite:glow);
            for (int i=0; i<18; i++)
            {
                float a = i*2.4f;
                Vector3 p = At(at, radius*Mathf.Cos(a)*t, radius*t*(1.3f+Mathf.Sin(a)-1.55f*t));
                Stamp(p, i%3 == 0 ? Color.white : Gold, .055f*(1-t), .2f*(1-t), a*Mathf.Rad2Deg);
            }
        }

        // Start at the floor. Only the fading streaks above the head imply a fall.
        void HammerImpact(Vector3 foot, float h)
        {
            Vector3 p = At(foot,0,.92f);
            if (hammer && h < HammerFadeEnd)
            {
                float alpha = 1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.1f,HammerFadeEnd,h));
                float trail = 1-Mathf.InverseLerp(.035f,.17f,h);
                if (trail > 0)
                {
                    Stamp(At(p,0,.88f*trail),new Color(1,.69f,.23f,.21f*trail),1,1,0,hammer,108);
                    for (int i=0; i<12; i++)
                    {
                        float len = (.6f+trail*2.45f)*(.8f+.22f*Mathf.Sin(i*4));
                        Color tint = i%3 == 0 ? Color.white : Gold;
                        tint.a = .86f*trail;
                        Stamp(At(p,(i-5.5f)*.145f,.26f+len*.5f),tint,i%3==0 ? .055f : .032f,len);
                    }
                }
                Stamp(p,new Color(1,1,1,alpha),1,1,0,hammer,110);
            }
            float t = Mathf.Clamp01(h/HammerEnd);
            float wave = Mathf.Clamp01(h/.42f);
            float spread = 1-(1-wave)*(1-wave);
            float flash = Mathf.Clamp01(1-h/.15f);
            var impact = At(foot,0,.24f);
            Sparks(impact,t,2.3f,.78f);
            if (wave >= 1) return;
            Stamp(impact,new Color(1,.94f,.62f,flash),2.6f,.95f,sprite:glow,order:111);
            Stamp(impact,new Color(1,1,.85f,flash),1.4f+2.5f*spread,.13f,order:112);
            for (int side=-1; side<=1; side+=2)
            {
                // Split the shockwave at the foot so the target and damage text stay readable.
                for (int j=0; j<5; j++)
                {
                    float length = (.32f+.11f*j)*(1-wave);
                    float a = .16f+j*.31f;
                    float radius = .28f + spread*(1.2f+.34f*Mathf.Sin(j*4));
                    Vector3 ray = At(impact,side*Mathf.Cos(a)*radius,Mathf.Sin(a)*radius);
                    Stamp(ray, j%2==0 ? Gold : Color.white,length,.095f*(1-wave),side*a*Mathf.Rad2Deg,order:111);
                }
                for (int j=0; j<4; j++)
                {
                    float x = (.45f+spread*1.92f)*(1-.12f*j);
                    var edge = At(foot,side*x,.07f+j*.065f);
                    Stamp(edge,j==0 ? Color.white : Gold,(.6f-.1f*j)*(1-wave),.07f*(1-wave),order:111);
                }
            }
        }
    }
}
