using Unity.Cinemachine;
using UnityEngine;

namespace HexFall.Player.Locomotion
{
    // Shakes the player camera when the local player takes damage. It lives on the player's Cinemachine camera
    // (one per scene, so a hit shakes once): the local damage signal drives a Cinemachine Impulse source, and the
    // CinemachineImpulseListener on the same camera makes it felt. A hit the shield absorbed completely is no shake.
    [RequireComponent(typeof(CinemachineImpulseSource))]
    public class DamageCameraShake : MonoBehaviour
    {
        [Tooltip("Impulse strength for a scratch (the smallest hit that gets through the shield).")]
        [SerializeField] private float minAmplitude = 0.15f;
        [Tooltip("Impulse strength for a hit that takes all of the player's health or more.")]
        [SerializeField] private float maxAmplitude = 1.2f;

        private CinemachineImpulseSource _source;

        private void Awake() => _source = GetComponent<CinemachineImpulseSource>();

        private void OnEnable() => LocalDamageFeed.Received += OnDamage;

        private void OnDisable() => LocalDamageFeed.Received -= OnDamage;

        private void OnDamage(LocalDamage damage)
        {
            var amplitude = DamageShake.Amplitude(damage.Taken, damage.MaxHealth, minAmplitude, maxAmplitude);
            if (amplitude <= 0f || _source == null) return;
            _source.GenerateImpulseAt(transform.position, DamageShake.Velocity(damage.Origin, transform.position, amplitude));
        }
    }
}
