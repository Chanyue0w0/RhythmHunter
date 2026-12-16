using UnityEngine;
using UnityEngine.UI;
using RhythmHunter.RhythmDemo;

namespace RhythmHunter.FightDemo
{
    // All edges share one FFT sample and a single UI mesh.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class FightComboSpectrum : MaskableGraphic
    {
        private FightComboSpectrum() => useLegacyMeshGeneration = false;
        private const int Bands = 44;
        private readonly float[] bins = new float[512];
        private readonly float[] levels = new float[Bands];
        private float strength, heightLimit, opacity;
        private float hitAge = 1, hitPower, hitHeight;
        public float Impact => hitPower * Pulse(hitAge);
        private FmodBeatClock source;
        public float Strength => strength;
        public float Peak { get; private set; }

        // A fast attack and a longer release, measured in beats.
        private static float Pulse(float age)
        {
            if (age >= .5f) return 0;
            if (age < .07f) return Mathf.Lerp(.72f, 1, age / .07f);
            float remaining = 1 - (age - .07f) / .43f;
            return remaining * remaining;
        }

        public void Display(FmodBeatClock clock, int combo, int fullAt, float maxHeight, bool hit, float extraHeight)
        {
            if (clock != source)
            {
                if (source) source.ReleaseMusicSpectrum();
                source = clock;
            }
            if (!source || !source.IsPlaying) { ClearSpectrum(); return; }
            if (source.IsPaused) return;
            float progress = Mathf.Clamp01(combo / (float)Mathf.Max(1, fullAt));
            float target = combo > 0 ? Mathf.Lerp(.2f, 1, progress) : 0;
            float dt = Time.unscaledDeltaTime;
            hitHeight = extraHeight;
            if (combo <= 0 || extraHeight <= 0 || source.MusicVolume <= 0)
                hitPower = 0;
            else if (hit)
            {
                hitAge = 0;
                hitPower = Mathf.Lerp(.35f, 1, progress);
            }
            else
                hitAge = Mathf.Min(1, hitAge + dt * 1000 / Mathf.Max(1, (float)source.MillisecondsPerBeat));
            strength = Mathf.MoveTowards(strength, target, dt * (target > strength ? 4 : 2.5f));
            if (strength <= 0) { ClearSpectrum(); return; }
            // Ease in over the first half of the streak. Even the hit flash uses this envelope.
            float fadeIn = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0, .5f, progress));
            float targetOpacity = .64f * fadeIn;
            float beatDelta = dt * 1000 / Mathf.Max(1, (float)source.MillisecondsPerBeat);
            opacity = Mathf.Lerp(opacity, targetOpacity, 1 - Mathf.Exp(-4 * beatDelta));
            heightLimit = maxHeight;
            int count = source.ReadMusicSpectrum(bins);
            Peak = 0;
            int start = 1;
            for (int i = 0; i < Bands; i++)
            {
                int end = Mathf.Max(start + 1, Mathf.RoundToInt(Mathf.Pow(480f,(i+1f)/Bands)));
                float amplitude = 0;
                for (int j = start; j < end && j < count; j++) amplitude = Mathf.Max(amplitude,bins[j]);
                start = end;
                float next = Mathf.Clamp01((20 * Mathf.Log10(Mathf.Max(1e-6f,amplitude)) + 72) / 53);
                float response = next > levels[i] ? 30 : 7;
                levels[i] = Mathf.Lerp(levels[i],next,1-Mathf.Exp(-response*dt));
                Peak = Mathf.Max(Peak, levels[i]);
            }
            SetVerticesDirty();
        }

        private void ClearSpectrum()
        {
            if (source) source.ReleaseMusicSpectrum();
            source = null;
            strength = Peak = hitPower = opacity = 0;
            hitAge = 1;
            System.Array.Clear(levels,0,levels.Length);
            SetVerticesDirty();
        }

        protected override void OnDisable()
        {
            ClearSpectrum();
            base.OnDisable();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            float impact = Impact;
            if (strength <= 0 || (Peak < .005f && impact <= 0)) return;
            Rect r = rectTransform.rect;
            float pitch = r.width / (2 * Bands);
            float row = r.height / Bands;
            float cap = Mathf.Min(r.height * heightLimit, r.width * .09f);
            float lift = impact * Mathf.Min(r.height * hitHeight, r.width * .07f);
            float visibility = opacity * Mathf.Max(impact, strength * Mathf.Clamp01(Peak * 4));
            for (int i = 0; i < Bands; i++)
            {
                float u = (i + .5f) / Bands;
                float level = levels[i];
                float amplitude = cap * (.23f + .77f * strength) * (.12f + level * .88f)
                    + lift * (.6f + .4f * level);
                float alpha = visibility * (.65f + .35f * level);
                // Keep the strongest side motion away from corner HUD and timing marks.
                float sideShape = Mathf.Sin(Mathf.PI * u);
                float reach = Mathf.Min(r.width * .034f, amplitude * .28f) * (.15f + .85f * sideShape);
                float top = Mathf.Min(r.height * .027f, amplitude * .12f) * (1 - .65f * u);
                // Leave the central 50% of the bottom edge clear, including at peak impact.
                float fade = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.12f, .5f, u));
                float bottom = Mathf.Min(r.height * .014f, amplitude * .065f) * fade;
                for (int side = 0; side < 2; side++)
                {
                    bool left = side == 0;
                    float x = left ? r.xMin : r.xMax;
                    float center = x + (left ? 1 : -1) * (i + .5f) * pitch;
                    Band(mesh, x, r.yMin + (i + .5f) * row, left ? Vector2.right : Vector2.left,
                        row, reach, alpha * (.45f + .55f * sideShape));
                    Band(mesh, center, r.yMax, Vector2.down, pitch, top, alpha * .52f);
                    Band(mesh, center, r.yMin, Vector2.up, pitch, bottom, alpha * .32f * fade);
                }
            }
        }

        private static void Band(VertexHelper mesh, float x, float y, Vector2 inward, float pitch, float length, float alpha)
        {
            if (length < .5f || alpha < 1f / 255) return;
            float size = Mathf.Max(2, 2 * Mathf.Round(pitch * .21f));
            float step = size + Mathf.Max(1, Mathf.Round(size * .25f));
            Vector2 origin = new Vector2(Mathf.Round(x), Mathf.Round(y));
            Vector2 half = new Vector2(inward.y, -inward.x) * (size * .5f);
            // Fade the last whole pixel block instead of stretching it between steps.
            for (float d = 0; d < length; d += step)
            {
                float coverage = Mathf.Clamp01((length - d) / size);
                Color tint = d + step >= length
                    ? new Color(.82f, .96f, 1, alpha * coverage)
                    : new Color(.46f, .78f, .96f, alpha * .84f);
                Vector2 start = origin + inward * d;
                Bar(mesh, start, start + inward * size, half, tint);
            }
        }

        private static void Bar(VertexHelper mesh, Vector2 start, Vector2 end, Vector2 half, Color tint)
        {
            int index = mesh.currentVertCount;
            mesh.AddVert(start - half,tint,Vector2.zero);
            mesh.AddVert(end - half,tint,Vector2.zero);
            mesh.AddVert(end + half,tint,Vector2.zero);
            mesh.AddVert(start + half,tint,Vector2.zero);
            mesh.AddTriangle(index,index+1,index+2);
            mesh.AddTriangle(index,index+2,index+3);
        }
    }
}
