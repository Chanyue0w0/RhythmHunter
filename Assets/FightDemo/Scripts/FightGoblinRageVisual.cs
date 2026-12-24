using UnityEngine;

namespace RhythmHunter.FightDemo
{
    // Anchor layers in the active frame, so sprite pivots, recoil and flips stay intact.
    [DefaultExecutionOrder(221)]
    public sealed class FightGoblinRageVisual : MonoBehaviour
    {
        const int Steps = 8;
        const int Width = 32;
        const int Height = 20;
        readonly Sprite[] glare = new Sprite[Steps];
        Sprite[] profileGlare;
        Texture2D atlas;
        readonly Sprite[] steam = new Sprite[Steps];
        Material outlineMaterial;
        MaterialPropertyBlock hit;
        static readonly int OffsetX = Shader.PropertyToID("_HitOffsetX");
        static readonly int OffsetZ = Shader.PropertyToID("_HitOffsetZ");
        SpriteRenderer body, eyes, anger, outline;
        FightCombatController combat;
        Sprite lastFrame;
        Vector3 face;
        string characterId;
        bool faceVisible, profile;
        float phase;

        FightUnitSlot owner;
        internal static FightGoblinRageVisual Create(FightUnitSlot slot, FightCombatController fight)
        {
            var target = slot.CombatAnimator.TargetRenderer;
            var root = new GameObject(slot.CharacterDefinition.CharacterId + " Rage");
            root.transform.SetParent(target.transform, false);
            var visual = root.AddComponent<FightGoblinRageVisual>();
            visual.hit = new MaterialPropertyBlock();
            visual.owner = slot;
            visual.body = target;
            visual.characterId = slot.CharacterDefinition.CharacterId;
            visual.combat = fight;
            visual.anger = visual.Layer("Anger and steam");
            visual.outline = visual.Layer("Red outline");
            var shader = Resources.Load<Shader>("GoblinRageOutline");
            if (shader)
            {
                visual.outlineMaterial = new Material(shader);
                visual.outline.sharedMaterial = visual.outlineMaterial;
            }
            visual.eyes = visual.Layer("Glare");
            visual.BuildSprites();
            visual.Refresh();
            return visual;
        }

        SpriteRenderer Layer(string label)
        {
            var child = new GameObject(label);
            child.layer = body.gameObject.layer;
            child.transform.SetParent(transform, false);
            var renderer = child.AddComponent<SpriteRenderer>();
            renderer.enabled = false;
            return renderer;
        }

        void LateUpdate() => Refresh();

        void Refresh()
        {
            if (!body || !body.enabled || !body.sprite || !combat || (!combat.PressurePhaseActive && !combat.DrumRageOn(owner)))
            {
                eyes.enabled = anger.enabled = outline.enabled = false;
                return;
            }
            if (!combat.IsPaused && !combat.TimingCalibrationActive && !combat.EnemyActionsPaused &&
                combat.BeatClock && combat.BeatClock.TryGetBeatPhase(out float current)) phase = current;

            var frame = body.sprite;
            if (frame != lastFrame)
            {
                lastFrame = frame;
                face = Face(characterId, frame.name);
                profile = characterId == "Goblin_King" && (frame.name is "Heavy Strike_5" or "Heavy Strike_6");
                faceVisible = face.x > 0 && !(characterId == "Goblin_Normal" && frame.name == "attack_3");
            }

            var pos = new Vector2(face.x, frame.rect.height - face.y) - frame.pivot;
            if (body.flipX) pos.x = -pos.x;
            if (body.flipY) pos.y = -pos.y;
            // The hit flash shader moves the body in world space without moving its transform.
            body.GetPropertyBlock(hit);
            transform.localPosition = body.transform.InverseTransformVector(
                new Vector3(hit.GetFloat(OffsetX), 0, hit.GetFloat(OffsetZ)));
            bool king = characterId == "Goblin_King";
            float texels = king ? 4 : 8;
            float pixel = texels / frame.pixelsPerUnit;
            float height = king ? 16 : characterId == "Goblin_Killer" ? 13 : 11;
            float mirror = body.flipX == body.flipY ? 1 : -1;
            eyes.transform.localRotation = Quaternion.Euler(0, 0, face.z * mirror);
            eyes.transform.localPosition = pos / frame.pixelsPerUnit;
            anger.transform.localPosition = eyes.transform.localPosition +
                new Vector3(0, body.flipY ? -height : height, 0) * pixel;
            anger.transform.localScale =
                new Vector3(body.flipX ? -pixel : pixel, body.flipY ? -pixel : pixel, 1);
            float spread = characterId == "Goblin_Giant" || characterId == "Goblin_Killer" ? 1.2f : 1;
            eyes.transform.localScale = Vector3.Scale(anger.transform.localScale, king ? new Vector3(.5f, .5f, 1) : new Vector3(spread, 1, 1));
            eyes.sortingLayerID = anger.sortingLayerID = outline.sortingLayerID = body.sortingLayerID;
            eyes.sortingOrder = body.sortingOrder + 1;
            anger.sortingOrder = body.sortingOrder + 2;
            // The shader discards the body. Keep it at actor depth so background
            // props cannot cut gaps in the king's raised blade.
            outline.sortingOrder = body.sortingOrder;
            float pulse = Mathf.Pow(1 - phase, 4);
            int step = Mathf.Clamp((int)(phase * Steps), 0, Steps - 1);
            eyes.enabled = faceVisible;
            eyes.sprite = profile ? profileGlare[step] : glare[step];
            anger.enabled = face.x > 0;
            anger.sprite = steam[step];
            eyes.color = anger.color = new Color(1, 1, 1, body.color.a);
            outline.enabled = outlineMaterial != null;
            if (outlineMaterial && outline.sprite != frame)
            {
                outline.sprite = frame;
                outlineMaterial.SetFloat("_Pixel", pixel);
                outlineMaterial.SetFloat("_Texels", texels);
            }
            outline.flipX = body.flipX;
            outline.flipY = body.flipY;
            outline.color = new Color(1, .098f, .208f, body.color.a * (.55f + .45f * pulse));
        }

