using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace RhythmHunter.FightDemo
{
    // All visible long notes share one mesh. Project each end onto the existing lane
    // so its width and center follow the perspective of the black dividers.
    internal sealed class FightBossHoldRibbon : System.IDisposable
    {
        readonly Mesh mesh = new() { name = "Gold hold notes" };
        readonly MeshRenderer renderer;
        readonly List<Vector3> vertices = new(384);
        readonly List<Color32> colors = new(384);
        readonly List<int> indices = new(576);
        readonly bool linear = QualitySettings.activeColorSpace == ColorSpace.Linear;
        public Material Material { get; } = new(Shader.Find("Sprites/Default"))
            { name = "Gold hold", mainTexture = Texture2D.whiteTexture };
        static readonly Color32 Ink = new(73, 32, 12, 255);
        static readonly Color32 Amber = new(224, 122, 14, 255);
        static readonly Color32 Gold = new(255, 206, 45, 255);
        static readonly Color32 Cream = new(255, 251, 195, 255);

        public FightBossHoldRibbon(Transform parent)
        {
            var root = new GameObject("CounterHoldNotes");
            root.transform.SetParent(parent, false);
            mesh.MarkDynamic();
            root.AddComponent<MeshFilter>().sharedMesh = mesh;
            renderer = root.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = Material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.sortingOrder = -1;
            renderer.enabled = false;
        }

        public void BeginFrame()
        {
            vertices.Clear();
            indices.Clear();
            colors.Clear();
        }

        public void Draw(Camera view, FightBossPhaseTwoChartLight chart, Vector3 target,
            double elapsed, double duration, float slide, bool held, bool assisted)
        {
            if (!chart) return;
            Vector3 right = view.transform.right;
            Vector3 up = view.transform.up;
            bool Sample(double time, out Vector3 center, out float width)
            {
                center = target;
                Vector3 direction = Vector3.down;
                float t = FightBossRhythmBattle.GuideProgress(time - elapsed, slide);
                return chart.TryFitLane(view, target, t, ref center, ref direction, out width, true);
            }
            if (!Sample(0, out var head, out float w) ||
                !Sample(duration, out var tail, out float endWidth)) return;

            // Translucent ribbon, two gold rails and moving quarter-beat markers.
            void Band(float x, float y, Color32 tint) =>
                Quad(head + right * (x*w), head + right * (y*w),
                     tail + right * (y*endWidth), tail + right * (x*endWidth), tint);

            Color32 core = assisted ? new Color32(100,244,255,255) : Gold;
            Band(-.21f, .21f, assisted ? new Color32(35,186,234,120) : new Color32(255, 174, 24, held ? (byte)168 : (byte)91));
            for (int s = -1; s <= 1; s += 2)
            {
                Band(s*.21f, s*.255f, Ink);
                Band(s*.21f, s*.24f, core);
                Band(s*.19f, s*.21f, held ? Color.white : Cream);
            }
            Band(-.025f, .025f, new Color32(255, 247, 163, 160));
            const double interval = FightBossRhythmChart.CounterIntervalBeats;
            // Space subdivisions along the visible band. Independently snapping each one
            // to a whole beat would pile all four diamonds onto the same guide.
            double visible = System.Math.Min(duration, elapsed + FightBossRhythmBattle.GuideCount - 1 + slide);
            double start = System.Math.Max(0, elapsed);
            for (double time = interval; time < visible; time += interval)
            {
                if (time <= start + .1 || visible <= start) continue;
                float f = (float)((time - start) / (visible - start));
                Vector3 p = Vector3.Lerp(head, tail, f);
                float width = Mathf.Lerp(w, endWidth, f);
                bool downbeat = System.Math.Abs(time - System.Math.Round(time)) < .001;
                float size = downbeat ? .12f : .049f;
                Diamond(p, right * width * size, up * width * size * .65f, Ink);
                Diamond(p, right * width * size * .75f, up * width * size * .46f, downbeat ? core : Cream);
            }

            // Stepped keycap with a bright central gem. The head stays planted while held.
            float pulse = held ? 1 - Mathf.Repeat((float)(elapsed / interval), 1) : 0;
            // Brackets remain visible on either side of the back-facing hero.
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 edge = head + right * (s * w * (.41f + .045f * pulse));
                Diamond(edge, right * w * .074f, up * w * .112f, Ink);
                Diamond(edge, right * w * .054f, up * w * .087f, core);
                Diamond(edge, right * w * .03f, up * w * .055f, held ? Color.white : Amber);
            }
            Vector3 xAxis = right * (w * .025f);
            Vector3 yAxis = up * (w * .025f * (1 + .2f * pulse));
            void Row(int half, int low, int high, Color32 tint) =>
                Quad(head - xAxis*half + yAxis*low, head + xAxis*half + yAxis*low,
                     head + xAxis*half + yAxis*high, head - xAxis*half + yAxis*high, tint);
            Row(16, -2, 2, Ink);
            Row(14, -3, 3, Ink);
            Row(15, -1, 1, Amber);
            Row(13, -2, 2, core);
            Row(13, 1, 2, Cream);
            Row(12, -2, -1, Amber);
            Row(11, -1, 1, held ? Color.white : Cream);
            Diamond(head, xAxis * 6, yAxis * 5, Ink);
            Diamond(head, xAxis * 5, yAxis * 4, held ? Color.white : Amber);
            Diamond(head, xAxis * 3, yAxis * 2, held ? Gold : Cream);
        }

        void Diamond(Vector3 p, Vector3 x, Vector3 y, Color32 color) =>
            Quad(p-x, p+y, p+x, p-y, color);

        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color32 color)
        {
            int i = vertices.Count;
            Transform root = renderer.transform;
            vertices.Add(root.InverseTransformPoint(a));
            vertices.Add(root.InverseTransformPoint(b));
            vertices.Add(root.InverseTransformPoint(c));
            vertices.Add(root.InverseTransformPoint(d));
            if (linear) color = ((Color)color).linear;
            for (int j = 0; j < 4; j++) colors.Add(color);
            indices.Add(i); indices.Add(i+1); indices.Add(i+2);
            indices.Add(i); indices.Add(i+2); indices.Add(i+3);
        }

        public void EndFrame()
        {
            if (vertices.Count == 0) { renderer.enabled = false; return; }
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetTriangles(indices, 0);
            renderer.enabled = true;
        }

        public void Clear() { if (renderer) renderer.enabled = false; }

        public void Dispose()
        {
            if (renderer) Object.Destroy(renderer.gameObject);
            Object.Destroy(mesh);
            Object.Destroy(Material);
        }
    }
}
