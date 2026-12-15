using UnityEngine;
using UnityEngine.InputSystem;

namespace HexFall.Player
{
    // Where a development strike lands, and from which side.
    public enum DevHitSpot
    {
        ChestFront,
        LeftShoulder,
        RightShoulder,
        ChestBack,
        Head,
    }

    // Development tool: number keys fake a hit on a chosen spot of this wizard's body (1 chest from the front,
    // 2 left shoulder, 3 right shoulder, 4 chest from behind, 5 head), so the hit reaction can be tuned on any spot
    // without lining up a shooter. The hit goes through HitFeedback only (recoil, hit shell, damage number); health,
    // shield and parry are not touched. Keys only work in the editor and development builds, and only on a wizard
    // that runs its own state: a networked copy (a view of the server's state) is never struck.
    public sealed class DevHitTester : MonoBehaviour
    {
        [Tooltip("Empty: the humanoid UpperChest (or Chest) bone.")]
        [SerializeField] private Transform chest;
        [Tooltip("Empty: the humanoid Head bone.")]
        [SerializeField] private Transform head;
        [Tooltip("Empty: the humanoid LeftUpperArm bone.")]
        [SerializeField] private Transform leftShoulder;
        [Tooltip("Empty: the humanoid RightUpperArm bone.")]
        [SerializeField] private Transform rightShoulder;
        [SerializeField] private int damage = 15;
        [Tooltip("How far in front of (or behind) the anchor the hit lands, in metres: the body's half depth.")]
        [SerializeField] private float surfaceDepth = 0.12f;

        private HitFeedback _feedback;
        private PlayerVitals _vitals;
        private bool _anchorsLooked;

        // Sets the anchors at runtime (a test seam; empty anchors fall back to the humanoid bones).
        internal void SetAnchors(Transform chestAnchor, Transform headAnchor, Transform leftShoulderAnchor, Transform rightShoulderAnchor)
        {
            chest = chestAnchor;
            head = headAnchor;
            leftShoulder = leftShoulderAnchor;
            rightShoulder = rightShoulderAnchor;
            _anchorsLooked = true;
        }

        private void Update()
        {
            if (!Debug.isDebugBuild) return;
            var keyboard = Keyboard.current;
            if (keyboard == null) return;
            if (keyboard.digit1Key.wasPressedThisFrame) Strike(DevHitSpot.ChestFront);
            else if (keyboard.digit2Key.wasPressedThisFrame) Strike(DevHitSpot.LeftShoulder);
            else if (keyboard.digit3Key.wasPressedThisFrame) Strike(DevHitSpot.RightShoulder);
            else if (keyboard.digit4Key.wasPressedThisFrame) Strike(DevHitSpot.ChestBack);
            else if (keyboard.digit5Key.wasPressedThisFrame) Strike(DevHitSpot.Head);
        }

        // Fakes one hit on the spot. False when nothing was struck (a networked copy, no anchor, no HitFeedback).
        public bool Strike(DevHitSpot spot)
        {
            if (_vitals == null) _vitals = GetComponent<PlayerVitals>();
            if (_vitals != null && _vitals.UsesReplicatedState) return false;
            if (_feedback == null) _feedback = GetComponent<HitFeedback>();
            if (_feedback == null) return false;
            var anchor = AnchorOf(spot);
            if (anchor == null) return false;

            // The struck surface faces the side the hit comes from; the hit travels against that normal.
            var normal = spot == DevHitSpot.ChestBack ? -transform.forward : transform.forward;
            var point = anchor.position + normal * surfaceDepth;
            _feedback.Show(new HitInfo(damage, null, point, normal), damage);
            return true;
        }

        private Transform AnchorOf(DevHitSpot spot)
        {
            LookUpAnchors();
            switch (spot)
            {
                case DevHitSpot.LeftShoulder: return leftShoulder;
                case DevHitSpot.RightShoulder: return rightShoulder;
                case DevHitSpot.Head: return head;
                default: return chest;
            }
        }

        private void LookUpAnchors()
        {
            if (_anchorsLooked) return;
            _anchorsLooked = true;
            var animator = GetComponent<Animator>();
            if (animator == null || !animator.isHuman) return;
            if (chest == null) chest = animator.GetBoneTransform(HumanBodyBones.UpperChest);
            if (chest == null) chest = animator.GetBoneTransform(HumanBodyBones.Chest);
            if (head == null) head = animator.GetBoneTransform(HumanBodyBones.Head);
            if (leftShoulder == null) leftShoulder = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            if (rightShoulder == null) rightShoulder = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
        }
    }
}