        // Positions are measured from each frame's top left, before pivot and flip.
        // The third value is the angle of the glare in the unflipped local plane.
        static Vector3 Face(string id, string frame)
        {
            switch (id)
            {
                case "Goblin_Killer":
                    return frame switch
                    {
                        "idle_1" or "attack_2" or "attack_4" => new Vector3(288, 128),
                        "idle_2" or "attack_3" or "attack_5" => new Vector3(296, 136),
                        "idle_3" or "attack_1" => new Vector3(296, 160),
                        "attack_6" => new Vector3(316, 180),
                        "attack_7" => new Vector3(348, 188),
                        "attack_8" => new Vector3(268, 164),
                        "attack_9" => new Vector3(236, 148),
                        "attack_10" => new Vector3(228, 148),
                        "attacked_1" => new Vector3(268, 136),
                        "attacked_2" => new Vector3(268, 128),
                        _ => default
                    };
                case "Goblin_Giant":
                    return frame switch
                    {
                        "idle_1" or "idle_2" => new Vector3(484, 244),
                        "idle_3" or "attack_1" => new Vector3(484, 268),
                        "attack_2" => new Vector3(452, 234, 16),
                        "attack_3" => new Vector3(428, 220, 18),
                        "attack_4" => new Vector3(484, 270, -10),
                        "attacked_1" => new Vector3(464, 220, 8),
                        "attacked_2" => new Vector3(464, 228, 8),
                        _ => default
                    };
                case "Goblin_King":
                    return frame switch
                    {
                        "idle_1" or "Strike_1" or "Heavy Strike_1" => new Vector3(292, 226),
                        "idle_2" => new Vector3(292, 230),
                        "idle_3" => new Vector3(288, 229),
                        "attacked_1" or "Strike_2" => new Vector3(292, 219, 5),
                        "attacked_2" => new Vector3(292, 217, 5),
                        "Strike_3" => new Vector3(286, 189, 12),
                        "Strike_4" => new Vector3(286, 193, 12),
                        "Strike_5" => new Vector3(268, 200, 14),
                        "Strike_6" => new Vector3(298, 216, 10),
                        "Strike_7" => new Vector3(282, 208, 10),
                        "Strike_8" => new Vector3(280, 210, 20),
                        "Strike_9" => new Vector3(302, 214),
                        "Strike_10" => new Vector3(292, 214),
                        "Heavy Strike_2" => new Vector3(291, 215, 12),
                        "Heavy Strike_3" => new Vector3(280, 194),
                        "Heavy Strike_4" => new Vector3(268, 188),
                        "Heavy Strike_5" => new Vector3(322, 216),
                        "Heavy Strike_6" => new Vector3(320, 216),
                        "panting_1" or "panting_3" => new Vector3(314, 234),
                        "panting_2" => new Vector3(318, 234),
                        _ => default
                    };
                default:
                    return frame switch
                    {
                        "idle_1" or "attack_1" => new Vector3(128, 104),
                        "idle_2" => new Vector3(128, 112),
                        "idle_3" => new Vector3(128, 120),
                        "attack_2" => new Vector3(112, 76),
                        "attacked_1" => new Vector3(124, 96),
                        "attacked_2" => new Vector3(124, 88),
                        "attack_3" => new Vector3(164, 116),
                        _ => default
                    };
            }
        }

