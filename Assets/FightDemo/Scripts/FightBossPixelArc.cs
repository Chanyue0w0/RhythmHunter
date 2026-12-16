using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace RhythmHunter.FightDemo
{
    // The blade, flame animation and material are shared by all pooled notes.
    internal sealed class FightBossPixelArc : System.IDisposable
    {
        private readonly Mesh mesh = BuildMesh();
        private readonly Mesh[] flames = BuildFlames();
        private readonly Mesh shadowMesh = BuildShadow();
        public float ScaleToFit(float width, float progress)
        {
            // Ease away from a readable minimum at the narrow end of the chart.
            float fit = Mathf.Lerp(.76f, .91f, progress * progress) * width / mesh.bounds.size.x;
            return Mathf.Lerp(.48f, fit, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.48f, .75f, fit)));
        }
        private readonly Material material = new(Shader.Find("Sprites/Default"))
        {
            name = "Boss pixel arc",
            mainTexture = Texture2D.whiteTexture
        };

        public FightBossRhythmVisual Create(Transform parent)
        {
            var root = new GameObject("BossPixelArc");
            root.transform.SetParent(parent, false);
            root.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = root.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            // Art2ActorPresentation draws the party at order zero.
            renderer.sortingOrder = -1;
            var visual = root.AddComponent<FightBossRhythmVisual>();
            var shadow = new GameObject("ArcGroundShadow");
            shadow.transform.SetParent(root.transform, false);
            shadow.AddComponent<MeshFilter>().sharedMesh = shadowMesh;
            var shade = shadow.AddComponent<MeshRenderer>();
            shade.sharedMaterial = material;
            shade.shadowCastingMode = ShadowCastingMode.Off;
            shade.receiveShadows = false;
            shade.sortingOrder = -3;
            var tail = new GameObject("ArcSoulFire");
            tail.transform.SetParent(root.transform, false);
            var filter = tail.AddComponent<MeshFilter>();
            var fire = tail.AddComponent<MeshRenderer>();
            fire.sharedMaterial = material;
            fire.shadowCastingMode = ShadowCastingMode.Off;
            fire.receiveShadows = false;
            fire.sortingOrder = -2;
            visual.SetArcRenderer(renderer, shadow.transform, filter, flames);
            return visual;
        }

        public FightBossArcShards CreateShards(Transform parent) => new(parent, material);

        // Stepped footprint, sized in the same local units as the arc.
        private static Mesh BuildShadow()
        {
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            var colors = new List<Color32>();
            for (int x = -7; x <= 7; x++)
            {
                float z = Mathf.Round(x * x / 16f) * .08f;
                float half = Mathf.Abs(x) < 6 ? .16f : .1f;
                int i = vertices.Count;
                vertices.Add(new Vector3((x-.5f)*.11f, 0, z-half));
                vertices.Add(new Vector3((x-.5f)*.11f, 0, z+half));
                vertices.Add(new Vector3((x+.5f)*.11f, 0, z+half));
                vertices.Add(new Vector3((x+.5f)*.11f, 0, z-half));
                for (int k = 0; k < 4; k++) colors.Add(new Color32(0,0,0,84));
                triangles.Add(i); triangles.Add(i+1); triangles.Add(i+2);
                triangles.Add(i); triangles.Add(i+2); triangles.Add(i+3);
            }
            var result = new Mesh { name = "Arc ground shadow" };
            result.SetVertices(vertices);
            result.SetColors(colors);
            result.SetTriangles(triangles, 0);
            result.UploadMeshData(true);
            return result;
        }

        private static Mesh[] BuildFlames()
        {
            var frames = new Mesh[8];
            for (int i = 0; i < frames.Length; i++)
                frames[i] = BuildMesh(i / (float)frames.Length);
            return frames;
        }

        private static Mesh BuildMesh(float phase = -1)
        {
            const int radius = 24;
            const float pixel = 1.815f / (2 * radius + 1);
            var vertices = new List<Vector3>();
            var colors = new List<Color32>();
            var indices = new List<int>();
            var ink = new Color32(27, 12, 43, 255);
            var plum = new Color32(51, 13, 85, 212);
            var violet = new Color32(113, 37, 166, 146);
            var steel = new Color32(195, 149, 237, 214);
            var silver = new Color32(252, 244, 255, 255);
            bool linear = QualitySettings.activeColorSpace == ColorSpace.Linear;

            // Keep the original footprint. Recede along local Z toward the caster.
            void Strip(int x, int bottom, int top, Color32 tint, float back = 0, float depth = 0, int width = 1)
            {
                if (top <= bottom) return;
                int i = vertices.Count;
                vertices.Add(new Vector3(x - .5f, bottom, back) * pixel);
                vertices.Add(new Vector3(x - .5f, top, back + depth) * pixel);
                vertices.Add(new Vector3(x - .5f + width, top, back + depth) * pixel);
                vertices.Add(new Vector3(x - .5f + width, bottom, back) * pixel);
                if (linear) tint = ((Color)tint).linear;
                for (int k = 0; k < 4; k++) colors.Add(tint);
                indices.Add(i); indices.Add(i+1); indices.Add(i+2);
                indices.Add(i); indices.Add(i+2); indices.Add(i+3);
            }

            // Stepped flames flare on each downbeat, then shed embers toward the caster.
            void Wake(int x, int y, int width, int length, int sweep)
            {
                float cycle = phase * Mathf.PI * 2;
                int height = Mathf.RoundToInt(length * (.64f + .36f * Mathf.Pow(1 - phase, 3)
                    + .13f * Mathf.Sin(cycle + x)));
                for (int row = 0; row < height; row++)
                {
                    float t = row / (float)height;
                    int center = x + Mathf.RoundToInt(sweep * t + 2 * t * Mathf.Sin(row * .55f - cycle + x));
                    int half = Mathf.RoundToInt(width * (1 - t) * .5f);
                    float z = 6 + row * .45f;
                    Strip(center - half, y + row, y + row + 1,
                        new Color32(58, 5, 98, (byte)(206 - 110 * t)), z, .45f, half * 2 + 1);
                    if (half > 0)
                        Strip(center - half + 1, y + row, y + row + 1,
                            new Color32(186, 34, 238, (byte)(190 - 140 * t)), z, .45f, half * 2 - 1);
                    if (t < .48f)
                        Strip(center, y + row, y + row + 1, new Color32(255, 111, 222, 190), z, .45f);
                }
                float age = Mathf.Repeat(phase + x * .17f, 1);
                int ember = y + Mathf.RoundToInt(length * (.8f + age * .55f));
                Strip(x + sweep, ember, ember + 2, new Color32(255, 88, 214, (byte)(220 * (1 - age))), 10);
            }
            if (phase >= 0)
            {
                Wake(-20, 8, 6, 17, 6);
                Wake(-13, 5, 8, 26, 8);
                Wake(-5, 4, 7, 16, 5);
                Wake(2, 3, 7, 24, 5);
                Wake(10, 5, 8, 14, 4);
                Wake(18, 8, 8, 21, 2);
            }
            else for (int x = -radius; x <= radius; x++)
            {
                int edge = Mathf.Abs(x);
                float u = edge / (float)radius;
                int arc = Mathf.RoundToInt(12 * u * u + 3 * Mathf.Pow(u, 6) + x * .06f);
                int chip = Mathf.Max(0, 5 - 2 * Mathf.Abs(x + 13), 4 - 2 * Mathf.Abs(x - 11));
                int front = arc - 12 + chip;
                int tooth = (x + radius) % 9;
                int back = arc + 6 - Mathf.RoundToInt(12 * u * u) + Mathf.Max(0, tooth - 5);
                if (edge >= radius - 1)
                {
                    Strip(x, front, back + 2, ink, 0, 7);
                    continue;
                }
                int bevel = Mathf.Min(front + 8, back - 1);
                Strip(x, front, front + 2, ink);
                Strip(x, front + 2, front + 5, silver);
                Strip(x, front + 5, bevel, steel, 0, 2);
                int ridge = Mathf.Max(bevel, back - 3);
                Strip(x, bevel, ridge, violet, 2, 4);
                Strip(x, ridge, back, plum, ridge == bevel ? 2 : 6, ridge == bevel ? 5 : 1);
                Strip(x, back, back + 2, ink, 7);
            }
            var result = new Mesh { name = phase < 0 ? "Goblin King serrated crescent" : "Arc soul fire" };
            result.SetVertices(vertices);
            result.SetColors(colors);
            result.SetTriangles(indices, 0);
            result.UploadMeshData(true);
            return result;
        }

        public void Dispose()
        {
            Object.Destroy(mesh);
            foreach (var flame in flames) Object.Destroy(flame);
            Object.Destroy(shadowMesh);
            Object.Destroy(material);
        }
    }
}
