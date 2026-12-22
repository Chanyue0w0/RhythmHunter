using UnityEngine;
using UnityEngine.InputSystem;

namespace RhythmHunter.RhythmDemo
{
    [DefaultExecutionOrder(-1500)]
    [RequireComponent(typeof(FmodBeatClock), typeof(FmodRhythmJudge))]
    public sealed class PulseMusicLab : MonoBehaviour
    {
        public enum Song { Astral, Heavy, Swift }
        [SerializeField] Song openingSong;
        [SerializeField] bool repeat = true;
        [SerializeField] bool click;
        FmodBeatClock clock;
        Song song;
        PulseTrack track;

        void Awake()
        {
            clock = GetComponent<FmodBeatClock>();
            Select(openingSong, false);
        }

        public void Select(Song next, bool restart = true)
        {
            song = next;
            track = song == Song.Heavy ? PulseTrack.Heavy :
                    song == Song.Swift ? PulseTrack.Swift : PulseTrack.Astral;
            if (restart) clock.StopMusic();
            clock.Configure(track.Path, 0, true, clock.MusicVolume);
            track.Apply(clock);
            clock.ConfigureStageSections(repeat);
            clock.BeatTappingEnabled = click;
            GetComponent<FmodRhythmJudge>().ResetDuplicateTracking();
            if (restart) clock.RestartMusic();
        }

        void Update()
        {
            var k = Keyboard.current;
            if (k == null) return;
            if (k.f1Key.wasPressedThisFrame) Select(Song.Astral);
            if (k.f2Key.wasPressedThisFrame) Select(Song.Heavy);
            if (k.f3Key.wasPressedThisFrame) Select(Song.Swift);
            if (k.pKey.wasPressedThisFrame) clock.SetPaused(!clock.IsPaused);
            if (k.cKey.wasPressedThisFrame) clock.BeatTappingEnabled = click = !click;
            if (k.bKey.wasPressedThisFrame) clock.JumpToBossSection();
            if (k.lKey.wasPressedThisFrame)
                repeat = clock.OvertimeMusicEnabled ? !clock.DisableOvertimeMusic() : clock.EnableOvertimeMusic();
        }

        void OnGUI()
        {
            clock.TryGetRawTimelinePositionMs(out int ms);
            var old = GUI.matrix;
            float scale = Screen.width / 1100f;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            GUI.Box(new Rect(0, 0, 1100, 46),
                $"F1 Astral    F2 Heavy    F3 Swift      |      P Pause    C Click    L Loop    B Boss      |      Space / A Tap music beat\n" +
                $"{song}    {ms / 1000f:F3}s     Beat {track.Beat(ms / 1000d):F2}     Boss {track.Seconds(track.BossBeat):F3}s     " +
                $"Loops {clock.CompletedMusicLoops}    Repeat {clock.OvertimeMusicEnabled}    Click {clock.BeatTappingEnabled}    {(clock.IsPaused ? "PAUSED" : clock.LastError)}");
            GUI.matrix = old;
        }
    }
}
