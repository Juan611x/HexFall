using HexFall.World;
using UnityEngine;

namespace HexFall.Player
{
    // The flame loop of the fire orb. The AudioSource (looping, 3D, short linear rolloff) lives in the prefab; this
    // sets its volume from the effects level the player saved in the menu, like the other spatial SFX, starts it at a
    // random point of the loop (several fire pickups do not play in phase) and plays it whenever the orb is enabled.
    public class FireOrbAudio : MonoBehaviour
    {
        [SerializeField] private AudioSource source;
        [Range(0f, 1f), Tooltip("Base volume, before the player's effects level.")]
        [SerializeField] private float baseVolume = 0.5f;

        public void Configure(AudioSource audioSource, float baseVolume)
        {
            source = audioSource;
            this.baseVolume = baseVolume;
        }

        private void OnEnable()
        {
            if (source == null) return;
            ApplyVolume(SpatialSfx.EffectsLevel());
            if (!Application.isPlaying) return;
            if (source.clip != null) source.time = Random.value * source.clip.length;
            if (!source.isPlaying) source.Play();
        }

        internal void ApplyVolume(float effectsLevel)
        {
            if (source != null) source.volume = SpatialSfx.Scaled(baseVolume, effectsLevel);
        }
    }
}
