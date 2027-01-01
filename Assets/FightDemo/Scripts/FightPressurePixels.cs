using UnityEngine;
using UnityEngine.UI;

namespace RhythmHunter.FightDemo
{
    // Reuse the bar's Image bounds so the countdown, shake and break trail share one timeline.
    [RequireComponent(typeof(Image))]
    public sealed class FightPressurePixels : BaseMeshEffect
    {
        public enum Part { Track, Fill, End }
        public Part part;
        static readonly Color ink = new Color32(13, 3, 11, 255);
        static readonly Color shadow = new Color32(85, 4, 31, 255);

        public override void ModifyMesh(VertexHelper mesh)
        {
            if (!IsActive()) return;
            var r = graphic.rectTransform.rect;
            mesh.Clear();
            if (r.width <= 0 || r.height <= 0) return;
            Color tint = graphic.color;
            float x = r.xMin, y = r.yMin;
            const float border = 2;
            if (part == Part.Track)
            {
                Quad(mesh, x-border, y-border, r.xMax+border, r.yMax+border, ink);
                Quad(mesh, x, y, r.xMax, r.yMax, tint);
                return;
            }
            if (part == Part.End)
            {
                Quad(mesh, x-border, y-border, r.xMax+border, r.yMax+border, ink);
                float cap = Mathf.Min(5, r.height / 3);
                Quad(mesh, x, y, r.xMax, y+cap, new Color32(172, 9, 43, 255));
                Quad(mesh, x, y+cap, r.xMax, r.yMax-cap, new Color32(249, 32, 51, 255));
                Quad(mesh, x, r.yMax-cap, r.xMax, r.yMax, tint);
                return;
            }

            // Mirror flat-colour bands around the skull. Drop bands as the timer gets narrow.
            int steps = Mathf.Clamp(Mathf.FloorToInt(r.width / 12), 0, 6);
            float cell = r.width / (2 * steps + 1);
            Color hot = Color.Lerp(tint, new Color(1, .83f, .59f, tint.a), .52f);
            for (int i = -steps; i <= steps; i++)
            {
                float distance = Mathf.Abs(i) / (float)Mathf.Max(1, steps);
                Color c = distance < .5f ? Color.Lerp(hot, tint, distance*2)
                    : Color.Lerp(tint, shadow, (distance-.5f)*2);
                c.a = tint.a;
                Quad(mesh, x+(i+steps)*cell, y, x+(i+steps+1)*cell, r.yMax, c);
            }
        }

        static void Quad(VertexHelper mesh, float l, float b, float r, float t, Color32 color)
        {
            int n = mesh.currentVertCount;
            mesh.AddVert(new Vector3(l,b), color, Vector2.zero);
            mesh.AddVert(new Vector3(l,t), color, Vector2.zero);
            mesh.AddVert(new Vector3(r,t), color, Vector2.zero);
            mesh.AddVert(new Vector3(r,b), color, Vector2.zero);
            mesh.AddTriangle(n,n+1,n+2);
            mesh.AddTriangle(n,n+2,n+3);
        }
    }
}
