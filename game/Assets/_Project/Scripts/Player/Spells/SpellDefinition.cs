using System;
using UnityEngine;

namespace HexFall.Player.Spells
{
    // Data only: runtime state (cooldowns, charge) lives in SpellCaster.
    [CreateAssetMenu(fileName = "Spell", menuName = "HexFall/Spell Definition")]
    public sealed class SpellDefinition : ScriptableObject
    {
        [Serializable]
        public struct ProjectileSettings
        {
            [Tooltip("Initial speed in m/s.")] public float speed;
            [Tooltip("Weight: a multiplier of the world gravity (Physics.gravity). 0 = no drop, 1 = falls like a normal object, 0.1 = a slight drop.")]
            public float weight;
            [Tooltip("Air drag: the fraction of speed lost per second, applied exponentially (v *= exp(-drag x dt)), so it is frame-rate independent. 0 = none.")]
            public float drag;
            [Tooltip("Horizontal yaw curve in degrees per second. 0 = none.")] public float curveDegreesPerSecond;
            public float sizeScale;
            public float lifetimeSeconds;
        }

        [Serializable]
        public struct ChargeSettings
        {
            public float maxChargeSeconds;

            [Header("Damage")]
            [Tooltip("Damage before the charge multiplier: what a tap deals and what the multiplier scales.")]
            [UnityEngine.Serialization.FormerlySerializedAs("minDamage")] public int baseDamage;
            [Tooltip("Constant: damageMultiplier applies at full charge only. Curve: the damage curve sets the multiplier at every charge.")]
            public ChargeDamageMode damageMode;
            [Tooltip("Constant mode: multiplier on the base damage at full charge; any lesser charge deals the base damage. A value of 0 (or less) counts as x1.")]
            public float constantMultiplier;
            [Tooltip("Curve mode: x = charge (0 = tap, 1 = full), y = multiplier on the base damage.")]
            public AnimationCurve damageCurve;

            [Header("Feedback")]
            [Tooltip("Projectile and orb size multiplier at no charge.")] public float minSizeScale;
            [Tooltip("Projectile and orb size multiplier at full charge.")] public float maxSizeScale;
            [Tooltip("Colour the spell colour blends toward as the charge grows.")] public Color fullChargeColor;
            [Tooltip("How far toward the full-charge colour a full charge goes: 0 keeps the spell colour, 1 reaches it.")]
            public float colorBlend;
            [Tooltip("Projectile speed multiplier at full charge (1 = no change).")] public float speedScaleAtMax;
            [Tooltip("Show a charging orb at the muzzle while the charge is held.")] public bool showOrb;
            [Tooltip("Orb diameter in metres at size scale 1.")] public float orbSize;

            [Header("Animation")]
            [Tooltip("UpperBody animator state played while charging. An unknown name falls back to the Charging mapping.")]
            public string windUpState;
            [Tooltip("Normalized time of that state where the pose is held while the charge lasts.")]
            public float windUpHoldNormalized;
        }

        [Serializable]
        public struct BurstSettings
        {
            public int count;
            public float intervalSeconds;
            [Tooltip("Angle step between consecutive shots, centred on the aim.")] public float spreadDegrees;
        }

        [Serializable]
        public struct ChannelSettings
        {
            public float durationSeconds;
            public float ticksPerSecond;
            public int damagePerTick;
            public float rangeMeters;
            [Tooltip("Extra cooldown per second actually channelled.")] public float cooldownPerChannelSecond;

            [Header("Wind-up")]
            [Tooltip("UpperBody animator state played before the channel starts and held while it lasts. An unknown name falls back to the Channelling mapping.")]
            public string windUpState;
            [Tooltip("Normalized time of that state where the pose is held. The channel starts when the pose is reached.")]
            public float windUpHoldNormalized;
            [Tooltip("Fallback: the channel starts this long after the press even if the animator never reports the pose; keep it above the time the pose takes to arrive. 0 = no wind-up, the channel starts on press (the default).")]
            public float windUpTimeoutSeconds;
        }

        // The held-cast pose of a spell: the animator state to play and freeze at HoldNormalized. Charged spells
        // read it from their charge settings, Channel spells from their channel settings; other patterns have none.
        // TimeoutSeconds is only meaningful for a channel (when the cast really starts if the pose is never reported).
        public readonly struct WindUpPose
        {
            public readonly bool Enabled;
            public readonly string State;
            public readonly float HoldNormalized;
            public readonly float TimeoutSeconds;

            public WindUpPose(bool enabled, string state, float holdNormalized, float timeoutSeconds)
            {
                Enabled = enabled;
                State = state;
                HoldNormalized = holdNormalized;
                TimeoutSeconds = timeoutSeconds;
            }
        }

        // Optional hooks, all unused for now; consumers must null-check.
        [Serializable]
        public struct SpellEffects
        {
            public GameObject castEffect;
            public GameObject impactEffect;
            public GameObject enemyHitEffect;
            public GameObject surfaceImpactParticles;
            public GameObject surfaceDecal;
            public AudioClip castClip;
            public AudioClip impactClip;
            public AudioClip chargeOrLoopClip;

