using System.Collections.Generic;
using UnityEngine;

namespace RhythmHunter.FightDemo
{
    // One point-filtered texture per motif, shared by tiles and preview.
    internal sealed class CavePixels
    {
        readonly Dictionary<char,Texture2D> textures = new();
        static readonly Dictionary<char,string> art = new()
        {
            ['P'] = @"....k..k........
..koykkork......
..kyoorrrrk...bk
..koyrrorrrkklyb
.koroyrrork.klsk
..kfkffkkfkbczbk
..kwdwfdwfkzyk..
..kfwfwwfkerk...
.krekkkkkerrk...
.krkquuuukerrk..
krkwkuuuukwkrrk.
kekkqqqqqkkerrrk
.kekqqkqqkkeeeek
..kbfk.kfbk.kkk.
...kkk.kkk......",
            ['G'] = @"..............
..k........k..
..knkkkkkkknk.
..kngggggggnk.
..khggggggghk.
...khgkggkngk.
...khgrggrggk.
...khgwggwghk.
..kgkkkkkkgk..
.kngkhgggnkgk.
.khkkhggghkkk.
..kkkeeeek....
...kgkkkgk....
..khgk.kgnk...
...kk...kk....",
            ['B'] = @".......y........
....y..yb..y....
...kbybyybybk...
..kngyyyyyygnk..
...khgggggghk...
..rekgkrgkrgker.
.krwwkwgggwkwwrk
.kghhgkkkkghhgk.
kngkhgggggggkgnk
khkkggggggngkkhk
.bkrhgggggghrkb.
kskekbbyybbkeksk
klikekggggkekilk
lsiskkgkkgkksisl
.kllkkwkkwkkllk.
..kk........kk..",
            ['T'] = @"....kkkkkk....
..kkyyyyyykk..
.kbybrroorbyk.
.kyybrrrrbyyk.
.kyybeeeebyyk.
.kbbyyyyyybbk.
.kkkkywwykkkk.
.kbybykkybybk.
.kbyryyyyrybk.
.kbyreeeerybk.
.kkbyyyyyybkk.
...kkkkkkkk...",
            ['F'] = @".......k.....
......kok....
....k.krk....
...kokrykk...
...koryoykk..
..kroyywyork.
..kroywwwyrk.
...kroyyyok..
.kbbkrrrokbbk
.kabbbkbbbbak
..kkabbbaakk.
.kbbbaakbbbk.
..kkk...kkk..",
            ['Q'] = @"...kkkkkk...
..kvwwwwvk..
.kvwwvvvvvk.
.kvvukkkuvk.
.kuuk..kvvk.
..kk..kvvuk.
.....kvvuk..
....kvvuk...
....kuuk....
.....kk.....
....kvwk....
....kuvk....
.....kk.....",
            ['N'] = @".....kkkk.....
....kmtmtk....
...kmtkyktk...
..kmtkywyktk..
.kkmmttyttmkk.
.kttttttttttk.
..kfkkffkkfk..
..kfdwffwdfk..
..kkaawwaakk..
.ktkaabbaaktk.
.kfktkaaktkfk.
..kktbyybtkk..
...kddkkddk...
...kkk..kkk...",
            ['.'] = @"..sss..
.sllls.
..sss.."
        };
        const string Keys = "kdwroyslabghvumtefnquczi";
        static readonly int[] Palette = {0x0a0c15,0x33212a,0xffefcb,0xe95636,0xff9239,0xffce66,
            0x7e94a3,0xcddae0,0x6c4231,0xb6743d,0x34ad56,0x177354,0xbd99ea,0x6c5399,0x76bfb4,0x336566,0xa12a28,
            0xf1b88c,0x64d64b,0x37343a,0x695e53,0x00d0fe,0x15336f,0x414665};
        public static Color32 ColorOf(int c) => new((byte)(c>>16),(byte)(c>>8),(byte)c,255);

        public Texture2D Get(char key)
        {
            if (textures.TryGetValue(key,out var tex)) return tex;
            const int size = 32;
            var data = new Color32[size*size];
            void Box(int x,int y,int w,int h,int rgb)
            {
                for (int j=y;j<y+h;j++)
                    for (int i=x;i<x+w;i++)
                        if (i>=0 && i<size && j>=0 && j<size) data[(31-j)*size+i]=ColorOf(rgb);
            }
            if (art.TryGetValue(key,out string source))
            {
                var lines = source.Replace("\r","").Split('\n');
                int width = 0;
                foreach (string line in lines) width=Mathf.Max(width,line.Length);
                for (int y=0;y<lines.Length;y++)
                    for (int x=0;x<lines[y].Length;x++)
                    {
                        int index=Keys.IndexOf(lines[y][x]);
                        if (index>=0) Box(16-width+x*2,16-lines.Length+y*2,2,2,Palette[index]);
                    }
            }
            else if (key=='*')
            {
                foreach (int x in new[]{0,25})
                    foreach (int y in new[]{0,25})
                    {
                        Box(x,y==0 ? 0 : 31,7,1,0xffcd71);
                        Box(x==0 ? 0 : 31,y,1,7,0xffcd71);
                    }
            }
            else
            {
                var random = new System.Random(key);
                if (key>='a' && key<='d')
                {
                    Box(1,1,30,30,0x14252a);
                    Box(1,1,30,28,0x293d3d);
                    Box(2,1,28,1,0x405553);
                    for (int n=0;n<10;n++)
                        Box(random.Next(2,24),random.Next(3,28),random.Next(2,7),1,n%2==0 ? 0x324847 : 0x233737);
                }
                else
                {
                    Box(0,0,32,32,0x091622);
                    for (int row=0;row<3;row++)
                        for (int col=-1;col<3;col++)
                        {
                            int x=col*16+(row%2)*8+random.Next(-2,3), y=row*11+random.Next(-2,2);
                            Box(x,y+3,15,8,0x11263a);
                            Box(x+2,y+1,11,7,0x193849);
                            Box(x+4,y,7,2,0x26556a);
                            Box(x+1,y+3,3,3,0x20465c);
                            Box(x+3,y+1,2,2,0x357191);
                            Box(x+11,y+5,3,3,0x102338);
                        }
                }
            }
            tex=new Texture2D(size,size,TextureFormat.RGBA32,false){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
            tex.SetPixels32(data);
            tex.Apply(false,true);
            textures.Add(key,tex);
            return tex;
        }
        public void Dispose()
        {
            foreach (var tex in textures.Values) Object.Destroy(tex);
        }
    }
}
