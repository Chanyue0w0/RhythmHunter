using System;

namespace RhythmHunter.RhythmDemo
{
    // Matching FMOD tempo anchors from Docs/PulseLab/timing.json, in musical beats.
    public sealed class PulseTrack
    {
        public static readonly PulseTrack Astral = new PulseTrack(
            "event:/Ritual Slam _120_3", 96, 128, 119.713333,
            new[] { 0, 240 },
            new[] { 0.0d, 119.00826446280992d });
        public static readonly PulseTrack Heavy = new PulseTrack(
            "event:/Ritual Slam_120_3_Heavy", 120, 152, 123.69,
            new[] { 0, 4, 16, 40, 64, 120, 152, 216, 252 },
            new[] { 0.0d, 1.996d, 7.914d, 19.698d, 31.429d, 58.742270833333336d, 74.35245833333333d, 105.547d, 123.085d });
        public static readonly PulseTrack Swift = new PulseTrack(
            "event:/Ritual Slam_120_3_Swift", 96, 128, 115.57,
            new[] { 0, 16, 40, 72, 96, 128, 176, 208, 236 },
            new[] { 0.0d, 7.852d, 19.533d, 35.083d, 46.728541666666665d, 62.2409375d, 85.447d, 100.89d, 114.364d });

        public static PulseTrack Find(string path) =>
            path == Heavy.Path ? Heavy : path == Swift.Path ? Swift : path == Astral.Path ? Astral : null;

        public readonly string Path;
        public readonly int LoopBeat, BossBeat;
        public readonly double EndSeconds;
        readonly int[] beats;
        readonly double[] times;

        PulseTrack(string path, int loop, int boss, double end, int[] grid, double[] seconds)
        {
            Path = path;
            LoopBeat = loop;
            BossBeat = boss;
            EndSeconds = end;
            beats = grid;
            times = seconds;
        }

        public double Seconds(double beat)
        {
            int i = 0;
            while (i + 2 < beats.Length && beat >= beats[i + 1]) i++;
            return times[i] + (beat - beats[i]) * (times[i+1] - times[i]) / (beats[i+1] - beats[i]);
        }

        public double Beat(double seconds)
        {
            int i = 0;
            while (i + 2 < times.Length && seconds >= times[i + 1]) i++;
            return beats[i] + (seconds - times[i]) * (beats[i+1] - beats[i]) / (times[i+1] - times[i]);
        }

        static FmodBeatClock.SongMarker Marker(string label, double seconds) =>
            new FmodBeatClock.SongMarker { name = label, positionMs = (int)Math.Round(seconds * 1000) };

        public void Apply(FmodBeatClock clock)
        {
            clock.ConfigureOpeningTempo((float)(60 / Seconds(1)));
            clock.ConfigureSongMarkers(new[]
            {
                Marker("Overtime_Start", Seconds(LoopBeat)),
                Marker("Normal_End", Seconds(BossBeat)),
                Marker("Overtime_End", Seconds(BossBeat)),
                Marker("Boss_End", EndSeconds)
            });
        }
    }
}
