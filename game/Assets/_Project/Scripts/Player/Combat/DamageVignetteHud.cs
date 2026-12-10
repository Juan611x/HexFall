using UnityEngine;
using UnityEngine.UI;

namespace HexFall.Player
{
    // The ink vignette of the local player's damage feedback: a full-screen image under the indicator marks that
    // darkens the screen edges with dark red ink when the local player takes damage (more for a bigger hit, more
    // on the side the hit came from) and fades out. It listens to LocalDamageFeed, so it works offline and for the
    // owning client online. The image is hidden whenever no ink shows, so an idle vignette costs nothing to draw.
    [RequireComponent(typeof(RawImage))]
    public class DamageVignetteHud : MonoBehaviour
    {
        [Header("Hit")]
        [Tooltip("Seconds the ink takes to fade out after a hit (it rises at once).")]
        [SerializeField] private float lifetimeSeconds = 0.6f;
        [Tooltip("Strength of the smallest hit that gets through the shield.")]
        [Range(0f, 1f), SerializeField] private float minStrength = 0.35f;
        [Tooltip("Strength of a hit that takes all of the player's health or more. Hits stack up to 1.")]
        [Range(0f, 1f), SerializeField] private float maxStrength = 1f;

        [Header("Look")]
        [Tooltip("Extra ink on the screen edge facing the hit (0 = even all around).")]
        [Range(0f, 1f), SerializeField] private float directionalWeight = 0.6f;
        [Tooltip("Blobs of ink across the screen height: higher is finer and more broken up.")]
        [SerializeField] private float noiseScale = 3.5f;
        [Tooltip("Softness of the ink's border.")]
        [Range(0.005f, 0.5f), SerializeField] private float edgeSoftness = 0.08f;
        [Tooltip("How see-through the whole vignette is (1 = solid ink at full intensity, 0 = invisible).")]
        [Range(0f, 1f), SerializeField] private float opacity = 0.45f;
        [SerializeField] private Color inkColor = new Color(0.231f, 0.039f, 0.071f, 1f);
        [SerializeField] private Color glowColor = new Color(0.882f, 0.114f, 0.282f, 1f);
        [Tooltip("Material with the HexFall/UI/DamageVignette shader; each vignette works on its own copy.")]
        [SerializeField] private Material vignetteMaterial;

        private RawImage _image;
        private Material _material;
        private DamageVignette _vignette;
        private Vector3 _viewerPosition;
        private Vector3 _viewerForward = Vector3.forward;

        public RawImage Graphic => _image != null ? _image : (_image = GetComponent<RawImage>());
        public float Intensity => _vignette?.Intensity ?? 0f;

        private void OnEnable()
        {
            _vignette = new DamageVignette(lifetimeSeconds);
            if (vignetteMaterial != null && vignetteMaterial.shader != null)
                _material = new Material(vignetteMaterial) { hideFlags = HideFlags.DontSave };
            else
                Debug.LogWarning("DamageVignetteHud: the vignette material (or its shader) is missing, so the damage vignette stays hidden.", this);
            var image = Graphic;
            image.raycastTarget = false;
            if (_material != null) image.material = _material;
            PushLook();
            image.enabled = false;
            LocalDamageFeed.Received += OnDamage;
        }

        private void OnDisable()
        {
            LocalDamageFeed.Received -= OnDamage;
            var image = Graphic;
            image.material = vignetteMaterial;
            image.enabled = false;
            if (_material != null) Dispose(_material);
            _material = null;
            _vignette = null;
        }

        private void OnValidate()
        {
            if (_material != null) PushLook();
        }

        private void Update()
        {
            var cam = Camera.main;
            if (cam != null)
            {
                _viewerPosition = cam.transform.position;
                _viewerForward = cam.transform.forward;
            }
            Tick(Time.deltaTime, _viewerPosition, _viewerForward);
        }

        private void OnDamage(LocalDamage damage)
        {
            if (_vignette == null) return;
            var strength = DamageVignette.StrengthOf(damage.Taken, damage.MaxHealth, minStrength, maxStrength);
            if (strength <= 0f) return;
            _vignette.Add(strength, DamageDirection.ScreenAngle(damage.Origin, _viewerPosition, _viewerForward));
            if (_material != null) _material.SetFloat("_Seed", Random.value * 100f);
        }

        // Ages the ink and pushes it to the material; the image is only enabled while ink shows. The viewer is
        // where hits are measured from (a hit that arrives later is aimed from the viewer of the last tick).
        public void Tick(float deltaTime, Vector3 viewerPosition, Vector3 viewerForward)
        {
            _viewerPosition = viewerPosition;
            _viewerForward = viewerForward;
            if (_vignette == null) return;
            _vignette.Step(deltaTime);

            var image = Graphic;
            // Without our material the image would draw as an opaque white quad, so it never shows.
            var active = _vignette.Active && _material != null;
            if (image.enabled != active) image.enabled = active;
            if (!active) return;

            var rect = ((RectTransform)transform).rect;
            _material.SetFloat("_Intensity", _vignette.Intensity);
            _material.SetFloat("_DirAngle", _vignette.Angle);
            if (rect.height > 1f) _material.SetFloat("_Aspect", rect.width / rect.height);
        }

        private void PushLook()
        {
            if (_material == null) return;
            _material.SetFloat("_DirWeight", directionalWeight);
            _material.SetFloat("_NoiseScale", noiseScale);
            _material.SetFloat("_EdgeSoftness", edgeSoftness);
            _material.SetFloat("_Opacity", opacity);
            _material.SetColor("_Color", inkColor);
            _material.SetColor("_GlowColor", glowColor);
        }

        private static void Dispose(Object target)
        {
            if (Application.isPlaying) Destroy(target);
            else DestroyImmediate(target);
        }
    }
}
