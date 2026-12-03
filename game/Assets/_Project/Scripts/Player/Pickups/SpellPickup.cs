using HexFall.Player.Spells;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HexFall.Player
{
    // A spell lying on the ground. It does not extend Pickup: that base collects on touch, hides and
    // respawns, while this one keeps its place, holds whichever spell is on it (swapped by Interact) and
    // only reports who is in reach. What a touch means is the wizard's SpellInteractor's call (take it at
    // once while holding Base, else wait for Interact). Spell pickups never respawn.
    // The motion is the shared PickupMotion. The look is the held spell's pickupVisual, or, for a spell without one,
    // the floating sphere tinted with the spell colour.
    [RequireComponent(typeof(Collider))]
    public class SpellPickup : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        [Tooltip("The spell lying here. Empty offers nothing.")]
        [SerializeField] private SpellDefinition spell;
        [Tooltip("The floating model. Moved and turned; the root stays put.")]
        [SerializeField] private Transform visual;
        [Tooltip("The renderer tinted with the spell colour (through a property block).")]
        [SerializeField] private Renderer tint;
        [Tooltip("Networked games: seconds a taken pickup stays gone before it comes back with its spell.")]
        [SerializeField] private float respawnSeconds = 20f;
        [SerializeField] private float bobHeight = 0.15f;
        [SerializeField] private float bobPeriodSeconds = 2f;
        [SerializeField] private float spinDegreesPerSecond = 45f;

        private MaterialPropertyBlock _block;
        private Vector3 _restPosition;
        private SpellInteractor _reachedBy;
        private GameObject _shown;
        // The colliders of the wizard inside the trigger: the reach lasts until the last one leaves.
        private readonly TouchSet<Object> _touching = new TouchSet<Object>();

        public SpellDefinition Spell => spell;

        // How long the pickup stays gone once the server hands it to a player (networked games only; offline it
        // is swapped, never taken away).
        public float RespawnSeconds => respawnSeconds;

        // The server's word: there (true) or taken. A taken pickup is hidden and out of reach for everybody.
        public void SetAvailable(bool available)
        {
            Consumed = !available;
            gameObject.SetActive(available);
        }

        // The held spell's own visual, living under the floating model; null while the tinted sphere shows.
        internal GameObject ShownVisual => _shown;

        // Taken by a wizard that held Base: nothing is left to pick up.
        public bool Consumed { get; private set; }

        private void Awake()
        {
            GetComponent<Collider>().isTrigger = true;
            if (visual != null) _restPosition = visual.localPosition;
            Refresh();
        }

        private void OnDisable()
        {
            _touching.Clear();
            if (_reachedBy != null) _reachedBy.Leave(this);
            _reachedBy = null;
        }

        private void Update()
        {
            // A collider disabled or destroyed inside the trigger never raises an exit: end the reach here.
            if (_reachedBy != null && _touching.Prune(IsAlive))
            {
                _reachedBy.Leave(this);
                _reachedBy = null;
            }
            if (visual == null) return;
            visual.localPosition = _restPosition + Vector3.up * PickupMotion.Bob(Time.time, bobHeight, bobPeriodSeconds);
            visual.localRotation = Quaternion.Euler(0f, PickupMotion.Spin(Time.time, spinDegreesPerSecond), 0f);
        }

        private void OnTriggerEnter(Collider other) => Reach(other);
        private void OnTriggerExit(Collider other) => Leave(other);

        internal void Reach(Collider collider) => Reach(collider.gameObject, collider);
        internal void Leave(Collider collider) => Leave(collider.gameObject, collider);
        internal void Reach(GameObject collector) => Reach(collector, collector);
        internal void Leave(GameObject collector) => Leave(collector, collector);

        // Something touched the trigger: a wizard with a SpellInteractor takes it from here.
        private void Reach(GameObject collector, Object key)
        {
            if (Consumed) return;
            var interactor = collector.GetComponentInParent<SpellInteractor>();
            if (interactor == null) return;
            _touching.Add(key);
            _reachedBy = interactor;
            interactor.Reach(this);
        }

        private void Leave(GameObject collector, Object key)
        {
            var interactor = collector.GetComponentInParent<SpellInteractor>();
            if (interactor == null) return;
            var left = _touching.Remove(key);
            var pruned = _touching.Prune(IsAlive);
            if (!left && !pruned && !_touching.IsEmpty) return; // others of the wizard are still inside
            interactor.Leave(this);
            if (_reachedBy == interactor) _reachedBy = null;
        }

        private static bool IsAlive(Object key)
        {
            if (key == null) return false;
            if (key is Collider collider) return collider.enabled && collider.gameObject.activeInHierarchy;
            if (key is GameObject go) return go.activeInHierarchy;
            return true;
        }

        // Interact swapped: this pickup now holds the spell the wizard put down.
        internal void Hold(SpellDefinition newSpell)
        {
            spell = newSpell;
            Refresh();
        }

        // The wizard took it and left nothing behind.
        internal void Consume()
        {
            Consumed = true;
            gameObject.SetActive(false);
        }

        // The held spell's look: its own visual under the floating model (so bob and spin carry it) and the fallback
        // sphere hidden, or, for a spell without one (or none), the sphere tinted with the spell colour.
        private void Refresh()
        {
            if (_shown != null)
            {
                if (Application.isPlaying) Destroy(_shown);
                else DestroyImmediate(_shown);
            }
            _shown = null;

            var prefab = spell != null ? spell.PickupVisual : null;
            if (prefab != null && visual != null)
            {
                _shown = Instantiate(prefab, visual, false);
                _shown.SetActive(true);
            }
            if (tint != null) tint.enabled = _shown == null;
            ApplyTint();
        }

        private void ApplyTint()
        {
            if (tint == null) return;
            _block ??= new MaterialPropertyBlock();
            _block.Clear();
            if (spell != null)
            {
                _block.SetColor(BaseColorId, spell.Color);
                _block.SetColor(ColorId, spell.Color);
            }
            tint.SetPropertyBlock(_block);
        }
    }
}
