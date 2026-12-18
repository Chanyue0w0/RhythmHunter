using System;
using System.Collections.Generic;

namespace RhythmHunter.FightDemo
{
    internal enum CaveTile { Floor, Wall, Chest, Camp, Miner, Unknown, Guard, Boss }
    internal enum CaveEntry { None, Advantage, Ambush }

    // Indices run left to right, starting at the top. The border is presentation only.
    internal sealed class CaveGrid
    {
        public const int Start = 12;
        public int Position { get; private set; } = Start;
        public int Visits { get; private set; } = 1;
        public int Chests { get; private set; }
        public int Wins { get; private set; }
        public CaveEntry Entry { get; private set; }
        public bool IsBoss => this[Position] == CaveTile.Boss;
        public float Hp { get; private set; }
        public float MaxHp { get; private set; }
        public string Message { get; private set; } = "找到並擊敗哥布林王";
        readonly CaveTile[] tiles = new CaveTile[16];
        readonly bool[] seen = new bool[16];
        readonly int ambush;
        public CaveTile this[int i] => tiles[i];
        public bool Visited(int i) => seen[i];
        public static int Distance(int a,int b) => Math.Abs(a%4-b%4)+Math.Abs(a/4-b/4);
        public bool CanEnter(int i) => Entry == CaveEntry.None && i >= 0 && i < 16 &&
            Distance(Position,i) == 1 && tiles[i] != CaveTile.Wall;

        public CaveGrid(int seed,float hp)
        {
            Hp = MaxHp = hp;
            seen[Start] = true;
            var rng = new Random(seed);
            var bag = new List<int>();
            for (int i=0;i<16;i++) if (i!=Start) bag.Add(i);
            int Take()
            {
                int n = rng.Next(bag.Count);
                int tile = bag[n];
                bag.RemoveAt(n);
                return tile;
            }
            // Fallback layout also leaves both exits open and the boss optional until the end.
            for (int attempt=0; ;attempt++)
            {
                Array.Clear(tiles,0,16);
                if (attempt == 64)
                {
                    tiles[3] = CaveTile.Boss;
                    tiles[5] = tiles[10] = CaveTile.Wall;
                    break;
                }
                int boss = rng.Next(16);
                if (Distance(Start,boss)<4) continue;
                tiles[boss] = CaveTile.Boss;
                int wallA=rng.Next(16), wallB=rng.Next(16);
                if (wallA==wallB) continue;
                tiles[wallA] = tiles[wallB] = CaveTile.Wall;
                if (tiles[boss]!=CaveTile.Boss || tiles[Start]!=0 || tiles[8]!=0 || tiles[13]!=0) continue;
                var reached = new List<int>{Start};
                for (int n=0;n<reached.Count;n++)
                    for (int j=0;j<16;j++)
                        if (tiles[j]==0 && Distance(reached[n],j)==1 && !reached.Contains(j)) reached.Add(j);
                if (reached.Count==13) break;
            }
            bag.RemoveAll(i => tiles[i]!=CaveTile.Floor);
            int first = rng.Next(2)==0 ? 8 : 13;
            bag.Remove(first);
            tiles[first] = tiles[Take()] = CaveTile.Guard;
            if (rng.Next(2)==0) tiles[Take()] = CaveTile.Guard;
            tiles[Take()] = tiles[Take()] = CaveTile.Chest;
            tiles[Take()] = CaveTile.Camp;
            tiles[Take()] = CaveTile.Miner;
            ambush = Take();
            tiles[ambush] = tiles[Take()] = CaveTile.Unknown;
        }

        public void Move(int i)
        {
            if (!CanEnter(i)) return;
            Position = i;
            if (!seen[i]) Visits++;
            seen[i] = true;
            var tile = tiles[i];
            if (tile==CaveTile.Guard || tile==CaveTile.Boss || (tile==CaveTile.Unknown && i==ambush))
            {
                Entry = tile==CaveTile.Unknown ? CaveEntry.Ambush : CaveEntry.Advantage;
                return;
            }
            tiles[i] = CaveTile.Floor;
            switch (tile)
            {
                case CaveTile.Chest: Chests++; Message = "取得寶箱 × 1"; break;
                case CaveTile.Camp:
                    float before = Hp;
                    Hp = Math.Min(MaxHp,Hp+2);
                    Message = $"營火休息　HP +{Hp-before:0.#}";
                    break;
                case CaveTile.Miner:
                    bool warned = !seen[ambush];
                    if (warned) tiles[ambush] = CaveTile.Guard;
                    Message = warned ? "礦工指出了伏兵的位置！" : "礦工「伏兵都被你解決了！」";
                    break;
                case CaveTile.Unknown: Message = "只是落石聲，安全通過"; break;
                default: Message = "安全通過"; break;
            }
        }

        public void Win(float remaining,float maximum)
        {
            if (Entry==CaveEntry.None) return;
            Wins++;
            Hp = remaining;
            MaxHp = maximum;
            tiles[Position] = CaveTile.Floor;
            Entry = CaveEntry.None;
            Message = $"戰鬥勝利　剩餘 HP {Hp:0.#} / {MaxHp:0.#}";
        }
    }
}
