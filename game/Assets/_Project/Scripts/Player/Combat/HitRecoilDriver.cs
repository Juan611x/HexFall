using System;
using HexFall.Player.Locomotion;
using UnityEngine;

namespace HexFall.Player
{
    // The upper body's recoil from a hit, on top of whatever the Animator plays. HitFeedback kicks it with every hit
    // that took damage (offline and on every network client), so no extra net message is needed. The hit's torque
    // about the pivot (where the torso bends) drives two HitRecoil springs: the body's and a softer, slower one for
    // the head (whiplash). Each frame the springs are written to the recoil handles: the sources of additive
    // OverrideTransform constraints (Pivot space) on spine, chest, head and upper arms. Each handle rests at identity
    // under a parent aligned with the wizard root, so a handle rotation is an offset in body axes (x right, y up,
    // z forward) that the constraint turns into the bone's own axes. Handles at rest leave the animated pose untouched.
    // Written in LateUpdate, the rig shows it the next frame (as with PlayerIKDriver). A dead wizard drops the
    // recoil and ignores hits, so nothing fights the death pose. Any missing handle only disables its own part.
    public sealed class HitRecoilDriver : MonoBehaviour
    {
        [Header("Rig")]
        [Tooltip("Where the torso bends (below the chest). Empty: the humanoid Spine bone, else Pivot Height above the root.")]
        [SerializeField] private Transform pivot;
        [SerializeField] private float pivotHeight = 0.95f;
        [SerializeField] private Transform spineHandle;
        [SerializeField] private Transform chestHandle;
        [SerializeField] private Transform headHandle;
        [SerializeField] private Transform leftArmHandle;
        [SerializeField] private Transform rightArmHandle;
        [Header("Body spring")]
        [SerializeField] private float frequency = 3.5f;
        [SerializeField] private float dampingRatio = 0.45f;
        [SerializeField] private float maxAngle = 25f;
        [Header("Head spring (softer: lags the body)")]
        [SerializeField] private float headFrequency = 2.5f;
        [SerializeField] private float headDampingRatio = 0.35f;
        [SerializeField] private float headMaxAngle = 30f;
        [Header("Kick")]
        [Tooltip("Degrees per second of kick per point of damage per metre of lever.")]
        [SerializeField] private float gain = 40f;
        [SerializeField] private float maxImpulse = 400f;
        [Tooltip("Scales every recoil rotation the handles show (after the springs, so their angle cap does not clip it). " +
                 "1 = the springs as they are; above 1 exaggerates the reaction.")]
        [SerializeField] private float exaggeration = 1.5f;
        [Header("Share of the body recoil per bone")]
        [SerializeField] private float spineShare = 0.3f;
        [SerializeField] private float chestShare = 0.5f;
        [SerializeField] private float headShare = 1f;
        [Tooltip("Struck-side arm swing back, per degree of torso twist.")]
        [SerializeField] private float armSwing = 0.6f;
        [Tooltip("The other arm swings forward (opens) by this share of the struck arm's swing.")]
        [SerializeField] private float otherArmShare = 0.5f;
        [Tooltip("Handle axis (body axes at bind) that swings the hanging left hand back. The rig binds in T-pose, so a " +
                 "hanging arm swings about the bind's -y on the left and +y on the right.")]
        [SerializeField] private Vector3 leftArmSwingAxis = Vector3.down;
        [SerializeField] private Vector3 rightArmSwingAxis = Vector3.up;

        private HitRecoil _body;
        private HitRecoil _head;
        private PlayerAnimatorBridge _bridge;
        private bool _bridgeLooked;
        private bool _handlesAtRest = true;

        // Whether the wizard is dead; the default asks the animator bridge (fed the server's dead flag). A test seam.
        internal Func<bool> DeadQuery;

        public Vector3 BodyAngles => Body.Angles;

        public Vector3 HeadAngles => Head.Angles;

        public bool AtRest => Body.AtRest && Head.AtRest;

