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
            const int radius = 16;
            const float pixel = .055f;
            var vertices = new List<Vector3>();
            var colors = new List<Color32>();
            var indices = new List<int>();
            var ink = new Color32(32, 13, 36, 255);
            var shadow = new Color32(121, 21, 44, 228);
            var ember = new Color32(213, 44, 27, 210);
            var copper = new Color32(255, 104, 29, 222);
            var glass = new Color32(255, 94, 24, 130);
            var amber = new Color32(255, 164, 35, 205);
            var light = new Color32(255, 246, 168, 250);
            var depth = new Vector3(0, 5, 7);
            bool linear = QualitySettings.activeColorSpace == ColorSpace.Linear;

            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color32 tint)
            {
                int i = vertices.Count;
                vertices.Add(a * pixel); vertices.Add(b * pixel);
                vertices.Add(c * pixel); vertices.Add(d * pixel);
                if (linear) tint = ((Color)tint).linear;
                for (int k = 0; k < 4; k++) colors.Add(tint);
                indices.Add(i); indices.Add(i+1); indices.Add(i+2);
                indices.Add(i); indices.Add(i+2); indices.Add(i+3);
            }

            // Quantize the bend to whole pixels. Only draw the visible shell so the
            // transparent front never darkens from a second layer of back faces.
            int Bend(int x) => Mathf.RoundToInt(7f * x * x / (radius * radius));
            for (int x = -radius; x <= radius; x++)
            {
                Vector3 p = new Vector3(x - .5f, Bend(x) - 9, 0);
                Vector3 right = Vector3.right;
                void Strip(float from, float to, Color32 tint)
                {
                    Vector3 a = p + Vector3.up * from, b = p + Vector3.up * to;
                    Quad(a, b, b + right, a + right, tint);
                }
                int edge = Mathf.Abs(x);
                Vector3 top = p + Vector3.up * 6;
                Vector3 back = top + depth;
                bool cap = edge >= radius - 1;
                // A shallow bevel catches the light. Shade the receding surface
                // in discrete bands so the curve stays legible at sprite scale.
                Vector3 lip = top + new Vector3(0, 1, .5f);
                Vector3 ridge = top + depth * .8f;
                Color32 face = x < -6 ? copper : x > 7 ? shadow : ember;
                Color32 glint = x >= -10 && x <= -6 ? light : amber;
                Quad(top, lip, lip + right, top + right, cap ? ink : glint);
                Quad(lip, ridge, ridge + right, lip + right, cap ? ink : face);
                Quad(ridge, back, back + right, ridge + right, cap ? ink : shadow);
                Quad(back, back + Vector3.up * 2, back + Vector3.up * 2 + right, back + right, ink);
                if (x < radius)
                {
                    Vector3 step = Vector3.up * (Bend(x + 1) - Bend(x));
                    if (step != Vector3.zero)
                    {
                        Vector3 corner = top + right;
                        Vector3 bevel = lip + right;
                        Color32 side = cap ? ink : step.y > 0 ? copper : shadow;
                        Quad(corner, bevel, bevel + step, corner + step, side);
                        Quad(bevel, corner + depth, corner + depth + step, bevel + step, side);
                    }
                }
                if (cap) { Strip(-1, 6, ink); continue; }
                Strip(-1, 1, ink);
                Strip(1, 3, light);
                Strip(3, 6, edge == radius - 2 ? amber : glass);
            }
            var result = new Mesh { name = "Stepped arc prism" };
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
