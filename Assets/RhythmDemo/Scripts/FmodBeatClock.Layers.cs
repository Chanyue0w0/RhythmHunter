using FMOD;
using FMOD.Studio;
using FMODUnity;
using UnityEngine;

namespace RhythmHunter.RhythmDemo
{
    public enum BattleMusicVersion { Original, Filtered, LayeredV2, LayeredV3 }

    public sealed partial class FmodBeatClock
    {
        // The authored event owns beats/markers; the companion receives identical transport commands.
        private Bank layersBank;
        private EventInstance layersInstance;
        public bool LayeredMusicAvailable => layersInstance.isValid();
        public BattleMusicVersion ActiveMusicVersion => requestedVersion;
        public bool TryGetLayerTimelinePositionMs(out int ms)
        {
            ms = 0;
            return layersInstance.isValid() && layersInstance.getTimelinePosition(out ms) == RESULT.OK;
        }
        private float layersBlend;
        private BattleMusicVersion requestedVersion = BattleMusicVersion.Original;
        private float requestedIntensity;
        private float lastMixIntensity = float.NaN, lastOriginalVolume = float.NaN, lastLayerVolume = float.NaN;
        private BattleMusicVersion lastMixVersion;
        private bool WantsLayers => requestedVersion == BattleMusicVersion.LayeredV2 || requestedVersion == BattleMusicVersion.LayeredV3;
        private static readonly string[] LayerParameters = { "DrumsGainDb", "BassGainDb", "GuitarGainDb", "TextureGainDb" };
        // Approved opening: leave space for Combo to add instruments and energy.
        // No loudness compensation: it previously made the low stage louder than full.
        private static readonly float[,] LayerWeights = { {.7f,.35f,.05f,.15f}, {.85f,.65f,.25f,.35f}, {1,.85f,.5f,.6f}, {1,1,.75f,.8f}, {1,1,1,1} };
        // Keep the whole arrangement quietly audible; unlocks bring each instrument forward.
        private static readonly float[,] RewardLayerWeights = { {1,.18f,.18f,.18f}, {1,1,.18f,.18f}, {1,1,1,.18f}, {1,1,1,1} };

        private EventInstance CreateBattleMusicInstance()
        {
            var original = RuntimeManager.CreateInstance(musicEventPath);
            if (musicEventPath != "event:/Ritual Slam _120_3") return original;
            var bytes = Resources.Load<TextAsset>("ComboMusicV2Bank");
            if (!bytes) { UnityEngine.Debug.LogWarning("[Combo Music] V2 bank missing; using original/filtered music.", this); return original; }
            var system = RuntimeManager.StudioSystem;
            var result = system.loadBankMemory(bytes.bytes, LOAD_BANK_FLAGS.NORMAL, out layersBank);
            if (result == RESULT.OK)
            {
                result = system.getEventByID(GUID.Parse("{fcf3ae75-47fb-50e1-9ae4-5575af308a93}"), out var description);
                if (result == RESULT.OK) result = description.createInstance(out layersInstance);
            }
            if (result != RESULT.OK)
            {
                ReleaseLayerBank();
                UnityEngine.Debug.LogWarning("[Combo Music] V2 unavailable: " + result, this);
            }
            layersBlend = WantsLayers && LayeredMusicAvailable ? 1 : 0;
            lastMixIntensity = lastOriginalVolume = lastLayerVolume = float.NaN;
            if (layersInstance.isValid()) layersInstance.setParameterByName("OriginalGainDb", -80, true);
            ApplyLayerMix();
            return original;
        }

        public void SetBattleMusic(BattleMusicVersion version, float intensity, bool enabled)
        {
            requestedVersion = enabled ? version : BattleMusicVersion.Original;
            requestedIntensity = Mathf.Clamp01(intensity);
            SetMusicProgression(intensity, enabled && (version == BattleMusicVersion.Filtered ||
                WantsLayers && !LayeredMusicAvailable));
        }

        private void PrepareLayerMusic()
        {
            if (!layersInstance.isValid()) return;
            layersBlend = WantsLayers ? 1 : 0;
            layersInstance.setPitch(musicPitch);
            layersInstance.setPaused(paused);
            layersInstance.setParameterByName(overtimeParameter, OvertimeMusicEnabled ? 1 : 0, true);
            ApplyLayerMix();
            SetEventMusicVolume(musicVolume * sectionGain * ProgressionGain);
        }

        private void UpdateLayerMix()
        {
            if (!layersInstance.isValid()) return;
            layersBlend = Mathf.MoveTowards(layersBlend, WantsLayers ? 1 : 0, Time.unscaledDeltaTime / .15f);
            ApplyLayerMix();
        }

        private RESULT SetEventMusicVolume(float volume)
        {
            float layerVolume = volume / ProgressionGain * layersBlend;
            if (layersInstance.isValid() && !Mathf.Approximately(layerVolume,lastLayerVolume))
            { if(layersInstance.setVolume(layerVolume)==RESULT.OK) lastLayerVolume=layerVolume; }
            float originalVolume=volume * (1 - layersBlend);
            if(Mathf.Approximately(originalVolume,lastOriginalVolume)) return RESULT.OK;
            var result=musicInstance.setVolume(originalVolume);
            if(result==RESULT.OK) lastOriginalVolume=originalVolume;
            return result;
        }

        private RESULT SetMusicTimelinePosition(int ms)
        {
            if (layersInstance.isValid()) layersInstance.setTimelinePosition(ms);
            return musicInstance.setTimelinePosition(ms);
        }

        private RESULT SetMusicLoopParameter(float value)
        {
            if (layersInstance.isValid()) layersInstance.setParameterByName(overtimeParameter, value, true);
            return musicInstance.setParameterByName(overtimeParameter, value, true);
        }

        private static float GainDb(float gain) => gain <= .0001f ? -80 : Mathf.Max(-80, 20 * Mathf.Log10(gain));
        private void ApplyLayerMix()
        {
            if (!layersInstance.isValid()) return;
            if (requestedVersion == lastMixVersion && Mathf.Approximately(requestedIntensity,lastMixIntensity)) return;
            lastMixVersion = requestedVersion;
            lastMixIntensity=requestedIntensity;
            var weights = requestedVersion == BattleMusicVersion.LayeredV3 ? RewardLayerWeights : LayerWeights;
            int intervals = weights.GetLength(0) - 1;
            float stage = requestedIntensity * intervals;
            int a = Mathf.Min(intervals - 1, Mathf.FloorToInt(stage)), b = a + 1;
            float t = stage - a;
            for (int i = 0; i < 4; i++)
                layersInstance.setParameterByName(LayerParameters[i], GainDb(Mathf.Lerp(weights[a,i], weights[b,i], t)), true);
        }

        private void ReleaseLayerBank()
        {
            if (layersInstance.isValid()) { layersInstance.stop(FMOD.Studio.STOP_MODE.IMMEDIATE); layersInstance.release(); layersInstance.clearHandle(); }
            if (layersBank.hasHandle()) { layersBank.unload(); layersBank.clearHandle(); }
            layersBlend = 0;
            lastMixIntensity = lastOriginalVolume = lastLayerVolume = float.NaN;
        }
    }
}
