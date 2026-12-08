using System;

namespace RhythmHunter.FightDemo
{
    // One shared streak per song beat, independent of which hero was called.
    public sealed class FightMusicCombo
    {
        public int Count { get; private set; }
        public long LastAcceptedBeat { get; private set; } = long.MinValue;
        private double expectedBeat = double.NaN;
        private bool eligible;

        public void Reset()
        {
            Count = 0; LastAcceptedBeat = long.MinValue;
            expectedBeat = double.NaN; eligible = false;
        }

        public void SetEligible(bool value, double now)
        {
            if (value && !eligible && Count > 0) expectedBeat = Math.Ceiling(now);
            if (!value) expectedBeat = double.NaN;
            eligible = value;
        }

        public void Advance(double now, double lateWindowBeats)
        {
            if (eligible && Count > 0 && !double.IsNaN(expectedBeat) && now > expectedBeat + lateWindowBeats)
                Miss();
        }

        public bool Accept(long beat)
        {
            if (!eligible || beat <= LastAcceptedBeat) return false;
            if (!double.IsNaN(expectedBeat) && beat > expectedBeat) Count = 0;
            Count = Count == int.MaxValue ? Count : Count + 1;
            LastAcceptedBeat = beat; expectedBeat = beat + 1;
            return true;
        }

        public void Miss()
        {
            if (!eligible) return;
            Count = 0; expectedBeat = double.NaN;
        }
    }
}
