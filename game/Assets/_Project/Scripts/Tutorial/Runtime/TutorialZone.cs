using System;
using UnityEngine;

namespace HexFall.Tutorial.Runtime
{
    // A trigger volume that raises "zone:<zoneId>" once when the local player enters it. Always live: it is
    // bound by the runner, not shown or hidden by a group.
    [RequireComponent(typeof(Collider))]
    public sealed class TutorialZone : MonoBehaviour
    {
        [SerializeField] private string zoneId;

        private ITutorialSignalSink _sink;
        private GameObject _player;
        private int _inside;

        public string ZoneId => zoneId;

        private void Awake() => GetComponent<Collider>().isTrigger = true;

        private void Reset() => GetComponent<Collider>().isTrigger = true;

        public void Bind(ITutorialSignalSink sink, GameObject player)
        {
            _sink = sink ?? throw new ArgumentNullException(nameof(sink));
            _player = player != null ? player : throw new ArgumentNullException(nameof(player));
            _inside = 0;
        }

        public void Unbind()
        {
            _sink = null;
            _player = null;
            _inside = 0;
        }

        private void OnTriggerEnter(Collider other) => NotifyEntered(other);

        private void OnTriggerExit(Collider other) => NotifyExited(other);

        // The player has several colliders, so only the first one in raises the signal.
        public void NotifyEntered(Collider other)
        {
            if (!IsPlayer(other)) return;
            if (_inside++ == 0) _sink.Raise(new TutorialSignal("zone:" + zoneId));
        }

        public void NotifyExited(Collider other)
        {
            if (!IsPlayer(other) || _inside == 0) return;
            _inside--;
        }

        private bool IsPlayer(Collider other) =>
            _sink != null && _player != null && other != null && other.transform.IsChildOf(_player.transform);
    }
}
