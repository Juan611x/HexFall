using System;
using System.Collections.Generic;
using UnityEngine;

namespace HexFall.Tutorial.Runtime
{
    // A trigger volume that raises "zone:<zoneId>" when the local player enters it, and again while they stay.
    // Always live: it is bound by the runner, not shown or hidden by a group.
    [RequireComponent(typeof(Collider))]
    public sealed class TutorialZone : MonoBehaviour
    {
        [SerializeField] private string zoneId;

        private ITutorialSignalSink _sink;
        private GameObject _player;
        private readonly HashSet<Collider> _inside = new HashSet<Collider>();

        public string ZoneId => zoneId;

        private void Awake() => GetComponent<Collider>().isTrigger = true;

        private void Reset() => GetComponent<Collider>().isTrigger = true;

        public void Bind(ITutorialSignalSink sink, GameObject player)
        {
            _sink = sink ?? throw new ArgumentNullException(nameof(sink));
            _player = player != null ? player : throw new ArgumentNullException(nameof(player));
            _inside.Clear();
        }

        public void Unbind()
        {
            _sink = null;
            _player = null;
            _inside.Clear();
        }

        // A disabled zone or player never sends the exits, so forget who was inside.
        private void OnDisable() => _inside.Clear();

        private void OnTriggerEnter(Collider other) => NotifyEntered(other);

        private void OnTriggerExit(Collider other) => NotifyExited(other);

        private void OnTriggerStay(Collider other) => NotifyStayed(other);

        // A step that starts while the player already stands here still hears the zone: staying re-raises it.
        // Only the step waiting on this zone listens, so the repeats are harmless.
        public void NotifyStayed(Collider other)
        {
            if (!IsPlayer(other)) return;
            _sink.Raise(new TutorialSignal("zone:" + zoneId));
        }

        // The player has several colliders, so only the first one in raises the signal.
        public void NotifyEntered(Collider other)
        {
            if (!IsPlayer(other)) return;
            // Colliders destroyed or disabled while inside never exit: prune them before the first-entry check.
            _inside.RemoveWhere(collider => collider == null || !collider.enabled || !collider.gameObject.activeInHierarchy);
            var first = _inside.Count == 0;
            _inside.Add(other);
            if (first) _sink.Raise(new TutorialSignal("zone:" + zoneId));
        }

        public void NotifyExited(Collider other)
        {
            if (!IsPlayer(other)) return;
            _inside.Remove(other);
        }

        private bool IsPlayer(Collider other) =>
            _sink != null && _player != null && other != null && other.transform.IsChildOf(_player.transform);
    }
}
