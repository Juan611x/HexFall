using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace HexFall.Player
{
    // Wraps the hit area of a target in a thin glowing shell made from the spell's hit shell material. On the first
    // hit it mirrors the target's own renderers into shell renderers (children of their source transform, so they
    // follow it; a skinned shell shares the mesh, bones and root bone, so it follows the animation). A small pool of
    // slots lets a few hits overlap: a new hit takes a free slot, else the oldest. HitShellTimeline gives each slot
    // its spread and fade; the per-hit values go through a MaterialPropertyBlock, so the material stays shared.
    public class HitShell : MonoBehaviour
    {
        private const string ShellPrefix = "HitShell_";
        private static readonly int HitPointId = Shader.PropertyToID("_HitPoint");
        private static readonly int ProgressId = Shader.PropertyToID("_Progress");
        private static readonly int FadeId = Shader.PropertyToID("_Fade");
        private static readonly int SeedId = Shader.PropertyToID("_Seed");

        public enum ShellTarget { Body, Shield }

        [Tooltip("Body wraps the wizard (or dummy) body; Shield wraps only the MagicShield sphere on this object.")]
        [SerializeField] private ShellTarget target = ShellTarget.Body;
        [Min(1), SerializeField] private int slots = 3;
        [Tooltip("Seconds the shell takes to spread to its full size.")]
        [SerializeField] private float spreadSeconds = 0.15f;
        [Tooltip("Seconds it stays at full strength.")]
        [SerializeField] private float holdSeconds = 0.25f;
        [Tooltip("Seconds it takes to fade out.")]
        [SerializeField] private float fadeSeconds = 0.4f;

        private sealed class Slot
        {
            public readonly List<Renderer> Renderers = new List<Renderer>();
            public bool Busy;
            public float Elapsed;
            public int Sequence;
        }

        private readonly List<Slot> _slots = new List<Slot>();
        private readonly List<bool> _busy = new List<bool>();
        private readonly List<float> _started = new List<float>();
        private MaterialPropertyBlock _block;
        private bool _built;
        private int _sequence;

        public ShellTarget Target => target;
        public int SlotCount => _slots.Count;
        public int LastSlot { get; private set; } = -1;

        public int ActiveSlots
        {
            get
            {
                var n = 0;
                foreach (var slot in _slots) if (slot.Busy) n++;
                return n;
            }
        }

        public bool IsSlotActive(int index) => index >= 0 && index < _slots.Count && _slots[index].Busy;

        public IReadOnlyList<Renderer> ShellRenderers(int index) => _slots[index].Renderers;

        // Starts a shell at the hit point with the hit spell's material. A hit without a spell, or whose spell has no
        // shell material, does nothing.
        public void Play(HitInfo hit)
        {
            if (hit.Spell == null) return;
            var material = hit.Spell.Effects.hitShellMaterial;
            if (material == null) return;
            Build();
            if (_slots.Count == 0) return;

            for (var i = 0; i < _slots.Count; i++)
            {
                _busy[i] = _slots[i].Busy;
                _started[i] = _slots[i].Sequence;
            }
            var index = HitShellTimeline.PickSlot(_busy, _started);
            if (index < 0) return;

            var slot = _slots[index];
            slot.Busy = true;
            slot.Elapsed = 0f;
            slot.Sequence = ++_sequence;
            LastSlot = index;

            _block ??= new MaterialPropertyBlock();
            var seed = Random.value * 100f;
            var timeline = Timeline();
            foreach (var shell in slot.Renderers)
            {
                shell.sharedMaterials = Repeat(material, SubMeshCount(shell));
                var point = shell.transform.InverseTransformPoint(hit.Point);
                Write(shell, new Vector4(point.x, point.y, point.z, 0f), seed, timeline.Progress(0f), timeline.Fade(0f));
                shell.enabled = true;
            }
        }

        // Advances every busy slot; a slot whose fade has finished is hidden and freed.
        public void Step(float deltaTime)
        {
            if (float.IsNaN(deltaTime) || deltaTime <= 0f) return;
            var timeline = Timeline();
            foreach (var slot in _slots)
            {
                if (!slot.Busy) continue;
                slot.Elapsed += deltaTime;
                if (timeline.IsDone(slot.Elapsed))
                {
                    slot.Busy = false;
                    foreach (var shell in slot.Renderers) shell.enabled = false;
                    continue;
                }
                foreach (var shell in slot.Renderers) WriteProgress(shell, timeline.Progress(slot.Elapsed), timeline.Fade(slot.Elapsed));
            }
        }

        private void Update() => Step(Time.deltaTime);

        private HitShellTimeline Timeline() => new HitShellTimeline(Sane(spreadSeconds), Sane(holdSeconds), Sane(fadeSeconds));

        private static float Sane(float seconds) => float.IsNaN(seconds) || float.IsInfinity(seconds) || seconds < 0f ? 0f : seconds;

        private static int SubMeshCount(Renderer shell)
        {
            var mesh = shell is SkinnedMeshRenderer skinned ? skinned.sharedMesh : shell.GetComponent<MeshFilter>().sharedMesh;
            return mesh == null ? 1 : Mathf.Max(1, mesh.subMeshCount);
        }

        private static Material[] Repeat(Material material, int count)
        {
            var all = new Material[count];
            for (var i = 0; i < count; i++) all[i] = material;
            return all;
        }

        private void Write(Renderer shell, Vector4 hitPoint, float seed, float progress, float fade)
        {
            shell.GetPropertyBlock(_block);
            _block.SetVector(HitPointId, hitPoint);
            _block.SetFloat(SeedId, seed);
            _block.SetFloat(ProgressId, progress);
            _block.SetFloat(FadeId, fade);
            shell.SetPropertyBlock(_block);
        }

        private void WriteProgress(Renderer shell, float progress, float fade)
        {
            _block ??= new MaterialPropertyBlock();
            shell.GetPropertyBlock(_block);
            _block.SetFloat(ProgressId, progress);
            _block.SetFloat(FadeId, fade);
            shell.SetPropertyBlock(_block);
        }

        // Mirrors the target's renderers once, one set per slot. The body target wraps only what is the body: labels
        // (TextMesh), disabled or inactive renderers, earlier shells and the effect visuals (shield, beam, charge orb)
        // are left out, so an effect shown later never gets a shell of its own. The shield target wraps only the
        // MagicShield sphere on this object, even while it is hidden (it is shown when the hit lands).
        private void Build()
        {
            if (_built) return;
            _built = true;

            var sources = new List<Renderer>();
            if (target == ShellTarget.Shield)
            {
                var sphere = GetComponent<MagicShield>() != null ? GetComponent<Renderer>() : null;
                if (sphere != null && HasMesh(sphere)) sources.Add(sphere);
            }
            else
            {
                foreach (var source in GetComponentsInChildren<Renderer>(true))
                {
                    if (!source.enabled || !source.gameObject.activeInHierarchy || source.name.StartsWith(ShellPrefix)) continue;
                    if (source.GetComponent<TextMesh>() != null || IsEffectVisual(source)) continue;
                    if (HasMesh(source)) sources.Add(source);
                }
            }

            for (var i = 0; i < Mathf.Max(1, slots); i++)
            {
                var slot = new Slot();
                foreach (var source in sources) slot.Renderers.Add(Mirror(source, i));
                _slots.Add(slot);
                _busy.Add(false);
                _started.Add(0f);
            }
        }

        private static bool HasMesh(Renderer source)
        {
            if (source is SkinnedMeshRenderer skinned) return skinned.sharedMesh != null;
            if (!(source is MeshRenderer)) return false;
            var filter = source.GetComponent<MeshFilter>();
            return filter != null && filter.sharedMesh != null;
        }

        // Shield, spell beam and charge orb visuals come and go on their own; they are not the body.
        private static bool IsEffectVisual(Renderer source) =>
            source.GetComponentInParent<MagicShield>(true) != null
            || source.GetComponentInParent<SpellBeam>(true) != null
            || source.GetComponentInParent<Spells.ChargeOrb>(true) != null;

        private static Renderer Mirror(Renderer source, int slot)
        {
            var go = new GameObject(ShellPrefix + slot);
            go.transform.SetParent(source.transform, false);
            go.layer = source.gameObject.layer;

            Renderer shell;
            if (source is SkinnedMeshRenderer skinned)
            {
                var copy = go.AddComponent<SkinnedMeshRenderer>();
                copy.sharedMesh = skinned.sharedMesh;
                copy.bones = skinned.bones;
                copy.rootBone = skinned.rootBone;
                copy.localBounds = skinned.localBounds;
                copy.updateWhenOffscreen = skinned.updateWhenOffscreen;
                shell = copy;
            }
            else
            {
                go.AddComponent<MeshFilter>().sharedMesh = source.GetComponent<MeshFilter>().sharedMesh;
                shell = go.AddComponent<MeshRenderer>();
            }

            shell.shadowCastingMode = ShadowCastingMode.Off;
            shell.receiveShadows = false;
            shell.lightProbeUsage = LightProbeUsage.Off;
            shell.reflectionProbeUsage = ReflectionProbeUsage.Off;
            shell.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            shell.enabled = false;
            return shell;
        }
    }
}
