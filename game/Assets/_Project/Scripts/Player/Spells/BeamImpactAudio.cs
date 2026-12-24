using HexFall.Player.Spells;
using HexFall.World;
using UnityEngine;

namespace HexFall.Player
{
    // The looping sound at the end of a channelled beam. It follows what the beam touches: the spell's enemy
    // clip on a damageable target, its surface clip on any other surface, silence when nothing is hit.
    // The source is built on first use; an unchanged clip keeps playing so it never restarts every frame.
    public sealed class BeamImpactAudio : MonoBehaviour
    {
        [SerializeField] private float minDistance = 2f;
        [SerializeField] private float maxDistance = 30f;

        private AudioSource _source;

        internal bool Active { get; private set; }
        internal AudioClip CurrentClip { get; private set; }
        internal AudioSource Source => _source;

        // How many times a loop was actually started (a new or swapped clip).
        internal int Starts { get; private set; }

        internal void Show(bool hit, bool damageable, Vector3 point, SpellDefinition.SpellEffects effects)
        {
            var (clip, volume) = HitSoundPlan.Select(damageable, effects, null, 0f);
            if (!hit || clip == null)
            {
                Stop();
                return;
            }

            transform.position = point;
            if (Active && ReferenceEquals(clip, CurrentClip))
            {
                // A held beam keeps its loop, so a mixer change has to reach the source already playing.
                ApplyVolume(volume);
                return;
            }

            Build();
            _source.clip = clip;
            ApplyVolume(volume);
            _source.time = BoltFlightAudio.StartOffset(clip.length, Random.value);
            if (Application.isPlaying) _source.Play();
            CurrentClip = clip;
            Active = true;
            Starts++;
        }

        private void ApplyVolume(float volume) => _source.volume = SpatialSfx.Scaled(volume, SpatialSfx.EffectsLevel());

        public void Stop()
        {
            if (_source != null) _source.Stop();
            CurrentClip = null;
            Active = false;
        }

        private void Build()
        {
            if (_source != null) return;
            _source = gameObject.AddComponent<AudioSource>();
            _source.loop = true;
            _source.playOnAwake = false;
            _source.spatialBlend = 1f;
            _source.rolloffMode = AudioRolloffMode.Linear;
            _source.minDistance = minDistance;
            _source.maxDistance = maxDistance;
        }
    }
}
