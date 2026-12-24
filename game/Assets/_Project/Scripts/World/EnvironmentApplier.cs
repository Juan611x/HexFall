using UnityEngine;
using UnityEngine.Rendering;

namespace HexFall.World
{
    // Puts a map's EnvironmentProfile into the scene: sky (or its fallback), ambient light, fog and the
    // moon light, aimed from where the moon is drawn in the sky. Runs in the editor too, so the scene
    // looks right while it is being built.
    [ExecuteAlways]
    public class EnvironmentApplier : MonoBehaviour
    {
        private static readonly int MainTex = Shader.PropertyToID("_MainTex");
        private static readonly int Rotation = Shader.PropertyToID("_Rotation");

        private static readonly int HeightDensity = Shader.PropertyToID("_HexFogHeightDensity");
        private static readonly int HeightBase = Shader.PropertyToID("_HexFogHeightBase");
        private static readonly int HeightFalloff = Shader.PropertyToID("_HexFogHeightFalloff");
        private static readonly int HeightMaxOpacity = Shader.PropertyToID("_HexFogHeightMaxOpacity");
        private static readonly int NoiseScale = Shader.PropertyToID("_HexFogNoiseScale");
        private static readonly int NoiseStrength = Shader.PropertyToID("_HexFogNoiseStrength");
        private static readonly int Wind = Shader.PropertyToID("_HexFogWind");
        private static readonly int HeightColor = Shader.PropertyToID("_HexFogHeightColor");

        [SerializeField] private EnvironmentProfile profile;
        [SerializeField] private Light moonLight;

        // The last one enabled, so a map that unloads late does not turn off the fog of the next one.
        private static EnvironmentApplier _current;

        private void OnEnable()
        {
            _current = this;
            Apply(profile, moonLight);
        }

        // Unlike RenderSettings, shader globals outlive the scene: without this the ground fog would follow the
        // player into scenes that have no environment, such as the menu.
        private void OnDisable()
        {
            if (_current != this) return;
            _current = null;
            Shader.SetGlobalFloat(HeightDensity, 0f);
        }

        private void OnValidate() => Apply(profile, moonLight);

        public static void Apply(EnvironmentProfile profile, Light moon)
        {
            if (profile == null) return;

            var hasSky = profile.sky != null && profile.sky.HasProperty(MainTex) && profile.sky.GetTexture(MainTex) != null;
            if (hasSky && profile.sky.HasProperty(Rotation)) profile.sky.SetFloat(Rotation, profile.skyRotation);
            RenderSettings.skybox = hasSky ? profile.sky : profile.fallbackSky;

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = profile.ambientSky;
            RenderSettings.ambientEquatorColor = profile.ambientEquator;
            RenderSettings.ambientGroundColor = profile.ambientGround;
            RenderSettings.reflectionIntensity = profile.reflectionIntensity;

            RenderSettings.fog = profile.fog;
            RenderSettings.fogMode = profile.fogMode;
            RenderSettings.fogColor = profile.fogColor;
            RenderSettings.fogStartDistance = profile.fogStart;
            RenderSettings.fogEndDistance = profile.fogEnd;
            RenderSettings.fogDensity = profile.fogDensity;

            // Ground fog layer (own color, noise), read per pixel by PSXFog.hlsl.
            Shader.SetGlobalFloat(HeightDensity, profile.heightFogDensity);
            Shader.SetGlobalFloat(HeightBase, profile.heightFogBase);
            Shader.SetGlobalFloat(HeightFalloff, profile.heightFogFalloff);
            Shader.SetGlobalFloat(HeightMaxOpacity, profile.heightFogMaxOpacity);
            Shader.SetGlobalFloat(NoiseScale, profile.noiseScale);
            Shader.SetGlobalFloat(NoiseStrength, profile.noiseStrength);
            Shader.SetGlobalVector(Wind, profile.windVelocity);
            Shader.SetGlobalColor(HeightColor, profile.heightFogColor);

            if (moon == null) return;
            moon.type = LightType.Directional;
            moon.color = profile.moonColor;
            moon.intensity = profile.moonIntensity;
            moon.shadowStrength = profile.moonShadowStrength;
            var towardMoon = PanoramicSky.Direction(profile.moonU, profile.moonV, profile.skyRotation);
            moon.transform.rotation = Quaternion.LookRotation(-towardMoon);
            RenderSettings.sun = moon;
        }
    }
}
