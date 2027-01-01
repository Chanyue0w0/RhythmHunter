using UnityEngine;

namespace RhythmHunter.FightDemo
{
    public sealed partial class FightCharacterDefinition
    {
        public enum AimedApplicationMode { GoldOnShotHit, GreenOnPreparation }
        public enum AimedActivationSource { OwnerShotOnly, AnyHeroDirectHit }
        [Header("Aimed / Automatic Shooter Skill")]
        [SerializeField] private bool enableAimedFollowUp;
        [SerializeField] private AimedApplicationMode aimedApplication;
        [SerializeField] private AimedActivationSource aimedActivation;
        [SerializeField, Min(1)] private int aimedGreenBeats = 4;
        [SerializeField, Min(1)] private int aimedGoldBeats = 8;
        [SerializeField, Min(1f)] private float aimedFollowUpDamage = 2;
        [SerializeField] private GameObject aimedPreparationEffect;
        [SerializeField, Min(0)] private float aimedPreparationEffectLifetime = .5f;
        [SerializeField] private GameObject aimedGoldProjectile;
        [SerializeField] private GameObject aimedTargetEffect;
        [Tooltip("Muzzle on the first normal attack sprite, in pixels from top left. Negative uses the generic cast anchor.")]
        [SerializeField] private Vector2 aimedMuzzlePixel = new(-1, -1);

        internal bool TryGetAimedMuzzle(SpriteRenderer renderer, out Vector3 position)
        {
            position = default;
            var sprite = renderer ? renderer.sprite : null;
            if (!sprite || aimedMuzzlePixel.x < 0 || aimedMuzzlePixel.y < 0 ||
                aimedMuzzlePixel.x > sprite.rect.width || aimedMuzzlePixel.y > sprite.rect.height)
                return false;

            Vector2 pixel = new(aimedMuzzlePixel.x, sprite.rect.height - aimedMuzzlePixel.y);
            Vector2 local = (pixel - sprite.pivot) / sprite.pixelsPerUnit;
            if (renderer.flipX) local.x = -local.x;
            if (renderer.flipY) local.y = -local.y;
            position = renderer.transform.TransformPoint(local);
            return true;
        }

        public bool EnableAimedFollowUp => enableAimedFollowUp;
        public AimedApplicationMode AimedApplication => aimedApplication;
        public AimedActivationSource AimedActivation => aimedActivation;
        public int AimedGreenBeats => Mathf.Max(1, aimedGreenBeats);
        public int AimedGoldBeats => Mathf.Max(1, aimedGoldBeats);
        public float AimedFollowUpDamage => Mathf.Max(1f, aimedFollowUpDamage);
        public GameObject AimedPreparationEffect => aimedPreparationEffect;
        public float AimedPreparationEffectLifetime => aimedPreparationEffectLifetime;
        public GameObject AimedGoldProjectile => aimedGoldProjectile;
        public GameObject AimedTargetEffect => aimedTargetEffect;
    }
}
