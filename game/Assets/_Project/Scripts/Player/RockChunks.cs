using System;
using System.Collections.Generic;
using UnityEngine;
using Random = System.Random;

namespace HexFall.Player
{
    // The rock chunks orbiting the earth orb. One MeshRenderer per chunk, pooled in the prefab; each gets its own
    // procedural low-poly rock (RockChunkMesh, a different seed per slot) generated once and destroyed with this
    // component. RockOrbit (pure) decides every chunk's angle, height, radius, bob, tumble and fade; this places the
    // renderer on the orbit (horizontal, around the vertical axis), tumbles it, scales it with the fade (a chunk grows in
    // and shrinks away instead of popping) and passes the per-chunk fade and seed through a MaterialPropertyBlock, so
    // the material stays shared. The seed is renewed whenever the orbit's spawn generation of that chunk changes.
    //
    // Hide() keeps the chunks off across later Steps until Show(). Serialized values are validated once, when the orbit
    // is built: a bad value is reported once and disables the component instead of throwing every frame.
    public class RockChunks : MonoBehaviour
    {
        [SerializeField] private Renderer[] chunks;
        [Tooltip("Radius of the orb the chunks circle, in the local space of this object.")]
        [SerializeField] private float orbRadius = 0.5f;
        [Tooltip("Radius of a fully grown chunk as a fraction of the orb radius.")]
        [SerializeField] private float chunkSize = 0.4f;
        [Tooltip("Orbit height and distance from the axis, in orb-radius units.")]
        [SerializeField] private float minHeight = -0.45f;
        [SerializeField] private float maxHeight = 0.65f;
        [SerializeField] private float minOrbitRadius = 1.35f;
        [SerializeField] private float maxOrbitRadius = 1.9f;
        [Tooltip("Orbit speed range in degrees per second (each chunk picks its own and a random direction).")]
        [SerializeField] private float minSpeedDegrees = 20f;
        [SerializeField] private float maxSpeedDegrees = 60f;
        [SerializeField] private float minLifetime = 5f;
        [SerializeField] private float maxLifetime = 9f;
        [SerializeField] private float minExpiryGap = 0.5f;
        [SerializeField] private float bobAmplitude = 0.06f;
        [SerializeField] private float bobHz = 0.35f;
        [SerializeField] private float minTumbleDegrees = 25f;
        [SerializeField] private float maxTumbleDegrees = 70f;
        [Tooltip("Rock shape: icosahedron subdivisions (20 * 4^n triangles) and roughness.")]
        [SerializeField] private int meshSubdivisions = 1;
        [SerializeField] private float meshJitter = 0.3f;
        [SerializeField] private int meshSeed = 1;

        private static readonly int FadeId = Shader.PropertyToID("_Fade");
        private static readonly int SeedId = Shader.PropertyToID("_Seed");

        private Random _random;
        private RockOrbit _orbit;
        private MaterialPropertyBlock _block;
        private Mesh[] _meshes;
        private bool _hidden;
        private bool _broken;

        public float OrbRadius => orbRadius;
        public float ChunkSize => chunkSize;

        public IReadOnlyList<RockChunkState> States
        {
            get
            {
                EnsureOrbit();
                return _orbit.Chunks;
            }
        }

        public float SeedOf(int index)
        {
            EnsureOrbit();
            return _orbit.Chunks[index].Seed;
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
                Debug.LogError("RockChunks disabled: " + e.Message, this);
                enabled = false;
            }
        }

        private void OnDestroy() => DestroyMeshes();

        // Test and prefab seam: the renderers to drive and the random source (null = a fresh random).
        public void Configure(Renderer[] chunkRenderers, Random random)
        {
            DestroyMeshes();
            chunks = chunkRenderers;
            _random = random;
            _orbit = null;
            _broken = false;
            enabled = true; // a fixed configuration brings back a component that a bad value disabled
        }

        public void Hide()
        {
            _hidden = true;
            if (chunks == null) return;
            foreach (var chunk in chunks)
                if (chunk != null) chunk.enabled = false;
        }

        public void Show() => _hidden = false;

        public void Step(float deltaTime)
        {
            EnsureOrbit();
            _orbit.Tick(deltaTime);

            int count = _orbit.Chunks.Count;
            for (int i = 0; i < chunks.Length; i++)
            {
                var chunk = chunks[i];
                if (chunk == null) continue;
                if (i >= count || _hidden)
                {
                    if (chunk.enabled) chunk.enabled = false;
                    continue;
                }

                var state = _orbit.Chunks[i];
                float angle = state.AngleDegrees * Mathf.Deg2Rad;
                var t = chunk.transform;
                t.localPosition = new Vector3(Mathf.Cos(angle) * state.Radius, state.Height + state.Bob, Mathf.Sin(angle) * state.Radius) * orbRadius;
                t.localRotation = Quaternion.AngleAxis(state.TumbleDegrees, new Vector3(state.TumbleAxisX, state.TumbleAxisY, state.TumbleAxisZ));
                t.localScale = Vector3.one * (chunkSize * orbRadius * state.Scale);
                chunk.enabled = state.Scale > 0.001f;
                if (!chunk.enabled) continue;

                chunk.GetPropertyBlock(_block);
                _block.SetFloat(FadeId, state.Fade);
                _block.SetFloat(SeedId, state.Seed);
                chunk.SetPropertyBlock(_block);
            }
        }

        private void EnsureOrbit()
        {
            if (_orbit != null) return;
            if (chunks == null || chunks.Length == 0) throw new InvalidOperationException("RockChunks needs chunk renderers");
            if (float.IsNaN(orbRadius) || float.IsInfinity(orbRadius) || orbRadius <= 0f) throw new InvalidOperationException("orbRadius must be a finite value > 0");
            if (float.IsNaN(chunkSize) || float.IsInfinity(chunkSize) || chunkSize <= 0f) throw new InvalidOperationException("chunkSize must be a finite value > 0");

            var random = _random ?? new Random();
            int count = Mathf.Clamp(chunks.Length, 1, RockOrbit.MaxChunks);
            // Throws on any bad serialized value (reported once by Update).
            var orbit = new RockOrbit(random, count, minSpeedDegrees, maxSpeedDegrees, minLifetime, maxLifetime, minHeight, maxHeight,
                minOrbitRadius, maxOrbitRadius, bobAmplitude, bobHz, minTumbleDegrees, maxTumbleDegrees, minExpiryGap);

            DestroyMeshes();
            _meshes = new Mesh[count];
            for (int i = 0; i < count; i++)
            {
                var mesh = RockChunkMesh.Create(meshSeed + i * 7919, 1f, meshSubdivisions, meshJitter);
                mesh.hideFlags = HideFlags.HideAndDontSave;
                _meshes[i] = mesh;
                var chunk = chunks[i];
                if (chunk == null) continue;
                var filter = chunk.GetComponent<MeshFilter>();
                if (filter != null) filter.sharedMesh = mesh;
            }

            _random = random;
            _block = _block ?? new MaterialPropertyBlock();
            _orbit = orbit;
        }

        private void DestroyMeshes()
        {
            if (_meshes == null) return;
            foreach (var mesh in _meshes)
            {
                if (mesh == null) continue;
                if (Application.isPlaying) Destroy(mesh);
                else DestroyImmediate(mesh);
            }

            _meshes = null;
        }
    }
}
