using System;
using UnityEngine;

namespace RhythmHunter.FightDemo
{
    public sealed class BarHubCatalog : ScriptableObject
    {
        [Serializable]
        public sealed class Hero
        {
            public FightCharacterDefinition prefab;
            public int guideIndex;
            public bool PreviewOnly => prefab && prefab.NormalAbilityType == FightCharacterDefinition.AbilityBehavior.Unavailable;
            [TextArea] public string introduction;
            public string frontPassive, middlePassive, backPassive;
            public Sprite[] idle;
            public Vector2 feet;
            public float scale;
            public bool flip;
            [Tooltip("勾選時將 Sprite 的 Pivot 對準腳底，否則使用圖片底邊。")]
            public bool pivotAtFeet;
            public string Passive(int slot) => slot == 0 ? frontPassive : slot == 1 ? middlePassive : backPassive;
        }

        public FightChapterDefinition[] chapters;
        [Tooltip("地圖專用 FMOD event:/ 路徑。留空時沿用洞穴一般戰鬥曲。")]
        public string mapMusicEventPath;
        public FightHeroGuide guide;
        public Hero[] heroes;
        [Tooltip("只在酒館出現的訪客，不會進入出戰名單。")]
        public Hero[] guests = Array.Empty<Hero>();
        public Material outline, shadow;
    }

    // A draft can have gaps. Only a complete, confirmed team survives scene changes.
    public sealed class BarParty
    {
        static FightCharacterDefinition[] confirmed;
        readonly BarHubCatalog.Hero[] members = new BarHubCatalog.Hero[3];
        public BarHubCatalog.Hero this[int slot] => members[slot];
        public bool Complete => Array.TrueForAll(members, h => h != null && h.prefab);
        public int Position(BarHubCatalog.Hero hero) => Array.IndexOf(members, hero);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => confirmed = null;

        public BarParty(BarHubCatalog catalog)
        {
            for (int i = 0; i < members.Length; i++)
                members[i] = confirmed == null ? catalog.heroes[i] :
                    Array.Find(catalog.heroes, h => h.prefab == confirmed[i]);
        }

        public void Set(int slot, BarHubCatalog.Hero hero)
        {
            int old = hero == null ? -1 : Position(hero);
            if (old >= 0) members[old] = members[slot];
            members[slot] = hero;
        }

        public bool Confirm()
        {
            if (!Complete) return false;
            confirmed = Array.ConvertAll(members, h => h.prefab);
            return true;
        }

        public static void ApplyTo(FightCharacterDefinition[] slots)
        {
            if (confirmed != null) Array.Copy(confirmed, slots, confirmed.Length);
        }
    }
}
