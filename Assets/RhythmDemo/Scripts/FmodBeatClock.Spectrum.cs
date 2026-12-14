using System;
using System.Runtime.InteropServices;
using FMOD;

namespace RhythmHunter.RhythmDemo
{
    public sealed partial class FmodBeatClock
    {
        private DSP musicFft;
        private ChannelGroup spectrumGroup;
        private IntPtr spectrumEvent;

        // Read only the header and first (mono) channel of FMOD's DSP_PARAMETER_FFT.
        // The full binding marshals a new 32-element pointer array on every poll.
        [StructLayout(LayoutKind.Sequential)]
        private struct SpectrumHeader
        {
            public int length, channels;
            public IntPtr samples;
        }

        public int ReadMusicSpectrum(float[] buffer)
        {
            if (!IsPlaying || paused || !isActiveAndEnabled || musicVolume <= 0) return 0;
            var source = layersBlend >= .5f && layersInstance.isValid() ? layersInstance : musicInstance;
            if (spectrumEvent != source.handle) ReleaseMusicSpectrum();
            if (!musicFft.hasHandle())
            {
                if (source.getChannelGroup(out spectrumGroup) != RESULT.OK ||
                    spectrumGroup.getSystemObject(out var core) != RESULT.OK ||
                    core.createDSPByType(DSP_TYPE.FFT, out musicFft) != RESULT.OK) return 0;
                musicFft.setParameterInt((int)DSP_FFT.WINDOWSIZE, 2048);
                musicFft.setParameterInt((int)DSP_FFT.DOWNMIX, (int)DSP_FFT_DOWNMIX_TYPE.MONO);
                if (spectrumGroup.addDSP((int)CHANNELCONTROL_DSP_INDEX.HEAD, musicFft) != RESULT.OK)
                {
                    ReleaseMusicSpectrum();
                    return 0;
                }
                spectrumEvent = source.handle;
            }
            if (musicFft.getParameterData((int)DSP_FFT.SPECTRUMDATA, out var data, out _) != RESULT.OK ||
                data == IntPtr.Zero) return 0;
            var header = Marshal.PtrToStructure<SpectrumHeader>(data);
            if (header.channels < 1 || header.samples == IntPtr.Zero || header.length <= 0) return 0;
            int count = Math.Min(buffer.Length, header.length);
            Marshal.Copy(header.samples, buffer, 0, count);
            return count;
        }

        public void ReleaseMusicSpectrum()
        {
            if (musicFft.hasHandle())
            {
                if (spectrumGroup.hasHandle()) spectrumGroup.removeDSP(musicFft);
                musicFft.release();
                musicFft.clearHandle();
            }
            spectrumGroup.clearHandle();
            spectrumEvent = IntPtr.Zero;
        }
    }
}
