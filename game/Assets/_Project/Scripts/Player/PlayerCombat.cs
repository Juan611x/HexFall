using HexFall.Player.Actions;
using HexFall.Player.Spells;
using HexFall.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HexFall.Player
{
    // Receives the Attack and Parry actions from PlayerInput (Send Messages), applies the attack cooldown
    // and the shield rules, and drives the shield VFX. Incoming damage goes through
    // ResolveHit, which says how much of it the shield absorbed.
    public class PlayerCombat : MonoBehaviour, IHeldSpellSource
    {
        [Header("Spell")]
        [Tooltip("The spell the attack casts; the Base spell by default. Cooldown, damage and projectile speed come from it.")]
        [SerializeField] private SpellDefinition activeSpell;
        [Header("Bolt")]
        [SerializeField] private Bolt boltPrefab;
        [SerializeField] private Transform muzzle;
        [SerializeField] private float boltDelaySeconds = 0.2f;
        [SerializeField] private float aimDistance = 100f;
        [Tooltip("How long after the bolt leaves the wizard keeps facing the crosshair.")]
        [SerializeField] private float faceAimHoldSeconds = 0.3f;
        [Tooltip("How fast the wizard turns to the crosshair when attacking (a fast turn, not a snap).")]
        [SerializeField] private float faceAimDegreesPerSecond = 1800f;
        [Header("Shield")]
        [SerializeField] private int shieldCharges = 3;
        [SerializeField] private float chargeRechargeSeconds = 6f;
        [SerializeField] private float perfectParrySeconds = 0.15f;
        [SerializeField] private float guardSeconds = 0.4f;
        [SerializeField, Range(0f, 1f)] private float partialBlock = 0.5f;
        [SerializeField] private MagicShield shield;
        [Header("Beam")]
        [Tooltip("The channelled-spell beam (Water); optional. Shown while a channel runs.")]
        [SerializeField] private SpellBeam beam;
        [Header("Charge")]
        [Tooltip("The orb shown at the muzzle while a charged spell is held; optional.")]
        [SerializeField] private ChargeOrb chargeOrb;

        // Counts cast starts (Attack, Charging, Channelling), so Attack() also reports an attack chained on the tick the last one ended.
        private int _attackStarts;

        // The Attack input action, to notice a hold whose release was lost. Null without PlayerInput.
        private InputAction _attackAction;

        // True while the running cast was started from the Attack input; only those casts can have a lost release.
        private bool _inputCast;

        // True while a press the machine refused (and keeps pending) came from the Attack input: it is dropped when
        // the input stops being held, and the cast it starts later is an input cast.
        private bool _inputPending;

        private CastAnchors _anchors;

        // Test seams: where the crosshair points and whether Attack is held. Null in production.
        internal System.Func<Vector3> AimOverride { get; set; }
        internal System.Func<bool> AttackHeldSource { get; set; }
        // Test seam: the clock every machine tick uses (Time.time when null).
        internal System.Func<float> ClockOverride { get; set; }

        internal float Now => ClockOverride != null ? ClockOverride() : Time.time;

        // The action state machine; the IK, animator and audio adapters read it. Null before Awake.
        public ActionMachine Machine { get; private set; }

        // Set by the networked game: shots, channels and parries go to the relay (the server) instead of dealing
        // damage here. Null offline, where the combat is the whole game.
        public ICombatRelay Relay { get; set; }

        private bool Relayed => Relay != null && Relay.Relaying;

        // Where the active spell starts from and where the crosshair points, as the relay streams them to the
        // server while a channel runs. Owner-only: the aim reads the local camera.
        public Vector3 CastPoint => CastOrigin();
        public Vector3 AimTarget => AimPoint();

        // The channelled-spell beam, for the replicas of other players' channels.
        public SpellBeam Beam => beam;

        public int MaxShieldCharges => shieldCharges;
        public int ShieldCharges => Machine?.ShieldCharges(Now) ?? shieldCharges;

        // True from the attack until the wizard stops facing the crosshair, and while the shield guard
        // is up. Used by the IK to aim the head and chest harder.
        public bool IsActing => Machine != null && Machine.IsActing;

        private void Awake()
        {
            var playerInput = GetComponent<PlayerInput>();
            _attackAction = playerInput != null && playerInput.actions != null ? playerInput.actions.FindAction("Attack") : null;
            Machine =new ActionMachine(new ActionSettings
            {
                boltDelaySeconds = boltDelaySeconds,
                faceAimHoldSeconds = faceAimHoldSeconds,
                shieldCharges = shieldCharges,
                chargeRechargeSeconds = chargeRechargeSeconds,
                perfectParrySeconds = perfectParrySeconds,
                guardSeconds = guardSeconds,
                partialBlock = partialBlock,
            }, CasterFor(activeSpell));
            Machine.StateChanged += OnActionChanged;
            Machine.ShotFired += FireShot;
            Machine.HitResolved += OnHitResolved;
            Machine.ChannelStarted += OnChannelStarted;
            Machine.ChannelTicked += OnChannelTicked;
            Machine.ChannelEnded += OnChannelEnded;
        }

        private void OnDestroy()
        {
            if (Machine == null) return;
            Machine.StateChanged -= OnActionChanged;
            Machine.ShotFired -= FireShot;
            Machine.HitResolved -= OnHitResolved;
            Machine.ChannelStarted -= OnChannelStarted;
            Machine.ChannelTicked -= OnChannelTicked;
            Machine.ChannelEnded -= OnChannelEnded;
        }

        // The shield flash follows the action state; the animator follows it in ActionAnimatorBridge.
        private void OnActionChanged(ActionStateId from, ActionStateId to)
        {
            if (ActionStateRules.StartsCast(from, to))
            {
                _attackStarts++;
                // A pending input press starts its cast on whichever tick finds the wizard ready (Step or not).
                if (_inputPending)
                {
                    _inputPending = false;
                    if (to == ActionStateId.Charging || to == ActionStateId.Channelling) _inputCast = true;
                }
                if (to == ActionStateId.Charging && Relayed) Relay.ChargeStarted();
            }
            else if (to == ActionStateId.Parry)
            {
                if (shield != null) shield.Flash(guardSeconds);
                if (Relayed) Relay.ParryPressed();
            }
        }

        private void OnHitResolved(HitResult hit)
        {
            if (hit.Grade != ParryGrade.None && shield != null) shield.Deflect();
        }

        // The Attack action is Press-and-Release: it reports the press and the release, which a charge
        // and a channel need.
        public void OnAttack(InputValue value)
        {
            // The release is ignored too: a button let go behind a menu must not fire the charge. Step drops it.
            if (LocalInputGate.Blocked) return;
            if (value.isPressed) StartAttackFromInput();
            else ReleaseAttack();
        }

        // An attack from the Attack input: a hold it starts is dropped if the input stops being held.
        internal bool StartAttackFromInput()
        {
            var started = Attack();
            if (started) _inputCast = true;
            else if (Machine.HasPendingAttack) _inputPending = true;
            return started;
        }

        // The cast animation reached its wind-up pose (ActionAnimatorBridge): a channel waiting for it starts now.
        public void ReportPoseReached()
        {
            if (Machine != null) Machine.PoseReached(Now);
        }

        public void ReleaseAttack()
        {
            _inputCast = false;
            _inputPending = false;
            Machine.Tick(new ActionIntent(false, false, true), Now);
        }

        // The spell the attack casts. Null means the Base default of the action machine.
        public SpellDefinition ActiveSpell => activeSpell;

        // Raised by SetSpell when the held spell becomes a different one (a pickup or loadout swap). The
        // spell assigned in the inspector is not an event: nobody can subscribe before Awake.
        public event System.Action<SpellDefinition> SpellChanged;

        // Swaps the spell; a cast in progress is cancelled.
        public void SetSpell(SpellDefinition spell)
        {
            var changed = !ReferenceEquals(activeSpell, spell);
            activeSpell = spell;
            if (Machine != null) Machine.SetCaster(CasterFor(spell) ?? new SpellCaster(BaseConfig), Now);
            if (changed) SpellChanged?.Invoke(spell);
        }

        private static readonly CastConfig BaseConfig = new CastConfig
        {
            Pattern = CastPattern.Single, Damage = 18, CooldownSeconds = 0.5f,
        };

        private static SpellCaster CasterFor(SpellDefinition spell) =>
            spell != null ? new SpellCaster(spell.ToCastConfig()) : null;

        public void OnParry(InputValue value)
        {
            if (value.isPressed && !LocalInputGate.Blocked) Parry();
        }

        public bool Attack()
        {
            var before = _attackStarts;
            Machine.Tick(new ActionIntent(true, false), Now);
            return _attackStarts != before;
        }

        private void Update()
        {
            Step(Now, AttackHeld());
        }

        // One frame of the machine. A hold (charge, channel) whose attack input is no longer held lost its
        // release (focus lost, input disabled or blocked): it is dropped, not fired. Only casts started from the input count;
        // a scripted Attack() has no input to lose.
        internal void Step(float now, bool attackHeld)
        {
            attackHeld &= !LocalInputGate.Blocked;
            if (!Machine.IsHolding) _inputCast = false;
            if (!Machine.HasPendingAttack) _inputPending = false;
            var lost = !attackHeld && Machine.IsHolding && _inputCast;
            if (lost) _inputCast = false;
            if (!attackHeld && _inputPending)
            {
                Machine.DropPendingAttack(); // the click was let go without a release event
                _inputPending = false;
            }
            Machine.Tick(new ActionIntent(false, false, false, lost), now); // a pending press that starts is promoted in OnActionChanged
            UpdateChargeOrb(now);
        }

        // The orb follows the machine: shown while a charge is held, hidden in every other state, so release,
        // parry, a spell swap and a lost release all hide it without each having to know about it.
        private void UpdateChargeOrb(float now)
        {
            if (chargeOrb == null) return;
            if (Machine.Current == ActionStateId.Charging && activeSpell != null)
                chargeOrb.Show(activeSpell, Machine.ChargeLevel(now), now, CastOrigin());
            else
                chargeOrb.Hide();
        }

        // False only when the Attack action exists and is not pressed; without PlayerInput nothing can
        // say the hold ended, so it keeps going.
        private bool AttackHeld()
        {
            if (AttackHeldSource != null) return AttackHeldSource();
            if (_attackAction == null) return true;
            return _attackAction.IsPressed();
        }

        // Runs after the movement controller, which only turns the wizard toward where it walks, so an
        // attack always faces the crosshair until the bolt is gone.
        private void LateUpdate()
        {
            if (Machine.FacesAim) FaceAim();
        }

        private void FaceAim()
        {
            var current = transform.eulerAngles.y;
            var target = AimFacing.YawToward(transform.position, AimPoint(), current);
            var yaw = AimFacing.Turn(current, target, faceAimDegreesPerSecond * Time.deltaTime);
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        }

        // Speed comes from the active spell, damage and spread from the shot.
        private void FireShot(ProjectileShot shot)
        {
            // The spell's own projectile when it has one, else the caster's default.
            var prefab = activeSpell != null ? activeSpell.ProjectileOr(boltPrefab) : boltPrefab;
            if (prefab == null) return;
            var origin = CastOrigin();
            var direction = ShotAim.Offset(AimPoint() - origin, shot.SpreadDegrees);
            if (Relayed)
            {
                // The server decides what the shot hits; this one only predicts how it looks.
                var cosmetic = LaunchCosmetic(activeSpell, origin, direction, shot.Charge, BoltMode.Cosmetic, 0f);
                if (cosmetic != null) Relay.ShotFired(activeSpell, origin, direction.normalized, shot.Charge, shot.Index, cosmetic);
                return;
            }
            var bolt = BoltPool.Get(prefab, origin, Quaternion.identity);
            var projectile = activeSpell != null ? activeSpell.Projectile : BaseProjectile;
            try
            {
                bolt.Launch(gameObject, direction, projectile, shot.Damage, activeSpell, shot.Charge);
            }
            catch
            {
                BoltPool.Release(bolt); // a bolt that never flew must not stay active
                throw;
            }
            if (activeSpell != null && activeSpell.Effects.castEffect != null)
                Instantiate(activeSpell.Effects.castEffect, origin, Quaternion.LookRotation(direction));
        }

        // A bolt that looks like a shot of `spell` but deals no damage: the caster's prediction of its own shot or a
        // replica of another player's (BoltMode). A null spell is the base spell. Null when there is no bolt to draw.
        public Bolt LaunchCosmetic(SpellDefinition spell, Vector3 origin, Vector3 direction, float charge, BoltMode mode, float elapsedSeconds)
        {
            var prefab = spell != null ? spell.ProjectileOr(boltPrefab) : boltPrefab;
            if (prefab == null) return null;
            var bolt = BoltPool.Get(prefab, origin, Quaternion.identity);
            var projectile = spell != null ? spell.Projectile : BaseProjectile;
            try
            {
                bolt.Launch(gameObject, direction, projectile, 0, spell, charge, mode, elapsedSeconds);
            }
            catch
            {
                BoltPool.Release(bolt);
                throw;
            }
            if (spell != null && spell.Effects.castEffect != null && direction.sqrMagnitude > 0f)
                Instantiate(spell.Effects.castEffect, origin, Quaternion.LookRotation(direction));
            return bolt;
        }

        // The default bolt of the wizard (the radius and life the server flies a spell without its own bolt by).
        public Bolt ProjectilePrefabFor(SpellDefinition spell) => spell != null ? spell.ProjectileOr(boltPrefab) : boltPrefab;

        private Vector3 MuzzlePosition() => muzzle != null ? muzzle.position : transform.position + Vector3.up * 1.3f;

        // Where the active spell starts from: its cast anchor on the wizard (the muzzle, the staff orb, ...), or
        // the muzzle when the wizard has no anchors.
        private Vector3 CastOrigin()
        {
            if (_anchors == null) _anchors = GetComponent<CastAnchors>();
            var fallback = MuzzlePosition();
            return _anchors != null ? _anchors.PositionFor(activeSpell != null ? activeSpell.CastAnchor : CastAnchors.Muzzle, fallback) : fallback;
        }

        private void OnChannelStarted()
        {
            if (beam != null) beam.Begin(gameObject, activeSpell, CastOrigin, AimPoint);
            if (Relayed) Relay.ChannelStarted(activeSpell, CastOrigin(), AimPoint());
        }

        // Relayed, the server ticks the damage; the beam is only drawn here.
        private void OnChannelTicked(int damage) { if (beam != null && !Relayed) beam.QueuePulse(damage); }

        private void OnChannelEnded(float seconds)
        {
            if (beam != null) beam.End();
            if (Relayed) Relay.ChannelEnded();
        }

        // Ballistics of the default Base spell: 30 m/s, straight.
        private static readonly SpellDefinition.ProjectileSettings BaseProjectile = new SpellDefinition.ProjectileSettings
        {
            speed = 30f, weight = 0f, drag = 0f, curveDegreesPerSecond = 0f, sizeScale = 1f, lifetimeSeconds = 3f,
        };

        // The point under the crosshair: the first thing the camera's centre ray hits that is not the
        // wizard, or a far point along that ray.
        private Vector3 AimPoint()
        {
            if (AimOverride != null) return AimOverride();
            return AimPointFrom(Camera.main);
        }

        internal Vector3 AimPointFrom(Camera cam)
        {
            if (cam == null) return transform.position + transform.forward * aimDistance;
            var ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            var best = ray.GetPoint(aimDistance);
            var bestDistance = aimDistance;
            foreach (var hit in Physics.RaycastAll(ray, aimDistance, CollisionLayers.SpellHitMask, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider.transform.IsChildOf(transform) || hit.distance >= bestDistance) continue;
                best = hit.point;
                bestDistance = hit.distance;
            }
            return best;
        }

        public void Parry()
        {
            Machine.Tick(new ActionIntent(false, true), Now);
        }

        // Restores every shield charge. False when the shield was already full.
        public bool RefillShield() => Machine.RefillShield(Now);

        // Empties the shield (the tutorial uses it so the refill pickup is not a no-op).
        public void DrainShield() => Machine.DrainShield(Now);

        public HitResult ResolveHit(int damage) => Machine.ResolveHit(damage, Now);
    }
}
