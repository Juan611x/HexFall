using UnityEngine;

namespace HexFall.Player
{
    // Makes the fire orb's point light flicker: its intensity is the base intensity times LightFlicker.Factor of the
    // time. Each instance starts at its own phase so several fire pickups do not pulse together.
    public class FireOrbLight : MonoBehaviour
    {
        [SerializeField] private Light target;
        [SerializeField] private float baseIntensity = 1.6f;
        [Tooltip("How far the intensity strays from the base, as a fraction of it (0.25 = between 75 % and 125 %).")]
        [SerializeField] private float depth = 0.25f;
        [Tooltip("Time multiplier: above 1 flickers faster.")]
        [SerializeField] private float speed = 1f;
        [SerializeField] private float seed;

        private float _phase;

        public void Configure(Light light, float baseIntensity, float depth, float speed, float seed)
        {
            target = light;
            this.baseIntensity = baseIntensity;
            this.depth = depth;
            this.speed = speed;
            this.seed = seed;
        }

        private void OnEnable() => _phase = Random.value * 100f;

        private void Update() => Apply(Time.time);

        internal void Apply(float time)
        {
            if (target == null) return;
            target.intensity = baseIntensity * LightFlicker.Factor(time * speed, seed + _phase, depth);
        }
    }
}
