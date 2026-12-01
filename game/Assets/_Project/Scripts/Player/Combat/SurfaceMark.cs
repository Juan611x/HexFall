using System.Collections.Generic;
using UnityEngine;

namespace HexFall.Player
{
    // A burn, dent or crack left where a spell hit a surface. The prefab root is spawned with forward on the surface
    // normal (HitEffectPlan); its visible quad is a child the prefab author lays in the surface plane. It lifts off the
    // surface, rolls and scales once, holds, fades and removes itself; marks of one kind are capped so spam stays cheap.
    public class SurfaceMark : MonoBehaviour
    {
        private static readonly Dictionary<string, List<SurfaceMark>> Live = new Dictionary<string, List<SurfaceMark>>();
        private const string DefaultKind = "default";
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        public string kind = DefaultKind;
        public int maxPerKind = 24;
        [Tooltip("Metres along the surface normal, so the mark does not z-fight the surface.")]
        public float lift = 0.01f;
        public bool randomRoll = true;
        public float minSize = 0.8f;
        public float maxSize = 1.2f;
        public float holdSeconds = 8f;
        public float fadeSeconds = 4f;

        private readonly List<Renderer> _renderers = new List<Renderer>();
        private readonly List<Color> _baseColors = new List<Color>();
        private readonly List<Color> _baseTints = new List<Color>();
        private MaterialPropertyBlock _block;
        private bool _begun;
        // The key this mark registered under, so renaming kind later cannot strand it in the registry.
        private string _registeredKind;

        public float Elapsed { get; private set; }
        public float Alpha { get; private set; } = 1f;

        public static int LiveCount(string kind) => Live.TryGetValue(kind ?? DefaultKind, out var list) ? Count(list) : 0;

        // Entries still listed under a kind, destroyed ones included: proves removal does not rely on the null prune.
        internal static int RegisteredCount(string kind) => Live.TryGetValue(kind ?? DefaultKind, out var list) ? list.Count : 0;

        // For tests and scene resets.
        public static void ClearRegistry() => Live.Clear();

        private static int Count(List<SurfaceMark> list)
        {
            list.RemoveAll(m => m == null);
            return list.Count;
        }

        private void OnEnable()
        {
            if (!_begun) Begin(new System.Random());
        }

        private void OnDestroy() => Unregister();

        private void Update() => Advance(Time.deltaTime);

        // Places, rolls and scales the mark and registers it under its kind. Edit-mode tests call it with a seeded generator.
        internal void Begin(System.Random rng)
        {
            _begun = true;
            Elapsed = 0f;
            Alpha = 1f;

            var t = transform;
            t.position += t.forward * lift;
            if (randomRoll) t.rotation *= Quaternion.AngleAxis((float)rng.NextDouble() * 360f, Vector3.forward);
            var lo = Mathf.Min(minSize, maxSize);
            var hi = Mathf.Max(minSize, maxSize);
            t.localScale *= lo + (float)rng.NextDouble() * (hi - lo);

            CacheRenderers();
            Register();
        }

        internal void Advance(float dt)
        {
            if (float.IsNaN(dt) || float.IsInfinity(dt) || dt < 0f) return;
            if (!_begun) return;
            Elapsed += dt;
            Alpha = MarkFade.Alpha(Elapsed, holdSeconds, fadeSeconds);
            ApplyAlpha();
            if (MarkFade.IsDone(Elapsed, holdSeconds, fadeSeconds)) Remove();
        }

        // Property block, not material.color: that would instantiate a material per mark.
        private void CacheRenderers()
        {
            _renderers.Clear();
            _baseColors.Clear();
            _baseTints.Clear();
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                var mat = r.sharedMaterial;
                _renderers.Add(r);
                _baseColors.Add(mat != null && mat.HasProperty(BaseColorId) ? mat.GetColor(BaseColorId) : Color.white);
                _baseTints.Add(mat != null && mat.HasProperty(ColorId) ? mat.GetColor(ColorId) : Color.white);
            }
        }

        private void ApplyAlpha()
        {
            if (_block == null) _block = new MaterialPropertyBlock();
            for (int i = 0; i < _renderers.Count; i++)
            {
                var r = _renderers[i];
                if (r == null) continue;
                var baseColor = _baseColors[i];
                var tint = _baseTints[i];
                baseColor.a *= Alpha;
                tint.a *= Alpha;
                r.GetPropertyBlock(_block);
                _block.SetColor(BaseColorId, baseColor);
                _block.SetColor(ColorId, tint);
                r.SetPropertyBlock(_block);
            }
        }

        private void Register()
        {
            var key = kind ?? DefaultKind;
            _registeredKind = key;
            if (!Live.TryGetValue(key, out var list))
            {
                list = new List<SurfaceMark>();
                Live[key] = list;
            }
            list.RemoveAll(m => m == null);
            list.Add(this);
            // Oldest first: the list is in spawn order.
            while (list.Count > Mathf.Max(1, maxPerKind))
            {
                var oldest = list[0];
                list.RemoveAt(0);
                if (oldest != null) oldest.DestroySelf();
            }
        }

        private void Unregister()
        {
            if (_registeredKind != null && Live.TryGetValue(_registeredKind, out var list)) list.Remove(this);
            _registeredKind = null;
        }

        private void Remove()
        {
            Unregister();
            DestroySelf();
        }

        private void DestroySelf()
        {
            if (Application.isPlaying) Object.Destroy(gameObject);
            else DestroyImmediate(gameObject);
        }
    }
}
