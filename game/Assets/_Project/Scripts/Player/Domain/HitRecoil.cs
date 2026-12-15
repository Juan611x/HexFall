using UnityEngine;

namespace HexFall.Player
{
    // The upper body's recoil from hits: three independent damped springs (pitch / yaw / roll in body space,
    // degrees, Unity Euler order x / y / z) pulled back to zero. A kick adds angular velocity; each axis is
    // capped so stacked hits add up to the cap and no further. Stepping is split into equal sub-steps no longer
    // than MaxSubStep, so the motion is the same at any frame rate.
    public sealed class HitRecoil
    {
        private const float MaxSubStep = 1f / 240f;
        private const float MaxFrame = 1f;
        private const float RestAngle = 0.01f;
        private const float RestSpeed = 0.1f;

        private readonly float _stiffness;
        private readonly float _damping;
        private readonly float _maxAngle;
        private Vector3 _angles;
        private Vector3 _velocity;

        // frequency: natural frequency in Hz (how fast it springs back). dampingRatio: 0 bounces forever, 1 does
        // not overshoot. maxAngle: cap per axis in degrees. Odd values are made safe rather than thrown.
        public HitRecoil(float frequency, float dampingRatio, float maxAngle)
        {
            var hz = Sane(frequency, 1f);
            var omega = 2f * Mathf.PI * (hz > 0f ? hz : 1f);
            _stiffness = omega * omega;
            _damping = 2f * Mathf.Clamp(Sane(dampingRatio, 0.5f), 0f, 4f) * omega;
            _maxAngle = Sane(maxAngle, 0f);
        }

        // Current offset in degrees: x pitch (+ tips the top forward), y yaw (+ turns the right shoulder back), z roll.
        public Vector3 Angles => _angles;

        public bool AtRest => _angles == Vector3.zero && _velocity == Vector3.zero;

        // Adds angular velocity (degrees per second). Non-finite impulses are ignored.
        public void Kick(Vector3 angularImpulse)
        {
            if (!IsFinite(angularImpulse.x) || !IsFinite(angularImpulse.y) || !IsFinite(angularImpulse.z)) return;
            _velocity += angularImpulse;
        }

        // Advances the springs by dt seconds. Non-finite or non-positive dt does nothing; a long hitch is cut to MaxFrame.
        public void Step(float dt)
        {
            if (!IsFinite(dt) || dt <= 0f || AtRest) return;
            dt = Mathf.Min(dt, MaxFrame);

            var steps = Mathf.CeilToInt(dt / MaxSubStep);
            var h = dt / steps;
            for (var i = 0; i < steps; i++)
            {
                _angles.x = Advance(_angles.x, ref _velocity.x, h);
                _angles.y = Advance(_angles.y, ref _velocity.y, h);
                _angles.z = Advance(_angles.z, ref _velocity.z, h);
            }

            SettleIfStill();
        }

        public void Reset()
        {
            _angles = Vector3.zero;
            _velocity = Vector3.zero;
        }

        // Semi-implicit Euler on one axis, then the cap: an angle pushed past it is held there and loses the
        // velocity that pushes it further out.
        private float Advance(float angle, ref float velocity, float h)
        {
            velocity += (-_stiffness * angle - _damping * velocity) * h;
            angle += velocity * h;
            if (Mathf.Abs(angle) > _maxAngle)
            {
                angle = Mathf.Sign(angle) * _maxAngle;
                if (velocity * angle > 0f) velocity = 0f;
            }
            return angle;
        }

        private void SettleIfStill()
        {
            if (Mathf.Abs(_angles.x) > RestAngle || Mathf.Abs(_angles.y) > RestAngle || Mathf.Abs(_angles.z) > RestAngle) return;
            if (Mathf.Abs(_velocity.x) > RestSpeed || Mathf.Abs(_velocity.y) > RestSpeed || Mathf.Abs(_velocity.z) > RestSpeed) return;
            Reset();
        }

        private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

        private static float Sane(float value, float fallback) => IsFinite(value) && value >= 0f ? value : fallback;
    }
}
