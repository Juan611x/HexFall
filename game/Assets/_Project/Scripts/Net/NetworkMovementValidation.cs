using System;
using System.Collections.Generic;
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
    //    PlayerMotor teleport (rune circle) with a ServerRpc just before the transform teleport. NGO's own
    //    teleport flag is not exposed to the server's gameplay code, and a declared destination is also what
    //    range and cooldown are judged against. A declaration is only taken when it matches a rune-circle link
    //    read from the scene (RuneCircleLinkDiscovery, TeleportAuthorizer): the last accepted position is on
    //    the source circle and the destination is its target. Anything else is refused and the teleport that
    //    follows is judged as the violation it is.
    //  - The spawn slot is the server's: NetworkPlayerControl calls PlaceAt when it assigns the slot, the
    //    validator opens a placement there, and the owner's own placement lands on it with no declaration.
    //  - Ground is confirmed by a physics probe on the server (PhysicsGroundProbe) and a body that does not
    //    move is still judged each tick (Hold), so a hover in the air does not escape sampling.
    //  - Links are live (SceneTeleportLinkSource): positions are read at each declaration and the scene is
    //    rescanned, rate-limited, when a declaration matches nothing. Arriving at a circle locks its outgoing
    //    link until the accepted body leaves its footprint (TeleportAuthorizer.Observe), as the owner's gate does.
    //  - A placement never strikes while the owner is silent (still loading); the slot is resent periodically.
    //  - A still body is judged each tick (Hold) but the hover clock only runs while the owner's replicated
    //    state keeps arriving (NetworkLocomotionSync.UpdatesReceived, fed by a low-rate owner beat): a link stall
    //    is not a hover, for a bounded credit (MovementTuning.hoverStallCreditSeconds).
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
        private TeleportAuthorizer _authorizer;
        private ITeleportLinkSource _linkSource;
        private int _seenUpdates;
        private bool _hasPlacement;
        private Vector3 _placementFeet;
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

        // Server: the player was placed by the server and has not arrived there yet.
        public bool IsPlacing => _validator != null && _validator.IsCorrecting;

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
            var probe = new PhysicsGroundProbe(_motor.GroundLayers, transform, tuning.groundProbeRadius, tuning.groundContactTolerance, FeetOffset);
            _validator = new MovementValidator(BuildLimits(), probe);
            if (_linkSource == null) _linkSource = new SceneTeleportLinkSource(tuning.teleportLinkRefreshSeconds);
            _authorizer = new TeleportAuthorizer(_linkSource, tuning);
            _seenUpdates = _sync != null ? _sync.UpdatesReceived : 0;
            if (_hasPlacement) _validator.PlaceAt(PositionForFeet(_placementFeet), NetworkManager.ServerTime.Time);
            NetworkManager.NetworkTickSystem.Tick += OnTick;
        }

        // Server: replaces the rune-circle links the teleports are checked against (the scene's by default).
        public void SetTeleportLinks(IReadOnlyList<TeleportLink> links)
        {
            _linkSource = new StaticTeleportLinkSource(links);
            if (_validator != null) _authorizer = new TeleportAuthorizer(_linkSource, tuning);
        }

        // Server: the player's spawn slot (a feet position) was assigned. The baseline moves there and the
        // owner's own placement, which arrives there, is accepted without a declaration.
        public void PlaceAt(Vector3 feet)
        {
            _hasPlacement = true;
            _placementFeet = feet;
            if (_validator != null) _validator.PlaceAt(PositionForFeet(feet), NetworkManager.ServerTime.Time);
        }

        // The validator works on the transform's position; the motor places feet.
        private Vector3 PositionForFeet(Vector3 feet) => feet - FeetOffset();

        private Vector3 FeetOffset()
        {
            var motor = _motor != null ? _motor : GetComponent<PlayerMotor>();
            return motor != null ? motor.FeetPosition - transform.position : Vector3.zero;
        }

        public override void OnNetworkDespawn()
        {
            if (NetworkManager != null && NetworkManager.NetworkTickSystem != null) NetworkManager.NetworkTickSystem.Tick -= OnTick;
            _validator = null;
            _authorizer = null;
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
        private void DeclareTeleportRpc(Vector3 destination) => ReceiveTeleportDeclaration(destination);

        // Server: takes a declared teleport destination (a transform position) when the level offers it. The
        // body's last accepted position must be on a rune circle whose target is the destination.
        public bool ReceiveTeleportDeclaration(Vector3 destination)
        {
            if (_validator == null || _authorizer == null || !_validator.HasBaseline || _validator.IsCorrecting) return false;
            if (!IsFinite(destination)) return false;

            var now = NetworkManager.ServerTime.Time;
            var offset = FeetOffset();
            if (!_authorizer.TryAuthorize(_validator.LastAccepted + offset, destination + offset, now))
            {
                Debug.LogWarning($"Teleport declared by client {OwnerClientId} to {destination} matches no rune circle " +
                    $"from {_validator.LastAccepted}; refused.", this);
                return false;
            }
            _validator.DeclareTeleport(destination, now);
            return true;
        }

        private void OnTick()
        {
            if (_validator == null || !MovementValidationRules.Validates(IsServer, IsOwner, validateHost)) return;

            LocomotionStateId? state = null;
            if (_sync != null && _sync.TryGetPublishedState(out var published)) state = published;
            ProcessSample(transform.position, NetworkManager.ServerTime.Time, state, ReceivedFreshState());
        }

        // Did anything arrive from the owner since the last tick (a state or its liveness beat)? The host's own
        // player is the server itself: its link cannot stall.
        private bool ReceivedFreshState()
        {
            if (_sync == null || IsOwner) return true;
            var updates = _sync.UpdatesReceived;
            var fresh = updates != _seenUpdates;
            _seenUpdates = updates;
            return fresh;
        }

        // Server: judges one tick of the body. The replicated position only changes when the owner's update
        // arrives; a changed position is a sample, so a quiet link is not read as standing still and a late
        // burst is not read as one fast tick. A position that did not change is not a sample but is not
        // ignored either: the validator's hover clock runs on it (Hold), so a body hanging motionless in the
        // air is caught. While a correction is pending the unchanged position is sampled every tick: a dropped
        // correction leaves the owner standing where it was, and only the validator's timeout resends it.
        // freshState: the owner's replicated state changed since the previous call; false is a stalled link, and
        // a body hanging in the air is then not read as hovering (see MovementValidator.Hold).
        public MovementOutcome ProcessSample(Vector3 position, double now, LocomotionStateId? state, bool freshState = true)
        {
            MovementVerdict verdict;
            if (_hasLastSample && position == _lastSample && !_validator.IsCorrecting)
            {
                verdict = _validator.Hold(now, state, freshState);
            }
            else
            {
                _hasLastSample = true;
                _lastSample = position;
                verdict = _validator.Validate(position, now, state);
            }
            Apply(verdict, position);
            // The authorizer's arrival lock opens when the accepted body leaves the circle it arrived at.
            if (verdict.Outcome == MovementOutcome.Accepted && _authorizer != null) _authorizer.Observe(position + FeetOffset());
            return verdict.Outcome;
        }

        private void Apply(MovementVerdict verdict, Vector3 position)
        {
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
