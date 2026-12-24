using System.Linq;
using UnityEditor;
using UnityEngine;

namespace RhythmHunter.FightDemo.Editor
{
    public static class BarHubSetup
    {
        const string Root = "Assets/FightDemo/";
        static T Load<T>(string path) where T : Object =>
            AssetDatabase.LoadAssetAtPath<T>(Root + path) ?? throw new System.Exception(path);

        [MenuItem("Rhythm Hunter/Bar/Refresh hub references")]
        public static void Build()
        {
            const string path = Root + "Resources/BarHubCatalog.asset";
            var catalog = AssetDatabase.LoadAssetAtPath<BarHubCatalog>(path);
            bool create = !catalog;
            if (create)
            {
                catalog = ScriptableObject.CreateInstance<BarHubCatalog>();
                catalog.heroes = new[] {
                    new BarHubCatalog.Hero { introduction = "艾力克斯揮舞長劍，跟著節拍接連斬擊。留意下一拍的時機，蓄力後再打出重擊。" },
                    new BarHubCatalog.Hero { introduction = "瑞緹絲和史萊姆路克是形影不離的搭檔。路克能替隊友擋下攻擊，還能用黏液削弱敵人。", feet = new Vector2(456,416), scale = .33f, flip = true },
                    new BarHubCatalog.Hero { introduction = "死亡比利擅長從遠處鎖定獵物。他隨節拍旋轉手槍充能，再發射能量彈追擊。", feet = new Vector2(1090,310), scale = .51f }
                };
            }
            catalog.chapters = new[] { Load<FightChapterDefinition>("Levels/Chapter01.asset"), Load<FightChapterDefinition>("Levels/Chapter02.asset") };
            catalog.guide = Load<FightHeroGuide>("Resources/FightHeroGuide.asset");
            catalog.outline = Load<Material>("Art2Prototype/BarWarriorOutline.mat");
            catalog.shadow = Load<Material>("Art2Prototype/Art2ContactShadow.mat");
            string[] names = { "LongSwordWarrior_Weapon", "Mage", "Skeleton" };
            string[] frames = { null, "2.mage/idle_lie/idle_lie_", "5.skelenton/idle/idle_" };
            for (int i = 0; i < names.Length; i++)
            {
                var hero = catalog.heroes[i];
                hero.guideIndex = i;
                hero.prefab = Load<GameObject>("Prefabs/ArtBattle/" + names[i] + ".prefab").GetComponentInChildren<FightCharacterDefinition>(true);
                if (!hero.prefab) throw new System.Exception(names[i]);
                if (i > 0) hero.idle = Enumerable.Range(1, 3).Select(n =>
                    AssetDatabase.LoadAllAssetsAtPath(Root + "Arts/角色/" + frames[i] + n + ".png").OfType<Sprite>().First()).ToArray();
            }
            AddCompanion(catalog, "Dwarf", "dwarf", new Vector2(700,375), .37f,
                "這位矮人正在吧檯旁歇腳，頭盔上的金角隨著節拍輕輕晃動。");
            AddCompanion(catalog, "Alchemist", "herbalist", new Vector2(210,445), .37f,
                "煉金術師盯著玻璃管裡的氣泡，輕聲數著拍子。\n「等到第四拍再加一滴，這次應該就不會冒煙了。」", flip: true);
            if (create) AssetDatabase.CreateAsset(catalog, path);
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssetIfDirty(catalog);
        }

        static void AddCompanion(BarHubCatalog catalog, string prefabName, string portraitName,
            Vector2 feet, float scale, string introduction, bool flip = false)
        {
            var prefab = Load<GameObject>("Prefabs/ArtBattle/" + prefabName + ".prefab");
            var definition = prefab.GetComponent<FightCharacterDefinition>();
            var guest = catalog.heroes.FirstOrDefault(h => h.prefab == definition);
            if (guest == null)
            {
                guest = catalog.guests.FirstOrDefault(h => h.prefab == definition) ??
                    new BarHubCatalog.Hero { feet = feet, scale = scale, flip = flip, introduction = introduction };
                catalog.heroes = catalog.heroes.Append(guest).ToArray();
            }
            catalog.guests = catalog.guests.Where(h => h.prefab != definition).ToArray();
            guest.prefab = definition;
            guest.pivotAtFeet = true;
            var portrait = Load<Sprite>("Arts/全角色頭像/" + portraitName + ".PNG");
            guest.guideIndex = System.Array.FindIndex(catalog.guide.heroes, h => h.portrait == portrait);
            if (guest.guideIndex < 0) throw new System.Exception($"Missing {portraitName} portrait in FightHeroGuide");
            guest.idle = prefab.GetComponentInChildren<FightCharacterCombatAnimator>(true).Frames.ToArray();
        }
    }
}
