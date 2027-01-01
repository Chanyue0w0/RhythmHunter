using System;
using System.Collections.Generic;
using UnityEngine;

namespace RhythmHunter.FightDemo
{
    [CreateAssetMenu(menuName = "Rhythm Hunter/Boss Rhythm Chart")]
    public sealed class FightBossRhythmChart : ScriptableObject
    {
        public const double CounterIntervalBeats = .25;
        public enum Lane { Left, Middle, Right }
        [Serializable] public struct Note
        {
            [Min(0)] public float arrivalBeat; // Heavy uses half a chart step per music beat.
            public Lane lane;
            public bool counter;
            [Tooltip("Single full-width parry. All three heroes strike together.")]
            public bool teamCounter;
            [HideInInspector] // Legacy chart data. Each gold gem now resolves exactly once.
            [Range(1, 32)] public int holdTicks;
            public int TickCount => 1;
            public double Duration => (TickCount - 1) * CounterIntervalBeats;
            [Tooltip("Positive = later, negative = earlier. Song milliseconds, separate from input calibration.")]
            public float offsetMs;
            public bool useFreeTime;
            [Min(0), Tooltip("Seconds after Normal_End, including the transition.")]
            public double timeSeconds;
            public double EffectiveBeat(double msPerBeat, double currentBeat, double sectionTimeMs) =>
                useFreeTime ? currentBeat + (timeSeconds * 1000 + offsetMs - sectionTimeMs) / msPerBeat
                    : arrivalBeat + offsetMs / msPerBeat;
        }
        [Tooltip("First dive hits one beat after resistance. Space the three dive hits one beat apart.")]
        public bool unitedFinish;
        [Tooltip("Arrivals relative to Normal_End, including the transition. Overlapping windows are allowed; one press selects the nearest unjudged note in its lane.")]
        public List<Note> notes = new();
        [Min(.25f)] public float travelBeats = 2;
        [Min(.1f)] public float animationBeats = 1;
        public bool Validate(out string error)
        {
            var occupied = new HashSet<string>();
            foreach (var note in notes)
                if ((note.counter && note.teamCounter) || float.IsNaN(note.arrivalBeat) || float.IsInfinity(note.arrivalBeat) || note.arrivalBeat < 0 || (int)note.lane < 0 || (int)note.lane > 2 ||
                    float.IsNaN(note.offsetMs) || float.IsInfinity(note.offsetMs) ||
                    double.IsNaN(note.timeSeconds) || double.IsInfinity(note.timeSeconds) || note.timeSeconds < 0 ||
                    !occupied.Add(note.useFreeTime ? $"time:{note.timeSeconds:R}:{note.offsetMs:R}" : $"beat:{note.arrivalBeat}:{note.offsetMs:R}"))
                { error = "Invalid or duplicate arrival. Times must be finite and nonnegative; each arrival has only one lane."; return false; }
            if (travelBeats <= 0 || animationBeats <= 0) { error = "Travel/animation beats must be positive."; return false; }
            error = null; return true;
        }
        public bool ValidateTiming(double msPerBeat, double currentBeat, double sectionTimeMs, double windowMs, out string error)
        {
            if (!Validate(out error)) return false;
            var times = new List<(double start, double end, Note note)>();
            foreach (var note in notes)
            {
                double start = note.EffectiveBeat(msPerBeat, currentBeat, sectionTimeMs);
                times.Add((start, start + note.Duration, note));
            }
            times.Sort((a, b) => a.start.CompareTo(b.start));
            var active = new List<(double end, Lane lane)>(2);
            for (int i = 0; i < times.Count; i++)
            {
                var (start, end, note) = times[i];
                if (start < 0 || (i > 0 && (start - times[i - 1].start) * msPerBeat < .001))
                { error = "Notes must start after Normal_End with distinct arrivals."; return false; }
                for (int j = active.Count - 1; j >= 0; j--)
                    if ((start - active[j].end) * msPerBeat >= .001) active.RemoveAt(j);
                if (active.Count >= 2 || (active.Count == 1 && (end <= start || active[0].lane == note.lane)))
                { error = "Only two staggered counter holds on different lanes may overlap."; return false; }
                if (end > start) active.Add((end, note.lane));
            }
            return true;
        }
        public void GeneratePrototype()
        {
            notes.Clear(); int count = 0;
            // Deliberate phrases: spacious introduction, alternating lanes, short rests, dense finale.
            int[] pattern = { 0, 2, 1, 0, 1, 2, 0, 2, 1, 2, 0, 1 };
            for (int beat = 16; beat <= 110;)
            {
                if ((beat >= 64 && beat < 68) || (beat >= 96 && beat < 100)) { beat++; continue; }
                notes.Add(new Note { arrivalBeat = beat, lane = (Lane)pattern[count++ % pattern.Length] });
                beat += beat < 32 ? 4 : beat < 64 ? 2 : 1;
            }
        }
    }
}
