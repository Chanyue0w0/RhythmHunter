using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace RhythmHunter.FightDemo
{
    // One mesh and material per battle, shared by all pooled notes.
    internal sealed class FightBossPixelArc : System.IDisposable
    {
        private readonly Mesh mesh = BuildMesh();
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
            shade.sortingOrder = -2;
            visual.SetArcRenderer(renderer, shadow.transform);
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

        private static Mesh BuildMesh()
        {
            const int radius = 24;
            const float pixel = 1.815f / (2 * radius + 1);
            var vertices = new List<Vector3>();
            var colors = new List<Color32>();
            var indices = new List<int>();
            var ink = new Color32(27, 12, 43, 255);
            var plum = new Color32(66, 29, 91, 237);
            var violet = new Color32(133, 82, 162, 215);
            var steel = new Color32(197, 174, 218, 245);
            var silver = new Color32(252, 244, 255, 255);
            bool linear = QualitySettings.activeColorSpace == ColorSpace.Linear;

            // Keep the original footprint. Recede along local Z toward the caster.
            void Strip(int x, int bottom, int top, Color32 tint)
            {
                if (top <= bottom) return;
                int i = vertices.Count;
                Vector3 Point(float u, float v) => new Vector3(u, v, (v + 8) * .32f) * pixel;
                vertices.Add(Point(x - .5f, bottom));
                vertices.Add(Point(x - .5f, top));
                vertices.Add(Point(x + .5f, top));
                vertices.Add(Point(x + .5f, bottom));
                if (linear) tint = ((Color)tint).linear;
                for (int k = 0; k < 4; k++) colors.Add(tint);
                indices.Add(i); indices.Add(i+1); indices.Add(i+2);
                indices.Add(i); indices.Add(i+2); indices.Add(i+3);
            }

            // Broken, tapered streaks behind the cutting edge. Baked once for the note pool.
            void Wake(int x, int y, int width, int length, int sweep)
            {
                for (int row = 0; row < length; row++)
                {
                    float t = row / (float)length;
                    int left = x + Mathf.RoundToInt(sweep * t);
                    int count = Mathf.CeilToInt(width * (1 - t));
                    var tint = new Color32(65, 23, 94, (byte)(165 * (1 - t)));
                    for (int j = 0; j < count; j++) Strip(left + j, y + row, y + row + 1, tint);
                }
            }
            Wake(-21, 3, 5, 12, 9);
            Wake(-14, -1, 7, 24, 14);
            Wake(-7, 0, 5, 14, 9);
            Wake(5, -1, 4, 9, 6);
            Wake(14, 1, 4, 14, 7);
            var spark = new Color32(242, 157, 255, 226);
            Strip(-22, 12, 14, spark);
            Strip(-17, 17, 18, spark);
            Strip(8, 10, 11, spark);
            Strip(20, 16, 18, spark);

            for (int x = -radius; x <= radius; x++)
            {
                int edge = Mathf.Abs(x);
                float u = edge / (float)radius;
                int arc = Mathf.RoundToInt(12 * u * u + 3 * Mathf.Pow(u, 6) + x * .06f);
                int chip = Mathf.Max(0, 5 - 2 * Mathf.Abs(x + 13), 4 - 2 * Mathf.Abs(x - 11));
                int front = arc - 12 + chip;
                int tooth = (x + radius) % 9;
                int back = arc + 1 - Mathf.RoundToInt(8 * u * u) + Mathf.Max(0, tooth - 5);
                Strip(x, front, front + 2, ink);
                if (edge < radius - 1)
                {
                    Strip(x, front + 2, front + 4, silver);
                    Strip(x, front + 4, front + 6, steel);
                    Strip(x, front + 6, back - 3, violet);
                }
                Strip(x, edge >= radius - 1 ? front + 2 : Mathf.Max(front + 6, back - 3), back, plum);
                Strip(x, back, back + 2, ink);
            }
            var result = new Mesh { name = "Goblin King serrated crescent" };
            result.SetVertices(vertices);
            result.SetColors(colors);
            result.SetTriangles(indices, 0);
            result.UploadMeshData(true);
            return result;
        }

        public void Dispose()
        {
            Object.Destroy(mesh);
            Object.Destroy(shadowMesh);
            Object.Destroy(material);
        }
    }
}
