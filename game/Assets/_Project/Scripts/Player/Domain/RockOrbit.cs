using System;
using System.Collections.Generic;

namespace HexFall.Player
{
    public readonly struct RockChunkState
    {
        public readonly float Fade;                 // opacity in [0,1] (smooth fade in, hold, fade out)
        public readonly float Scale;                // size multiplier in [0,1]: follows the fade, so a chunk grows in and shrinks out
        public readonly float AngleDegrees;         // position around the vertical axis, in [0,360)
        public readonly float AngularSpeedDegrees;  // signed degrees per second of this chunk's orbit (sign = direction)
        public readonly float Height;               // base height, in orb-radius units
        public readonly float Radius;               // distance from the axis, in orb-radius units
        public readonly float Bob;                  // vertical offset in orb-radius units, within +-bobAmplitude
        public readonly float TumbleAxisX;          // unit axis the chunk tumbles around
        public readonly float TumbleAxisY;
        public readonly float TumbleAxisZ;
        public readonly float TumbleDegrees;        // rotation around that axis, in [0,360)
        public readonly float Seed;                 // renewed on every respawn, for the shader's per-chunk variation
        public readonly int Generation;             // how many times this slot has respawned

        public RockChunkState(float fade, float angleDegrees, float angularSpeedDegrees, float height, float radius, float bob,
            float tumbleAxisX, float tumbleAxisY, float tumbleAxisZ, float tumbleDegrees, float seed, int generation)
        {
            Fade = fade;
            Scale = fade;
            AngleDegrees = angleDegrees;
            AngularSpeedDegrees = angularSpeedDegrees;
            Height = height;
            Radius = radius;
            Bob = bob;
            TumbleAxisX = tumbleAxisX;
            TumbleAxisY = tumbleAxisY;
            TumbleAxisZ = tumbleAxisZ;
            TumbleDegrees = tumbleDegrees;
            Seed = seed;
            Generation = generation;
        }
    }

    // The orbit of the rock chunks around the earth orb. FlameCardScheduler (no angular speed of its own) decides each
    // slot's life: staggered spawn and expiry, fade, height and radius per spawn. On top of it every chunk gets, per
    // spawn, its own orbit speed and direction, a tumble axis and rate, a bob phase and a shader seed. Everything is a
    // function of the scheduler's life (age = progress * lifetime), so motion is continuous inside a life. Pure: the
    // random source is injected; bad deltas are ignored by the scheduler.
    public sealed class RockOrbit
    {
        public const int MaxChunks = FlameCardScheduler.MaxCards;

        private readonly Random _random;
        private readonly FlameCardScheduler _scheduler;
        private readonly float _minSpeed;
        private readonly float _maxSpeed;
        private readonly float _bobAmplitude;
        private readonly float _bobHz;
        private readonly float _minTumble;
        private readonly float _maxTumble;
        private readonly float[] _speed;
        private readonly float[] _axisX;
        private readonly float[] _axisY;
        private readonly float[] _axisZ;
        private readonly float[] _tumbleRate;
        private readonly float[] _tumbleStart;
        private readonly float[] _bobPhase;
        private readonly float[] _seed;
        private readonly int[] _generation;
        private readonly RockChunkState[] _states;

        public IReadOnlyList<RockChunkState> Chunks => _states;

