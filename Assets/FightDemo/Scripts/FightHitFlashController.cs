using System.Collections.Generic;
using UnityEngine;

namespace RhythmHunter.FightDemo
{
    [DisallowMultipleComponent, DefaultExecutionOrder(220)]
    public sealed class FightHitFlashController : MonoBehaviour
    {
        public enum FlashMode { WholeSprite, RightToLeft }
        [SerializeField] private bool flashEnabled = false;
        [SerializeField, Min(.001f)] private float durationSeconds = .08f;
        [SerializeField] private Color flashColor = Color.white;
        [Tooltip("0 = original artwork, 1 = solid flash color. Lower values retain sprite detail and reduce glare.")]
        [SerializeField, Range(0f, 1f)] private float flashStrength = .35f;
        [SerializeField] private FlashMode mode = FlashMode.WholeSprite;
        [SerializeField, Range(.05f, 1f)] private float sweepWidth = .35f;
        [SerializeField, Min(0)] private float recoilDistance = .11f;
        [SerializeField, Min(.01f)] private float recoilSeconds = .14f;
        [Tooltip("Only these sprite parts flash; do not include shadows, particles or status icons.")]
        [SerializeField] private SpriteRenderer[] targets;
        [Tooltip("Optional. Right-to-left follows this camera; otherwise uses Camera.main.")]
        [SerializeField] private Camera viewCamera;
        private readonly List<SpriteRenderer> activeTargets = new();
        private readonly HashSet<SpriteRenderer> warned = new();
        private MaterialPropertyBlock properties;
        private FightUnitSlot slot;
        private float elapsed;
        private long lastImpactBeat = long.MinValue;
        private int impactFrame = -1;
        private float recoilX, recoilZ;
        private static readonly int DepthOffset = Shader.PropertyToID("_HitOffsetZ");
        private bool presentationFlash;
        private float presentationStrength, presentationDuration;
        public void TriggerPresentationFlash(float strength, float seconds)
        {
            if(!isActiveAndEnabled)return;
            StartFlash();
            presentationFlash=true;presentationStrength=Mathf.Clamp01(strength);presentationDuration=Mathf.Max(.001f,seconds);
            ApplyFlash(0);
        }
        internal void CounterHit(float strength, float seconds, Vector3 offset)
        {
            TriggerPresentationFlash(strength, seconds);
            if (!IsFlashing) return;
            impactFrame = Time.frameCount;
            recoilX = offset.x;
            recoilZ = offset.z;
        }
        public bool IsFlashing { get; private set; }
        private static readonly int Amount = Shader.PropertyToID("_FlashAmount");
        private static readonly int Offset = Shader.PropertyToID("_HitOffsetX");
        private static readonly int Tint = Shader.PropertyToID("_FlashColor");
        private static readonly int Sweep = Shader.PropertyToID("_FlashSweep");
        private static readonly int Axis = Shader.PropertyToID("_FlashAxis");

        public void Configure(SpriteRenderer[] renderers, Camera camera = null)
        { ClearFlash(); targets = renderers; viewCamera = camera; }

        private void Reset()
        {
            var animator = GetComponentInChildren<FightCharacterCombatAnimator>(true);
            targets = animator && animator.TargetRenderer
                ? new[] { animator.TargetRenderer } : GetComponentsInChildren<SpriteRenderer>(true);
        }
        private void OnEnable()
        {
            properties ??= new MaterialPropertyBlock();
            if (targets == null || targets.Length == 0) Reset();
            slot = GetComponentInParent<FightUnitSlot>();
            if (!slot) return;
            slot.DamageConfirmed += OnDamage;
            slot.HealthChanged += OnHealthChanged;
        }
        private void OnDamage(FightUnitSlot unit, FightUnitSlot.DamageKind kind)
        {
            if (!flashEnabled || unit.Team != FightUnitSlot.UnitTeam.Enemy ||
                kind == FightUnitSlot.DamageKind.DamageOverTime || presentationFlash) return;
            var fight = unit.CombatController;
            if (fight && fight.BossPhaseTwoActive) return;
            var clock = fight ? fight.BeatClock : null;
            // Group by impact time on this enemy, never by the original attack's input beat.
            if (clock && clock.TryGetBeatPosition(out long beat,out _))
            {
                if (lastImpactBeat == beat) return;
                lastImpactBeat = beat;
            }
            else if (impactFrame == Time.frameCount) return;
            TriggerFlash();
            if (!IsFlashing) return;
            impactFrame = Time.frameCount;
            // Rest and death animations already displace the model. Do not stack a second hop.
            if (unit.CurrentHp > 0 && !unit.RestHitHopActive && !unit.BossPhaseOneTired)
            {
                float direction = fight && fight.TankSlot && unit.transform.position.x > fight.TankSlot.transform.position.x ? 1 : -1;
                recoilX = direction * recoilDistance * (fight ? 1 + .28f * fight.HeavyImpact : 1);
            }
        }
        private void OnHealthChanged(FightUnitSlot unit, float hp, float maximum)
        { if (hp <= 0) ClearFlash(); }

