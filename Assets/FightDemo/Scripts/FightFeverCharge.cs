using System;
using System.Collections.Generic;
using UnityEngine;

namespace RhythmHunter.FightDemo
{
    [Serializable]
    public sealed class FightFeverCharge
    {
        [Min(1)] public float limitBeats = 16;
        [Min(1)] public int requiredHits = 16;
        public sealed class Note { public double Beat; public bool Hit; }
        private readonly List<Note> notes = new();
        public IReadOnlyList<Note> Notes => notes;
        public float Progress => Mathf.Clamp01((float)Hits / Mathf.Max(1, requiredHits));
        public int Hits { get; private set; }
        public double Elapsed { get; private set; }
        public bool Won => Hits >= Mathf.Max(1, requiredHits);
        public bool Expired => !Won && Elapsed >= limitBeats;
        private double firstBeat;
        private int level;
        public void Reset(double firstNote = 1)
        {
            Hits = 0; Elapsed = 0; level = 0; firstBeat = firstNote;
            notes.Clear(); AddNotes(firstBeat, 1);
        }
        private void AddNotes(double from, int division)
        {
            for (double beat = from; beat < limitBeats - .000001; beat += 1d / division)
                notes.Add(new Note { Beat = beat });
        }
        public void Advance(double beats)
        {
            if (!Won && !Expired && beats > 0) Elapsed += beats;
        }
        public bool Press(double window = .18)
        {
            if (Won || Expired) return false;
            for (int i = 0; i < notes.Count; i++)
            {
                var note = notes[i];
                double spacing = i + 1 < notes.Count ? notes[i + 1].Beat - note.Beat : 1;
                if (i > 0) spacing = Math.Min(spacing, note.Beat - notes[i - 1].Beat);
                double tolerance = Math.Min(window, spacing * .4);
                if (note.Hit || Math.Abs(note.Beat - Elapsed) > tolerance) continue;
                note.Hit = true; Hits++;
                if (Hits % 6 == 0 && level < 2)
                {
                    level++;
                    // Announce denser notes at least one main beat ahead, on the song's grid.
                    double transition = firstBeat + Math.Floor(Math.Max(Elapsed, note.Beat) - firstBeat + .000001) + 2;
                    notes.RemoveAll(n => n.Beat >= transition - .000001);
                    AddNotes(transition, 1 << level);
                }
                return true;
            }
            return false;
        }
    }
}
