using System;
using System.Collections.Generic;

namespace HexFall.Player
{
    public readonly struct FlameCardState
    {
        public readonly float Progress;       // life progress in [0,1]
        public readonly float Fade;           // opacity in [0,1] (fade in, hold, fade out)
        public readonly float AngleDegrees;   // position around the vertical axis, in [0,360)
        public readonly float Direction;      // +1 or -1: which way the card turns
        public readonly float Height;         // base height of the card, in orb-radius units
        public readonly float Radius;         // distance from the axis, in orb-radius units (> 1 = outside the sphere)
        public readonly float Lifetime;       // seconds the card lives
        public readonly int Generation;       // how many times this slot has respawned (0 = the initial card)

        public FlameCardState(float progress, float fade, float angleDegrees, float direction, float height, float radius, float lifetime, int generation = 0)
        {
            Progress = progress;
            Fade = fade;
            AngleDegrees = angleDegrees;
            Direction = direction;
            Height = height;
            Radius = radius;
            Lifetime = lifetime;
            Generation = generation;
        }
    }

    // Keeps N flame bands (formerly cards) alive around the fire orb. Each one starts at a random angle, turns horizontally at the
    // angular speed (optionally in a random direction), fades in, holds and fades out, then respawns somewhere else
    // with a new height and radius within the bounds. Lifetimes are staggered: the initial life phases are spread
    // evenly, and every respawn picks a lifetime whose expiry stays apart from the other cards' (several candidates,
    // then the farthest one), so the cards never vanish together. A finished card carries its leftover time into the
    // next one, so a hitched delta does not respawn them all at once. Pure: the random source is injected.
    public sealed class FlameCardScheduler
    {
        public const int MaxCards = 12;
        private const float FadeInEnd = 0.2f;
        private const float FadeOutStart = 0.65f;
        private const int Candidates = 8;
        private const int MaxCarryRespawns = 16;

        private readonly Random _random;
        private readonly float _angularSpeed;
        private readonly bool _randomDirection;
        private readonly float _minLifetime;
        private readonly float _maxLifetime;
        private readonly float _minHeight;
        private readonly float _maxHeight;
        private readonly float _minRadius;
        private readonly float _maxRadius;
        private readonly float _minExpiryGap;
        private readonly float[] _age;
        private readonly float[] _startAngle;
        private readonly FlameCardState[] _states;
        private readonly bool[] _placed;
        private readonly float[] _lifetimes = new float[Candidates];
        private readonly float[] _remaining = new float[Candidates];
        private readonly float[] _others;

        public IReadOnlyList<FlameCardState> Cards => _states;

        public FlameCardScheduler(Random random, int count = 5, float angularSpeedDegrees = 70f, bool randomDirection = false,
            float minLifetime = 1f, float maxLifetime = 1.8f, float minHeight = -0.35f, float maxHeight = 0.5f,
            float minRadius = 1.08f, float maxRadius = 1.3f, float minExpiryGap = 0.15f)
        {
            if (random == null) throw new ArgumentNullException(nameof(random));
            if (count < 1 || count > MaxCards) throw new ArgumentOutOfRangeException(nameof(count));
            if (!IsFinite(angularSpeedDegrees) || angularSpeedDegrees < 0f) throw new ArgumentOutOfRangeException(nameof(angularSpeedDegrees), "must be a finite value >= 0");
            if (!IsFinite(minLifetime) || !IsFinite(maxLifetime) || minLifetime <= 0f || maxLifetime < minLifetime) throw new ArgumentException("invalid lifetime range");
            if (!IsFinite(minHeight) || !IsFinite(maxHeight) || maxHeight < minHeight) throw new ArgumentException("invalid height range");
            if (!IsFinite(minRadius) || !IsFinite(maxRadius) || minRadius <= 0f || maxRadius < minRadius) throw new ArgumentException("invalid radius range");
            if (!IsFinite(minExpiryGap) || minExpiryGap < 0f) throw new ArgumentOutOfRangeException(nameof(minExpiryGap), "must be a finite value >= 0");

            _random = random;
            _angularSpeed = angularSpeedDegrees;
            _randomDirection = randomDirection;
            _minLifetime = minLifetime;
            _maxLifetime = maxLifetime;
            _minHeight = minHeight;
            _maxHeight = maxHeight;
            _minRadius = minRadius;
            _maxRadius = maxRadius;
            _minExpiryGap = minExpiryGap;
            _age = new float[count];
            _startAngle = new float[count];
            _states = new FlameCardState[count];
            _placed = new bool[count];
            _others = new float[count];

            for (int i = 0; i < count; i++)
            {
                float phase = (i + (float)_random.NextDouble() * 0.5f) / count; // evenly spread life phases
                float lifetime = PickLifetime(i, 0f, phase, NextLifetime());
                _age[i] = phase * lifetime;
                _startAngle[i] = (float)_random.NextDouble() * 360f;
                float direction = NextDirection();
                _states[i] = Make(i, _age[i] / lifetime, lifetime, direction, Between(_minHeight, _maxHeight), Between(_minRadius, _maxRadius), 0);
                _placed[i] = true;
            }
        }

