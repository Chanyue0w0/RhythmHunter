using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace RhythmHunter.FightDemo
{
    // Camera-facing sprites on the existing chart plane. All generated art is
    // built once per encounter; only pooled transforms/colors change each frame.
    internal sealed class FightBossFinalePixels : System.IDisposable
    {
        readonly Transform camera, root;
        readonly bool orthographic;
        readonly List<SpriteRenderer> pool = new();
        readonly List<Sprite> generated = new();
        readonly Dictionary<Sprite,Bounds> bounds = new();
        int used;
        public readonly Material Material = new(Shader.Find("Sprites/Default"));
        public readonly Sprite chip, star, halo, ring, slash, wave, goldWave, chevron, holdA, keyR, gem, bottle, fist, smoke;
        readonly Sprite[] icons = new Sprite[6];
        public Vector3 X => camera.right;
        public Vector3 Y => camera.up;
        public static readonly Color Gold = new Color32(255,184,37,255), Red = new Color32(255,43,43,255),
            Violet = new Color32(167,74,255,255), Lilac = new Color32(221,202,255,255),
            Ice = new Color32(66,210,255,255), Green = new Color32(83,255,149,255), Ink = new Color32(43,16,33,255);
        public static Color Fade(Color c,float alpha) { c.a = Mathf.Clamp01(alpha); return c; }
        public static Color Hue(int k) => k switch { 1=>Ice, 2=>Green, 3=>Gold, 4=>new Color32(219,108,255,255),5=>Red,_=>new Color32(255,116,33,255) };
        public static int Kind(FightUnitSlot h) => h?.CharacterDefinition?.CharacterId switch {
            "Mage"=>1,"SkeletonGunner"=>2,"Dwarf"=>3,"Alchemist"=>4,"Minotaur"=>5,_=>0 };
        public FightBossFinalePixels(Transform owner,Camera cam)
        {
            camera=cam.transform;orthographic=cam.orthographic;
            root=new GameObject("Boss 繚 Pixel Finale").transform;
            root.SetParent(owner,false);
            chip=Make(1,1,(x,y)=>Color.white);
            star=Make(19,19,(x,y)=>Mathf.Abs(x*y)<=3 ? Color.white : Color.clear);
            halo=Make(35,35,(x,y)=>Fade(Color.white,Mathf.Pow(Mathf.Clamp01(1-Mathf.Sqrt(x*x+y*y)/17f),2)));
            ring=Make(51,51,(x,y)=>x*x+y*y is >= 525 and <= 625 ? Color.white:Color.clear);
            slash=Make(63,13,(x,y)=>Mathf.Abs(y+Mathf.RoundToInt(x*x*.004f)-2)<=2-Mathf.Abs(x)/14 ? Color.white:Color.clear);
            Sprite MakeWave(bool golden) => Make(161,33,(x,y)=>{
                // Match the guard guide: centre lower on screen, tips rising toward the boss.
                int h=y+4-x*x/900;
                int flame=(int)Mathf.Repeat(x*x*17+x*37,11);
                if(h < -7 || h>5+flame/2) return Color.clear;
                if(golden)
                {
                    if(h == -5 || h == -4) return new Color32(255,255,195,255);
                    if(h < -5 || h>3+flame/2) return new Color32(130,62,5,255);
                    if(h < -2 || h >= 2) return new Color32(255,221,36,255);
                    return new Color32(255,139,5,248);
                }
                // Silver bevel and violet flame tips match the ordinary sword wave.
                if(h < -5 || h>3+flame/2) return new Color32(26,11,44,255);
                if(h == -5) return new Color32(251,245,255,255);
                if(h < -2) return Lilac;
                if(h == -2) return new Color32(124,94,168,255);
                if(h < 1) return new Color32(42,14,70,255);
                return h<3 ? new Color32(102,34,163,255) : Violet;
            });
            wave=MakeWave(false);
            goldWave=MakeWave(true);
            chevron=Make(13,9,(x,y)=>{
                int d=y+3-Mathf.Abs(x);
                if(d < -1 || d>3)return Color.clear;
                return d<0 || d>2 || Mathf.Abs(x)==6 ? Ink : Color.white;
            });
            // Neutral version of the round A prompt so both hold phases can tint it.
            holdA=Make(21,21,(x,y)=>{
                int r=x*x+y*y;
                if(r>108)return Color.clear;
                if(r>=82)return Ink;
                if(Mathf.Abs(x)<=4 && y>=-5 && y<=5 &&
                    (Mathf.Abs(x)>=3 || y>=4 || y==0 || y==-1))return Ink;
                return r>58 && y<0 ? new Color32(170,155,191,255) : Color.white;
            });
            string[] letter={"######.","##...##","##...##","######.","####...","##.##..","##..##.","##...##","##...##"};
            keyR=Make(17,17,(x,y)=>{
                int edge=Mathf.Max(Mathf.Abs(x),Mathf.Abs(y));
                if(Mathf.Abs(x)+Mathf.Abs(y)>14)return Color.clear;
                if(edge==8 || Mathf.Abs(x)+Mathf.Abs(y)==14)return Ink;
                if(Mathf.Abs(x)<=3 && Mathf.Abs(y)<=4 && letter[4-y][x+3]=='#')return Ink;
                return y<=-6 ? new Color32(104,127,146,255) : new Color32(255,246,214,255);
            });
            gem=Make(31,31,(x,y)=>{
                int a=Mathf.Abs(x)+Mathf.Abs(y);
                if(a>15)return Color.clear;
                if(a>=14)return Ink;
                if(a>=12)return y>=0?new Color32(255,252,191,255):Gold;
                if(a>=10)return new Color32(213,92,8,255);
                return new Color32(73,29,24,255);
            });
            smoke=Make(33,33,(x,y)=>x*x+y*y<192+Mathf.Sin(Mathf.Atan2(y,x)*8)*34?Color.white:Color.clear);
            bottle=Glyph("..#####../...###.../...#.#.../..#...#../.#######./#########/#########/.#######./..#####..");
            fist=Glyph("..##.##.##.../.###########./.##.##.##.##./.###########./.###########./....########./######.#####./.##########../..########.../...######....");
            icons[0]=Glyph("........##/.......###/......###./.....###../....###.../.#.###..../..###...../...##...../.##..#..../##........");
            icons[1]=Glyph("....#..../...###.../...###.../..#####../.#######./###.#####/###.#####/.##..###./..#####..");
            icons[2]=Glyph("....#..../..#####../.#..#..#./.#.....#./###.#.###/.#.....#./.#..#..#./..#####../....#....");
            icons[3]=Glyph("..####.../.######../.#######./.#######./..####.../....##.../....##.../....##.../....##...");
            icons[4]=bottle;icons[5]=fist;
        }
        Sprite Glyph(string rows)
        {
            var a=rows.Split('/');int w=a[0].Length;
            return Make(w,a.Length,(x,y)=>a[a.Length-1-y-a.Length/2][x+w/2]=='#'?Color.white:Color.clear);
        }
        Sprite Make(int w,int h,System.Func<int,int,Color> pixel)
        {
            var tex=new Texture2D(w,h,TextureFormat.RGBA32,false){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
            var data=new Color32[w*h];
            for(int i=0;i<data.Length;i++)data[i]=pixel(i%w-w/2,i/w-h/2);
            tex.SetPixels32(data);tex.Apply(false,true);
            var sprite=Sprite.Create(tex,new Rect(0,0,w,h),new Vector2(.5f,.5f),1,0,SpriteMeshType.FullRect);
            generated.Add(sprite);return sprite;
        }
        public void Begin()=>used=0;
        public void End(){for(int i=used;i<pool.Count;i++)pool[i].enabled=false;}
        Material flatMask;
        Material FlatMask => flatMask ? flatMask :
            (flatMask=new Material(Resources.Load<Shader>("BossImpactMask")));
        public void Blackout(Vector3 center,float w,float h,int order)
        {
            Stamp(chip,center,w,h,Color.black,order);
            pool[used-1].sharedMaterial=FlatMask;
        }
        public void Mask(SpriteRenderer source,Vector3 offset,Color tint,int order)
        {
            if(!source || !source.sprite || tint.a<=0)return;
            Stamp(chip,source.transform.position,1,1,tint,order);
            var r=pool[used-1];
            r.sprite=source.sprite;
            r.sharedMaterial=FlatMask;
            r.flipX=source.flipX;
            r.transform.localScale=source.transform.lossyScale;
            r.transform.SetPositionAndRotation(source.transform.position+offset,source.transform.rotation);
        }
        public void Stamp(Sprite s,Vector3 p,float w,float h,Color c,int order=30,float angle=0,bool flipX=false)
        {
            if(!s||c.a<=0||w<=0||h<=0)return;
            if(used==pool.Count)
            {
                var obj=new GameObject("Pixel");
                obj.transform.SetParent(root,false);
                var sr=obj.AddComponent<SpriteRenderer>();sr.sharedMaterial=Material;pool.Add(sr);
            }
            var r=pool[used++];r.enabled=true;if(r.sharedMaterial!=Material)r.sharedMaterial=Material;r.flipX=flipX;r.sprite=s;r.color=c;r.sortingOrder=order;
            if(!bounds.TryGetValue(s,out var b))
            {
                var v=s.vertices;b=new Bounds(v[0],Vector3.zero);
                foreach(Vector2 point in v)b.Encapsulate(point);
                bounds.Add(s,b);
            }
            // Bring billboards toward the lens without changing their screen size.
            // This keeps the lower half of a large burst above the floor.
            if (orthographic) p-=camera.forward*4;
            else
            {
                p=Vector3.Lerp(camera.position,p,.6f);
                w*=.6f;h*=.6f;
            }
            var rot=camera.rotation*Quaternion.Euler(0,0,angle);
            var scale=new Vector3(w/Mathf.Max(.001f,b.size.x),h/Mathf.Max(.001f,b.size.y),1);
            r.transform.localScale=scale;
            if(flipX)scale.x=-scale.x; // Mirror the trimmed sprite about its visual centre.
            r.transform.SetPositionAndRotation(p-rot*Vector3.Scale(b.center,scale),rot);
        }
        public void Jewel(Vector3 p,int k,float s,float opacity)
        {
            Stamp(halo,p,s*2,s*2,Fade(Gold,.68f*opacity),41);
            Stamp(gem,p,s,s,Fade(Color.white,opacity),42);
            Stamp(icons[k],p,s*.43f,s*.43f,Fade(new Color32(255,242,153,255),opacity),43);
        }
        public void Burst(Vector3 p,float t,Color c,float size)
        {
            if(t<0||t>=1)return;
            float a=1-t,d=size*(1-a*a*a);
            Stamp(halo,p,size*1.65f,size*1.65f,Fade(c,a*.75f),32);
            Stamp(ring,p,d,d*.78f,Fade(c,a),33);
            Stamp(star,p,size*a*.69f,size*a*.69f,Fade(Color.white,a),35);
            for(int i=0;i<18;i++)
            {
                float angle=i*137.5f;
                var ray=X*Mathf.Cos(angle*Mathf.Deg2Rad)+Y*Mathf.Sin(angle*Mathf.Deg2Rad);
                Stamp(chip,p+ray*d*(.38f+.08f*(i%5))-Y*t*t*.38f,(i%3==0?.48f:.16f)*a,.08f*a,i%4==0?Color.white:c,34,angle);
            }
        }
        public void Dispose()
        {
            foreach(var s in generated){Object.Destroy(s.texture);Object.Destroy(s);}
            if(flatMask)Object.Destroy(flatMask);
            Object.Destroy(Material);Object.Destroy(root.gameObject);
        }
    }
}
