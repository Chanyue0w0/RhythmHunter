using System.Collections.Generic;
using UnityEngine;

namespace RhythmHunter.FightDemo
{
    // Transient pixel art is shared across the controller's icon and effect pools.
    internal sealed partial class FightCraftEffects
    {
        readonly List<Sprite> art = new();
        readonly List<Texture2D> textures = new();
        readonly Sprite[] digits = new Sprite[FightCombatController.ForgeLimit + 1], bottles = new Sprite[10];
        readonly Sprite dot, glow, healingCross, healingRing;
        Sprite hammer, forge;
        static readonly Color Gold = new(1, .68f, .08f), Mint = new(.22f, 1, .66f);
        static readonly Color Ink = new Color32(34, 23, 41, 255);
        const int Size = 24;

        Sprite Make(Texture2D texture, float ppu, float pivotX = .5f)
        {
            var sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height),
                new Vector2(pivotX, .5f), ppu, 0, SpriteMeshType.FullRect);
            art.Add(sprite);
            return sprite;
        }

        Texture2D Canvas(int n = Size)
        {
            var texture = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            texture.SetPixels32(new Color32[n * n]);
            textures.Add(texture);
            return texture;
        }

        public FightCraftEffects(Transform parent, Camera view)
        {
            camera = view;
            root = new GameObject("Craft effects").transform;
            root.SetParent(parent, false);
            dot = Make(Texture2D.whiteTexture, Texture2D.whiteTexture.width);
            var light = Canvas(32);
            for (int x = 0; x < 32; x++)
                for (int y = 0; y < 32; y++)
                {
                    float r = Mathf.Clamp01(1 - new Vector2(x - 15.5f, y - 15.5f).magnitude / 16);
                    light.SetPixel(x, y, new Color(1, 1, 1, r * r));
                }
            light.Apply(false, true);
            glow = Make(light, 32);
            healingCross = HealingCross();
            healingRing = HealingRing();
            for (int i = 1; i < digits.Length; i++) digits[i] = Badge(i);
            for (int i = 0; i < bottles.Length; i++) bottles[i] = Bottle(i);
        }

        public void Dispose()
        {
            EndStrike();
            if (torso) Object.Destroy(torso.gameObject);
            if (mallet) Object.Destroy(mallet.gameObject);
            foreach (var sprite in art) Object.Destroy(sprite);
            foreach (var texture in textures) Object.Destroy(texture);
        }

        Sprite HealingCross()
        {
            var texture = Canvas(11);
            for (int y=0; y<11; y++)
                for (int x=0; x<11; x++)
                {
                    int dx = Mathf.Abs(x-5), dy = Mathf.Abs(y-5);
                    if (Mathf.Min(dx,dy) > 2) continue;
                    bool border = Mathf.Min(dx,dy) == 2 || Mathf.Max(dx,dy) == 5;
                    texture.SetPixel(x,y, border ? new Color32(5,83,57,255) :
                        dx == 0 || dy == 0 ? Color.white : new Color32(83,255,154,255));
                }
            texture.Apply(false,true);
            return Make(texture,11);
        }

        Sprite HealingRing()
        {
            var texture = Canvas(48);
            for (int y=0; y<12; y++)
                for (int x=0; x<48; x++)
                {
                    float r = new Vector2((x-23.5f)/24, (y-5.5f)/6).sqrMagnitude;
                    if (r > 1 || r < .71f) continue;
                    texture.SetPixel(x,y+18,Color.white);
                }
            texture.Apply(false,true);
            return Make(texture,48);
        }

        Sprite Badge(int level)
        {
            var t = Canvas();
            if (level == FightCombatController.ForgeLimit)
                for (int i = 3; i <= 20; i++)
                    for (int j = 0; j < 2; j++)
                    {
                        Color c = j == 0 ? Gold : new Color(1, .94f, .57f);
                        t.SetPixel(i, 1+j, c); t.SetPixel(i, 22-j, c);
                        t.SetPixel(1+j, i, c); t.SetPixel(22-j, i, c);
                    }
            string bits = new[] { "", "010110010010111", "111001111100111", "111001111001111", "101101111001001" }[level];
            for (int pass = 1; pass >= 0; pass--)
                for (int i = 0; i < bits.Length; i++)
                    if (bits[i] == '1')
                        for (int x = -pass; x <= 1+pass; x++)
                            for (int y = -pass; y <= 1+pass; y++)
                                t.SetPixel(17 + 2*(i%3) + x, 9 - 2*(i/3) + y, pass == 1 ? Ink : Color.white);
            t.Apply(false, true);
            return Make(t, 36);
        }

        // Keep the glass highlights above the liquid at every progress step.
        Sprite Bottle(int level)
        {
            string[] shape = {
                "......#####......",
                ".....#hggbr#.....",
                ".....#gbbrr#.....",
                "....#########....",
                "....#Wwhhhls#....",
                ".....#lsss##.....",
                ".....#w...s#.....",
                "....#wh...ls#....",
                "...#wh.....ls#...",
                "..#wh.......ls#..",
                ".#wh..W......ls#.",
                ".#w.W.........s#.",
                "#wh.W.........ls#",
                "#wl.h..........s#",
                "#hl...........ls#",
                "#ll.........h.ls#",
                ".#s.........hls#.",
                ".#sl........sls#.",
                "..#sll....llss#..",
                "...##ssllsss##...",
                ".....#######....."
            };
            bool ready = level >= 8, refined = level == 9;
            Color32 light = refined ? new Color32(255,213,81,255) :
                ready ? new Color32(115,250,177,255) : new Color32(163,186,198,255);
            Color32 shade = refined ? new Color32(158,78,26,255) :
                ready ? new Color32(29,112,85,255) : new Color32(67,81,109,255);
            var texture = Canvas();
            int surface = 18 - Mathf.RoundToInt(10 * Mathf.Min(level,8)/8f);
            for (int y=0;y<shape.Length;y++)
                for (int x=0;x<shape[y].Length;x++)
                {
                    char c = shape[y][x];
                    if (c == '.' && (x < shape[y].IndexOf('#') || x > shape[y].LastIndexOf('#'))) continue;
                    Color32 col = c switch
                    {
                        '#' => new Color32(17,12,22,255), 'W' => new Color32(255,255,255,255),
                        'w' => new Color32(225,252,249,255), 'h' => new Color32(255,234,163,255),
                        'g' => new Color32(235,164,65,255), 'b' => new Color32(166,82,27,255),
                        'r' => new Color32(89,41,30,255), 's' => shade, 'l' => light,
                        _ => new Color32(35,49,68,246)
                    };
                    if (c == '.' && y >= surface)
                    {
                        bool deep = y >= 16 || x > 11;
                        if (y == surface) col = ready ? new Color32(198,255,216,255) : new Color32(192,216,219,255);
                        else if (!ready) col = deep ? new Color32(73,103,123,255) : new Color32(110,152,164,255);
                        else if (refined) col = deep ? new Color32(0,144,133,255) : new Color32(0,235,182,255);
                        else col = deep ? new Color32(0,127,66,255) : new Color32(27,220,95,255);
                        if (ready && ((x==7 && y==15) || (x==10 && y==11))) col = new Color32(186,255,167,255);
                    }
                    texture.SetPixel(x+4,22-y,col);
                }
            if (refined)
            {
                for (int side=-1;side<=1;side+=2)
                    for (int i=0;i<3;i++)
                    {
                        int x=12+side*(9+i);
                        for (int j=0;j<5-i;j++) texture.SetPixel(x,6+i*2+j,j==0 ? shade : light);
                        texture.SetPixel(x,11+i,Color.white);
                    }
                for (int i=-3;i<=3;i++) texture.SetPixel(12+i,2,light);
                texture.SetPixel(12,1,Gold);
                texture.SetPixel(12,3,Color.white);
            }
            texture.Apply(false,true);
            return Make(texture,31);
        }

        public FightStatusIcon CreateIcon(Transform parent, bool buff)
        {
            var obj = new GameObject(buff ? "Forge" : "Brew");
            obj.transform.SetParent(parent, false);
            var body = obj.AddComponent<SpriteRenderer>();
            body.sprite = buff ? digits[1] : bottles[0];
            body.sortingOrder = 120;
            var detail = new GameObject("Stack").AddComponent<SpriteRenderer>();
            detail.transform.SetParent(obj.transform, false);
            detail.sortingOrder = 121;
            return obj.AddComponent<FightStatusIcon>();
        }

        public void Decorate(FightStatusIcon icon, Sprite source, int count, int age)
        {
            if (source)
            {
                if (!forge) forge = Make(source.texture, source.texture.width / .49f);
                icon.SetCraftArt(forge, digits[count]);
            }
            else icon.SetCraftArt(bottles[age >= 16 ? 9 : Mathf.Min(8, age)], null);
        }
    }
}
