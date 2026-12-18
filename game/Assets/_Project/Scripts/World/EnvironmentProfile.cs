using UnityEngine;

namespace HexFall.World
{
    // Everything that sets the mood of a map: the sky, where its moon is, the moonlight, ambient light
    // and fog. Shared by maps through the Environment prefab so they all start with the same look.
    [CreateAssetMenu(menuName = "HexFall/Environment Profile", fileName = "EP_New")]
    public class EnvironmentProfile : ScriptableObject
    {
        [Header("Sky")]
        [Tooltip("Skybox/Panoramic material. Used only while its texture is present.")]
        public Material sky;
        [Tooltip("Plain sky used when the sky texture is missing (e.g. a local import not done yet).")]
        public Material fallbackSky;
        [Tooltip("Applied to the sky material's Rotation; the moonlight follows it.")]
        public float skyRotation;
        [Tooltip("Where the moon sits in the sky image (u from the left, v from the bottom).")]
        [Range(0f, 1f)] public float moonU = 0.5f;
        [Range(0f, 1f)] public float moonV = 0.75f;

        [Header("Moonlight")]
        public Color moonColor = new Color(0.62f, 0.7f, 1f);
        public float moonIntensity = 0.35f;
        [Range(0f, 1f)] public float moonShadowStrength = 0.8f;

        [Header("Ambient (trilight)")]
        public Color ambientSky = new Color(0.06f, 0.08f, 0.14f);
        public Color ambientEquator = new Color(0.035f, 0.045f, 0.08f);
        public Color ambientGround = new Color(0.015f, 0.015f, 0.025f);
        [Range(0f, 1f)] public float reflectionIntensity = 0.3f;

        [Header("Fog")]
        public bool fog = true;
        [Tooltip("Linear is the PS1 look: clear up to Start, fully fogged at End. Exponential modes use Density.")]
        public FogMode fogMode = FogMode.Linear;
        public Color fogColor = new Color(0.025f, 0.035f, 0.07f);
        public float fogStart = 8f;
        public float fogEnd = 45f;
        public float fogDensity = 0.035f;

        // The fields below add a ground-hugging fog layer on top of the distance fog (read per pixel by PSXFog.hlsl).
        // Their defaults are "off", so a profile that does not set them keeps the plain distance fog.
        [Tooltip("Extra fog thickness at and below Height Fog Base. 0 = no height fog.")]
        [Min(0f)] public float heightFogDensity;
        [Tooltip("World height (y) where the height fog is at full thickness.")]
        public float heightFogBase;
        [Tooltip("Exponential rate per metre: the layer's density halves every 0.69/Falloff metres above the base and never cuts off. Higher = a thinner, lower layer.")]
        [Min(0f)] public float heightFogFalloff = 0.5f;
        [Tooltip("Most the ground layer can cover a pixel (0..1). Lower it so the floor never turns opaque.")]
        [Range(0f, 1f)] public float heightFogMaxOpacity = 1f;
        [Tooltip("Size of the drifting banks: noise frequency in 1/metres (0.1 = banks about 10 m wide).")]
        [Min(0f)] public float noiseScale = 0.1f;
        [Tooltip("How much the noise breaks the ground fog into banks. 0 = uniform fog, 1 = banks can clear completely.")]
        [Range(0f, 1f)] public float noiseStrength;
        [Tooltip("Wind in metres per second; the fog banks drift this way.")]
        public Vector3 windVelocity = new Vector3(0.3f, 0f, 0.1f);
        [Tooltip("Color of the ground fog layer, independent from the distance fog color.")]
        public Color heightFogColor = new Color(0.6f, 0.65f, 0.72f);
    }
}
