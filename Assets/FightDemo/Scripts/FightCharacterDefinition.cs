using UnityEngine;
using UnityEngine.Serialization;

namespace RhythmHunter.FightDemo
{
    /// <summary>
    /// Authoring data stored directly on every hero/enemy prefab.
    /// The roster manager reads this component when it spawns the battlefield lineup.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed partial class FightCharacterDefinition : MonoBehaviour
    {
        public enum AbilityBehavior
        {
            DamageFront,
            Guard,
            HealParty,
            DamageAll,
            GuardAndDamageFront,
            Unavailable,
            AimedShot,
            BreakingSlash,
            EnergySurge,
            FormationBreaker,
            RestoreArmor,
            SlimeFragments,
            SmallBombs,
            Forge,
            BrewPotion,
            ResonanceMonk,
            ResonanceBard,
            Windblade,
            Dancer,
            Lancer,
            Drummer,
            Cleric,
            Duelist,
            Echo,
            Dragoon,
            Meteor,
            Chrono
        }

        [SerializeField] Sprite[] expansionEffects;
        public Sprite[] ExpansionEffects => expansionEffects;
        public enum ArmorRestoreMode { None, FixedAmount, Full }

        [Header("Identity")]
        [Tooltip("Disable for passive practice targets. They remain damageable enemies but never start attacks.")]
        [SerializeField] private bool enemyCanAttack = true;
        public bool EnemyCanAttack => enemyCanAttack;
        [SerializeField] private string characterId = "character";
        [SerializeField] private string displayName = "CHARACTER";
        [SerializeField] private FightUnitSlot.UnitTeam team;
        [SerializeField] private FightUnitSlot.UnitRole role;

        [Header("Base Combat Information")]
        [SerializeField, Min(1f)] private float maxHp = 8f;
        [SerializeField, Range(0, 20)] private int defense;
        [Tooltip("Added to shared armor capacity only while this character occupies the front position.")]
        [SerializeField, Min(0)] private int frontlineDefenseBonus;
        [Header("Basic Ability")]
        [SerializeField] private string basicAbilityName = "Basic Ability";
        [Tooltip("Character-owned Basic behavior on every beat, independent of party position. In EqualBeat mode Guard protects only the successfully judged beat, never a later attack.")]
        [SerializeField] private AbilityBehavior normalAbilityBehavior;
        [SerializeField] private Sprite forgeIcon;
        internal Sprite ForgeIcon => forgeIcon;
        [SerializeField, Min(0)] private float normalAbilityPower = 2f;
        [Tooltip("Consecutive judged beats needed for Aimed Shot. Repeated inputs on one beat never advance it.")]
        [SerializeField, Min(1)] private int consecutiveInputBeats = 3;
        [Tooltip("Guard covers these judged beats, including every eligible hit on each beat.")]
        [SerializeField, Min(1)] private int basicGuardBeats = 1;
        [Header("Basic Guard Slime Projectile (visual only)")]
        [SerializeField] private GameObject guardProjectilePrefab;
        [SerializeField, Min(.01f)] private float guardProjectileFlightBeats = .1f;
        [SerializeField, Min(.01f)] private float guardProjectileFadeBeats = .4f;
        [Tooltip("小史萊姆命中後，延遲幾拍才生成護盾特效；不延遲格擋判定。")]
        [SerializeField, Min(0)] private float guardEffectDelayAfterImpactBeats = .1f;
        public float GuardEffectDelayAfterImpactBeats => guardEffectDelayAfterImpactBeats;
        [SerializeField] private Vector3 guardProjectileFinalScale = Vector3.one * 1.5f;
        [SerializeField] private Vector3 guardProjectileSpawnOffset;
        public enum GuardProjectileAnchor { Feet, Cast, Impact, ActorRoot }
        [Tooltip("小史萊姆抵達的目標掛點，預設為腳底；會搜尋完整角色子階層。")]
        [SerializeField] private GuardProjectileAnchor guardProjectileTargetAnchor = GuardProjectileAnchor.Feet;
        [Tooltip("選填：相對於目標角色根物件的路徑，或子物件名稱。留空使用上方掛點選項。")]
        [SerializeField] private string guardProjectileTargetPath;
        [Tooltip("命中掛點的世界座標偏移：X 左右、Y 高度、Z 場景深度；放大淡出時仍使用此偏移。")]
        [SerializeField] private Vector3 guardProjectileTargetOffset;
        public GameObject GuardProjectilePrefab => guardProjectilePrefab;
        public float GuardProjectileFlightBeats => guardProjectileFlightBeats;
        public float GuardProjectileFadeBeats => guardProjectileFadeBeats;
        public Vector3 GuardProjectileFinalScale => guardProjectileFinalScale;
        public Vector3 GuardProjectileSpawnOffset => guardProjectileSpawnOffset;
        public GuardProjectileAnchor GuardProjectileTargetAnchor => guardProjectileTargetAnchor;
        public string GuardProjectileTargetPath => guardProjectileTargetPath;
        public Vector3 GuardProjectileTargetOffset => guardProjectileTargetOffset;
        [SerializeField] private bool basicInterruptsEnemy;
        [SerializeField, Min(0)] private float successfulInterruptDamageBonus;
        [SerializeField, Min(1f)] private float attackPower = 2f;
        [Header("Team Skill / Legacy Fourth-Beat Skill")]
        [SerializeField, Min(1)] private int teamSkillManaCost = 10;
        [Tooltip("Beats reserved for this character's Team Skill performance before the next character starts.")]
        [SerializeField, Range(1, 4)] private int teamSkillPerformanceBeats = 4;
        [Tooltip("Fallback when no Team Skill animation exists: 0 = first beat, 1 = second beat. Animated Team Skills resolve on their first attack-effect frame instead.")]
        [SerializeField, Range(0, 3)] private int teamSkillEffectBeatOffset;
        [SerializeField] private string skillName = "Beat Skill";
        [Tooltip("Used by the EqualBeat Team Skill chain in formation order, and by legacy fourth-beat skills.")]
        [SerializeField] private AbilityBehavior skillBehavior;
        [FormerlySerializedAs("skillDamage")]
        [SerializeField, Min(0)] private float skillPower = 2f;
        [Tooltip("Energy Surge focused damage or Formation Breaker piercing damage, before Fragile.")]
        [SerializeField, Min(0)] private float conditionalSkillPower = 8f;
        [Header("Triggered Shared Armor Recovery")]
        [Tooltip("After a successful Basic input; never passive regeneration.")]
        [SerializeField] private ArmorRestoreMode basicArmorRecovery;
        [SerializeField, Min(0)] private float basicArmorRecoveryAmount = 2f;
        [Tooltip("After this character's Team Skill resolves, not after every party member.")]
        [SerializeField] private ArmorRestoreMode teamSkillArmorRecovery;
        [SerializeField, Min(0)] private float teamSkillArmorRecoveryAmount = 2f;
        public ArmorRestoreMode BasicArmorRecovery => basicArmorRecovery;
        public ArmorRestoreMode TeamSkillArmorRecovery => teamSkillArmorRecovery;
        public float BasicArmorRecoveryAmount => basicArmorRecoveryAmount;
        public float TeamSkillArmorRecoveryAmount => teamSkillArmorRecoveryAmount;
        [Header("On-hit Status Parameters")]
        [SerializeField] private bool basicAppliesBleeding;
        [SerializeField, Min(1f)] private float bleedDamage = 1f;
        [SerializeField, Min(1)] private int bleedBeats = 4;
        [SerializeField, Min(1f)] private float fragmentDamage = 2f;
        [SerializeField, Min(1)] private int fragmentBeats = 4;
        [SerializeField, Min(0)] private float fragmentDetonationDelayBeats = .5f;
        [Tooltip("Explosion VFX at the victim after the beat delay. Empty uses the caster's existing skill effect.")]
        [SerializeField] private GameObject fragmentExplosionEffectPrefab;
        [Tooltip("0 lets the explosion prefab manage its own lifetime.")]
        [SerializeField, Min(0)] private float fragmentExplosionLifetime;
        [SerializeField, Min(1)] private int stunBeats = 4;
        [SerializeField, Range(1, 3)] private int statusSkillTargetLimit = 3;
        [Tooltip("Immune to interruption and stun. Does not prevent incoming damage.")]
        [SerializeField] private bool crowdControlImmune;
        public bool BasicAppliesBleeding => basicAppliesBleeding;
        public float BleedDamage => Mathf.Max(1f, bleedDamage);
        public int BleedBeats => Mathf.Max(1, bleedBeats);
        public float FragmentDamage => Mathf.Max(1f, fragmentDamage);
        public int FragmentBeats => Mathf.Max(1, fragmentBeats);
        public float FragmentDetonationDelayBeats => Mathf.Max(0, fragmentDetonationDelayBeats);
        public GameObject FragmentExplosionEffectPrefab => fragmentExplosionEffectPrefab;
        public float FragmentExplosionLifetime => Mathf.Max(0, fragmentExplosionLifetime);
        public int StunBeats => Mathf.Max(1, stunBeats);
        public int StatusSkillTargetLimit => Mathf.Clamp(statusSkillTargetLimit, 1, 3);
        public bool CrowdControlImmune => crowdControlImmune || (bossPattern.enabled && bossPattern.superArmor);
        [Header("Enemy Action")]
        [Tooltip("Schedule one hit at each Normal animation attack-effect frame using its beat durations. Supports multi-hit attacks and interruption.")]
        [SerializeField] private bool enemyAttackUsesEffectFrames;
        public bool EnemyAttackUsesEffectFrames => enemyAttackUsesEffectFrames;
        [Tooltip("Ordinary combat beats between starting the attack animation and its hit. 2 means attack frame 3 for one-beat frames.")]
        [SerializeField, Min(0)] private int attackWindupBeats;
        public int AttackWindupBeats => Mathf.Max(0, attackWindupBeats);
        [Tooltip("Whether the currently pending attack / active windup can be interrupted. Idle and recovery never qualify.")]
        [SerializeField] private bool attackInterruptible = true;
        [Header("Replaceable Ability Effects")]
        [Tooltip("Optional visual-only Basic Ability prefab. Damage never depends on this prefab or projectile travel.")]
        [SerializeField] private GameObject normalAbilityEffectPrefab;
        [Tooltip("Show prototype attack visuals when no ability effect prefab is assigned.")]
        [SerializeField] private bool useFallbackAbilityEffects = true;
        [Tooltip("Optional replaceable VFX prefab spawned when this character uses its skill.")]
        [SerializeField] private GameObject skillEffectPrefab;
        [Tooltip("Visual lifetime in seconds. Set to 0 when the effect prefab destroys itself.")]
        [SerializeField, Min(0f)] private float abilityEffectLifetime = 1.5f;
        [Tooltip("Caster/guard/heal VFX anchor. Add or move VFX_CastAnchor inside this character prefab.")]
        [SerializeField] private Transform castEffectAnchor;
        [Tooltip("Incoming damage VFX anchor. Add or move VFX_ImpactAnchor inside this character prefab.")]
        [SerializeField] private Transform impactEffectAnchor;
        [Tooltip("3D 頭頂資訊掛點；在 Prefab 中移動 HeadAnchor 可調整狀態圖示與傷害數字的位置。")]
        [SerializeField] private Transform headAnchor;
        public Transform HeadAnchor => headAnchor;
        [Tooltip("AI attack interval. Player-controlled party members ignore this value.")]
        [SerializeField, Min(1)] private int attackIntervalBeats = 4;
        [SerializeField, Min(1)] private int maxMana = 4;

        [Header("Visuals")]
        [Tooltip("Opt into the Art2 scene floor-occlusion correction. Keeps scenery occlusion and shadows without moving the character or foot anchor.")]
        [SerializeField] private bool ignoreFloorOcclusion;
        public bool IgnoreFloorOcclusion => ignoreFloorOcclusion;
        [SerializeField] private Color accentColor = Color.white;

        public string CharacterId => characterId;
        public string DisplayName => displayName;
        public FightUnitSlot.UnitTeam Team => team;
        public FightUnitSlot.UnitRole Role => role;
        public float MaxHp => maxHp;
        public int Defense => Mathf.Clamp(defense, 0, 20);
        public int FrontlineDefenseBonus => Mathf.Max(0, frontlineDefenseBonus);
        public string BasicAbilityName => string.IsNullOrWhiteSpace(basicAbilityName) ? "Basic Ability" : basicAbilityName;
        public AbilityBehavior BasicAbilityType => normalAbilityBehavior;
        public float BasicAbilityPower => normalAbilityPower;
        public int ConsecutiveInputBeats => Mathf.Max(1, consecutiveInputBeats);
        public int BasicGuardBeats => Mathf.Max(1, basicGuardBeats);
        public bool BasicInterruptsEnemy => basicInterruptsEnemy;
        public float SuccessfulInterruptDamageBonus => Mathf.Max(0, successfulInterruptDamageBonus);
        public float ConditionalSkillPower => Mathf.Max(0, conditionalSkillPower);
        public bool AttackInterruptible => attackInterruptible;
        public AbilityBehavior NormalAbilityType => normalAbilityBehavior;
        public float NormalAbilityPower => normalAbilityPower;
        public float AttackPower => attackPower;
        public string SkillName => skillName;
        public int TeamSkillManaCost => Mathf.Max(1, teamSkillManaCost);
        public int TeamSkillPerformanceBeats => Mathf.Clamp(teamSkillPerformanceBeats, 1, 4);
        public int TeamSkillEffectBeatOffset => Mathf.Clamp(teamSkillEffectBeatOffset, 0, TeamSkillPerformanceBeats - 1);
        public AbilityBehavior SkillType => skillBehavior;
        public float SkillPower => skillPower;
        public GameObject NormalAbilityEffectPrefab => normalAbilityEffectPrefab;
        public bool UseFallbackAbilityEffects => useFallbackAbilityEffects;
        public GameObject SkillEffectPrefab => skillEffectPrefab;
        public float AbilityEffectLifetime => abilityEffectLifetime;
        public Transform AuthoredCastEffectAnchor => castEffectAnchor;
        public Transform AuthoredImpactEffectAnchor => impactEffectAnchor;
        public Transform CastEffectAnchor => castEffectAnchor != null ? castEffectAnchor : transform;
        public Transform ImpactEffectAnchor => impactEffectAnchor != null ? impactEffectAnchor : transform;
        public int AttackIntervalBeats => attackIntervalBeats;
        public int MaxMana => maxMana;
        public Color AccentColor => accentColor;

        public void Configure(
            string id,
            string shownName,
            FightUnitSlot.UnitTeam unitTeam,
            FightUnitSlot.UnitRole unitRole,
            float hp,
            AbilityBehavior normalBehavior,
            float normalPower,
            float attack,
            string abilityName,
            AbilityBehavior abilityBehavior,
            float abilityDamage,
            GameObject abilityEffect,
            int intervalBeats,
            int manaCapacity,
            Color color,
            int configuredDefense = 0)
        {
            characterId = id;
            displayName = shownName;
            team = unitTeam;
            role = unitRole;
            maxHp = QuantizePositive(hp);
            defense = Mathf.Clamp(configuredDefense, 0, 20);
            normalAbilityBehavior = normalBehavior;
            normalAbilityPower = normalBehavior == AbilityBehavior.Guard
                ? 0f
                : QuantizePositive(normalPower);
            attackPower = QuantizePositive(attack);
            skillName = abilityName;
            skillBehavior = abilityBehavior;
            skillPower = abilityBehavior == AbilityBehavior.Guard
                ? 0f
                : QuantizePositive(abilityDamage);
            skillEffectPrefab = abilityEffect;
            attackIntervalBeats = Mathf.Max(1, intervalBeats);
            maxMana = Mathf.Max(1, manaCapacity);
            accentColor = color;
        }

        public void ConfigureEffectHooks(
            GameObject normalEffect,
            GameObject skillEffect,
            float effectLifetime,
            Transform castAnchor,
            Transform impactAnchor)
        {
            normalAbilityEffectPrefab = normalEffect;
            skillEffectPrefab = skillEffect;
            abilityEffectLifetime = Mathf.Max(0f, effectLifetime);
            castEffectAnchor = castAnchor;
            impactEffectAnchor = impactAnchor;
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            maxHp = QuantizePositive(maxHp);
            defense = Mathf.Clamp(defense, 0, 20);
            normalAbilityPower = normalAbilityBehavior == AbilityBehavior.Guard
                ? 0f
                : QuantizePositive(normalAbilityPower);
            attackPower = QuantizePositive(attackPower);
            skillPower = skillBehavior == AbilityBehavior.Guard
                ? 0f
                : QuantizePositive(skillPower);
            attackIntervalBeats = Mathf.Max(1, attackIntervalBeats);
            maxMana = Mathf.Max(1, maxMana);
            abilityEffectLifetime = Mathf.Max(0f, abilityEffectLifetime);
        }
#endif

        private static float QuantizePositive(float value)
        {
            return FightCombatUnits.Positive(value);
        }
    }
}
