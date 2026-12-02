using System;
using HexFall.Player.Locomotion;
using Unity.Netcode;
using UnityEngine;

namespace HexFall.Net
{
    // The server's check of an owner-authoritative player (DD-024). The owner keeps simulating and its
    // NetworkTransform keeps replicating; this component only watches. Each network tick on the server it
    // samples the replicated position, runs it through MovementValidator and, on a violation, tells the
    // owner to teleport back to the last accepted position (PlayerMotor.Teleport, which re-teleports the
    // NetworkTransform). It never takes authority from the owner.
    //  - Teleports are honoured only when the owner declared them: NetworkPlayerControl announces each
    //    PlayerMotor teleport (rune circle, spawn placement) with a ServerRpc just before the transform
    //    teleport. NGO's own teleport flag is not exposed to the server's gameplay code, and a declared
    //    destination is also what range and cooldown are judged against.
    //  - The host's own player is not validated by default (ValidateHost): its owner is the server, there is
    //    nobody remote to correct, and a correction would fight local play.
    //  - One incident is one violation: the validator opens a correction on a rejection and ignores samples
    //    until the owner lands on the target (resending once if it does not), so the samples already in flight
    //    when the owner is told to go back add no strikes. Violations are counted and logged. StrikeLimit only
    //    raises StrikeLimitReached; kicking belongs to the match lifecycle (T8), not here.
    //  - CorrectRpc is server-invoked only: without that permission any client could rubber-band any player.
    [DisallowMultipleComponent]
    public sealed class NetworkMovementValidation : NetworkBehaviour
    {
        [SerializeField] private MovementTuning tuning = new MovementTuning();
        [Tooltip("Also validate the host's own player (off in play; the server path is exercised by tests).")]
        [SerializeField] private bool validateHost;
        [Tooltip("Violations after which StrikeLimitReached is raised once. 0 never raises it. Nothing is kicked here.")]
        [SerializeField] private int strikeLimit = 5;

        private PlayerMotor _motor;
        private NetworkLocomotionSync _sync;
        private MovementValidator _validator;
        private bool _correcting;
        private bool _hasLastSample;
        private Vector3 _lastSample;

        public bool ValidateHost
        {
            get => validateHost;
            set => validateHost = value;
        }

        // Violations the server has counted for this player (corrections sent).
        public int Violations { get; private set; }

        // Raised on the server, once, when Violations reaches the strike limit.
        public event Action<ulong, int> StrikeLimitReached;

        // The limits this body is judged by: its own motor tuning plus the check's tolerances.
        public MovementLimits BuildLimits()
        {
            var motor = _motor != null ? _motor : GetComponent<PlayerMotor>();
            return MovementLimits.From(motor.Settings, tuning);
        }

        public override void OnNetworkSpawn()
        {
            _motor = GetComponent<PlayerMotor>();
            _sync = GetComponent<NetworkLocomotionSync>();
            if (!IsServer) return;
            _validator = new MovementValidator(BuildLimits());
            NetworkManager.NetworkTickSystem.Tick += OnTick;
        }

        public override void OnNetworkDespawn()
        {
            if (NetworkManager != null && NetworkManager.NetworkTickSystem != null) NetworkManager.NetworkTickSystem.Tick -= OnTick;
            _validator = null;
            _hasLastSample = false;
        }

        // Owner side: called by NetworkPlayerControl for every discontinuous move the motor makes, except the
        // ones the server asked for itself.
        public void AnnounceTeleport(Vector3 position)
        {
            if (!IsSpawned || !IsOwner || _correcting) return;
            DeclareTeleportRpc(position);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void DeclareTeleportRpc(Vector3 destination)
        {
            if (_validator == null || !IsFinite(destination)) return;
            _validator.DeclareTeleport(destination, NetworkManager.ServerTime.Time);
        }

        private void OnTick()
        {
            if (_validator == null || !MovementValidationRules.Validates(IsServer, IsOwner, validateHost)) return;

            var position = transform.position;
            // The replicated position only changes when the owner's update arrives; sampling just those keeps a
            // quiet link from being read as standing still and a late burst from being read as one fast tick.
            // While a correction is pending the unchanged position is sampled every tick: a dropped correction
            // leaves the owner standing where it was, and only the validator's timeout can resend it.
            if (_hasLastSample && position == _lastSample && !_validator.IsCorrecting) return;
            _hasLastSample = true;
            _lastSample = position;

            LocomotionStateId? state = null;
            if (_sync != null && _sync.TryGetPublishedState(out var published)) state = published;

            var now = NetworkManager.ServerTime.Time;
            var verdict = _validator.Validate(position, now, state);
            switch (verdict.Outcome)
            {
                case MovementOutcome.Rejected:
                    Violations++;
                    Debug.LogWarning($"Movement violation ({verdict.Violation}) by client {OwnerClientId}: " +
                        $"{position} is not reachable from {verdict.Position}; correcting (violation {Violations}).", this);
                    CorrectRpc(verdict.Position);
                    if (strikeLimit > 0 && Violations == strikeLimit) StrikeLimitReached?.Invoke(OwnerClientId, Violations);
                    break;
                case MovementOutcome.Resend:
                    // The correction did not land: send it again, it is still the same incident.
                    CorrectRpc(verdict.Position);
                    break;
            }
        }

        // Owner side: puts the body back where the server last accepted it. The motor's own teleport also
        // re-teleports the NetworkTransform, so every copy follows without interpolating across the jump.
        // Forced, so a correction is not swallowed while the owner is climbing (the climb is left).
        // Server-only invoke permission: the default (Everyone) would let any client move any player.
        [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Server)]
        private void CorrectRpc(Vector3 position)
        {
            if (_motor == null) return;
            var feet = position + (_motor.FeetPosition - transform.position);
            _correcting = true;
            try { _motor.ForceTeleport(feet, _motor.FacingYaw); }
            finally { _correcting = false; }
        }

        private static bool IsFinite(Vector3 v) =>
            !(float.IsNaN(v.x) || float.IsNaN(v.y) || float.IsNaN(v.z) || float.IsInfinity(v.x) || float.IsInfinity(v.y) || float.IsInfinity(v.z));
    }
}