        // Opacity over the life: 0 at the ends, 1 between FadeInEnd and FadeOutStart, smooth in between.
        public static float FadeAt(float progress)
        {
            if (float.IsNaN(progress)) return 0f;
            float p = Math.Max(0f, Math.Min(1f, progress));
            return Smooth(p / FadeInEnd) * (1f - Smooth((p - FadeOutStart) / (1f - FadeOutStart)));
        }

        // Negative, NaN and infinite deltas are ignored.
        public void Tick(float deltaTime)
        {
            if (float.IsNaN(deltaTime) || float.IsInfinity(deltaTime) || deltaTime <= 0f) return;

            var expired = new List<int>();
            for (int i = 0; i < _states.Length; i++)
            {
                _age[i] += deltaTime;
                var s = _states[i];
                if (_age[i] >= s.Lifetime)
                {
                    _placed[i] = false; // not one of the "others" until it has respawned
                    expired.Add(i);
                }
                else
                    _states[i] = Make(i, _age[i] / s.Lifetime, s.Lifetime, s.Direction, s.Height, s.Radius, s.Generation);
            }

            foreach (int i in expired) Respawn(i);
        }

        private void Respawn(int i)
        {
            // Carry the time past the expiry into the new card, consuming whole lifetimes a hitch skipped over.
            float leftover = _age[i] - _states[i].Lifetime;
            int generation = _states[i].Generation + 1;
            float lifetime = NextLifetime();
            for (int guard = 0; leftover >= lifetime; guard++)
            {
                if (guard >= MaxCarryRespawns)
                {
                    leftover %= lifetime;
                    break;
                }

                leftover -= lifetime;
                lifetime = NextLifetime();
            }

            lifetime = PickLifetime(i, leftover, 0f, lifetime);
            _age[i] = leftover;
            _startAngle[i] = (float)_random.NextDouble() * 360f;
            _states[i] = Make(i, leftover / lifetime, lifetime, NextDirection(), Between(_minHeight, _maxHeight), Between(_minRadius, _maxRadius), generation);
            _placed[i] = true;
        }

        // Lifetime whose remaining time stays apart from the other cards' remaining time. The card has already lived
        // `age` seconds (respawn carry) or sits at life `phase` (initial spread); redraws that would not outlast
        // `age` are replaced by `first`, which is known to.
        private float PickLifetime(int self, float age, float phase, float first)
        {
            _lifetimes[0] = first;
            for (int k = 1; k < Candidates; k++)
            {
                float candidate = NextLifetime();
                _lifetimes[k] = candidate * (1f - phase) > age ? candidate : first;
            }

            for (int k = 0; k < Candidates; k++) _remaining[k] = _lifetimes[k] * (1f - phase) - age;
            int n = 0;
            for (int j = 0; j < _states.Length; j++)
            {
                if (j == self || !_placed[j]) continue;
                _others[n++] = _states[j].Lifetime - _age[j];
            }

            return _lifetimes[WindCurrentScheduler.PickIndex(_remaining, _others, n, _minExpiryGap)];
        }

        private FlameCardState Make(int i, float progress, float lifetime, float direction, float height, float radius, int generation)
        {
            float angle = Wrap(_startAngle[i] + direction * _angularSpeed * _age[i]);
            return new FlameCardState(progress, FadeAt(progress), angle, direction, height, radius, lifetime, generation);
        }

        private static float Wrap(float degrees)
        {
            degrees %= 360f;
            return degrees < 0f ? degrees + 360f : degrees;
        }

        private float NextDirection() => _randomDirection && _random.NextDouble() < 0.5 ? -1f : 1f;

        private float NextLifetime() => Between(_minLifetime, _maxLifetime);

        private float Between(float min, float max) => min + (float)_random.NextDouble() * (max - min);

        private static float Smooth(float t)
        {
            t = Math.Max(0f, Math.Min(1f, t));
            return t * t * (3f - 2f * t);
        }

        private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
