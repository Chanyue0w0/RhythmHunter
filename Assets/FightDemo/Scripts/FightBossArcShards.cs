using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace RhythmHunter.FightDemo
{
    // All simultaneous blocks share one dynamic mesh and a fixed particle budget.
    internal sealed class FightBossArcShards : System.IDisposable
    {
        private const int Pieces = 28;
        private const int Capacity = Pieces * 4;
        private struct Piece
        {
            public Vector3 origin, right, up;
            public Vector2 velocity;
            public float age, lifetime, size, spin;
            public bool spark, gold;
        }

        private readonly Piece[] pieces = new Piece[Capacity];
        private readonly List<Vector3> vertices = new(Capacity * 12);
        private readonly List<Color32> colors = new(Capacity * 12);
        private readonly List<int> triangles = new(Capacity * 18);
        private readonly Mesh mesh = new() { name = "Block shards" };
        private readonly MeshRenderer renderer;
        private readonly bool linear = QualitySettings.activeColorSpace == ColorSpace.Linear;
        private int cursor;

        public FightBossArcShards(Transform parent, Material material)
        {
            var root = new GameObject("BossArcShards");
            root.transform.SetParent(parent, false);
            mesh.MarkDynamic();
            root.AddComponent<MeshFilter>().sharedMesh = mesh;
            renderer = root.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.sortingOrder = -1;
            renderer.enabled = false;
        }

        // A compact radial flash at the boss, with no particles travelling along the lanes.
        public void CounterImpact(Vector3 center, Transform camera, float strength = 1)
        {
            var root = renderer.transform;
            renderer.sortingOrder = 2;
            for (int i = 0; i < 14; i++)
            {
                float angle = i * (2 * Mathf.PI / 14) + .18f;
                pieces[cursor] = new Piece
                {
                    origin = root.InverseTransformPoint(center),
                    right = root.InverseTransformVector(camera.right),
                    up = root.InverseTransformVector(camera.up),
                    velocity = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (i % 2 == 0 ? 11 : 7) * strength,
                    lifetime = .13f + .02f * (i % 3), size = .042f * strength, spark = true, gold = true
                };
                cursor = (cursor + 1) % Capacity;
            }
            renderer.enabled = true;
            Tick(0);
        }

        public void Burst(Transform arc, Transform camera)
        {
            var root = renderer.transform;
            Vector3 up = root.InverseTransformVector(camera.up);
            Vector3 right = root.InverseTransformVector(camera.right);
            // Break across the width of the incoming arc. Launch chips back toward
            // the boss and fan faster sparks out past the silhouette of the guard.
            for (int i = 0; i < Pieces; i++)
            {
                bool spark = i >= 12;
                float offset = (i % 2 == 0 ? -1 : 1) * (.08f + .75f * ((i * 7) % 13) / 12f);
                float angle = .12f + (i * 11 % 17) * .084f;
                float speed = (spark ? 12 : 7) + i % 4;
                var start = arc.TransformPoint(offset, .15f + offset * offset * .4f, 0);
                pieces[cursor] = new Piece
                {
                    origin = root.InverseTransformPoint(start), right = right, up = up,
                    velocity = new Vector2(Mathf.Sign(offset) * Mathf.Cos(angle), Mathf.Sin(angle)) * speed,
                    lifetime = (spark ? .16f : .31f) + .017f * (i % 5),
                    size = spark ? .032f : .085f + .018f * (i % 3),
                    spin = Mathf.Sign(offset) * (8 + i % 7), spark = spark
                };
                cursor = (cursor + 1) % Capacity;
            }
            renderer.enabled = true;
            Tick(0);
        }

        public void Tick(float dt)
        {
            if (!renderer.enabled) return;
            vertices.Clear(); colors.Clear(); triangles.Clear();
            for (int i = 0; i < pieces.Length; i++)
            {
                ref Piece p = ref pieces[i];
                if (p.age >= p.lifetime) continue;
                p.age += dt;
                if (p.age >= p.lifetime) continue;
                float t = p.age / p.lifetime;
                float travel = p.age * (1 - .48f * t);
                Vector3 center = p.origin + p.right * (p.velocity.x * travel)
                    + p.up * (p.velocity.y * travel - (p.spark ? 0 : 14 * p.age * p.age));
                float size = p.size * (1 - t * t);
                float rotation = p.spark ? Mathf.Atan2(p.velocity.y, p.velocity.x)
                    : Mathf.Round(p.spin * p.age * 4) * .25f;
                Vector3 x = (p.right * Mathf.Cos(rotation) + p.up * Mathf.Sin(rotation)) * size;
                Vector3 y = (p.up * Mathf.Cos(rotation) - p.right * Mathf.Sin(rotation)) * size;
                if (p.spark)
                {
                    Quad(center, x * (1 + 6 * (1 - t)), y, p.gold ? (t < .32f ? new Color32(255, 251, 193, 255) : new Color32(255, 183, 26, 255)) : new Color32(241, 190, 255, 255));
                    continue;
                }
                Quad(center, x * 1.3f, y, new Color32(27, 12, 43, 255));
                Quad(center, x, y * .7f, t < .14f ? new Color32(252, 244, 255, 255) : new Color32(138, 78, 184, 255));
                Quad(center + y * .43f, x, y * .25f, new Color32(217, 195, 247, 255));
            }
            mesh.Clear();
            renderer.enabled = vertices.Count > 0;
            if (!renderer.enabled) return;
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);
        }

        private void Quad(Vector3 center, Vector3 x, Vector3 y, Color32 tint)
        {
            int i = vertices.Count;
            vertices.Add(center - x - y); vertices.Add(center - x + y);
            vertices.Add(center + x + y); vertices.Add(center + x - y);
            if (linear) tint = ((Color)tint).linear;
            for (int k = 0; k < 4; k++) colors.Add(tint);
            triangles.Add(i); triangles.Add(i+1); triangles.Add(i+2);
            triangles.Add(i); triangles.Add(i+2); triangles.Add(i+3);
        }

        public void Clear()
        {
            System.Array.Clear(pieces, 0, pieces.Length);
            renderer.enabled = false;
        }

        public void Dispose()
        {
            Object.Destroy(mesh);
            if (renderer) Object.Destroy(renderer.gameObject);
        }
    }
}
