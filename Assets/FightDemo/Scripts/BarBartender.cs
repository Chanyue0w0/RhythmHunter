using RhythmHunter.RhythmDemo;
using UnityEngine;

namespace RhythmHunter.FightDemo
{
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class BarBartender : MonoBehaviour
    {
        [SerializeField] Sprite[] idle, wink;
        [SerializeField] Vector2Int winkInterval = new(4, 9);
        [SerializeField] Vector2Int restBeats = new(6, 12);
        [SerializeField, Min(1)] int slideBeats = 2;
        [SerializeField, Min(0)] float travel = 1.45f;

        readonly System.Random random = new();
        SpriteRenderer body;
        FmodBeatClock clock;
        Vector3 home;
        long previousBeat = long.MinValue, nextWink, nextSlide, slideStart;
        float from, to;
        int stop;
        bool blinking, sliding;

        public void Initialize(FmodBeatClock music, SpriteRenderer counter)
        {
            clock = music;
            body = GetComponent<SpriteRenderer>();
            body.sortingOrder = counter.sortingOrder - 1;
            home = transform.localPosition;
        }

        int Interval(Vector2Int range)
        {
            int min = Mathf.Max(1, range.x);
            return random.Next(min, Mathf.Max(min, range.y) + 1);
        }

        void LateUpdate()
        {
            if (!body || Time.timeScale == 0 || (clock && clock.IsPaused)) return;
            if (clock && clock.TryGetBeatPosition(out long beat, out float phase))
                Sample(beat, phase);
            else if (!clock || !clock.HasTimingAnchor)
            {
                float time = Time.time * 2;
                Sample(Mathf.FloorToInt(time), time % 1);
            }
        }

        void Sample(long beat, float phase)
        {
            if (beat != previousBeat)
            {
                // Reschedule on music restart or when switching from the fallback clock.
                if (previousBeat == long.MinValue || beat < previousBeat || beat > previousBeat + 1)
                {
                    nextWink = beat + Interval(winkInterval);
                    nextSlide = beat + Interval(restBeats);
                    sliding = false;
                    transform.localPosition = home + Vector3.right * to;
                }
                previousBeat = beat;
                blinking = beat >= nextWink;
                if (blinking) nextWink = beat + Interval(winkInterval);
                if (beat >= nextSlide)
                {
                    // Roll between adjacent stops so the bartender always stays behind the bar.
                    stop = stop == 0 ? (random.Next(2) == 0 ? -1 : 1) : 0;
                    from = to;
                    to = stop * travel;
                    slideStart = beat;
                    sliding = true;
                    nextSlide = beat + slideBeats + Interval(restBeats);
                }
            }
            int frame = 2 - Mathf.Abs(2 - Mathf.FloorToInt(phase * 4));
            body.sprite = (blinking ? wink : idle)[frame];
            if (!sliding) return;
            float progress = (beat - slideStart + phase) / Mathf.Max(1, slideBeats);
            transform.localPosition = home + Vector3.right * Mathf.SmoothStep(from, to, progress);
            if (progress >= 1) sliding = false;
        }
    }
}
