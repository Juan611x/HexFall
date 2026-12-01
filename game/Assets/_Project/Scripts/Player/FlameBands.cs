using System;
using System.Collections.Generic;
using UnityEngine;
using Random = System.Random;

namespace HexFall.Player
{
    // The flame bands wrapped around the fire orb: continuous strips (FlameBandMesh, a patch of a shell just outside
    // the orb) that travel horizontally around it. One renderer per band, pooled in the prefab, all sharing one mesh and
    // one material. FlameCardScheduler decides each band's angle and fade; this turns the renderer around the vertical
    // axis (the mesh is centred on +X, so a band at angle a faces (cos a, 0, sin a)) and passes the per-band fade and
    // noise seed through a MaterialPropertyBlock, so the material stays shared. The seed is renewed whenever the
    // scheduler's spawn generation of that band changes, so a respawn after a hitch also gets a new look.
    //
    // Hide() keeps the bands off across later Steps until Show(). A bad serialized value is reported once and disables
    // the component instead of throwing every frame.
    public class FlameBands : MonoBehaviour
    {
        [SerializeField] private Renderer[] bands;
        [Tooltip("Radius of the orb the bands wrap, in the local space of this object.")]
        [SerializeField] private float orbRadius = 0.5f;
        [Tooltip("Shell radius as a multiple of the orb radius (slightly above 1 so the band hugs the sphere).")]
        [SerializeField] private float shellScale = 1.08f;
        [Tooltip("Horizontal span of one band, in degrees.")]
        [SerializeField] private float arcDegrees = 50f;
        [Tooltip("Bottom and top of the band as fractions of the orb height (0 = south pole, 1 = north pole).")]
        [SerializeField] private float minHeight = 0.2f;
        [SerializeField] private float maxHeight = 0.85f;
        [SerializeField] private int segmentsU = 14;
        [SerializeField] private int segmentsV = 12;
        [SerializeField] private float angularSpeedDegrees = 70f;
        [SerializeField] private bool randomDirection = true;
        [SerializeField] private float minLifetime = 1f;
        [SerializeField] private float maxLifetime = 1.8f;
        [SerializeField] private float minExpiryGap = 0.15f;

        private static readonly int FadeId = Shader.PropertyToID("_Fade");
        private static readonly int SeedId = Shader.PropertyToID("_Seed");

        private Random _random;
        private FlameCardScheduler _scheduler;
        private MaterialPropertyBlock _block;
        private float[] _seed;
        private int[] _generation;
        private bool _hidden;
        private bool _broken;

        public float OrbRadius => orbRadius;
        public float ShellScale => shellScale;

        public IReadOnlyList<FlameCardState> States
        {
            get
            {
                EnsureScheduler();
                return _scheduler.Cards;
            }
        }

        public float SeedOf(int index)
        {
            EnsureScheduler();
            return _seed[index];
        }

        private void Update()
        {
            if (_broken) return;
            try
            {
                Step(Time.deltaTime);
            }
            catch (Exception e)
            {
                _broken = true;
                Debug.LogError("FlameBands disabled: " + e.Message, this);
                enabled = false;
            }
        }

        // Test and prefab seam: the renderers to drive and the random source (null = a fresh random).
        public void Configure(Renderer[] bandRenderers, Random random)
        {
            bands = bandRenderers;
            _random = random;
            _scheduler = null;
            _broken = false;
            enabled = true; // a fixed configuration brings back a component that a bad value disabled
        }

        public void Hide()
        {
            _hidden = true;
            SetAll(false);
        }

        public void Show() => _hidden = false;

        public void Step(float deltaTime)
        {
            EnsureScheduler();
            _scheduler.Tick(deltaTime);

            int count = _scheduler.Cards.Count;
            for (int i = 0; i < bands.Length; i++)
            {
                var band = bands[i];
                if (band == null) continue;
                if (i >= count || _hidden)
                {
                    if (band.enabled) band.enabled = false;
                    continue;
                }

                var state = _scheduler.Cards[i];
                if (state.Generation != _generation[i])
                {
                    _generation[i] = state.Generation;
                    _seed[i] = (float)_random.NextDouble() * 100f; // a new band
                }

                band.transform.localPosition = Vector3.zero;
                band.transform.localScale = Vector3.one;
                band.transform.localRotation = Quaternion.Euler(0f, -state.AngleDegrees, 0f);
                band.enabled = state.Fade > 0.001f;
                if (!band.enabled) continue;

                band.GetPropertyBlock(_block);
                _block.SetFloat(FadeId, state.Fade);
                _block.SetFloat(SeedId, _seed[i]);
                band.SetPropertyBlock(_block);
            }
        }

        private void SetAll(bool value)
        {
            if (bands == null) return;
            foreach (var band in bands)
                if (band != null) band.enabled = value;
        }

        private void EnsureScheduler()
        {
            if (_scheduler != null) return;
            if (bands == null || bands.Length == 0) throw new InvalidOperationException("FlameBands needs band renderers");

            var random = _random ?? new Random();
            int count = Mathf.Clamp(bands.Length, 1, FlameCardScheduler.MaxCards);
            // Height and radius jitter is off (min == max): bands must stay hugging the sphere.
            var scheduler = new FlameCardScheduler(random, count, angularSpeedDegrees, randomDirection, minLifetime, maxLifetime,
                0f, 0f, 1f, 1f, minExpiryGap);
            var mesh = FlameBandMesh.GetShared(orbRadius * shellScale, arcDegrees, minHeight, maxHeight, segmentsU, segmentsV);

            _random = random;
            _block = _block ?? new MaterialPropertyBlock();
            _seed = new float[count];
            _generation = new int[count];
            for (int i = 0; i < count; i++)
            {
                _seed[i] = (float)random.NextDouble() * 100f;
                _generation[i] = scheduler.Cards[i].Generation;
            }

            foreach (var band in bands)
            {
                if (band == null) continue;
                var filter = band.GetComponent<MeshFilter>();
                if (filter != null) filter.sharedMesh = mesh;
            }

            _scheduler = scheduler;
        }
    }
}
