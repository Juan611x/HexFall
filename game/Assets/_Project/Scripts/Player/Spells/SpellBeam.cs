using System;
using System.Collections.Generic;
using HexFall.Player.Spells;
using UnityEngine;

namespace HexFall.Player
{
    // The visible and damaging side of a channelled spell (Water). Child of the wizard, driven by
    // PlayerCombat from the channel events: Begin shows a stretched cylinder tinted with the spell colour,
    // Refresh stretches it every frame, Pulse (one per channel tick) deals that tick's damage to whatever
    // the beam meets first, End hides it. Geometry is BeamTrace; this class only asks the physics engine.
    // Runs after the Cinemachine brain (order 100, LateUpdate): the muzzle (animated staff orb), the wizard's
    // facing and position and the camera aim are all final by then, so the beam never lags a frame behind.
    [DefaultExecutionOrder(ExecutionOrder)]
    public class SpellBeam : MonoBehaviour
    {
        public const int ExecutionOrder = 200;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        [Tooltip("Placed at the muzzle facing the aim; its Z scale is the beam length, X and Y the width.")]
        [SerializeField] private Transform pivot;
        [Tooltip("The cylinder's renderer, tinted with the spell colour through a property block.")]
        [SerializeField] private Renderer visual;
        [SerializeField] private float width = 0.25f;
        [Tooltip("Spray at the beam end (a child of the pivot at local z 1); it only emits while the beam hits a surface.")]
        [SerializeField] private ParticleSystem endSplash;
        [Tooltip("Looping water jet that runs exactly while the beam is out (optional).")]
        [SerializeField] private BoltFlightAudio jetAudio;
        [Tooltip("Looping impact sound at the beam end: the spell's enemy or surface hit clip, silent on nothing (optional).")]
        [SerializeField] private BeamImpactAudio impactAudio;

        private GameObject _owner;
        private SpellDefinition _spell;
        private MaterialPropertyBlock _block;
        private Func<Vector3> _origin;
        private Func<Vector3> _aim;
        private readonly List<int> _queuedTicks = new List<int>();
        private Vector3 _lastOrigin;
        private Vector3 _lastAim;
        private bool _hasPose;

        public bool IsActive { get; private set; }

        // Length of the beam as last drawn; 0 while inactive.
        public float Length { get; private set; }

        // The channel started: show the beam in the spell colour. The owner's colliders are never hit.
        public void Begin(GameObject owner, SpellDefinition spell) => Begin(owner, spell, null, null);

        // With sources, the beam draws itself and deals its queued ticks at the end of every frame.
        public void Begin(GameObject owner, SpellDefinition spell, Func<Vector3> origin, Func<Vector3> aim)
        {
            _origin = origin;
            _aim = aim;
            _queuedTicks.Clear();
            _hasPose = false;
            _owner = owner;
            _spell = spell;
            IsActive = true;
            Length = 0f;
            Tint();
            if (pivot != null) pivot.gameObject.SetActive(true);
            if (jetAudio != null) jetAudio.Play();
        }

        // The channel ended, was parried or cancelled: hide the beam. A tick the machine already fired in this
        // frame was emitted (expiry, release, parry and swap all raise the tick and the end in one step), so it
        // lands first, along the latest pose, before the beam is hidden.
        // If the owner is already destroyed the sources cannot be trusted: it only hides, nothing is evaluated or dealt.
        public void End()
        {
            if (IsActive && !OwnerDestroyed) UpdateToFinalPose();
            Hide();
        }

        // Teardown (the beam or its wizard is disabled or destroyed): hide and clear, no pose, no damage.
        private void OnDisable() => Hide();

        private bool OwnerDestroyed => !ReferenceEquals(_owner, null) && _owner == null;

        private void Hide()
        {
            IsActive = false;
            Length = 0f;
            _queuedTicks.Clear();
            SetSplash(false);
            if (jetAudio != null) jetAudio.Stop();
            if (impactAudio != null) impactAudio.Stop();
            if (pivot != null) pivot.gameObject.SetActive(false);
        }

        // A channel tick fired mid-frame. With sources its damage lands in the end-of-frame pass (or in End),
        // along the final pose. Without sources nothing would ever drain a queue, so it pulses at once along the
        // last pose given to Refresh (dropped if there was none).
        public void QueuePulse(int damage)
        {
            if (!IsActive) return;
            if (_origin != null && _aim != null) _queuedTicks.Add(damage);
            else if (_hasPose) Pulse(_lastOrigin, _lastAim, damage);
        }

        private void LateUpdate() => UpdateToFinalPose();

