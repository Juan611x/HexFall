using System.Collections.Generic;
using UnityEngine;

namespace HexFall.Player
{
    // Tints the wizard's suit with its match color through the PSXLit suit mask.
    // In play mode every wizard owns private copies of the suit materials, created once and destroyed with it,
    // which keeps the SRP Batcher path. Outside play mode a property block is used instead so editing the scene
    // never leaks material instances.
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public sealed class WizardSuit : MonoBehaviour
    {
        private static readonly int SuitMaskId = Shader.PropertyToID("_SuitMask");
        private static readonly int SuitColorId = Shader.PropertyToID("_SuitColor");

        [SerializeField] private WizardColor _color = WizardColor.Blue;

        private readonly List<Material> _instances = new List<Material>();
        private MaterialPropertyBlock _block;
        private bool _instanced;

        public WizardColor Color
        {
            get => _color;
            set
            {
                _color = value;
                Apply();
            }
        }

        private void OnEnable() => Apply();

        private void OnValidate() => Apply();

        private void OnDestroy()
        {
            foreach (var material in _instances)
                if (material != null) Destroy(material);
            _instances.Clear();
        }

        private void Apply()
        {
            // A prefab asset has no scene: editing it (an inspector change in play mode, or code touching the asset)
            // must never hand runtime material copies or property blocks to the asset itself.
            if (!gameObject.scene.IsValid()) return;

            var tint = WizardPalette.SuitColor(_color);
            if (Application.isPlaying) ApplyToInstances(tint);
            else ApplyWithPropertyBlock(tint);
        }

        private void ApplyToInstances(Color tint)
        {
            if (!_instanced) CreateInstances();
            foreach (var material in _instances)
                material.SetColor(SuitColorId, tint);
        }

        private void CreateInstances()
        {
            _instanced = true;
            foreach (var renderer in GetComponentsInChildren<Renderer>(true))
            {
                var materials = renderer.sharedMaterials;
                var changed = false;
                for (var i = 0; i < materials.Length; i++)
                {
                    if (!IsSuitMaterial(materials[i])) continue;
                    var copy = new Material(materials[i]) { name = materials[i].name + " (Suit)" };
                    _instances.Add(copy);
                    materials[i] = copy;
                    changed = true;
                }

                if (!changed) continue;
                renderer.sharedMaterials = materials;
                renderer.SetPropertyBlock(null);
            }
        }

        private void ApplyWithPropertyBlock(Color tint)
        {
            _block ??= new MaterialPropertyBlock();
            foreach (var renderer in GetComponentsInChildren<Renderer>(true))
            {
                var materials = renderer.sharedMaterials;
                for (var i = 0; i < materials.Length; i++)
                {
                    if (!IsSuitMaterial(materials[i])) continue;
                    renderer.GetPropertyBlock(_block, i);
                    _block.SetColor(SuitColorId, tint);
                    renderer.SetPropertyBlock(_block, i);
                }
            }
        }

        private static bool IsSuitMaterial(Material material) =>
            material != null && material.HasProperty(SuitMaskId) && material.GetTexture(SuitMaskId) != null;
    }
}
