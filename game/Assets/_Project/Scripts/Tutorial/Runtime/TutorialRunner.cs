using System.Collections.Generic;
using HexFall.Player.Locomotion;
using HexFall.Tutorial.Translators;
using HexFall.UI;
using UnityEngine;

namespace HexFall.Tutorial.Runtime
{
    // Plays the authored tutorial for the local player in an offline scene: locomotion signals advance
    // the sequence and the HUD panel shows the current step.
    public sealed class TutorialRunner : MonoBehaviour
    {
        [SerializeField] private List<TutorialStepEntry> steps = new List<TutorialStepEntry>();
        [SerializeField] private string completionMessage = "Tutorial complete";

        private PlayerMotor _motor;
        private PlayerHud _hud;
        private TutorialSequence _sequence;
        private TutorialPanelPresenter _presenter;
        private LocomotionTutorialTranslator _translator;
        private bool _subscribed;

        private void Awake()
        {
            _motor = FindAnyObjectByType<PlayerMotor>();
            _hud = FindAnyObjectByType<PlayerHud>();
        }

        // The motor creates its machine in Awake; bind here, and again in Start in case it was enabled later.
        private void OnEnable() => Bind();

        private void Start() => Bind();

        private void OnDisable() => Unbind();

        private void Update() => _presenter?.Tick(Time.deltaTime);

        private void Bind()
        {
            if (_subscribed) return;
            if (_motor == null || _motor.Machine == null || _hud == null || steps.Count == 0) return;
            _sequence = new TutorialSequence(TutorialStepMapper.ToSteps(steps));
            _presenter = new TutorialPanelPresenter(_sequence, _hud, completionMessage);
            _translator = new LocomotionTutorialTranslator(_motor.Machine, _sequence);
            _subscribed = true;
            _sequence.Start();
        }

        private void Unbind()
        {
            if (!_subscribed) return;
            _subscribed = false;
            _translator.Dispose();
            _presenter.Dispose();
            _translator = null;
            _presenter = null;
            _sequence = null;
        }
    }
}
