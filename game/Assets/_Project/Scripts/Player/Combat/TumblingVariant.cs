using UnityEngine;

namespace HexFall.Player
{
    // The body of a rock bolt: every launch shows one of a few meshes at a random orientation and tumbles around
    // a random axis, so the rocks of a multi-shot never look alike. Pooled bolts are re-enabled per launch, so the
    // roll happens in OnEnable.
    public class TumblingVariant : MonoBehaviour
    {
        [SerializeField] private Mesh[] variants;
        [SerializeField] private Vector2 spinDegreesPerSecond = new Vector2(180f, 420f);

        private Vector3 _axis = Vector3.up;
        private float _degreesPerSecond;

        private void OnEnable() => Randomize();

        private void Update() => Spin(Time.deltaTime);

        internal void Randomize()
        {
            var count = variants != null ? variants.Length : 0;
            Pick(count > 0 ? Random.Range(0, count) : 0, Random.rotationUniform, Random.onUnitSphere,
                Random.Range(spinDegreesPerSecond.x, spinDegreesPerSecond.y));
        }

        // The seam Randomize feeds; tests call it with fixed values.
        internal void Pick(int variantIndex, Quaternion rotation, Vector3 axis, float degreesPerSecond)
        {
            if (variants != null && variants.Length > 0 && TryGetComponent<MeshFilter>(out var filter))
                filter.sharedMesh = variants[Mathf.Clamp(variantIndex, 0, variants.Length - 1)];
            transform.localRotation = rotation;
            _axis = axis;
            _degreesPerSecond = degreesPerSecond;
        }

        internal void Spin(float dt) =>
            transform.localRotation *= Quaternion.AngleAxis(_degreesPerSecond * dt, _axis);
    }
}
