using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using RhythmHunter.FightDemo;

namespace RhythmHunter.FightDemoEditor
{
    [InitializeOnLoad]
    static class FightLiquidEffectSetup
    {
        static FightLiquidEffectSetup() => EditorApplication.update += Poll;
        static void Poll()
        {
            if (!File.Exists("Temp/LiquidEffectSetup.request") || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            File.Delete("Temp/LiquidEffectSetup.request");
            try { Build(); File.WriteAllText("Temp/LiquidEffectSetup.result", "PASS: reusable liquid effect assets configured."); }
            catch(Exception e) { File.WriteAllText("Temp/LiquidEffectSetup.result", "FAIL: " + e); }
        }
        [MenuItem("Rhythm Hunter/VFX/Configure Liquid Retaliation")]
        static void Build()
        {
            const string folder = "Assets/FightDemo/Prefabs/2DMaterial/";
            const string texturePath = folder + "LiquidDroplet.png";
            const string prefabPath = "Assets/FightDemo/Resources/ShieldLiquidRetaliation.prefab";
            var texture = new Texture2D(32,32,TextureFormat.RGBA32,false);
            for(int y=0;y<32;y++) for(int x=0;x<32;x++)
            {
                float dx=(x-15.5f)/15f,dy=(y-15.5f)/15f;
                float d=Mathf.Sqrt(dx*dx+dy*dy);
                float a=Mathf.Clamp01((1-d)*10);
                float body=Mathf.Lerp(.64f,1,Mathf.Clamp01(1-d));
                float shine=Mathf.Clamp01(1-Vector2.Distance(new Vector2(dx,dy),new Vector2(-.25f,.3f))/.28f);
                float v=Mathf.Lerp(body,1,shine);
                texture.SetPixel(x,y,new Color(v,v,v,a));
            }
            texture.Apply(); File.WriteAllBytes(texturePath,texture.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(texturePath);
            var importer=(TextureImporter)AssetImporter.GetAtPath(texturePath);
            importer.alphaIsTransparency=true; importer.wrapMode=TextureWrapMode.Clamp; importer.filterMode=FilterMode.Point;
            importer.mipmapEnabled=false; importer.textureCompression=TextureImporterCompression.Uncompressed; importer.SaveAndReimport();
            Material CreateMaterial(string path, Texture textureAsset)
            {
                var material=AssetDatabase.LoadAssetAtPath<Material>(path);
                if(!material) { material=new Material(Shader.Find("Sprites/Default")); AssetDatabase.CreateAsset(material,path); }
                material.mainTexture=textureAsset; EditorUtility.SetDirty(material); return material;
            }
            var droplet=CreateMaterial(folder+"LiquidDroplet.mat",AssetDatabase.LoadAssetAtPath<Texture>(texturePath));
            var ribbon=CreateMaterial(folder+"LiquidRibbon.mat",null);
            var root=new GameObject("ShieldLiquidRetaliation");
            try
            {
                var effect=root.AddComponent<FightLiquidRetaliation>();
                var data=new SerializedObject(effect);
                data.FindProperty("ribbonMaterial").objectReferenceValue=ribbon;
                data.FindProperty("dropletMaterial").objectReferenceValue=droplet;
                data.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root,prefabPath);
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
            AssetDatabase.SaveAssets();
        }
    }
}
