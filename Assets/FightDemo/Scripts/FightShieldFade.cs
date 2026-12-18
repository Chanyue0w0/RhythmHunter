using UnityEngine;
using System.Collections.Generic;
namespace RhythmHunter.FightDemo
{
    [DisallowMultipleComponent, DefaultExecutionOrder(200)]
    public sealed class FightShieldFade : MonoBehaviour
    {
        sealed class ParticleState
        {
            public ParticleSystem system;
            public ParticleSystem.Particle[] particles;
            public Color32[] colors;
            public int count;
        }
        readonly List<ParticleState> states = new();
        FightBattleEffect owner;
        SpriteRenderer[] sprites;
        Color[] spriteColors;
        float elapsed, duration, holdSeconds;
        bool begun;
        bool held;
        FightCombatController fight;
        float remainingBeats;
        int spawnFrame;
        internal void TrackAppearance(FightCombatController controller)
        {
            fight = controller;
            owner = GetComponent<FightBattleEffect>();
            remainingBeats = .5f;
            spawnFrame = Time.frameCount;
        }
        public void Hold() { Begin(1); held = true; }
        internal bool TryGetFrame(out Vector3 center, out float radius)
        {
            center = transform.position; radius = 1;
            foreach (var state in states)
            {
                var ps = state.system;
                if (!ps || ps.name != "Shield" || state.count == 0) continue;
                var main = ps.main;
                var space = main.simulationSpace == ParticleSystemSimulationSpace.Custom ? main.customSimulationSpace : ps.transform;
                center = main.simulationSpace == ParticleSystemSimulationSpace.World ? state.particles[0].position : space.TransformPoint(state.particles[0].position);
                var scale = main.scalingMode == ParticleSystemScalingMode.Hierarchy ? ps.transform.lossyScale : main.scalingMode == ParticleSystemScalingMode.Local ? ps.transform.localScale : Vector3.one;
                radius = state.particles[0].GetCurrentSize(ps) * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y)) * .5f;
                return true;
            }
            return false;
        }
        public float FadeProgress => Mathf.Clamp01(elapsed / Mathf.Max(.001f, duration));
        public void Begin(float seconds, float hold = .05f)
        {
            if (begun) return;
            begun = true; duration = Mathf.Max(.01f, seconds);
            holdSeconds = Mathf.Clamp(hold, 0, duration - .001f);
            owner = GetComponent<FightBattleEffect>(); owner?.RetainForFade();
            foreach (var ps in GetComponentsInChildren<ParticleSystem>(true))
            {
                // An instant guard may break before Unity emits even the first particle.
                // Capture the formed shield instead of freezing an empty/transparent frame.
                if (remainingBeats > 0 && ps.time < .12f) ps.Simulate(.12f,false,true,false);
                ps.Pause(false);
                var state = new ParticleState { system=ps, particles=new ParticleSystem.Particle[ps.main.maxParticles] };
                state.count=ps.GetParticles(state.particles); state.colors=new Color32[state.count];
                for(int i=0;i<state.count;i++)state.colors[i]=state.particles[i].startColor;
                states.Add(state);
            }
            sprites=GetComponentsInChildren<SpriteRenderer>(true); spriteColors=new Color[sprites.Length];
            for(int i=0;i<sprites.Length;i++)spriteColors[i]=sprites[i].color;
        }
        void LateUpdate()
        {
            if (begun) foreach(var state in states)if(state.system)state.system.Pause(false);
            if ((owner && owner.Frozen) || (fight && fight.BeatClock && fight.BeatClock.IsPaused)) return;
            if (remainingBeats > 0 && Time.frameCount == spawnFrame) return;
            Advance(Time.deltaTime);
        }
        internal void Advance(float seconds)
        {
            if (remainingBeats>0)
            {
                var clock = fight ? fight.BeatClock : null;
                float beatSeconds = clock && clock.MillisecondsPerBeat>0 ? (float)clock.MillisecondsPerBeat*.001f : .5f;
                remainingBeats = Mathf.Max(0,remainingBeats-seconds*(clock ? clock.MusicPitch : 1f)/beatSeconds);
            }
            if (!begun) return;
            if (!held) elapsed+=Mathf.Max(0,seconds);
            if (remainingBeats>0) elapsed=Mathf.Min(holdSeconds,elapsed);
            float alpha=1-Mathf.SmoothStep(0,1,Mathf.Clamp01((elapsed-holdSeconds)/Mathf.Max(.001f,duration-holdSeconds)));
            foreach(var state in states)
            {
                if(!state.system)continue;
                for(int i=0;i<state.count;i++)
                {
                    var c=state.colors[i];c.a=(byte)Mathf.RoundToInt(c.a*alpha);
                    state.particles[i].startColor=c;
                }
                state.system.SetParticles(state.particles,state.count);
            }
            for(int i=0;i<sprites.Length;i++)if(sprites[i]){var c=spriteColors[i];c.a*=alpha;sprites[i].color=c;}
            if(FadeProgress>=1)
            {
                if(owner)owner.Cancel();else{gameObject.SetActive(false);Destroy(gameObject);}
            }
        }
    }
}
