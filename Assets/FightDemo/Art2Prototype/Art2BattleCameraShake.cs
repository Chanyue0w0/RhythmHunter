using System.Collections.Generic;
using CartoonFX;
using UnityEngine;

namespace RhythmHunter.FightDemo.Art2
{
    // Adapt runtime combat instances only. Purchased prefabs and non-battle scenes stay untouched.
    [DefaultExecutionOrder(-10), DisallowMultipleComponent]
    public sealed class Art2BattleCameraShake : MonoBehaviour
    {
        public FightCombatController combat;
        public Art2CameraController cameraController;
        public bool enableEffectShake = true;
        [Min(0)] public float strengthMultiplier = .65f;
        [Min(0)] public float maximumEffectShake = .08f;
        [Min(1)] public float frequency = 24;
        [Header("Warrior primary hits (world units / seconds)")]
        [Min(0)] public float swordBasicStrength = .064f;
        [Min(.01f)] public float swordBasicDuration = .05f;
        [Min(0)] public float chargedStrength = .07f;
        [Min(.01f)] public float chargedDuration = .09f;
        [Header("Archer impact (world units / seconds)")]
        [Min(0)] public float shotStrength = .06f;
        [Min(.01f)] public float shotDuration = .045f;
        [Header("Holy hammer impact (world units / seconds)")]
        [Min(0)] public float hammerStrength = .08f;
        [Min(.01f)] public float hammerDuration = .105f;
        [Header("Shared hit cooldown")]
        [Min(0)] public float hitCooldown = .12f;
        private float hitAge = float.PositiveInfinity;
        private float hitDuration, hitStrength;
        private enum HitPriority { FollowUp, Shot, Sword, ChargedSword, HolyHammer }
        private HitPriority priority;
        private Vector2 hitDirection;
        private sealed class Voice
        {
            public CFXR_Effect effect;
            public FightBattleEffect owner;
            public CFXR_Effect.CameraShake settings;
            public float elapsed, phase;
        }
        private readonly List<Voice> voices = new();
        private readonly List<CFXR_Effect> adapted = new();
        private void OnEnable()
        {
            if (!combat) return;
            combat.BattleEffectSpawned += OnEffect;
            combat.SwordPrimaryHit += OnSwordHit;
            combat.AimedProjectileContact += OnShot;
            combat.HolyHammerHit += OnHammer;
        }

        private void OnSwordHit(FightUnitSlot actor, bool charged, int issuedFrame)
            => Pulse(charged ? HitPriority.ChargedSword : HitPriority.Sword,
                charged ? chargedStrength : swordBasicStrength, charged ? chargedDuration : swordBasicDuration,
                new Vector2(.92f, -.39f));

        private void OnHammer()
            => Pulse(HitPriority.HolyHammer, hammerStrength, hammerDuration, new Vector2(.12f, -.99f));

        private void OnShot(bool followUp)
            => Pulse(followUp ? HitPriority.FollowUp : HitPriority.Shot,
                shotStrength * (followUp ? .65f : 1f), shotDuration, new Vector2(.99f, -.14f));

        private void Pulse(HitPriority next, float strength, float duration, Vector2 direction)
        {
            if (!enableEffectShake || combat.IsPaused || strength <= 0) return;
            if (hitAge < hitCooldown && next <= priority) return;
            priority = next;
            hitAge = 0;
            hitStrength = strength * (1 + .16f * combat.HeavyImpact);
            hitDuration = duration;
            hitDirection = direction;
        }
        private void OnEffect(FightBattleEffect owner)
        {
            foreach (var effect in owner.GetComponentsInChildren<CFXR_Effect>(true))
            {
                var settings = effect.cameraShake;
                if (settings == null || !settings.enabled) continue;
                settings.StopShake(); settings.enabled = false;
                adapted.Add(effect);
                // Combat contacts have one dedicated pulse regardless of their particle count.
                if (owner.SuppressCameraShake) continue;
                // Bound simultaneous contributions; multiple particles cannot amplify indefinitely.
                if (voices.Count >= 8) voices.RemoveAt(0);
                voices.Add(new Voice { effect = effect, owner = owner, settings = settings, phase = Random.value * 6.28f });
            }
        }
        private void LateUpdate()
        {
            Vector2 offset = Vector2.zero;
            float strongest = 0;
            for (int i = voices.Count - 1; i >= 0; i--)
            {
                var v = voices[i];
                if (!v.effect || !v.owner || !v.owner.isActiveAndEnabled) { voices.RemoveAt(i); continue; }
                if (!v.owner.Frozen) v.elapsed += Time.deltaTime;
                float duration = Mathf.Max(.01f, v.settings.duration), t = v.elapsed - v.settings.delay;
                if (t > duration) { voices.RemoveAt(i); continue; }
                if (t < 0 || !enableEffectShake || v.owner.Frozen) continue;
                float weight = v.settings.shakeCurve != null ? v.settings.shakeCurve.Evaluate(t / duration) : 1 - t / duration;
                var strength = v.settings.shakeStrength;
                float phase = t * frequency * Mathf.PI * 2 + v.phase;
                float amplitude = weight * Mathf.Max(Mathf.Abs(strength.x), Mathf.Abs(strength.y));
                if (amplitude <= strongest) continue;
                strongest = amplitude;
                offset = new Vector2(Mathf.Sin(phase) * strength.x, Mathf.Sin(phase * 1.17f) * strength.y) * (weight * strengthMultiplier);
            }
            adapted.RemoveAll(x => x == null);
            if (!enableEffectShake || (combat && (combat.IsPaused || combat.TimingCalibrationActive || combat.FeverBattleSuspended)))
            {
                hitAge = float.PositiveInfinity;
                offset = Vector2.zero;
            }
            else if (hitAge < hitDuration)
            {
                // Immediate contact, one smaller rebound, then settle.
                float t = hitAge / hitDuration;
                float pulse = Mathf.Cos(t * Mathf.PI * 1.5f) * (1 - t) * (1 - t);
                offset = hitDirection * (pulse * hitStrength);
            }
            hitAge += Time.deltaTime;
            if (cameraController) cameraController.SetEffectShake(Vector2.ClampMagnitude(offset, maximumEffectShake));
        }
        private void OnDisable()
        {
            if (combat)
            {
                combat.BattleEffectSpawned -= OnEffect;
                combat.SwordPrimaryHit -= OnSwordHit;
                combat.AimedProjectileContact -= OnShot;
                combat.HolyHammerHit -= OnHammer;
            }
            hitAge = float.PositiveInfinity;
            if (cameraController) cameraController.SetEffectShake(Vector2.zero);
            foreach (var effect in adapted) if (effect && effect.cameraShake != null) effect.cameraShake.enabled = true;
            adapted.Clear(); voices.Clear();
        }
    }
}