        // Draws the beam and deals the queued ticks from the sources' current origin and aim.
        public void UpdateToFinalPose()
        {
            if (!IsActive || _origin == null || _aim == null) return;
            Vector3 origin, aim;
            try
            {
                origin = _origin();
                aim = _aim();
            }
            catch (MissingReferenceException)
            {
                _queuedTicks.Clear(); // a source was destroyed: there is no pose to deal along
                return;
            }
            Refresh(origin, aim);
            var ticks = _queuedTicks.ToArray();
            _queuedTicks.Clear();
            foreach (var damage in ticks) Pulse(origin, aim, damage);
        }

        // Stretches the visual from the muzzle toward the aim point, to the range or the first surface.
        public void Refresh(Vector3 origin, Vector3 aimPoint)
        {
            if (!IsActive) return;
            _lastOrigin = origin;
            _lastAim = aimPoint;
            _hasPose = true;
            var direction = BeamTrace.DirectionTo(origin, aimPoint);
            var segment = Trace(origin, direction, out var nearest);
            Length = segment.Length;
            SetSplash(segment.Hit);
            ShowImpact(segment, nearest, origin, direction);
            if (pivot == null || direction == Vector3.zero) return;
            pivot.SetPositionAndRotation(origin, Quaternion.LookRotation(direction));
            var parent = pivot.parent != null ? pivot.parent.lossyScale : Vector3.one;
            pivot.localScale = new Vector3(
                width / Mathf.Max(Mathf.Abs(parent.x), 1e-4f),
                width / Mathf.Max(Mathf.Abs(parent.y), 1e-4f),
                segment.Length / Mathf.Max(Mathf.Abs(parent.z), 1e-4f));
        }

        // One channel tick: damages the IDamageable under the beam right now. A surface that is not
        // damageable only spawns the surface effects; nothing in range does nothing.
        public void Pulse(Vector3 origin, Vector3 aimPoint, int damage)
        {
            if (!IsActive) return;
            var direction = BeamTrace.DirectionTo(origin, aimPoint);
            var segment = Trace(origin, direction, out var hit);
            if (!segment.Hit) return;

            var point = hit.distance <= 0f ? origin : hit.point;
            var normal = hit.distance <= 0f ? -direction : hit.normal;
            var target = hit.collider.GetComponentInParent<IDamageable>();
            target?.TakeHit(new HitInfo(damage, _owner, point, normal, _spell));
            SpawnEffects(target != null, point, normal);
        }

        private BeamSegment Trace(Vector3 origin, Vector3 direction, out RaycastHit nearest)
        {
            nearest = default;
            var range = _spell != null ? _spell.Channel.rangeMeters : 0f;
            if (direction == Vector3.zero || !(range > 0f)) return BeamTrace.Resolve(origin, direction, range, null);

            float? distance = null;
            foreach (var hit in Physics.RaycastAll(origin, direction, range, ~0, QueryTriggerInteraction.Ignore))
            {
                if (OwnerFilter.Owns(_owner, hit.collider.transform)) continue;
                if (distance != null && hit.distance >= distance.Value) continue;
                distance = hit.distance;
                nearest = hit;
            }
            return BeamTrace.Resolve(origin, direction, range, distance);
        }

        private void ShowImpact(BeamSegment segment, RaycastHit nearest, Vector3 origin, Vector3 direction)
        {
            if (impactAudio == null) return;
            var damageable = segment.Hit && nearest.collider != null
                && nearest.collider.GetComponentInParent<IDamageable>() != null;
            var effects = _spell != null ? _spell.Effects : default;
            impactAudio.Show(segment.Hit, damageable, origin + direction * segment.Length, effects);
        }

        private void SetSplash(bool emitting)
        {
            if (endSplash == null) return;
            var emission = endSplash.emission;
            emission.enabled = emitting;
            // The emission flag alone sprays nothing on a stopped system (no play on awake, or a re-activated pivot).
            if (emitting && !endSplash.isPlaying) endSplash.Play(true);
        }

        private void Tint()
        {
            if (visual == null) return;
            _block ??= new MaterialPropertyBlock();
            _block.Clear();
            if (_spell != null)
            {
                _block.SetColor(BaseColorId, _spell.Color);
                _block.SetColor(ColorId, _spell.Color);
            }
            visual.SetPropertyBlock(_block);
        }

        // The spell's optional effect prefabs; they clean themselves up. None are set yet.
        private void SpawnEffects(bool damageable, Vector3 point, Vector3 normal)
        {
            if (_spell == null) return;
            var rotation = normal.sqrMagnitude > 0f ? Quaternion.LookRotation(normal) : Quaternion.identity;
            foreach (var prefab in HitEffectPlan.Select(damageable, _spell.Effects))
                Instantiate(prefab, point, rotation);
        }
    }
}
