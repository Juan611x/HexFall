using HexFall.UI;
using HexFall.World;
using UnityEngine;

namespace HexFall.Player
{
    // The flame loop of the fire orb. The AudioSource (looping, 3D, short linear rolloff) lives in the prefab; this
    // sets its volume from the player's ambience level, live, starts it at a random point of the loop (several
    // fire pickups do not play in phase) and plays it whenever the orb is enabled.
    public class FireOrbAudio : MonoBehaviour
    {
        [SerializeField] private AudioSource source;
        [Range(0f, 1f), Tooltip("Base volume, before the player's ambience level.")]
        [SerializeField] private float baseVolume = 0.5f;

        public void Configure(AudioSource audioSource, float baseVolume)
        {
            source = audioSource;
            this.baseVolume = baseVolume;
        }

        private void OnEnable()
        {
            if (source == null) return;
            ApplyVolume(GameSettings.Sound.AmbienceMultiplier);
            if (!Application.isPlaying) return;
            if (source.clip != null) source.time = Random.value * source.clip.length;
            if (!source.isPlaying) source.Play();
        }

        // The loop outlives mixer changes, so the level is read again every frame.
        private void Update() => ApplyVolume(GameSettings.Sound.AmbienceMultiplier);

        internal void ApplyVolume(float level)
        {
            if (source != null) source.volume = SpatialSfx.Scaled(baseVolume, level);
        }
    }
}
