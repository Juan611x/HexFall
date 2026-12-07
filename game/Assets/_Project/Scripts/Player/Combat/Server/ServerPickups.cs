using System;
using System.Collections.Generic;
using UnityEngine;

namespace HexFall.Player.Server
{
    // What a pickup gives.
    public enum PickupKind : byte
    {
        Spell = 0,
        Heal = 1,
        ShieldRefill = 2,
    }

    // Why the server did or did not hand a pickup over.
    public enum PickupResult : byte
    {
        Collected = 0,
        UnknownPickup = 1,
        Dead = 2,
        TooFar = 3,
        Unavailable = 4,
        // Available and in reach, but it would change nothing (the spell is already held, health or shield is full).
        NothingToGive = 5,
        // The match has not started (it waits for players): nothing can be taken yet.
        MatchNotRunning = 6,
    }

    // Tunables of the server's reach check. A player touches a pickup's trigger on its own machine; the server
    // only sees positions that lag behind and a body whose pivot is at its feet, so it forgives some distance.
    [Serializable]
    public sealed class PickupSettings
    {
        // Added to the pickup's own reach radius (its trigger's horizontal half extent).
        public float reachToleranceMeters = 1.5f;
        // Largest height difference between the player's pivot and the pickup's.
        public float maxHeightDifferenceMeters = 3f;
    }

    // One pickup the server knows about, the same on every machine (the index is its id).
    public readonly struct PickupSpot
    {
        public readonly PickupKind Kind;
        // Spell: the spell it gives. Ignored otherwise.
        public readonly SpellId Spell;
        // Heal: how much health it gives. Ignored otherwise.
        public readonly int Amount;
        public readonly Vector3 Position;
        // Horizontal half extent of the pickup's trigger.
        public readonly float Reach;
        // How long it stays gone once taken.
        public readonly float RespawnSeconds;

        public PickupSpot(PickupKind kind, SpellId spell, int amount, Vector3 position, float reach, float respawnSeconds)
        {
            Kind = kind;
            Spell = spell;
            Amount = amount;
            Position = position;
            Reach = reach;
            RespawnSeconds = respawnSeconds;
        }
    }

    // The server's side of the pickups of a level: which are there, who may take one, what taking it does.
    // Pure and clock-free (every call takes the server time). A pickup is a spawn point with a timer: taken, it is
    // gone for everybody until its respawn time, then back as it was.
    public sealed class ServerPickups
    {
        // The availability bitmask is a ulong.
        public const int MaxPickups = 64;

        private readonly PickupSpot[] _spots;
        private readonly PickupSettings _settings;
        private readonly float[] _availableAt;

        public ServerPickups(IReadOnlyList<PickupSpot> spots, PickupSettings settings = null)
        {
            if (spots == null) throw new ArgumentNullException(nameof(spots));
            if (spots.Count > MaxPickups) throw new ArgumentException($"At most {MaxPickups} pickups are supported.", nameof(spots));
            _spots = new PickupSpot[spots.Count];
            for (var i = 0; i < _spots.Length; i++) _spots[i] = spots[i];
            _settings = settings ?? new PickupSettings();
            _availableAt = new float[_spots.Length];
            for (var i = 0; i < _availableAt.Length; i++) _availableAt[i] = float.NegativeInfinity;
        }

        public int Count => _spots.Length;

        public PickupSpot Spot(int id) => _spots[id];

        public bool IsAvailable(int id, float now) => id >= 0 && id < _spots.Length && now >= _availableAt[id];

        // Bit i set = pickup i is gone (taken and not back yet).
        public ulong GoneMask(float now)
        {
            var mask = 0ul;
            for (var i = 0; i < _spots.Length; i++)
                if (now < _availableAt[i]) mask |= 1ul << i;
            return mask;
        }

        // `position` is where the server has the player (its pivot, at the feet). Nothing changes unless the
        // result is Collected.
        public PickupResult TryCollect(int id, ServerCombatant who, Vector3 position, float now)
        {
            if (who == null || id < 0 || id >= _spots.Length) return PickupResult.UnknownPickup;
            if (!who.IsAlive) return PickupResult.Dead;
            if (now < _availableAt[id]) return PickupResult.Unavailable;

            var spot = _spots[id];
            if (!InReach(spot, position)) return PickupResult.TooFar;
            if (!Give(spot, who, now)) return PickupResult.NothingToGive;

            _availableAt[id] = now + Mathf.Max(0f, spot.RespawnSeconds);
            return PickupResult.Collected;
        }

        private bool InReach(PickupSpot spot, Vector3 position)
        {
            var dx = position.x - spot.Position.x;
            var dz = position.z - spot.Position.z;
            var reach = Mathf.Max(0f, spot.Reach) + Mathf.Max(0f, _settings.reachToleranceMeters);
            if (dx * dx + dz * dz > reach * reach) return false;
            return Mathf.Abs(position.y - spot.Position.y) <= _settings.maxHeightDifferenceMeters;
        }

        private static bool Give(PickupSpot spot, ServerCombatant who, float now)
        {
            switch (spot.Kind)
            {
                case PickupKind.Spell:
                    return who.HeldSpell != spot.Spell && who.Hold(spot.Spell, now);
                case PickupKind.Heal:
                    return who.Heal(spot.Amount) > 0;
                case PickupKind.ShieldRefill:
                    return who.RefillShield(now);
                default:
                    return false;
            }
        }
    }
}
