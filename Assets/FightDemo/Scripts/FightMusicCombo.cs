namespace RhythmHunter.FightDemo
{
    // One successful input per song beat. Silence preserves the streak.
    public sealed class FightMusicCombo
    {
        public int Count { get; private set; }
        public int TotalSuccesses { get; private set; }
        public long LastAcceptedBeat { get; private set; } = long.MinValue;
        private bool eligible;

        public void Reset()
        {
            Count = 0; TotalSuccesses = 0; LastAcceptedBeat = long.MinValue;
            eligible = false;
        }

        public void SetEligible(bool value) => eligible = value;

        public bool Accept(long beat)
        {
            if (!eligible || beat <= LastAcceptedBeat) return false;
            Count = Count == int.MaxValue ? Count : Count + 1;
            TotalSuccesses = TotalSuccesses == int.MaxValue ? TotalSuccesses : TotalSuccesses + 1;
            LastAcceptedBeat = beat;
            return true;
        }

        public void Miss()
        {
            if (!eligible) return;
            Break();
        }

        // Actual damage breaks the streak even while normal input is suspended.
        public void Break() => Count = 0;
    }
}
