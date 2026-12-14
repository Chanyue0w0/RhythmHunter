using System;
using UnityEngine;
using RhythmHunter.RhythmDemo;

namespace RhythmHunter.FightDemo
{
    public static class FightMusicPreferences
    {
        [Serializable] public sealed class Settings
        {
            public int schema = 3;
            public BattleMusicVersion version = BattleMusicVersion.Original;
            public float volume = .673f, riseBeats = 2, fallBeats = 4;
            public float rewardRiseBeats = 1;
        }
        public static bool IsValidation { get; private set; }
        public static string StorageKey => IsValidation ? "RhythmHunter.Music.Validation.v1" : "RhythmHunter.Music.v1";
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Initialize()
        {
            IsValidation = Array.Exists(Environment.GetCommandLineArgs(), a => a == "--music-validation");
#if UNITY_EDITOR
            if (System.IO.Directory.Exists("Temp"))
                foreach (var path in System.IO.Directory.EnumerateFiles("Temp", "*.request"))
                    if (path.Contains("Validation") || path.Contains("FeverPlay")) IsValidation = true;
            if (IsValidation) PlayerPrefs.DeleteKey(StorageKey);
#endif
        }
        public static Settings Load()
        {
            if (!PlayerPrefs.HasKey(StorageKey)) return null;
            try
            {
                var value = JsonUtility.FromJson<Settings>(PlayerPrefs.GetString(StorageKey));
                if (value == null || value.schema < 1 || value.schema > 3 || !Enum.IsDefined(typeof(BattleMusicVersion), value.version) ||
                    float.IsNaN(value.volume) || float.IsInfinity(value.volume) ||
                    float.IsNaN(value.riseBeats) || float.IsInfinity(value.riseBeats) ||
                    float.IsNaN(value.fallBeats) || float.IsInfinity(value.fallBeats) ||
                    float.IsNaN(value.rewardRiseBeats) || float.IsInfinity(value.rewardRiseBeats)) return null;
                // Return existing players to the original mix once, retaining their volume and timing.
                if (value.schema == 1) value.rewardRiseBeats = 1;
                if (value.schema < 3) { value.schema = 3; value.version = BattleMusicVersion.Original; }
                value.volume = Mathf.Clamp01(value.volume);
                value.riseBeats = Mathf.Clamp(value.riseBeats,.1f,16);
                value.fallBeats = Mathf.Clamp(value.fallBeats,.1f,16);
                value.rewardRiseBeats = Mathf.Clamp(value.rewardRiseBeats,.1f,16);
                return value;
            }
            catch (ArgumentException) { return null; }
        }
        public static void Save(Settings settings) => PlayerPrefs.SetString(StorageKey, JsonUtility.ToJson(settings));
    }
}
