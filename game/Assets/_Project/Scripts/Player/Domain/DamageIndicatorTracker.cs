using System.Collections.Generic;
using UnityEngine;

namespace HexFall.Player
{
    // The marks of the directional damage indicator: one per attacker position, each fading out over its lifetime.
    // A new hit from about where a live mark already is refreshes it instead of stacking; past the cap the oldest
    // mark goes.
    public sealed class DamageIndicatorTracker
    {
        public readonly struct Mark
        {
            public readonly Vector3 Origin;
            public readonly float Strength;
            public readonly float Age;
            // Strength after fading: full when new, zero at the end of the lifetime.
            public readonly float Alpha;

            public Mark(Vector3 origin, float strength, float age, float alpha)
            {
                Origin = origin;
                Strength = strength;
                Age = age;
                Alpha = alpha;
            }
        }

        private readonly float _lifetime;
        private readonly int _maxMarks;
        private readonly float _mergeDistance;
        private readonly List<Mark> _marks = new List<Mark>();

        public DamageIndicatorTracker(float lifetimeSeconds, int maxMarks, float mergeDistance)
        {
            _lifetime = float.IsNaN(lifetimeSeconds) || lifetimeSeconds < 0.01f ? 0.01f : lifetimeSeconds;
            _maxMarks = Mathf.Max(1, maxMarks);
            _mergeDistance = float.IsNaN(mergeDistance) ? 0f : Mathf.Max(0f, mergeDistance);
        }

        public int Count => _marks.Count;
        public IReadOnlyList<Mark> Marks => _marks;

        // How strongly a hit reads: nothing for no damage (or no max health to compare with), otherwise a line from
        // minStrength (a scratch) to 1 (the whole health or more) over the share of max health taken.
        public static float StrengthOf(int taken, int maxHealth, float minStrength = 0.35f)
        {
            if (taken <= 0 || maxHealth <= 0) return 0f;
            var min = float.IsNaN(minStrength) ? 0f : Mathf.Clamp01(minStrength);
            return min + (1f - min) * Mathf.Clamp01(taken / (float)maxHealth);
        }

        public void Add(Vector3 origin, float strength)
        {
            if (float.IsNaN(strength) || strength <= 0f) return;
            strength = Mathf.Min(1f, strength);

            for (var i = 0; i < _marks.Count; i++)
            {
                if ((_marks[i].Origin - origin).sqrMagnitude > _mergeDistance * _mergeDistance) continue;
                // The refreshed mark keeps the stronger of what it showed and what hit it now.
                _marks[i] = Make(origin, Mathf.Max(_marks[i].Alpha, strength), 0f);
                return;
            }

            if (_marks.Count >= _maxMarks) _marks.RemoveAt(OldestIndex());
            _marks.Add(Make(origin, strength, 0f));
        }

        public void Step(float deltaTime)
        {
            if (float.IsNaN(deltaTime) || deltaTime <= 0f) return;
            for (var i = _marks.Count - 1; i >= 0; i--)
            {
                var age = _marks[i].Age + deltaTime;
                if (age >= _lifetime) _marks.RemoveAt(i);
                else _marks[i] = Make(_marks[i].Origin, _marks[i].Strength, age);
            }
        }

        public void Clear() => _marks.Clear();

        private Mark Make(Vector3 origin, float strength, float age)
        {
            var left = 1f - Mathf.Clamp01(age / _lifetime);
            return new Mark(origin, strength, age, strength * left * left);
        }

        private int OldestIndex()
        {
            var oldest = 0;
            for (var i = 1; i < _marks.Count; i++)
                if (_marks[i].Age > _marks[oldest].Age) oldest = i;
            return oldest;
        }
    }
}
