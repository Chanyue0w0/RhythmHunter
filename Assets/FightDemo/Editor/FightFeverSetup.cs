using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using RhythmHunter.FightDemo;

namespace RhythmHunter.FightDemoEditor
{
    [InitializeOnLoad]
    static class FightFeverSetup
    {
        static FightFeverSetup() => EditorApplication.update += Poll;
        static void Poll()
        {
            if (File.Exists("Temp/FeverRhythm.request") && !EditorApplication.isCompiling && !EditorApplication.isUpdating)
            {
                File.Delete("Temp/FeverRhythm.request");
                try { ValidateCharge(); File.WriteAllText("Temp/FeverRhythm.result", "PASS: timed hits, duplicate/off-beat rejection, no decay, subdivisions, deadline and reset."); }
                catch (Exception e) { File.WriteAllText("Temp/FeverRhythm.result", "FAIL: " + e); }
            }
            if (File.Exists("Temp/FeverTuning.request") && !EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling && !EditorApplication.isUpdating)
            {
                File.Delete("Temp/FeverTuning.request");
                try
                {
                    ValidateCharge();
                    var scene = UnityEngine.SceneManagement.SceneManager.GetSceneByPath("Assets/FightDemo/Scenes/Art2_FightScene.unity");
                    if (!scene.isLoaded) throw new Exception("Open Art2_FightScene first.");
                    var fever = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<FightFeverController>(true)).Single();
                    var data = new SerializedObject(fever);
                    var charge = data.FindProperty("charge");
                    charge.FindPropertyRelative("requiredHits").intValue = 16;
                    charge.FindPropertyRelative("limitBeats").floatValue = 16;
                    data.ApplyModifiedProperties();
                    EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
                    File.WriteAllText("Temp/FeverTuning.result", "PASS: 16-beat challenge and charge tuning saved; charge checks passed.");
                }
                catch (Exception e) { File.WriteAllText("Temp/FeverTuning.result", "FAIL: " + e); }
                return;
            }
            if (File.Exists("Temp/FeverRefresh.request") && !EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling && !EditorApplication.isUpdating)
            {
                File.Delete("Temp/FeverRefresh.request"); AssetDatabase.Refresh(); return;
            }
            if (!File.Exists("Temp/FeverSetup.request") || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            File.Delete("Temp/FeverSetup.request");
            try { Configure(); File.WriteAllText("Temp/FeverSetup.result", "PASS: charge checks; Fever tutorial selected, full opening mana, camera and VFX wired; scene saved."); }
            catch (Exception e) { File.WriteAllText("Temp/FeverSetup.result", "FAIL: " + e); }
        }
        [MenuItem("Rhythm Hunter/Fever/Configure Tutorial and Validate")]
        public static void Configure()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            ValidateCharge();
            var scene = UnityEngine.SceneManagement.SceneManager.GetSceneByPath("Assets/FightDemo/Scenes/Art2_FightScene.unity");
            if (!scene.isLoaded) throw new Exception("Open Art2_FightScene first.");
            var fight = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<FightCombatController>(true)).Single();
            var stage = AssetDatabase.LoadAssetAtPath<FightStageDefinition>("Assets/FightDemo/Levels/Chapter01_Stage05_Tutorial.asset");
            var stageData = new SerializedObject(stage);
            stageData.FindProperty("teachesFever").boolValue = true;
            stageData.FindProperty("includeInProgression").boolValue = true;
            stageData.FindProperty("displayName").stringValue = "Chapter 1 - Stage 5 - Fever";
            stageData.FindProperty("waves").GetArrayElementAtIndex(0).FindPropertyRelative("front").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<FightCharacterDefinition>("Assets/FightDemo/Prefabs/ArtBattle/TrainingDummy.prefab");
            stageData.ApplyModifiedProperties();
            var planner = fight.GetComponent<FightLevelPlanner>(); var plan = new SerializedObject(planner);
            plan.FindProperty("chapter").objectReferenceValue = AssetDatabase.LoadAssetAtPath<FightChapterDefinition>("Assets/FightDemo/Levels/Chapter01.asset");
            plan.FindProperty("stageIndex").intValue = 4; plan.ApplyModifiedProperties();
            var data = new SerializedObject(fight); data.FindProperty("suspendFeverActivation").boolValue = false; data.ApplyModifiedProperties();
            var fever = fight.GetComponent<FightFeverController>() ?? Undo.AddComponent<FightFeverController>(fight.gameObject);
            var feverData = new SerializedObject(fever);
            feverData.FindProperty("chargeEffectPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/FightDemo/Prefabs/VFX/GemEnergyChargeEffect.prefab");
            feverData.FindProperty("battleCamera").objectReferenceValue = data.FindProperty("damageNumberCamera").objectReferenceValue;
            feverData.ApplyModifiedProperties();
            if (!fight.GetComponent<FightGamepadRumble>()) Undo.AddComponent<FightGamepadRumble>(fight.gameObject);
            if (!stage.Validate(out string error)) throw new Exception(error);
            AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
        }
        public static void ValidateCharge()
        {
            var c = new FightFeverCharge();
            c.Reset(); Check(!c.Press() && c.Progress == 0, "Off-beat must not add progress");
            c.Advance(1); Check(c.Press(), "Main beat must count");
            float before = c.Progress;
            Check(!c.Press() && c.Progress == before, "Duplicate must not count");
            c.Advance(.5); Check(!c.Press() && c.Progress == before, "Miss must not drain progress");
            c.Reset(); int accepted = 0;
            while (!c.Won && !c.Expired)
            {
                var note = c.Notes.FirstOrDefault(n => !n.Hit && n.Beat >= c.Elapsed);
                Check(note != null, "Enough notes must fit in 16 beats");
                c.Advance(note.Beat - c.Elapsed);
                Check(c.Press(), "Displayed beat must count"); accepted++;
                if (accepted == 6) Check(c.Notes.Any(n => Math.Abs(n.Beat - 8.5) < .001), "Half-beat upgrade missing");
            }
            Check(c.Won && accepted == 16 && c.Elapsed < 16, "16 timed hits must win");
            Check(c.Notes.Zip(c.Notes.Skip(1), (a,b) => b.Beat-a.Beat).Any(d => Math.Abs(d-.25)<.001), "Quarter-beat upgrade missing");
            Check(c.Notes.Zip(c.Notes.Skip(1), (a,b) => b.Beat-a.Beat).All(d => d >= .25-.001), "Density must not exceed quarter beats");
            c.Reset(); c.Advance(1.15); Check(c.Press(), "Relaxed main-beat window must accept a late hit");
            c.Reset(); int attempts = 0;
            while (!c.Won && !c.Expired)
            {
                var note = c.Notes.FirstOrDefault(n => !n.Hit && n.Beat > c.Elapsed);
                Check(note != null, "Missing notes for imperfect play");
                c.Advance(note.Beat - c.Elapsed);
                if (++attempts % 5 != 0) Check(c.Press(), "Expected timed hit");
                c.Advance(.001);
            }
            Check(c.Won && c.Elapsed < 16, "Missing one in five notes should still allow success");
            c.Reset(); c.Advance(16); Check(c.Expired && !c.Press(), "Deadline rejects input");
            c.Reset(); Check(c.Progress == 0 && c.Hits == 0 && !c.Expired, "Retry reset");
        }
        static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
    }
}
