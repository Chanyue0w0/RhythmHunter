using System;
using System.Collections.Generic;
using UnityEngine;

namespace RhythmHunter.FightDemo
{
    // Reusable shield rupture + liquid spray. Particle collisions never resolve gameplay.
    [DefaultExecutionOrder(300)]
    public sealed class FightLiquidRetaliation : MonoBehaviour
    {
        [SerializeField] private Material ribbonMaterial, dropletMaterial;
        [SerializeField] private Color liquidColor = new(.08f, .62f, .96f, 1);
        [SerializeField] private Color highlightColor = new(.7f, .96f, 1, 1);
        [SerializeField, Min(.1f)] private float shieldRadius = 1.05f;
        [SerializeField, Min(.1f)] private float visualLifetime = .85f;
        [SerializeField] private bool showRuptureRing = false;
        private FightCombatController fight;
        private FightBattleEffect owner;
        private FightUnitSlot target;
        private Transform receiverAnchor;
        private Func<bool> valid;
        private Action impact;
        private float flightBeats, age, emissionAge;
        private double travelBeats;
        private int lastMs;
        private Vector3 origin, nozzle, end, right, up, forward;
        private bool impacted;
        
        private FightShieldFade shieldFrame;
        private Vector3 shieldAnchorOffset;
        internal void ReleaseShell() { if (age >= visualLifetime) owner.Cancel(); }
        private void UpdateShieldFrame()
        {
            if (shieldFrame && shieldFrame.TryGetFrame(out var center, out var radius))
            {
                origin = center; shieldRadius = radius;
                if (receiverAnchor) shieldAnchorOffset = center - receiverAnchor.position;
            }
            // Keep the same alignment after the original shield finishes fading.
            else if (receiverAnchor) origin = receiverAnchor.position + shieldAnchorOffset;
        }
        private void LateUpdate() { if (owner && !owner.Frozen) { UpdateShieldFrame(); Present(); } }
        private ParticleSystem droplets, fragments, mist;
        private readonly List<LineRenderer> shell = new(), ribbons = new();
        private Material fallbackMaterial;
        private readonly System.Random random = new(7319);
        public bool Impacted => impacted;
        public float FlightBeats => flightBeats;
        public Vector3 SprayOrigin => nozzle;
        public Vector3 ShieldOrigin => origin;
        public float EffectAge => age;
        public bool HasTarget => target != null;

