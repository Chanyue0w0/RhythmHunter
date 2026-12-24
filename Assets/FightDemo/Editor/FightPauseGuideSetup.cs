using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using RhythmHunter.FightDemo;

namespace RhythmHunter.FightDemoEditor
{
    [InitializeOnLoad]
    static class FightPauseGuideSetup
    {
        static int previewFrames;
        static FightPauseGuideSetup() => EditorApplication.update += Poll;
        static void Poll()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            if (File.Exists("Temp/PauseGuideSetup.request") && !EditorApplication.isPlayingOrWillChangePlaymode)
            {
                File.Delete("Temp/PauseGuideSetup.request");
                try { Configure(); File.WriteAllText("Temp/PauseGuideSetup.result", "PASS: Six portraits and character descriptions saved."); }
                catch (Exception e) { File.WriteAllText("Temp/PauseGuideSetup.result", "FAIL: " + e); }
            }
            if (!File.Exists("Temp/PauseGuidePreview.request")) return;
            if (!EditorApplication.isPlaying)
            { if (!EditorApplication.isPlayingOrWillChangePlaymode) EditorApplication.isPlaying = true; return; }
            try
            {
                var pause = UnityEngine.Object.FindFirstObjectByType<FightPauseController>();
                if (!pause || !pause.MenuReady) return;
                var fight = pause.GetComponent<FightCombatController>();
                if (fight.AwaitingBattleStart) { fight.TryBeginBattle(); return; }
                if (fight.BattleEntranceRunning || fight.WaveEntranceRunning || fight.WaveTransitionActive) return;
                pause.SetPaused(true);
                if (++previewFrames < 25) return;
                if (previewFrames == 25)
                {
                    var content = GameObject.Find("PauseContent");
                    if (!content || content.GetComponentsInChildren<Image>().Count(i => i.name == "Portrait" && i.sprite) != 6)
                        throw new Exception("Expected six visible portraits");
                    var badges = content.GetComponentsInChildren<Image>().Where(i => i.name == "Role Icon")
                        .OrderBy(i => i.transform.position.x).Select(i => i.sprite.name);
                    if (!badges.SequenceEqual(new[] { "Damage", "Tank", "Support", "Support", "Damage", "Tank" }))
                        throw new Exception("Hero guide role icons do not match the six characters");
                    ScreenCapture.CaptureScreenshot("Temp/Pause-hero-guide.png"); return;
                }
                if (previewFrames < 30) return;
                pause.SetPaused(false);
                File.WriteAllText("Temp/PauseGuidePreview.result", "PASS: Six portraits and role icons, pause/resume; screenshot saved.");
            }
            catch (Exception e) { File.WriteAllText("Temp/PauseGuidePreview.result", "FAIL: " + e); }
            File.Delete("Temp/PauseGuidePreview.request"); previewFrames = 0; EditorApplication.isPlaying = false;
        }
        static Sprite RoleIcon(string name)
        {
            string path = $"Assets/FightDemo/Arts/UI/PartyRoles/{name}.png";
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (!importer) throw new Exception("Missing role icon: " + path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.npotScale = TextureImporterNPOTScale.None;
            if (AssetDatabase.WriteImportSettingsIfDirty(path)) AssetDatabase.ImportAsset(path);
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        [MenuItem("Rhythm Hunter/Pause/Configure Hero Guide")]
        static void Configure()
        {
            const string folder = "Assets/FightDemo/Resources";
            if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets/FightDemo", "Resources");
            const string path = folder + "/FightHeroGuide.asset";
            var guide = AssetDatabase.LoadAssetAtPath<FightHeroGuide>(path);
            if (!guide) { guide = ScriptableObject.CreateInstance<FightHeroGuide>(); AssetDatabase.CreateAsset(guide, path); }
            string[] files = { "hero", "mage", "skelenton", "herbalist", "minotaur", "dwarf" };
            string[] names = { "艾力克斯", "瑞緹絲與路克", "死亡比利", "煉金術師", "牛頭人", "矮人工匠" };
            string[] jobs = { "戰士", "法師", "遊俠", "", "武僧", "" };
            var damage = (label: "輸出", icon: RoleIcon("Damage"), color: new Color32(255,158,111,255));
            var tank = (label: "坦克", icon: RoleIcon("Tank"), color: new Color32(127,206,255,255));
            var support = (label: "輔助", icon: RoleIcon("Support"), color: new Color32(136,241,178,255));
            var roles = new[] { damage, tank, support, support, damage, tank };
            string[] abilities = { "斬擊、連續充能斬擊", "格擋一次傷害\n黏液降低敵人攻擊", "瞄準射擊\n標記與追擊", "釀造每拍＋1，呼叫再＋1，滿 8 後取用回復 1 HP\n再等 8 拍精煉，回復 2 HP 並解除一項負面狀態", "尚未開放", "鍛造使前衛充能＋1，下次攻擊每層＋2\n滿 3 層再呼叫矮人，消耗全層施放聖錘" };
            guide.heroes = new FightHeroGuide.Entry[6];
            for (int i = 0; i < 6; i++)
            {
                string portraitPath = "Assets/FightDemo/Arts/全角色頭像/" + files[i] + ".PNG";
                var portrait = AssetDatabase.LoadAllAssetsAtPath(portraitPath).OfType<Sprite>().FirstOrDefault();
                if (!portrait) throw new Exception("Missing sprite: " + portraitPath);
                guide.heroes[i] = new FightHeroGuide.Entry
                {
                    portrait = portrait, characterName = names[i], profession = jobs[i], abilities = abilities[i],
                    role = roles[i].label, roleIcon = roles[i].icon, roleColor = roles[i].color
                };
            }
            EditorUtility.SetDirty(guide); AssetDatabase.SaveAssets();
        }
    }
}