        void BuildSprites()
        {
            bool king = characterId == "Goblin_King";
            int trailScale = king ? 2 : 1;
            int width = Width * trailScale;
            atlas = new Texture2D(width, Height * Steps * 2, TextureFormat.RGBA32, false)
            {
                name = "Goblin Rage pixels", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp
            };
            var pixels = new Color32[atlas.width * atlas.height];
            var red = new Color32(255, 24, 46, 255);
            var dark = new Color32(23, 4, 24, 238);
            var gold = new Color32(255, 225, 123, 255);
            void Dot(int row, int x, int y, Color32 color) =>
                pixels[(row * Height + Height / 2 + y) * width + width / 2 + x] = color;

            for (int side = 0; side < 2; side++)
            {
                int Mirror(int x) => side == 0 ? x : -1 - x;
                for (int f = 0; f < Steps; f++)
                {
                    int length = 5 + (Steps - f) * (Steps - f) / 8;
                    for (int j = 0; j < length; j++)
                    {
                        int lift = j / 4 + Mathf.RoundToInt(Mathf.Sin((j - f) * .85f));
                        var tail = new Color32(255, 12, 46, (byte)(210 - j * 14));
                        var shade = new Color32(182, 0, 39, (byte)(120 - j * 8));
                        // The king's glare uses half-size dots. Keep the trail at full art-pixel scale.
                        for (int dx = 0; dx < trailScale; dx++)
                        for (int dy = 0; dy < trailScale; dy++)
                        {
                            int x = Mirror((3 + j) * trailScale + dx);
                            int y = lift * trailScale + dy;
                            Dot(f, x, y, tail);
                            Dot(f, x, y - trailScale, shade);
                        }
                    }
                    if (king)
                    {
                        // Two source texels per dot. Keep the original pupils 18 texels apart.
                        for (int j = 3; j <= 5; j++)
                        {
                            Dot(f, Mirror(j), 0, j == 4 && f < 2 ? gold : red);
                            Dot(f, Mirror(j), -1, j == 4 ? red : new Color32(181, 9, 27, 255));
                        }
                        continue;
                    }
                    for (int j = 1; j <= 3; j++)
                    {
                        Dot(f, Mirror(j), 1, dark);
                        Dot(f, Mirror(j), 0, f < 2 || j == 2 ? gold : red);
                        Dot(f, Mirror(j), -1, red);
                    }
                    if (f < 2) Dot(f, Mirror(2), 1, red);
                }
            }

            // Four inward-facing corners and two rising, staggered curls of steam.
            for (int f = 0; f < Steps; f++)
            {
                int row = Steps + f;
                int lift = Mathf.RoundToInt(2 * Mathf.Pow(1 - f / (float)Steps, 4));
                for (int side = -1; side <= 1; side += 2)
                {
                    int x = -3 + side * 2;
                    for (int sign = -1; sign <= 1; sign += 2)
                    {
                        int y = lift + sign * 2;
                        for (int j = 1; j <= 2; j++)
                        {
                            Dot(row, x + side * j, y, red);
                            Dot(row, x, y + sign * j, red);
                        }
                        Dot(row, x, y, new Color32(255, 153, 116, 255));
                    }

                    if (king) continue; // Keep the crown clear without removing the anger mark.
                    for (int h = 0; h < 13; h++)
                    {
                        if ((h - f + 16 + side * 2) % 8 >= 5) continue;
                        int u = side * (10 + Mathf.RoundToInt(1.6f * Mathf.Sin((h - f) * Mathf.PI / 4)));
                        var smoke = new Color32(255, 232, 211, (byte)(218 - h * 14));
                        Dot(row, u, h - 8, smoke);
                        Dot(row, u + side, h - 8, smoke);
                    }
                }
            }
            atlas.SetPixels32(pixels);
            atlas.Apply(false, true);
            Sprite Tile(int i) => Sprite.Create(atlas, new Rect(0, i * Height, width, Height),
                new Vector2(.5f, .5f), 1, 0, SpriteMeshType.FullRect);
            for (int i = 0; i < Steps; i++) glare[i] = Tile(i);
            for (int i = 0; i < Steps; i++) steam[i] = Tile(Steps + i);
            if (characterId == "Goblin_King")
            {
                // Only the near eye is visible in the side-on heavy strike.
                profileGlare = new Sprite[Steps];
                for (int i = 0; i < Steps; i++)
                    profileGlare[i] = Sprite.Create(atlas, new Rect(0, i * Height, width / 2, Height),
                        new Vector2(1, .5f), 1, 0, SpriteMeshType.FullRect);
            }
        }

        void OnDestroy()
        {
            foreach (var sprite in glare) if (sprite) Destroy(sprite);
            foreach (var sprite in steam) if (sprite) Destroy(sprite);
            if (profileGlare != null) foreach (var sprite in profileGlare) if (sprite) Destroy(sprite);
            if (outlineMaterial) Destroy(outlineMaterial);
            if (atlas) Destroy(atlas);
        }
    }
}
