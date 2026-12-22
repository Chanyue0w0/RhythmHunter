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
            double elapsed, double duration, float travel, bool held)
        {
            if (!chart) return;
            Vector3 right = view.transform.right;
            Vector3 up = view.transform.up;
            bool Sample(double time, out Vector3 center, out float width)
            {
                center = target;
                Vector3 direction = Vector3.down;
                float t = Mathf.Clamp01(1 + (float)(elapsed - time) / travel);
                return chart.TryFitLane(view, target, t, ref center, ref direction, out width);
            }
            if (!Sample(0, out var head, out float w) ||
                !Sample(duration, out var tail, out float endWidth)) return;

            // Translucent ribbon, two gold rails and moving quarter-beat markers.
            void Band(float x, float y, Color32 tint) =>
                Quad(head + right * (x*w), head + right * (y*w),
                     tail + right * (y*endWidth), tail + right * (x*endWidth), tint);

            Band(-.21f, .21f, new Color32(255, 174, 24, held ? (byte)168 : (byte)91));
            for (int s = -1; s <= 1; s += 2)
            {
                Band(s*.21f, s*.255f, Ink);
                Band(s*.21f, s*.24f, Gold);
                Band(s*.19f, s*.21f, held ? Color.white : Cream);
            }
            Band(-.025f, .025f, new Color32(255, 247, 163, 160));
            const double interval = FightBossRhythmChart.CounterIntervalBeats;
            for (double time = interval; time <= duration; time += interval)
            {
                if (time <= elapsed + .06 || time > elapsed + travel) continue;
                if (!Sample(time, out var p, out float width)) continue;
                Diamond(p, right * width * .105f, up * width * .065f, Ink);
                Diamond(p, right * width * .076f, up * width * .044f, Cream);
            }

            // Stepped keycap with a bright central gem. The head stays planted while held.
            float pulse = held ? 1 - Mathf.Repeat((float)(elapsed / interval), 1) : 0;
            Vector3 xAxis = right * (w * .025f);
            Vector3 yAxis = up * (w * .025f * (1 + .2f * pulse));
            void Row(int half, int low, int high, Color32 tint) =>
                Quad(head - xAxis*half + yAxis*low, head + xAxis*half + yAxis*low,
                     head + xAxis*half + yAxis*high, head - xAxis*half + yAxis*high, tint);
            Row(16, -2, 2, Ink);
            Row(14, -3, 3, Ink);
            Row(15, -1, 1, Amber);
            Row(13, -2, 2, Gold);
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
