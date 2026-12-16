using HexFall.UI;
using UnityEngine;

namespace HexFall.Player
{
    // The player's health. Offline, incoming hits go through the shield first (PlayerCombat), the rest is taken
    // from health, and the HUD is kept in sync. Until there is a death flow the wizard is simply restored to full
    // health and shield charges when defeated. With a health floor (the tutorial) the wizard is never defeated.
    // In a networked match the server owns health and shield (DD-024): the net layer switches this component to a
    // view with UseReplicatedState and feeds it the server's numbers through ApplyReplicated. A view never applies
    // damage or healing itself, so a client-side TakeHit can not double-apply a hit the server already resolved.
    [RequireComponent(typeof(PlayerCombat))]
    public class PlayerVitals : MonoBehaviour, IDamageable
    {
        [SerializeField] private string displayName = "Wizard";
        [SerializeField] private int maxHealth = 100;
        [Tooltip("Offline only: damage never takes health below this (the tutorial uses it so the player can not die). 0 = no floor.")]
        [SerializeField] private int healthFloor;

        private PlayerCombat _combat;
        private HitFeedback _feedback;
        private Health _health;
        private IPlayerStatusView _hud;
        private bool _hasStatus;

        // Finds the HUD to drive; the default looks the PlayerHud up in the scene. A test seam.
        internal System.Func<IPlayerStatusView> ViewFinder;

        // While no HUD is bound (a networked wizard spawns after the scene, the HUD may come later), look again.
        private const int RetryEveryFrames = 15;
        private int _unboundFrames;
        private int _shownCharges = -1;
        private bool _view;
        private PlayerStatus _status;

        // What the HUD was last given.
        public PlayerStatus Status => _status;

        public int ShownHealth => _status.Health;

        // True while the server's numbers are shown instead of local ones.
        public bool UsesReplicatedState => _view;

        private void Awake()
        {
            _combat = GetComponent<PlayerCombat>();
            _health = new Health(maxHealth, healthFloor);
        }

        private void Start()
        {
            TryBind();
            // A view is shown the server's numbers; before the first one arrives there is nothing to show.
            if (!_view) Push();
        }

        // Only an enabled copy drives the HUD: a networked remote copy keeps this component disabled.
        private void TryBind()
        {
            if (_hud != null || !isActiveAndEnabled) return;
            _hud = ViewFinder != null ? ViewFinder() : FindAnyObjectByType<PlayerHud>();
            if (_hud != null && _hasStatus) _hud.Show(_status);
        }

        // Switches between local health (offline) and a view of the replicated state.
        public void UseReplicatedState(bool on)
        {
            if (_view == on) return;
            _view = on;
            if (!on) Push();
        }

        // The server's health and shield, shown on the HUD. Ignored unless this is a view.
        public void ApplyReplicated(int health, int maxHealth, int shieldCharges, int maxShieldCharges)
        {
            if (!_view) return;
            _shownCharges = shieldCharges;
            Show(new PlayerStatus(displayName, health, maxHealth, shieldCharges, maxShieldCharges));
        }

        public void TakeHit(HitInfo hit)
        {
            if (_view) return;
            var result = _combat.ResolveHit(hit.Damage);
            _health.TakeDamage(result.Taken);
            // Offline only: every networked copy (server and host included) is a view and returned above, and shows
            // the hit from the server's hit message (NetworkVitals.ShowHit), so a hit is never shown twice.
            if (_feedback == null) _feedback = GetComponent<HitFeedback>();
            if (_feedback != null)
            {
                _feedback.Show(hit, result.Taken);
                if (result.Grade != ParryGrade.None) _feedback.ShowShield(hit);
            }
            LocalDamageFeed.Report(new LocalDamage(result.Taken, result.Grade, LocalDamage.OriginOf(hit), _health.Max));
            Debug.Log($"[Player] hit {hit.Damage}: {result.Grade}, took {result.Taken}, health {_health.Current}/{_health.Max}");
            if (_health.IsDead)
            {
                Debug.Log("[Player] defeated; restoring health and shield for testing");
                _health.Reset();
                _combat.RefillShield();
            }
            Push();
        }

        // Damage that skips the shield and parry and never defeats the wizard (health stays at 1 or above). Used by
        // the tutorial. Ignored by a replicated view, like every local health change. So it does not go unnoticed it
        // is shown as a projectile hit from a distance (StagedHit): body feedback and the local damage signal.
        public void TakeUnblockableDamage(int amount)
        {
            if (_view) return;
            var taken = _health.TakeNonLethal(amount);
            if (taken > 0) ShowStagedHit(taken);
            Push();
        }

        private void ShowStagedHit(int taken)
        {
            var shot = StagedHit.Of(transform.position, transform.forward, transform.right);
            var hit = new HitInfo(taken, null, shot.Point, shot.Normal);
            if (_feedback == null) _feedback = GetComponent<HitFeedback>();
            if (_feedback != null) _feedback.Show(hit, taken);
            LocalDamageFeed.Report(new LocalDamage(taken, ParryGrade.None, shot.Origin, _health.Max));
        }

        // Restores up to `amount` health. False when nothing was healed (already full).
        public bool Heal(int amount)
        {
            if (_view) return false;
            if (_health.Heal(amount) == 0) return false;
            Push();
            return true;
        }

        private void Update()
        {
            if (_hud == null && _unboundFrames++ % RetryEveryFrames == 0) TryBind();
            if (!_view && _combat.ShieldCharges != _shownCharges) Push();
        }

        private void Push()
        {
            _shownCharges = _combat.ShieldCharges;
            Show(new PlayerStatus(displayName, _health.Current, _health.Max, _shownCharges, _combat.MaxShieldCharges));
        }

        private void Show(PlayerStatus status)
        {
            _status = status;
            _hasStatus = true;
            if (_hud != null && isActiveAndEnabled) _hud.Show(status);
        }
    }
}