            [Tooltip("Played where the projectile hits something damageable. Empty uses the bolt's own impact sound.")]
            public AudioClip enemyHitClip;
            [Tooltip("Played where the projectile hits the world. Empty uses the bolt's own impact sound.")]
            public AudioClip surfaceHitClip;
            [Range(0f, 1f), Tooltip("Base volume of the enemy and surface hit clips, before the player's effects level.")]
            public float hitVolume;

            [Tooltip("Wraps the hit area of a damageable target in this material's glowing shell. Empty means no shell.")]
            public Material hitShellMaterial;
        }

        [Tooltip("Stable code identifier (tutorial signals, etc.); never shown to players. Do not rename once shipped.")]
        [SerializeField] private string id;
        [SerializeField] private string displayName = "Spell";
        [SerializeField] private Color color = Color.white;
        [SerializeField] private CastPattern pattern = CastPattern.Single;
        [SerializeField] private int damage = 18;
        [SerializeField] private float cooldownSeconds = 0.5f;
        [SerializeField] private ProjectileSettings projectile = new ProjectileSettings
        {
            speed = 30f, weight = 0f, drag = 0f, curveDegreesPerSecond = 0f, sizeScale = 1f, lifetimeSeconds = 3f,
        };
        [SerializeField] private ChargeSettings charge = new ChargeSettings
        {
            maxChargeSeconds = 1.2f, baseDamage = 18, damageMode = ChargeDamageMode.Constant,
            constantMultiplier = 1f, damageCurve = FlatCurve(),
            minSizeScale = 1f, maxSizeScale = 1f, fullChargeColor = Color.white, colorBlend = 0f, speedScaleAtMax = 1f,
            showOrb = true, orbSize = 0.25f, windUpState = "Charge", windUpHoldNormalized = 0.5f,
        };
        [SerializeField] private BurstSettings burst = new BurstSettings
        {
            count = 3, intervalSeconds = 0.08f, spreadDegrees = 3f,
        };
        [SerializeField] private ChannelSettings channel = new ChannelSettings
        {
            durationSeconds = 1.5f, ticksPerSecond = 10f, damagePerTick = 4,
            rangeMeters = 20f, cooldownPerChannelSecond = 0.6f,
            windUpState = "Charge", windUpHoldNormalized = 0.5f, windUpTimeoutSeconds = 0f,
        };
        [SerializeField] private SpellEffects effects;
        [Tooltip("Where the spell starts from: an id of the wizard's CastAnchors (Muzzle, StaffOrb). Empty or unknown = Muzzle.")]
        [SerializeField] private string castAnchor = CastAnchors.Muzzle;
        [Tooltip("The projectile this spell fires. Empty = the caster's default bolt.")]
        [SerializeField] private Bolt projectilePrefab;

        [Tooltip("The look of this spell lying on the ground as a pickup (shown under the floating model). Empty keeps the sphere tinted with the spell colour.")]
        [SerializeField] private GameObject pickupVisual;

        [Tooltip("The 16x16 pixel glyph the kill feed draws for a kill made with this spell (point filtered, drawn at 2x).")]
        [SerializeField] private Texture2D hudGlyph;

        // The spell's own projectile, or the caster's default when it has none.
        public Bolt ProjectilePrefab => projectilePrefab;
        public Bolt ProjectileOr(Bolt fallback) => projectilePrefab != null ? projectilePrefab : fallback;

        public GameObject PickupVisual => pickupVisual;

        public Texture2D HudGlyph => hudGlyph;

        public string Id => id;
        public string DisplayName => displayName;
        public Color Color => color;
        public CastPattern Pattern => pattern;
        public int Damage => damage;
        public float CooldownSeconds => cooldownSeconds;
        public ProjectileSettings Projectile => projectile;
        public ChargeSettings Charge => charge;
        public BurstSettings Burst => burst;
        public ChannelSettings Channel => channel;
        public SpellEffects Effects => effects;
        public string CastAnchor => string.IsNullOrWhiteSpace(castAnchor) ? CastAnchors.Muzzle : castAnchor;

        public WindUpPose WindUp
        {
            get
            {
                switch (pattern)
                {
                    case CastPattern.Charged:
                        return new WindUpPose(true, charge.windUpState, charge.windUpHoldNormalized, 0f);
                    case CastPattern.Channel:
                        return new WindUpPose(channel.windUpTimeoutSeconds > 0f, channel.windUpState,
                            channel.windUpHoldNormalized, channel.windUpTimeoutSeconds);
                    default:
                        return new WindUpPose(false, null, 0f, 0f);
                }
            }
        }

        public ChargeFeedbackConfig ToFeedbackConfig() => new ChargeFeedbackConfig
        {
            MinScale = charge.minSizeScale,
            MaxScale = charge.maxSizeScale,
            ColorBlend = charge.colorBlend,
            FullColor = ToRgb(charge.fullChargeColor),
            SpeedScaleAtMax = charge.speedScaleAtMax,
        };

