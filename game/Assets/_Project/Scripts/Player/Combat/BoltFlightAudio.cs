using System;
using System.Collections.Generic;
using HexFall.World;
using UnityEngine;

namespace HexFall.Player
{
    // The looping sound a projectile makes in flight: one 3D looping source per clip layer, started by the
    // bolt on launch and stopped when its flight finishes. Sources are created on first Play and reused.
    public sealed class BoltFlightAudio : MonoBehaviour
    {
        [Serializable]
        public struct Layer
        {
            public AudioClip clip;
            [Range(0f, 1f)] public float volume;
        }

        [SerializeField] private Layer[] layers = Array.Empty<Layer>();
        [SerializeField] private float minDistance = 2f;
        [SerializeField] private float maxDistance = 30f;

        private readonly List<AudioSource> _sources = new List<AudioSource>();
        private bool _built;

        internal bool Active { get; private set; }
        internal IReadOnlyList<AudioSource> Sources => _sources;

        // Where in a clip of the given length the loop starts, for a random value in [0, 1).
        internal static float StartOffset(float clipLength, float random01) =>
            clipLength > 0f && random01 >= 0f && random01 < 1f ? clipLength * random01 : 0f;

        public void Play()
        {
            Build();
            var level = SpatialSfx.EffectsLevel();
            var index = 0;
            foreach (var layer in layers)
            {
                if (layer.clip == null) continue;
                var source = _sources[index++];
                source.volume = SpatialSfx.Scaled(layer.volume, level);
                source.time = StartOffset(layer.clip.length, UnityEngine.Random.value);
                if (Application.isPlaying) source.Play();
            }
            Active = true;
        }

        public void Stop()
        {
            foreach (var source in _sources) source.Stop();
            Active = false;
        }

        private void Build()
        {
            if (_built) return;
            _built = true;
            if (layers == null) return;
            foreach (var layer in layers)
            {
                if (layer.clip == null) continue;
                var source = gameObject.AddComponent<AudioSource>();
                source.clip = layer.clip;
                source.loop = true;
                source.playOnAwake = false;
                source.spatialBlend = 1f;
                source.rolloffMode = AudioRolloffMode.Linear;
                source.minDistance = minDistance;
                source.maxDistance = maxDistance;
                _sources.Add(source);
            }
        }
    }
}