        public void TriggerFlash()
        {
            if (!flashEnabled || !isActiveAndEnabled) return;
            StartFlash();
        }
        private void StartFlash()
        {
            ClearFlash();
            properties ??= new MaterialPropertyBlock();
            if (targets == null) return;
            foreach (var renderer in targets)
            {
                if (!renderer || activeTargets.Contains(renderer)) continue;
                if (!renderer.sharedMaterial || !renderer.sharedMaterial.HasProperty(Amount))
                {
                    if (warned.Add(renderer)) Debug.LogWarning("[HitFlash] Material does not support _FlashAmount; left unchanged: " + renderer.name, renderer);
                    continue;
                }
                activeTargets.Add(renderer);
            }
            if (activeTargets.Count == 0) return;
            if (!viewCamera) viewCamera = Camera.main;
            elapsed = 0;
            IsFlashing = true;
            ApplyFlash(0);
        }
        private void LateUpdate()
        {
            if (!IsFlashing && (recoilX==0 && recoilZ==0)) return;
            if (!flashEnabled&&!presentationFlash) { ClearFlash(); return; }
            var fight = slot ? slot.CombatController : null;
            if (fight && (fight.IsPaused || fight.TimingCalibrationActive || (fight.BeatClock && fight.BeatClock.IsPaused))) return;
            if (impactFrame != Time.frameCount) Advance(Time.deltaTime);
        }
        private void Advance(float seconds)
        {
            elapsed += Mathf.Max(0, seconds);
            float duration=presentationFlash?presentationDuration:durationSeconds;
            IsFlashing = elapsed < Mathf.Max(.001f,duration);
            if (!IsFlashing && ((recoilX==0 && recoilZ==0) || elapsed>=recoilSeconds)) { ClearFlash(); return; }
            ApplyFlash(Mathf.Clamp01(elapsed / Mathf.Max(.001f, duration)));
        }
        private void ApplyFlash(float progress)
        {
            Vector3 right = viewCamera ? viewCamera.transform.right : Vector3.right;
            float minimum = float.PositiveInfinity, maximum = float.NegativeInfinity;
            if (mode == FlashMode.RightToLeft)
                foreach (var renderer in activeTargets)
                {
                    if (!renderer || !renderer.sprite) continue;
                    Bounds b = renderer.sprite.bounds;
                    for (int i = 0; i < 4; i++)
                    {
                        Vector3 p = b.center + new Vector3((i & 1) == 0 ? -b.extents.x : b.extents.x,
                            (i & 2) == 0 ? -b.extents.y : b.extents.y, 0);
                        if (renderer.flipX) p.x = -p.x;
                        if (renderer.flipY) p.y = -p.y;
                        float x = Vector3.Dot(renderer.transform.TransformPoint(p), right);
                        minimum = Mathf.Min(minimum, x); maximum = Mathf.Max(maximum, x);
                    }
                }
            bool sweep = !presentationFlash&&mode == FlashMode.RightToLeft && minimum <= maximum;
            Vector4 sweepData = sweep ? new Vector4(minimum, maximum, progress, sweepWidth) : Vector4.zero;
            float t = Mathf.Clamp01(elapsed / Mathf.Max(.01f,recoilSeconds));
            float kick = t < .2f ? 1-Mathf.Pow(1-t*5,3) : 1-Mathf.SmoothStep(0,1,(t-.2f)/.8f);
            foreach (var renderer in activeTargets)
            {
                if (!renderer) continue;
                // Merge only our properties; preserve animation texture, silhouette, focus and lighting blocks.
                renderer.GetPropertyBlock(properties);
                properties.SetFloat(Amount, !IsFlashing ? 0 : presentationFlash ? presentationStrength : Mathf.Clamp01(flashStrength));
                properties.SetFloat(Offset, recoilX*kick);
                properties.SetFloat(DepthOffset, recoilZ*kick);
                properties.SetColor(Tint, presentationFlash?Color.white:flashColor);
                properties.SetVector(Sweep, sweepData);
                properties.SetVector(Axis, right);
                renderer.SetPropertyBlock(properties);
            }
        }
        public void ClearFlash()
        {
            if (properties != null)
                foreach (var renderer in activeTargets)
                {
                    if (!renderer) continue;
                    renderer.GetPropertyBlock(properties);
                    properties.SetFloat(Amount, 0);
                    properties.SetFloat(Offset, 0);
                    properties.SetFloat(DepthOffset, 0);
                    renderer.SetPropertyBlock(properties);
                }
            activeTargets.Clear(); IsFlashing = false; elapsed = 0;presentationFlash=false;
            recoilX = recoilZ = 0;
        }
        private void OnDisable()
        {
            if (slot) { slot.DamageConfirmed -= OnDamage; slot.HealthChanged -= OnHealthChanged; }
            slot = null;
            lastImpactBeat = long.MinValue;
            impactFrame = -1;
            ClearFlash();
        }
    }
}