        // Size, colour and speed of the projectile (or orb) at a charge level. Only a Charged spell changes
        // with charge; every other pattern keeps its own colour and size.
        public ChargeLook LookAtCharge(float level) => pattern == CastPattern.Charged
            ? ChargeFeedback.Evaluate(ToFeedbackConfig(), ToRgb(color), level)
            : new ChargeLook(1f, ToRgb(color), 1f);

        private static Rgb ToRgb(Color c) => new Rgb(c.r, c.g, c.b);

        public CastConfig ToCastConfig() => new CastConfig
        {
            Pattern = pattern,
            Damage = damage,
            CooldownSeconds = cooldownSeconds,
            MaxChargeSeconds = charge.maxChargeSeconds,
            BaseDamage = charge.baseDamage,
            ChargeMode = charge.damageMode,
            ChargeMultiplier = charge.constantMultiplier,
            ChargeCurve = BakeDamageCurve(charge.damageCurve),
            BurstCount = burst.count,
            BurstIntervalSeconds = burst.intervalSeconds,
            BurstSpreadDegrees = burst.spreadDegrees,
            ChannelDurationSeconds = channel.durationSeconds,
            ChannelTicksPerSecond = channel.ticksPerSecond,
            ChannelDamagePerTick = channel.damagePerTick,
            ChannelCooldownPerSecond = channel.cooldownPerChannelSecond,
            ChannelWindUpTimeoutSeconds = channel.windUpTimeoutSeconds,
        };

        private static AnimationCurve FlatCurve() => AnimationCurve.Linear(0f, 1f, 1f, 1f);

        // The domain never sees the AnimationCurve: it gets a table of multipliers sampled over charge 0..1.
        private static float[] BakeDamageCurve(AnimationCurve curve) =>
            curve == null || curve.length == 0
                ? ChargeDamage.Bake(x => 1f)
                : ChargeDamage.Bake(curve.Evaluate);

        private static bool IsUsable(AnimationCurve curve)
        {
            if (curve == null || curve.length == 0) return false;
            foreach (var k in curve.keys)
                if (!IsFinite(k.time) || !IsFinite(k.value)) return false;
            return true;
        }

        private static bool IsFinite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);

        private void OnValidate() => Sanitize();

        // NaN and +/-Infinity fall back to 0 so the clamps below always see a finite number.
        private static float Finite(float v) => float.IsNaN(v) || float.IsInfinity(v) ? 0f : v;

        // Clamps obviously invalid authoring values; public so tests can run it without the editor callback.
        public void Sanitize()
        {
            damage = Mathf.Max(0, damage);
            cooldownSeconds = Mathf.Max(0f, Finite(cooldownSeconds));

            projectile.speed = Mathf.Max(0f, Finite(projectile.speed));
            projectile.weight = Mathf.Max(0f, Finite(projectile.weight));
            projectile.drag = Mathf.Max(0f, Finite(projectile.drag));
            projectile.curveDegreesPerSecond = Finite(projectile.curveDegreesPerSecond);
            projectile.sizeScale = Mathf.Max(0.01f, Finite(projectile.sizeScale));
            projectile.lifetimeSeconds = Mathf.Max(0.01f, Finite(projectile.lifetimeSeconds));

            charge.maxChargeSeconds = Mathf.Max(0f, Finite(charge.maxChargeSeconds));
            charge.baseDamage = Mathf.Max(0, charge.baseDamage);
            charge.constantMultiplier = !IsFinite(charge.constantMultiplier) || charge.constantMultiplier <= 0f
                ? 1f : charge.constantMultiplier;
            if (!IsUsable(charge.damageCurve)) charge.damageCurve = FlatCurve();
            charge.minSizeScale = Mathf.Max(0.01f, Finite(charge.minSizeScale));
            charge.maxSizeScale = Mathf.Max(0.01f, Finite(charge.maxSizeScale));
            charge.colorBlend = Mathf.Clamp01(Finite(charge.colorBlend));
            charge.speedScaleAtMax = Mathf.Max(0.01f, Finite(charge.speedScaleAtMax));
            charge.orbSize = Mathf.Max(0f, Finite(charge.orbSize));
            charge.windUpHoldNormalized = Mathf.Clamp01(Finite(charge.windUpHoldNormalized));

            burst.count = Mathf.Max(1, burst.count);
            burst.intervalSeconds = Mathf.Max(0f, Finite(burst.intervalSeconds));
            burst.spreadDegrees = Mathf.Max(0f, Finite(burst.spreadDegrees));

            channel.durationSeconds = Mathf.Max(0f, Finite(channel.durationSeconds));
            channel.ticksPerSecond = Mathf.Max(0.1f, Finite(channel.ticksPerSecond));
            channel.damagePerTick = Mathf.Max(0, channel.damagePerTick);
            channel.rangeMeters = Mathf.Max(0f, Finite(channel.rangeMeters));
            channel.cooldownPerChannelSecond = Mathf.Max(0f, Finite(channel.cooldownPerChannelSecond));
            channel.windUpHoldNormalized = Mathf.Clamp01(Finite(channel.windUpHoldNormalized));
            channel.windUpTimeoutSeconds = Mathf.Max(0f, Finite(channel.windUpTimeoutSeconds));
        }
    }
}
