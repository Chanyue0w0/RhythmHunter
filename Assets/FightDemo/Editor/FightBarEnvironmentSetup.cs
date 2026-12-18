using System;
using System.Collections.Generic;
using RhythmHunter.FightDemo;
using RhythmHunter.FightDemo.Art2;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace RhythmHunter.FightDemoEditor
{
    internal static class FightBarEnvironmentSetup
    {
        const string Source = "Assets/FightDemo/Arts/場景/Pixel/Bar/";
        const string Art = "Assets/FightDemo/Art2Prototype/";
        internal const string Prefab = "Assets/FightDemo/Prefabs/ArtBattle/BarEnvironment_2_5D.prefab";
        const float Width = 1280, Height = 720, Horizon = 476 / Height;
        static readonly Plane Floor = new Plane(Vector3.up, Vector3.zero);

        static Vector3 Project(Camera camera, Plane plane, float u, float v)
        {
            var ray = camera.ViewportPointToRay(new Vector3(u, v));
            if (!plane.Raycast(ray, out float distance)) throw new InvalidOperationException("Invalid Bar projection");
            return ray.GetPoint(distance);
        }

        // The wood floor meets the vertical back wall at preview row 244.
        static Mesh Room(Camera view)
        {
            var wall = new Plane(Vector3.back, Project(view, Floor, .5f, Horizon));
            const int rows = 90, columns = 8;
            var vertices = new Vector3[(rows + 1) * (columns + 1)];
            var uv = new Vector2[vertices.Length];
            var indices = new List<int>();
            for (int y = 0; y <= rows; y++)
            for (int x = 0; x <= columns; x++)
            {
                float u = (float)x / columns;
                float v = y <= 60 ? Horizon * y / 60 : Horizon + (1 - Horizon) * (y - 60) / 30;
                int i = y * (columns + 1) + x;
                vertices[i] = Project(view, y <= 60 ? Floor : wall, u, v);
                uv[i] = new Vector2(u, v);
                if (x == columns || y == rows) continue;
                int next = i + columns + 1;
                indices.AddRange(new[] { i, next, i + 1, i + 1, next, next + 1 });
            }
            const string path = Art + "BarRoom.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (!mesh) { mesh = new Mesh(); AssetDatabase.CreateAsset(mesh, path); }
            mesh.Clear();
            mesh.vertices = vertices;
            mesh.uv = uv;
            mesh.triangles = indices.ToArray();
            mesh.RecalculateNormals();
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        static Sprite SpriteFor(string name)
        {
            string path = Source + name + ".png";
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.npotScale = TextureImporterNPOTScale.None;
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);
            if (AssetDatabase.WriteImportSettingsIfDirty(path)) AssetDatabase.ImportAsset(path);
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        [MenuItem("Tools/Fight Demo/Rebuild Bar Environment Prefab")]
        internal static void Build()
        {
            var rig = Object.FindFirstObjectByType<Art2CameraController>();
            var source = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "BarScene"
                ? Camera.main : rig ? rig.GetComponent<Camera>() : null;
            if (!source || Application.isPlaying) throw new InvalidOperationException("Open BarScene or Art2_FightScene in Edit Mode");
            var root = new GameObject("BarEnvironment_2_5D");
            var view = new GameObject("Bar Projection").AddComponent<Camera>();
            try
            {
                view.CopyFrom(source);
                view.transform.SetPositionAndRotation(source.transform.position, source.transform.rotation);
                view.aspect = Width / Height;
                Assemble(root, view);
                if (!PrefabUtility.SaveAsPrefabAsset(root, Prefab)) throw new InvalidOperationException(Prefab);
                AssetDatabase.SaveAssets();
            }
            finally
            {
                Object.DestroyImmediate(root);
                Object.DestroyImmediate(view.gameObject);
            }
        }

        // Use the existing additive halo shader without adding lights that affect the fighters.
        static void Glow(Transform parent, string name, Vector2 offset, Vector2 size, Color tint)
        {
            string path = Art + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = new Material(Shader.Find("RhythmHunter/Art2/TorchHalo"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetColor("_HaloColor", tint);
            EditorUtility.SetDirty(material);
            var halo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(halo.GetComponent<Collider>());
            halo.name = name + "_" + parent.name;
            halo.transform.SetParent(parent, false);
            float units = 1f / (.8f * parent.GetComponent<SpriteRenderer>().sprite.pixelsPerUnit);
            halo.transform.localPosition = new Vector3(offset.x, offset.y, -1) * units;
            halo.transform.localScale = new Vector3(size.x, size.y, 1) * units;
            var renderer = halo.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.sortingOrder = -40;
        }

        static void Assemble(GameObject root, Camera view)
        {
            Transform Group(string name)
            {
                var child = new GameObject(name).transform;
                child.SetParent(root.transform, false);
                return child;
            }
            var room = Group("BarGround_XZ");
            room.gameObject.AddComponent<MeshFilter>().sharedMesh = Room(view);
            const string path = Art + "BarGround.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = new Material(Shader.Find("RhythmHunter/Bar/RoomLit"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = Shader.Find("RhythmHunter/Bar/RoomLit");
            material.SetTexture("_BaseMap", SpriteFor("background").texture);
            EditorUtility.SetDirty(material);
            var surface = room.gameObject.AddComponent<MeshRenderer>();
            surface.sharedMaterial = material;
            surface.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            surface.receiveShadows = true;
            const string cardsPath = Art + "BarSpriteCard.mat";
            var cards = AssetDatabase.LoadAssetAtPath<Material>(cardsPath);
            if (!cards)
            {
                cards = new Material(AssetDatabase.LoadAssetAtPath<Material>(Art + "ForestSpriteCard.mat"));
                cards.SetColor("_AmbientTint", new Color(.93f,.94f,1));
                cards.SetFloat("_AmbientStrength", .39f);
                cards.SetFloat("_LightInfluence", .67f);
                cards.SetFloat("_DiffuseFloor", .48f);
                AssetDatabase.CreateAsset(cards, cardsPath);
            }
            var contactMaterial = AssetDatabase.LoadAssetAtPath<Material>(Art + "Art2ContactShadow.mat");
            var contacts = Group("Furniture Shadows");
            var lights = Group("Wall Lights");
            var motion = new SerializedObject(root.AddComponent<SceneBeatMotionManager>());
            motion.FindProperty("pauseHeavyProps").boolValue = true;
            var targets = motion.FindProperty("targets");
            var backWall = new Plane(Vector3.back, Project(view, Floor, .5f, Horizon));
            int order = -100;
            // Coordinates are top-left in the 1280x720 reference. Props use 5px per texel vs 4px in the room.
            void Place(Transform group, string name, int x, int y, float lift = 0, string suffix = "", bool heavy = false)
            {
                var sprite = SpriteFor(name);
                var item = new GameObject(name + suffix).transform;
                item.SetParent(group, false);
                var renderer = item.gameObject.AddComponent<SpriteRenderer>();
                renderer.sprite = sprite;
                renderer.sharedMaterial = cards;
                renderer.sortingOrder = order++;
                float bottom = 1 - (y + sprite.rect.height * .8f) / Height;
                // Camera-facing cards must clear both the wall at the top and the floor at the foot.
                float top = 1 - (y - lift) / Height;
                float floorDepth = view.WorldToViewportPoint(Project(view, Floor, .5f, Mathf.Min(bottom, Horizon))).z;
                float wallDepth = view.WorldToViewportPoint(Project(view, backWall, .5f, Mathf.Max(top, Horizon))).z;
                float depth = Mathf.Min(floorDepth, wallDepth) - .22f;
                item.position = view.ViewportToWorldPoint(new Vector3((x + sprite.pivot.x * .8f) / Width,
                    bottom + sprite.pivot.y * .8f / Height, depth));
                item.rotation = view.transform.rotation;
                float unit = 2 * depth * Mathf.Tan(view.fieldOfView * Mathf.Deg2Rad / 2) / Height;
                item.localScale = Vector3.one * (.8f * unit * sprite.pixelsPerUnit);
                if (name == "table" || name == "stool" || name.StartsWith("chair_"))
                {
                    renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.TwoSided;
                    var shadow = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    Object.DestroyImmediate(shadow.GetComponent<Collider>());
                    shadow.name = item.name + "_Contact";
                    shadow.transform.SetParent(contacts, false);
                    shadow.transform.position = Project(view, Floor, (x + sprite.rect.width * .4f) / Width,
                        bottom + 6 / Height) + Vector3.up * .025f;
                    shadow.transform.rotation = Quaternion.Euler(90, 0, 0);
                    shadow.transform.localScale = new Vector3(sprite.rect.width * unit, 1, 1);
                    var contact = shadow.GetComponent<MeshRenderer>();
                    contact.sharedMaterial = contactMaterial;
                    contact.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    contact.receiveShadows = false;
                }
                if (name == "lamp")
                {
                    Glow(item, "BarAmber", new Vector2(0, -10), new Vector2(84, 92), new Color(1, .65f, .28f, .065f));
                    var bulb = new GameObject("LampLight" + suffix).AddComponent<Light>();
                    bulb.transform.SetParent(lights, false);
                    var lightPlane = new Plane(Vector3.back, Project(view, Floor, .5f, Horizon) + Vector3.back * 1.25f);
                    bulb.transform.position = Project(view, lightPlane, (x + 16) / Width, 1 - (y + 40) / Height);
                    bulb.type = LightType.Point;
                    bulb.color = new Color(1, .72f, .39f);
                    bulb.range = 5.8f;
                    bulb.intensity = 5;
                    bulb.shadows = LightShadows.None;
                }
                if (name == "tube")
                    Glow(item, "BarTeal", new Vector2(12, 0), new Vector2(124, 240), new Color(.28f, 1, .85f, .13f));
                if (name == "tripod")
                    Glow(item, "BarEmber", new Vector2(0, -3), new Vector2(68, 58), new Color(1, .38f, .16f, .38f));
                if (lift <= 0) return;
                int index = targets.arraySize++;
                var entry = targets.GetArrayElementAtIndex(index);
                entry.FindPropertyRelative("enabled").boolValue = true;
                entry.FindPropertyRelative("heavyProp").boolValue = heavy;
                entry.FindPropertyRelative("target").objectReferenceValue = item;
                entry.FindPropertyRelative("directionSpace").intValue = (int)Space.Self;
                entry.FindPropertyRelative("direction").vector3Value = heavy ? Vector3.right : Vector3.up;
                entry.FindPropertyRelative("amplitude").floatValue = unit * lift;
                entry.FindPropertyRelative("durationInBeats").floatValue = heavy ? .35f : .55f;
                entry.FindPropertyRelative("oscillations").intValue = heavy ? 2 : 1;
                entry.FindPropertyRelative("positiveOnly").boolValue = !heavy;
                entry.FindPropertyRelative("swingDegrees").floatValue = heavy ? 45f : 0f;
            }

            void HeavyProp(Transform group, string name, int x, int y, string suffix = "")
                => Place(group, name, x, y, 2, suffix, heavy: true);

            var wall = Group("Doors and Machinery");
            Place(wall, "rug", 1072, 376);
            Place(wall, "right_door", 1156, 152);
            Place(wall, "back_door", 844, 88);
            HeavyProp(wall, "controlpanel", 960, 16);
            Place(wall, "valve_gear", 20, 248);
            Place(wall, "gear_pipe", 664, 20);
            Place(wall, "gear_1", 696, 56);
            Place(wall, "gear_2", 672, 96);
            var gears = new SerializedObject(root.AddComponent<BarGearMotion>());
            gears.FindProperty("upperRight").objectReferenceValue = wall.Find("gear_1");
            gears.FindProperty("lowerLeft").objectReferenceValue = wall.Find("gear_2");
            gears.ApplyModifiedPropertiesWithoutUndo();
            Place(wall, "lamp", 208, 68, 4, "_L");
            Place(wall, "lamp", 772, 60, 4, "_R");
            HeavyProp(wall, "barrel_3", 148, 172);

            var shelf = Group("Bottle Shelf");
            Place(shelf, "shelf", 272, 20);
            Place(shelf, "shelf_bottle_1_1", 292, 52);
            Place(shelf, "shelf_bottle_1_2", 312, 52);
            Place(shelf, "shelf_bottle_1_3", 328, 60);
            Place(shelf, "shelf_bottle_1_4", 344, 56);
            Place(shelf, "shelf_bottle_1_5", 372, 56);
            Place(shelf, "shelf_bottle_1_6", 404, 56);
            Place(shelf, "shelf_bottle_2_1", 292, 100);
            Place(shelf, "shelf_bottle_2_2", 320, 100);
            Place(shelf, "shelf_bottle_2_3", 348, 104);
            Place(shelf, "shelf_bottle_2_4", 376, 100);
            Place(shelf, "shelf_bottle_2_5", 400, 100);
            for (int i = 0; i < 3; i++) Place(shelf, "shelf_cask", 284 + 48 * i, 148, 0, "_" + i);

            var lab = Group("Alchemy");
            Place(lab, "lab table", 528, 172);
            Place(lab, "boiler", 456, 148);
            Place(lab, "tube", 576, 52);
            Place(lab, "tripod", 536, 160);
            Place(lab, "flask_1", 464, 96, 5);
            Place(lab, "flask_2", 536, 108, 5);
            var bar = Group("Counter");
            Place(bar, "counter", 232, 180);
            Place(bar, "bar_bottle_1", 656, 176, 7);
            Place(bar, "bar_bottle_2", 612, 232, 6);
            Place(bar, "bar_bottle_3", 576, 228, 9);
            Place(bar, "bar_bottle_4", 300, 240, 6);
            Place(bar, "bar_bottle_5", 272, 240, 8);
            HeavyProp(bar, "stool", 256, 320, "_L");
            HeavyProp(bar, "stool", 432, 320, "_M");
            HeavyProp(bar, "stool", 592, 320, "_R");

            void Seating(string side, int x, int y)
            {
                var group = Group("Seating " + side);
                HeavyProp(group, "chair_left", x + 20, y - 20, "_" + side);
                HeavyProp(group, "table", x + 84, y, "_" + side);
                HeavyProp(group, "chair_right", x + 220, y - 20, "_" + side);
            }
            Seating("Far", 644, 396);
            Seating("Near", 224, 484);
            var supplies = Group("Storage");
            HeavyProp(supplies, "barrel_2", 176, 200);
            HeavyProp(supplies, "wooden box", 104, 236);
            HeavyProp(supplies, "tv", 128, 196);
            HeavyProp(supplies, "barrel_1", 84, 256);
            motion.ApplyModifiedPropertiesWithoutUndo();
            var pipes = Group("Alchemy Pipes");
            Place(pipes, "pipe_1", 464, 16);
            Place(pipes, "pipe_2", 484, 0);
            Place(pipes, "pipe_3", 556, 0);
            var sun = Group("BarSun_AdjustMe").gameObject.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1, .93f, .84f);
            sun.intensity = .89f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = .62f;
            sun.transform.rotation = Quaternion.Euler(53, -52, 0);
            ConfigureAtmosphere(root);
        }

        internal static void ConfigureAtmosphere(GameObject root)
        {
            if (!root.TryGetComponent<BarAtmosphere>(out var effects))
                effects = root.AddComponent<BarAtmosphere>();
            var data = new SerializedObject(effects);
            var lamps = data.FindProperty("lamps");
            var halos = data.FindProperty("halos");
            lamps.arraySize = halos.arraySize = 2;
            for (int i = 0; i < 2; i++)
            {
                string side = i == 0 ? "_L" : "_R";
                lamps.GetArrayElementAtIndex(i).objectReferenceValue =
                    root.transform.Find("Wall Lights/LampLight" + side).GetComponent<Light>();
                halos.GetArrayElementAtIndex(i).objectReferenceValue =
                    root.transform.Find("Doors and Machinery/lamp" + side + "/BarAmber_lamp" + side).GetComponent<MeshRenderer>();
            }
            data.FindProperty("pixelShader").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Shader>(Art + "SpriteCardUnlit.shader");
            data.FindProperty("tube").objectReferenceValue = root.transform.Find("Alchemy/tube");
            data.FindProperty("amberFlask").objectReferenceValue = root.transform.Find("Alchemy/flask_1");
            data.FindProperty("mintFlask").objectReferenceValue = root.transform.Find("Alchemy/flask_2");
            data.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
