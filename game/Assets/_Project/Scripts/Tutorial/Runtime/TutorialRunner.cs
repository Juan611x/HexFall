using System.Collections.Generic;
using HexFall.Player;
using HexFall.Player.Locomotion;
using HexFall.Tutorial.Translators;
using HexFall.UI;
using UnityEngine;

namespace HexFall.Tutorial.Runtime
{
    // Plays the authored tutorial for the local player in an offline scene: gameplay signals (locomotion,
    // spell pickups, dummy hits, vitals) advance the sequence and the HUD card shows the current step.
    public sealed class TutorialRunner : MonoBehaviour
    {
        [SerializeField] private List<TutorialStepEntry> steps = new List<TutorialStepEntry>();
        [SerializeField] private string completionTitle = "Tutorial complete";
        [SerializeField] private string completionMessage = "You are ready for the arena.";

        private PlayerMotor _motor;
        private PlayerCombat _combat;
        private PlayerHud _hud;
        private TutorialSequence _sequence;
        private TutorialCardPresenter _presenter;
        private TutorialTranslatorSet _translators;
        private TutorialActionDispatcher _actions;
        private TutorialZone[] _zones = new TutorialZone[0];
        private bool _subscribed;

        // A copy of the authored list: the presenter indexes it by step, so editing the Inspector list at runtime must not shift it.
        public static IReadOnlyList<TutorialStepEntry> Snapshot(List<TutorialStepEntry> entries) => new List<TutorialStepEntry>(entries);

        private void Awake()
        {
            _motor = FindAnyObjectByType<PlayerMotor>();
            _combat = FindLocalCombat(_motor != null ? _motor.gameObject : null);
            _hud = FindAnyObjectByType<PlayerHud>();
        }

        // The player's casts carry the combat object as their source, so it is the local player for ownership.
        // Without it the tutorial cannot start, so a missing one is reported instead of failing silently.
        public static PlayerCombat FindLocalCombat(GameObject player)
        {
            if (player == null) return null;
            var combat = player.GetComponent<PlayerCombat>();
            if (combat == null)
                Debug.LogWarning($"TutorialRunner: '{player.name}' has no PlayerCombat next to its PlayerMotor; the tutorial will not start.", player);
            return combat;
        }

        // The motor creates its machine in Awake; bind here, and again in Start in case it was enabled later.
        private void OnEnable() => Bind();

        private void Start() => Bind();

        private void OnDisable() => Unbind();

        private void Update()
        {
            _translators?.Tick(Time.deltaTime);
            _presenter?.Tick(Time.deltaTime);
        }

        private void Bind()
        {
            if (_subscribed) return;
            if (_motor == null || _motor.Machine == null || _combat == null || _hud == null || steps.Count == 0) return;
            var entries = Snapshot(steps);
            _sequence = new TutorialSequence(TutorialStepMapper.ToSteps(entries));
            _presenter = new TutorialCardPresenter(_sequence, entries, _hud, completionTitle, completionMessage);
            _translators = new TutorialTranslatorSet(_motor.Machine, _combat.gameObject, _combat, _sequence);
            BindEnvironment();
            _subscribed = true;
            _sequence.Start();
        }

        // Every group starts hidden and the dispatcher is ready before Start, which runs the first step's actions.
        private void BindEnvironment()
        {
            var groups = new TutorialGroupSet(FindObjectsByType<TutorialGroup>(FindObjectsInactive.Include, FindObjectsSortMode.None));
            groups.HideAll();
            _actions = new TutorialActionDispatcher(_sequence, message => Debug.LogWarning(message, this));
            TutorialEnvironmentActions.Register(_actions, groups, _combat.GetComponent<PlayerVitals>(), _combat);
            _zones = FindObjectsByType<TutorialZone>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var zone in _zones) zone.Bind(_sequence, _combat.gameObject);
        }

        private void Unbind()
        {
            if (!_subscribed) return;
            _subscribed = false;
            foreach (var zone in _zones)
                if (zone != null) zone.Unbind();
            _zones = new TutorialZone[0];
            _actions.Dispose();
            _actions = null;
            _translators.Dispose();
            _presenter.Dispose();
            _translators = null;
            _presenter = null;
            _sequence = null;
        }
    }
}
