using UnityEngine;

namespace HexFall.Player
{
    // On the root of a one-shot impact particle prefab: nothing pools these, so it destroys the effect once every
    // system has run dry, or after maxSeconds as a cap for a system that never ends.
    public class OneShotEffect : MonoBehaviour
    {
        public float maxSeconds = 4f;

        private ParticleSystem[] _systems;

        public float Elapsed { get; private set; }

        private void Update() => Advance(Time.deltaTime);

        internal void Advance(float dt)
        {
            if (float.IsNaN(dt) || float.IsInfinity(dt) || dt < 0f) return;
            Elapsed += dt;
            if (Elapsed >= maxSeconds || (HasSystems() && AllDone()))
            {
                if (Application.isPlaying) Destroy(gameObject);
                else DestroyImmediate(gameObject);
            }
        }

        private bool HasSystems()
        {
            if (_systems == null) _systems = GetComponentsInChildren<ParticleSystem>(true);
            return _systems.Length > 0;
        }

        // particleCount, not IsAlive: a looping system that is still playing reports alive with no particles, and
        // one that has not emitted yet reports none.
        private bool AllDone()
        {
            foreach (var p in _systems)
                if (p != null && (p.particleCount > 0 || p.isEmitting)) return false;
            return true;
        }
    }
}
