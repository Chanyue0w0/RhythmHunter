using UnityEngine;
using UnityEngine.UI;

namespace RhythmHunter.FightDemo
{
    // One reusable mesh, including the outline. No font atlas or per-hit object creation.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class FightMissPopup : MaskableGraphic
    {
        private static readonly string[] Rows =
        {
            "#...# ### .#### .####",
            "##.## .#. #.... #....",
            "#.#.# .#. #.... #....",
            "#...# .#. .###. .###.",
            "#...# .#. ....# ....#",
            "#...# .#. ....# ....#",
            "#...# ### ####. ####."
        };
        const float Pixel = 10f / 3f;
        const float Duration = .38f;
        private float elapsed;
        private Vector2 origin;

        public void Show(RectTransform stone)
        {
            elapsed = 0;
            rectTransform.sizeDelta = new Vector2(Rows[0].Length + 2, Rows.Length + 2) * Pixel;
            origin = Vector2.up * (stone.rect.height * .5f + rectTransform.sizeDelta.y * .5f + 6);
            gameObject.SetActive(true);
            Advance(0);
        }

        public void Advance(float seconds)
        {
            elapsed += seconds;
            float t = Mathf.Clamp01(elapsed / Duration);
            if (t >= 1) { gameObject.SetActive(false); return; }
            rectTransform.anchoredPosition = origin + Vector2.up * Mathf.Round(52 * t * (2 - t));
            canvasRenderer.SetAlpha(1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.32f, 1, t)));
        }

        static bool Filled(int x, int y) =>
            y >= 0 && y < Rows.Length && x >= 0 && x < Rows[y].Length && Rows[y][x] == '#';

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            for (int y = -1; y <= Rows.Length; y++)
            for (int x = -1; x <= Rows[0].Length; x++)
            {
                bool ink = Filled(x, y);
                if (!ink && !Filled(x-1,y) && !Filled(x+1,y) && !Filled(x,y-1) && !Filled(x,y+1)) continue;
                Color32 tint = ink ? new Color32(255, 52, 63, 255) : new Color32(39, 6, 16, 255);
                float left = (x - Rows[0].Length * .5f) * Pixel;
                float top = (Rows.Length * .5f - y) * Pixel;
                int i = mesh.currentVertCount;
                mesh.AddVert(new Vector3(left, top), tint, Vector2.zero);
                mesh.AddVert(new Vector3(left + Pixel, top), tint, Vector2.zero);
                mesh.AddVert(new Vector3(left + Pixel, top - Pixel), tint, Vector2.zero);
                mesh.AddVert(new Vector3(left, top - Pixel), tint, Vector2.zero);
                mesh.AddTriangle(i, i+1, i+2);
                mesh.AddTriangle(i, i+2, i+3);
            }
        }
    }
}
