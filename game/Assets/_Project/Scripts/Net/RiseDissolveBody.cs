using System.Collections.Generic;
using HexFall.Player.Locomotion;
using UnityEngine;

namespace HexFall.Net
{
    // Makes the wizard materialize bottom-up while it rises from the respawn circle, on EVERY copy (owner, host,
    // remote, late joiner): while the replicated rising flag (NetworkVitals.Rising) is set, a cut line travels
    // from the feet to above the head (RiseDissolve) and the PSXLit body materials hide everything above it and
    // glow white on it. The flag is polled rather than subscribed to because a late joiner gets it as a property
    // only, with no event.
    // The cut goes through per-slot MaterialPropertyBlocks, read-modify-write: the suit tint WizardSuit may keep in
    // the same blocks is never lost. Only slots whose material has the dissolve property are touched, and a
    // wizard that never rises never gets a block. When the rise ends the cut goes back to far above the body.
    [DisallowMultipleComponent]
    public sealed class RiseDissolveBody : MonoBehaviour
    {
        private static readonly int CutId = Shader.PropertyToID("_DissolveY");

        private readonly RiseDissolve _dissolve = new RiseDissolve(RiseDissolve.DefaultSeconds);
        private readonly List<KeyValuePair<Renderer, int>> _slots = new List<KeyValuePair<Renderer, int>>();
        private MaterialPropertyBlock _block;
        private NetworkVitals _vitals;
        private bool _applied;

        private void Awake() => _vitals = GetComponent<NetworkVitals>();

        private void Update() => Step(_vitals != null && _vitals.Rising, Time.deltaTime);

        private void OnDisable() => Restore();

        // Ends any rise on this copy and shows the whole body.
        internal void Restore()
        {
            _dissolve.SetRising(false);
            Release();
        }

        // One frame: the rising flag and the time since the last one.
        internal void Step(bool rising, float deltaTime)
        {
            var wasActive = _dissolve.Active;
            _dissolve.SetRising(rising);
            _dissolve.Tick(deltaTime);

            if (!_dissolve.Active)
            {
                Release();
                return;
            }

            if (!wasActive) Collect();
            var cut = _dissolve.Cut;
            Write(cut >= RiseDissolve.Visible ? RiseDissolve.Visible : transform.position.y + cut);
            _applied = true;
        }

        // Puts the cut back far above the body once, after a rise.
        private void Release()
        {
            if (!_applied) return;
            _applied = false;
            Write(RiseDissolve.Visible);
        }

        private void Collect()
        {
            _slots.Clear();
            foreach (var renderer in GetComponentsInChildren<Renderer>(true))
            {
                var materials = renderer.sharedMaterials;
                for (var i = 0; i < materials.Length; i++)
                    if (materials[i] != null && materials[i].HasProperty(CutId))
                        _slots.Add(new KeyValuePair<Renderer, int>(renderer, i));
            }
        }

        private void Write(float cutWorldY)
        {
            _block ??= new MaterialPropertyBlock();
            foreach (var slot in _slots)
            {
                if (slot.Key == null) continue;
                slot.Key.GetPropertyBlock(_block, slot.Value);
                _block.SetFloat(CutId, cutWorldY);
                slot.Key.SetPropertyBlock(_block, slot.Value);
            }
        }
    }
}