        public void Initialize(FightCombatController controller, FightUnitSlot receiver, FightUnitSlot destination, Camera camera,
            float durationBeats, Func<bool> isValid, Action onImpact)
        {
            fight = controller; target = destination; receiverAnchor = receiver.CastEffectAnchor;
            valid = isValid; impact = onImpact; flightBeats = Mathf.Max(.01f, durationBeats);
            right = camera ? camera.transform.right : Vector3.right;
            up = camera ? camera.transform.up : Vector3.up;
            forward = camera ? camera.transform.forward : Vector3.forward;
            shieldFrame = receiver.BrokenShieldFrame;
            UpdateShieldFrame();
            nozzle = origin - right * shieldRadius * .72f;
            end = target ? target.ImpactEffectAnchor.position : nozzle;
            transform.position = origin;
            if (!ribbonMaterial || !dropletMaterial)
            {
                fallbackMaterial = new Material(Shader.Find("Sprites/Default"));
                if (!ribbonMaterial) ribbonMaterial = fallbackMaterial;
                if (!dropletMaterial) dropletMaterial = fallbackMaterial;
            }
            var renderer = receiver.CombatAnimator ? receiver.CombatAnimator.TargetRenderer : null;
            int layer = renderer ? renderer.sortingLayerID : 0;
            int order = renderer ? renderer.sortingOrder + 20 : 20;
            if (showRuptureRing)
                for (int i = 0; i < 3; i++) shell.Add(CreateLine("BubbleMembrane" + i, layer, order + i));
            for (int i = 0; i < 4; i++) ribbons.Add(CreateLine("LiquidRibbon" + i, layer, order + 4 + i));
            droplets = CreateParticles("LiquidDroplets", layer, order + 8, .18f, .12f);
            fragments = CreateParticles("BubbleFragments", layer, order + 9, .36f, .2f);
            mist = CreateParticles("ImpactSplash", layer, order + 10, .3f, .13f);
            owner = GetComponent<FightBattleEffect>() ?? gameObject.AddComponent<FightBattleEffect>();
            owner.Configure(fight, false, 0);
            fight.BeatClock.TryGetTimelinePositionMs(out lastMs);
            BurstRupture(); Present();
        }
        private LineRenderer CreateLine(string name, int layer, int order)
        {
            var obj = new GameObject(name); obj.transform.SetParent(transform, false);
            var line = obj.AddComponent<LineRenderer>();
            line.sharedMaterial = ribbonMaterial; line.useWorldSpace = true;
            line.alignment = LineAlignment.View; line.numCapVertices = 2; line.numCornerVertices = 2;
            line.sortingLayerID = layer; line.sortingOrder = order;
            line.textureMode = LineTextureMode.Stretch; line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.widthCurve = new AnimationCurve(new Keyframe(0, .45f), new Keyframe(.45f, 1), new Keyframe(1, .25f));
            return line;
        }
        private ParticleSystem CreateParticles(string name, int layer, int order, float lifetime, float size)
        {
            var obj = new GameObject(name); obj.transform.SetParent(transform, false);
            var ps = obj.AddComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.playOnAwake = false; main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World; main.startLifetime = lifetime;
            main.startSize = size; main.startSpeed = 0; main.maxParticles = 512;
            main.gravityModifier = 0; main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            var emission = ps.emission; emission.enabled = false;
            var shape = ps.shape; shape.enabled = false;
            var color = ps.colorOverLifetime; color.enabled = true;
            var gradient = new Gradient(); gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(.85f, .5f), new GradientAlphaKey(0, 1) });
            color.color = gradient;
            var sizeModule = ps.sizeOverLifetime; sizeModule.enabled = true;
            sizeModule.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 1, 1, .25f));
            var velocity = ps.velocityOverLifetime; velocity.enabled = true; velocity.space = ParticleSystemSimulationSpace.World;
            velocity.speedModifier = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 1, 1, .6f));
            var pr = ps.GetComponent<ParticleSystemRenderer>();
            pr.sharedMaterial = dropletMaterial; pr.sortingLayerID = layer; pr.sortingOrder = order;
            pr.renderMode = ParticleSystemRenderMode.Billboard; pr.alignment = ParticleSystemRenderSpace.View;
            pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Play(false); return ps;
        }
        private float Rand(float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());
        private void Emit(ParticleSystem ps, Vector3 position, Vector3 velocity, float size, float life, Color color)
        {
            var p = new ParticleSystem.EmitParams { position = position, velocity = velocity, startSize = size,
                startLifetime = life, startColor = color, rotation = Rand(0, 360) };
            ps.Emit(p, 1);
        }
        private void BurstRupture()
        {
            // Break opens on screen-left; fade the opposite membrane as the liquid disperses.
            for (int i = 0; i < 38; i++)
            {
                float theta = Mathf.PI + Rand(-.9f, .9f);
                var radial = right * Mathf.Cos(theta) + up * Mathf.Sin(theta);
                Emit(fragments, origin + radial * shieldRadius * Rand(.7f, 1),
                    radial * Rand(1.4f, 4.5f) - right * Rand(.2f, 1.4f), Rand(.06f, .22f), Rand(.24f, .55f),
                    Color.Lerp(liquidColor, highlightColor, Rand(.2f, .9f)));
            }
        }
        private void Update()
        {
            if (!fight || !owner) return;
            if (valid != null && !valid() && !impacted) { owner.Cancel(); return; }
            if (!fight.BeatClock.TryGetTimelinePositionMs(out int now)) return;
            int delta = Math.Max(0, now - lastMs); lastMs = now;
            if (owner.Frozen) return;
            Advance(delta / Math.Max(1d, fight.BeatClock.MillisecondsPerBeat), Time.deltaTime);
        }
        internal void Advance(double beats, float seconds)
        {
            age += seconds; travelBeats += Math.Max(0, beats);
            if (age >= visualLifetime) { owner.Cancel(); return; }
            UpdateShieldFrame();
            if (target) end = target.ImpactEffectAnchor.position;
            nozzle = origin - right * shieldRadius * .72f;
            if (target && !impacted && travelBeats >= flightBeats)
            {
                impacted = true;
                var callback = impact; impact = null; callback?.Invoke();
                for (int i = 0; i < 28; i++)
                {
                    var radial = right * Rand(-1, 1) + up * Rand(-1, 1);
                    Emit(mist, end + radial * Rand(0, .25f), radial * Rand(1, 4), Rand(.07f, .25f), Rand(.25f, .5f),
                        Color.Lerp(liquidColor, highlightColor, Rand(.2f, .8f)));
                }
            }
            if (target && age < .22f)
            {
                emissionAge += seconds;
                while (emissionAge >= .012f)
                {
                    emissionAge -= .012f;
                    float head = Mathf.Clamp01((float)(travelBeats / flightBeats));
                    for (int k = 0; k < 5; k++)
                    {
                        float t = Rand(Mathf.Max(0, head - .65f), Mathf.Max(.001f, head));
                        float spread = .08f + .22f * t;
                        var direction = (end - nozzle).normalized;
                        Emit(droplets, Vector3.Lerp(nozzle, end, t) + up * Rand(-spread, spread) + right * Rand(-.08f, .08f),
                            direction * Rand(2, 7) + up * Rand(-2, 2), Rand(.06f, .18f), Rand(.15f, .38f),
                            Color.Lerp(liquidColor, highlightColor, Rand(.1f, .8f)));
                    }
                }
            }
            Present();
        }
        private void Present()
        {
            float shellFade = 1 - Mathf.SmoothStep(0, 1, Mathf.Clamp01(age / .7f));
            for (int j = 0; j < shell.Count; j++)
            {
                var line = shell[j]; line.enabled = shellFade > 0;
                float gap = Mathf.Lerp(.25f, 1.65f, Mathf.Clamp01(age / .28f));
                line.positionCount = 41;
                float radius = shieldRadius * (1 - j * .035f);
                for (int i = 0; i < 41; i++)
                {
                    float a = Mathf.Lerp(-Mathf.PI + gap, Mathf.PI - gap, i / 40f);
                    var p = origin + (right * Mathf.Cos(a) + up * Mathf.Sin(a)) * radius;
                    line.SetPosition(i, p - forward * (.015f * j));
                }
                line.widthMultiplier = (j == 0 ? .12f : j == 1 ? .045f : .025f) * Mathf.Lerp(.35f, 1, shellFade);
                var c = j == 0 ? liquidColor : highlightColor; c.a *= shellFade * (j == 2 ? .5f : 1);
                line.startColor = line.endColor = c;
            }
            float fade = Mathf.Clamp01(1 - Mathf.Max(0, age - .16f) / .28f);
            float head = Mathf.Clamp01((float)(travelBeats / flightBeats));
            for (int j = 0; j < ribbons.Count; j++)
            {
                var line = ribbons[j]; line.enabled = target && fade > 0 && head > 0;
                float tail = Mathf.Clamp01(Mathf.Max(0, age - .2f) / .28f);
                line.positionCount = 19;
                for (int i = 0; i < 19; i++)
                {
                    float t = Mathf.Lerp(tail, head, i / 18f);
                    float wave = Mathf.Sin(t * 14 + age * 32 + j) * (.04f + .13f * t);
                    float spread = (j - 1.5f) * .11f * t;
                    var p = Vector3.Lerp(nozzle, end, t) + up * (wave + spread) * Mathf.Sin(t * Mathf.PI) - forward * (j * .012f);
                    line.SetPosition(i, p);
                }
                line.widthMultiplier = (j == 0 ? .24f : j == 1 ? .13f : .055f) * fade;
                var c = j < 2 ? liquidColor : highlightColor; c.a *= fade * (j == 0 ? .8f : 1);
                line.startColor = line.endColor = c;
            }
        }
        private void OnDestroy() { if (fallbackMaterial) Destroy(fallbackMaterial); }
    }
}
