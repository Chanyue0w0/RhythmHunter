using FMOD;
using UnityEngine;

namespace RhythmHunter.RhythmDemo
{
    public sealed partial class FmodBeatClock
    {
        [Header("Combo Music Tone")]
        [SerializeField, Range(1000, 22000)] private float progressionLowCutoffHz = 6500;
        [SerializeField, Range(-12, 0)] private float progressionLowGainDb = -2.5f;
        private DSP progressionFilter;
        private ChannelGroup progressionGroup;
        private bool progressionEnabled, progressionErrorReported;
        private float progressionIntensity = 1;
        private float appliedProgressionIntensity = float.NaN;
        private float appliedLowCutoff = float.NaN;
        private float ProgressionGain => progressionEnabled
            ? Mathf.Pow(10, Mathf.Lerp(progressionLowGainDb, 0, progressionIntensity) / 20) : 1;
        public bool MusicProgressionFilterAttached => progressionFilter.hasHandle();

        // A per-event DSP keeps the mixed song usable without changing banks or other audio buses.
        public void SetMusicProgression(float intensity, bool enabled)
        {
            progressionIntensity = Mathf.Clamp01(intensity); progressionEnabled = enabled;
            if (!enabled) ReleaseProgressionFilter();
        }

        private void UpdateMusicProgression()
        {
            if (!progressionEnabled || !IsPlaying) return;
            if (!progressionFilter.hasHandle())
            {
                // Studio creates the channel group asynchronously after the event starts.
                if (musicInstance.getChannelGroup(out progressionGroup) != RESULT.OK) return;
                var result = progressionGroup.getSystemObject(out var core);
                if (result == RESULT.OK) result = core.createDSPByType(DSP_TYPE.LOWPASS_SIMPLE, out progressionFilter);
                if (result == RESULT.OK) result = progressionGroup.addDSP((int)CHANNELCONTROL_DSP_INDEX.TAIL, progressionFilter);
                if (result != RESULT.OK)
                {
                    ReleaseProgressionFilter();
                    if (!progressionErrorReported)
                    {
                        progressionErrorReported = true;
                        UnityEngine.Debug.LogWarning("[Music Progression] Filter unavailable: " + result, this);
                    }
                    return;
                }
            }
            if (Mathf.Approximately(appliedProgressionIntensity, progressionIntensity) && Mathf.Approximately(appliedLowCutoff, progressionLowCutoffHz)) return;
            appliedProgressionIntensity = progressionIntensity;
            appliedLowCutoff = progressionLowCutoffHz;
            float cutoff = Mathf.Exp(Mathf.Lerp(Mathf.Log(progressionLowCutoffHz), Mathf.Log(22000), progressionIntensity));
            progressionFilter.setParameterFloat((int)DSP_LOWPASS_SIMPLE.CUTOFF, cutoff);
            progressionFilter.setBypass(progressionIntensity >= .9999f);
        }

        private void ReleaseProgressionFilter()
        {
            appliedProgressionIntensity = float.NaN;
            if (progressionFilter.hasHandle())
            {
                if (progressionGroup.hasHandle()) progressionGroup.removeDSP(progressionFilter);
                progressionFilter.release(); progressionFilter.clearHandle();
            }
            progressionGroup.clearHandle();
        }
    }
}
