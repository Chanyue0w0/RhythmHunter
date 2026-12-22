using UnityEngine;

namespace RhythmHunter.FightDemo
{
    // The Normal Goblin has eight source pixels per art pixel. Anchor both
    // layers in the active frame, so sprite pivots, recoil and flips stay intact.
    [DefaultExecutionOrder(220)]
    public sealed class FightGoblinRageVisual : MonoBehaviour
    {
        const int Steps = 8;
        const int Width = 32;
        const int Height = 20;
        readonly Sprite[] glare = new Sprite[Steps];
        Texture2D atlas;
        Sprite demon;
        SpriteRenderer body, eyes, spirit;
        FightCombatController combat;
        Sprite lastFrame;
        Vector2 eyePixel;
        bool faceVisible;
        float phase;

        internal static FightGoblinRageVisual Create(SpriteRenderer target, FightCombatController fight)
        {
            var root = new GameObject("Normal Goblin Rage");
            root.transform.SetParent(target.transform, false);
            var visual = root.AddComponent<FightGoblinRageVisual>();
            visual.body = target;
            visual.combat = fight;
            visual.spirit = visual.Layer("Demon");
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
            if (!body || !body.enabled || !body.sprite || !combat || !combat.PressurePhaseActive)
            {
                eyes.enabled = spirit.enabled = false;
                return;
            }
            if (!combat.IsPaused && !combat.TimingCalibrationActive && !combat.EnemyActionsPaused &&
                combat.BeatClock && combat.BeatClock.TryGetBeatPhase(out float current)) phase = current;

            var frame = body.sprite;
            if (frame != lastFrame)
            {
                lastFrame = frame;
                // Eye centres measured from the top left of each original sprite.
                faceVisible = true;
                switch (frame.name)
                {
                    case "idle_1": case "attack_1": eyePixel = new Vector2(128, 104); break;
                    case "idle_2": eyePixel = new Vector2(128, 112); break;
                    case "idle_3": eyePixel = new Vector2(128, 120); break;
                    case "attack_2": eyePixel = new Vector2(112, 76); break;
                    case "attacked_1": eyePixel = new Vector2(124, 96); break;
                    case "attacked_2": eyePixel = new Vector2(124, 88); break;
                    // Face obscured during the downward strike.
                    default: eyePixel = new Vector2(164, 116); faceVisible = false; break;
                }
            }

            var pos = new Vector2(eyePixel.x, frame.rect.height - eyePixel.y) - frame.pivot;
            if (body.flipX) pos.x = -pos.x;
            if (body.flipY) pos.y = -pos.y;
            transform.localPosition = pos / frame.pixelsPerUnit;
            float pixel = 8f / frame.pixelsPerUnit;
            transform.localScale = new Vector3(pixel, pixel, 1);
            eyes.sortingLayerID = spirit.sortingLayerID = body.sortingLayerID;
            eyes.sortingOrder = body.sortingOrder + 1;
            spirit.sortingOrder = body.sortingOrder - 1;
            float pulse = Mathf.Pow(1 - phase, 4);
            eyes.enabled = faceVisible;
            eyes.sprite = glare[Mathf.Min(Steps - 1, (int)(phase * Steps))];
            eyes.color = new Color(1, 1, 1, body.color.a);
            spirit.enabled = true;
            spirit.transform.localPosition = new Vector3(body.flipX ? 2 : -2, 13 + Mathf.Round(2 * pulse), 0);
            spirit.color = new Color(1, .78f + .22f * pulse, 1, body.color.a * (.72f + .24f * pulse));
        }

        void BuildSprites()
        {
            atlas = new Texture2D(Width, Height * (Steps + 1), TextureFormat.RGBA32, false)
            {
                name = "Goblin Rage pixels", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp
            };
            var pixels = new Color32[atlas.width * atlas.height];
            var red = new Color32(255, 24, 46, 255);
            var dark = new Color32(23, 4, 24, 238);
            var gold = new Color32(255, 225, 123, 255);
            void Dot(int row, int x, int y, Color32 color) =>
                pixels[(row * Height + Height / 2 + y) * Width + Width / 2 + x] = color;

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
                        Dot(f, Mirror(3 + j), lift, tail);
                        Dot(f, Mirror(3 + j), lift - 1, new Color32(182, 0, 39, (byte)(120 - j * 8)));
                    }
                    for (int j = 1; j <= 3; j++)
                    {
                        Dot(f, Mirror(j), 1, dark);
                        Dot(f, Mirror(j), 0, f < 2 || j == 2 ? gold : red);
                        Dot(f, Mirror(j), -1, red);
                    }
                    if (f < 2) Dot(f, Mirror(2), 1, red);
                }
                // Mirrored half of the horned shadow, drawn behind the character.
                string[] half = {
                    "...........r", "..........rr", ".........rrk", "........rrk",
                    ".......rrrk", "......krrk", "kkkkkkkkkr", "kkkkkkkkkr",
                    "kkkkkkggkr", "kkkkgggkkr", "kkggggkkkr", "kkggkkkkkr",
                    "kkkkkkkkr", "kkkkkkkr..d", "kkkkkkr....d", "kkkkkr......d",
                    "kkkkr........d", "kkkr..........d"
                };
                for (int y = 0; y < half.Length; y++)
                    for (int x = 0; x < half[y].Length; x++)
                    {
                        char mark = half[y][x];
                        if (mark == '.') continue;
                        Dot(Steps, Mirror(x), 9 - y, mark == 'k' ? dark : mark == 'd' ?
                            new Color32(244, 17, 52, 110) : mark == 'g' ? gold : red);
                    }
            }
            atlas.SetPixels32(pixels);
            atlas.Apply(false, true);
            Sprite Tile(int i) => Sprite.Create(atlas, new Rect(0, i * Height, Width, Height),
                new Vector2(.5f, .5f), 1, 0, SpriteMeshType.FullRect);
            for (int i = 0; i < Steps; i++) glare[i] = Tile(i);
            demon = Tile(Steps);
            spirit.sprite = demon;
        }

        void OnDestroy()
        {
            foreach (var sprite in glare) if (sprite) Destroy(sprite);
            if (demon) Destroy(demon);
            if (atlas) Destroy(atlas);
        }
    }
}