        public RockOrbit(Random random, int count = 6, float minSpeedDegrees = 20f, float maxSpeedDegrees = 60f,
            float minLifetime = 5f, float maxLifetime = 9f, float minHeight = -0.45f, float maxHeight = 0.65f,
            float minRadius = 1.35f, float maxRadius = 1.9f, float bobAmplitude = 0.06f, float bobHz = 0.35f,
            float minTumbleDegrees = 25f, float maxTumbleDegrees = 70f, float minExpiryGap = 0.5f)
        {
            if (random == null) throw new ArgumentNullException(nameof(random));
            if (!IsFinite(minSpeedDegrees) || !IsFinite(maxSpeedDegrees) || minSpeedDegrees < 0f || maxSpeedDegrees < minSpeedDegrees)
                throw new ArgumentException("invalid orbit speed range");
            if (!IsFinite(minTumbleDegrees) || !IsFinite(maxTumbleDegrees) || minTumbleDegrees < 0f || maxTumbleDegrees < minTumbleDegrees)
                throw new ArgumentException("invalid tumble range");
            if (!IsFinite(bobAmplitude) || bobAmplitude < 0f) throw new ArgumentException("bob amplitude must be a finite value >= 0");
            if (!IsFinite(bobHz) || bobHz < 0f) throw new ArgumentException("bob frequency must be a finite value >= 0");

            // The scheduler validates count, lifetimes, heights, radii and the expiry gap.
            _scheduler = new FlameCardScheduler(random, count, 0f, true, minLifetime, maxLifetime, minHeight, maxHeight, minRadius, maxRadius, minExpiryGap);
            _random = random;
            _minSpeed = minSpeedDegrees;
            _maxSpeed = maxSpeedDegrees;
            _bobAmplitude = bobAmplitude;
            _bobHz = bobHz;
            _minTumble = minTumbleDegrees;
            _maxTumble = maxTumbleDegrees;

            int n = _scheduler.Cards.Count;
            _speed = new float[n];
            _axisX = new float[n];
            _axisY = new float[n];
            _axisZ = new float[n];
            _tumbleRate = new float[n];
            _tumbleStart = new float[n];
            _bobPhase = new float[n];
            _seed = new float[n];
            _generation = new int[n];
            _states = new RockChunkState[n];
            for (int i = 0; i < n; i++)
            {
                Redraw(i);
                _generation[i] = _scheduler.Cards[i].Generation;
            }

            Rebuild();
        }

        // Negative, NaN and infinite deltas are ignored.
        public void Tick(float deltaTime)
        {
            if (float.IsNaN(deltaTime) || float.IsInfinity(deltaTime) || deltaTime <= 0f) return;
            _scheduler.Tick(deltaTime);
            Rebuild();
        }

        private void Rebuild()
        {
            for (int i = 0; i < _states.Length; i++)
            {
                var card = _scheduler.Cards[i];
                if (card.Generation != _generation[i])
                {
                    _generation[i] = card.Generation;
                    Redraw(i);
                }

                float age = card.Progress * card.Lifetime;
                float signedSpeed = card.Direction * _speed[i];
                float angle = Wrap(card.AngleDegrees + signedSpeed * age);
                float bob = _bobAmplitude * (float)Math.Sin(2.0 * Math.PI * (_bobHz * age + _bobPhase[i]));
                float tumble = Wrap(_tumbleStart[i] + _tumbleRate[i] * age);
                _states[i] = new RockChunkState(card.Fade, angle, signedSpeed, card.Height, card.Radius, bob,
                    _axisX[i], _axisY[i], _axisZ[i], tumble, _seed[i], card.Generation);
            }
        }

        // The per-spawn draws of one slot.
        private void Redraw(int i)
        {
            _speed[i] = Between(_minSpeed, _maxSpeed);
            double z = _random.NextDouble() * 2.0 - 1.0;
            double theta = _random.NextDouble() * 2.0 * Math.PI;
            double r = Math.Sqrt(Math.Max(0.0, 1.0 - z * z));
            _axisX[i] = (float)(r * Math.Cos(theta));
            _axisY[i] = (float)z;
            _axisZ[i] = (float)(r * Math.Sin(theta));
            _tumbleRate[i] = Between(_minTumble, _maxTumble);
            _tumbleStart[i] = (float)_random.NextDouble() * 360f;
            _bobPhase[i] = (float)_random.NextDouble();
            _seed[i] = (float)_random.NextDouble() * 100f;
        }

        private float Between(float min, float max) => min + (float)_random.NextDouble() * (max - min);

        private static float Wrap(float degrees)
        {
            degrees %= 360f;
            return degrees < 0f ? degrees + 360f : degrees;
        }

        private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
