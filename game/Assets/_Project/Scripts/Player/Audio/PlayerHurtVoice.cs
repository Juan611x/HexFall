using System;
using UnityEngine;

namespace HexFall.Player
{
    // The local wizard grunts when damage gets through. HurtVoiceGate keeps it to one grunt per burst
    // (a rock volley, a water beam) and alternates the clips; the sound is 2D, since it is the player's
    // own voice, and follows the effects volume.
    public sealed class PlayerHurtVoice : MonoBehaviour
    {
        [Tooltip("Grunts that alternate, so the same one never plays twice in a row.")]
        [SerializeField] private AudioClip[] clips;
        [Range(0f, 1f)] [SerializeField] private float volume = 0.8f;
        [Tooltip("One grunt per burst: a damaging hit grunts only if no damaging hit arrived during the last this many seconds. Every damaging hit restarts the wait, so a beam grunts once at its start.")]
        [SerializeField] private float quietSeconds = 0.5f;

        private AudioSource _source;
        private HurtVoiceGate _gate;

        // Raised with the clip for every grunt played.
        public event Action<AudioClip> Grunted;

        private void Awake()
        {
            _source = gameObject.AddComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.spatialBlend = 0f;
            _gate = new HurtVoiceGate(quietSeconds, clips == null ? 0 : clips.Length);
        }

        private void OnEnable() => LocalDamageFeed.Received += OnDamage;

        private void OnDisable() => LocalDamageFeed.Received -= OnDamage;

        private void OnDamage(LocalDamage damage)
        {
            if (_gate == null) return;
            var index = _gate.OnHit(damage.Taken, Time.time);
            if (index < 0 || clips[index] == null) return;

            _source.PlayOneShot(clips[index], volume * EffectsVolume.Current());
            Grunted?.Invoke(clips[index]);
        }
    }
}
