using FMOD;
using FMODUnity;
using UnityEngine;

namespace RhythmHunter.FightDemo
{
    public sealed partial class FightAudioPlayer
    {
        Sound bubble;
        Channel poisonChannel;

        // Short pitched bubble, cached in FMOD Core so the bank and music event stay untouched.
        internal void PlayPoison(float gain, int stage)
        {
            if (!soundEnabled || !isActiveAndEnabled || gain<=0 || Paused(false) || !RuntimeManager.IsInitialized) return;
            var core = RuntimeManager.CoreSystem;
            if (!bubble.hasHandle())
            {
                const int rate = 24000, count = 3600;
                byte[] data = new byte[count*2];
                for (int i=0;i<count;i++)
                {
                    float t = i/(float)rate;
                    float envelope = Mathf.Min(1,t*250)*Mathf.Pow(1-i/(float)count,3);
                    float phase = Mathf.PI*2*(170*t+1800*t*t);
                    short v = (short)(20000*envelope*(Mathf.Sin(phase)+.18f*Mathf.Sin(2*phase)));
                    data[i*2] = (byte)v;
                    data[i*2+1] = (byte)(v>>8);
                }
                var info = new CREATESOUNDEXINFO {
                    cbsize = System.Runtime.InteropServices.Marshal.SizeOf<CREATESOUNDEXINFO>(),
                    length = (uint)data.Length, numchannels = 1, defaultfrequency = rate, format = SOUND_FORMAT.PCM16
                };
                if (core.createSound(data,MODE.OPENMEMORY|MODE.OPENRAW,ref info,out bubble)!=RESULT.OK) return;
            }
            if (core.playSound(bubble,default,true,out poisonChannel)!=RESULT.OK) return;
            poisonChannel.setPitch(stage==0 ? .65f : .94f+stage*.06f);
            poisonChannel.setVolume(gain*masterVolume);
            poisonChannel.setPaused(false);
        }

        private void StopPoison()
        {
            if (poisonChannel.hasHandle()) { poisonChannel.stop(); poisonChannel.clearHandle(); }
            if (bubble.hasHandle()) { bubble.release(); bubble.clearHandle(); }
        }
    }
}