        // Multiplier on every handle rotation; negative or non-finite values count as 0.
        public float Exaggeration
        {
            get => exaggeration;
            set => exaggeration = value;
        }

        private HitRecoil Body => _body ??= new HitRecoil(frequency, dampingRatio, maxAngle);

        private HitRecoil Head => _head ??= new HitRecoil(headFrequency, headDampingRatio, headMaxAngle);

        // Sets the rig references at runtime (a test seam; the prefab wires them in the Inspector).
        internal void SetRig(Transform pivotBone, Transform spine, Transform chest, Transform head, Transform leftArm, Transform rightArm)
        {
            pivot = pivotBone;
            spineHandle = spine;
            chestHandle = chest;
            headHandle = head;
            leftArmHandle = leftArm;
            rightArmHandle = rightArm;
            _handlesAtRest = false;
        }

        // A hit that took `taken` damage. Read in the wizard's own axes, so the reaction does not depend on facing.
        public void Kick(HitInfo hit, int taken)
        {
            if (taken <= 0 || IsDead()) return;
            Vector3? source = hit.Source != null ? hit.Source.transform.position : (Vector3?)null;
            var direction = HitTorque.Direction(hit.Point, hit.Normal, source);
            var body = transform;
            var impulse = HitTorque.Impulse(
                body.InverseTransformPoint(hit.Point),
                body.InverseTransformPoint(PivotPosition()),
                body.InverseTransformDirection(direction),
                taken, gain, maxImpulse);
            if (impulse == Vector3.zero) return;
            Body.Kick(impulse);
            Head.Kick(impulse);
        }

        private void LateUpdate() => Tick(Time.deltaTime);

        // Advances the springs and writes the handles.
        internal void Tick(float dt)
        {
            if (IsDead())
            {
                Body.Reset();
                Head.Reset();
            }
            else
            {
                Body.Step(dt);
                Head.Step(dt);
            }

            if (AtRest && _handlesAtRest) return;
            Write();
            _handlesAtRest = AtRest;
        }

        private void Write()
        {
            var scale = float.IsNaN(exaggeration) || float.IsInfinity(exaggeration) ? 0f : Mathf.Max(0f, exaggeration);
            var body = Body.Angles * scale;
            Set(spineHandle, body * spineShare);
            Set(chestHandle, body * chestShare);
            Set(headHandle, Head.Angles * (scale * headShare));
            Swing(leftArmHandle, leftArmSwingAxis, ArmPitch(body.y, -1f));
            Swing(rightArmHandle, rightArmSwingAxis, ArmPitch(body.y, 1f));
        }

        private static void Swing(Transform handle, Vector3 axis, float degrees)
        {
            if (handle != null) handle.localRotation = axis.sqrMagnitude > 0f ? Quaternion.AngleAxis(degrees, axis) : Quaternion.identity;
        }

        // + swings a hanging arm back about its swing axis. A twist that turns this arm's shoulder back (+y for the
        // right, -y for the left) swings it back; the opposite twist swings it forward, by the smaller share.
        private float ArmPitch(float yaw, float side)
        {
            var twist = yaw * side;
            return twist > 0f ? twist * armSwing : twist * armSwing * otherArmShare;
        }

        private static void Set(Transform handle, Vector3 euler)
        {
            if (handle != null) handle.localRotation = Quaternion.Euler(euler);
        }

        private Vector3 PivotPosition()
        {
            if (pivot == null)
            {
                var animator = GetComponent<Animator>();
                if (animator != null && animator.isHuman) pivot = animator.GetBoneTransform(HumanBodyBones.Spine);
            }
            return pivot != null ? pivot.position : transform.position + transform.up * pivotHeight;
        }

        private bool IsDead()
        {
            if (DeadQuery != null) return DeadQuery();
            if (!_bridgeLooked)
            {
                _bridge = GetComponent<PlayerAnimatorBridge>();
                _bridgeLooked = true;
            }
            return _bridge != null && _bridge.IsDead;
        }
    }
}
