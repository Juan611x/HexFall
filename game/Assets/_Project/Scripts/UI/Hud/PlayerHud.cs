using UnityEngine;
using UnityEngine.UIElements;

namespace HexFall.UI
{
    // Fills the HUD's player cluster. Until health and shield systems exist, it shows the serialized
    // values; gameplay code will call Show with the live status.
    [RequireComponent(typeof(UIDocument))]
    public class PlayerHud : MonoBehaviour, IInteractPromptView, ISpellRingView, IPlayerStatusView, ITutorialCardView, IPortraitView
    {
        [SerializeField] private string playerName = "Wizard";
        [SerializeField] private int health = 100;
        [SerializeField] private int maxHealth = 100;
        [SerializeField] private int shieldCharges = 3;
        [SerializeField] private int maxShieldCharges = 3;

        private InkPlayerHudElement _cluster;
        private Label _name;
        private Label _health;
        private Label _shield;
        private InkPromptElement _prompt;
        private SpellRingElement _ring;
        private TutorialPanelElement _tutorial;
        private VisualElement _spellGlyph;
        private VisualElement[] _spellLayers = new VisualElement[0];
        private VisualElement _spellHighlight;
        private bool _spellPulseApplied;
        private bool _glintApplied;

        private readonly PortraitHitTimer _hits = new PortraitHitTimer();
        private readonly RingPulse _pulse = new RingPulse();
        private readonly RingPulse _spellPulse = new RingPulse();
        private readonly RingGlint _glint = new RingGlint();
        private bool _glyphSeen;
        private Texture2D _lastGlyph;
        private PortraitPose _pose = PortraitPose.Idle;
        private Color _portraitTint = Color.white;

        // Seconds for the hit pose. Unscaled so a hit still ends while Time.timeScale is 0; a test seam.
        internal System.Func<float> Clock = () => Time.unscaledTime;

        private void OnEnable()
        {
            var root = GetComponent<UIDocument>().rootVisualElement;
            _cluster = root.Q<InkPlayerHudElement>("player-cluster");
            _name = root.Q<Label>("player-name");
            _health = root.Q<Label>("player-health");
            _shield = root.Q<Label>("player-shield");
            _prompt = root.Q<InkPromptElement>("interact-prompt");
            _ring = root.Q<SpellRingElement>("spell-ring");
            _tutorial = root.Q<TutorialPanelElement>("tutorial-panel");
            _spellGlyph = root.Q("spell-indicator-glyph");
            _spellHighlight = root.Q("spell-indicator-highlight");
            _spellLayers = new[]
            {
                root.Q("spell-indicator-shadow"), root.Q("spell-indicator-frame"),
                root.Q("spell-indicator-inner-shadow"), _spellHighlight, _spellGlyph,
            };
            ShowPlaceholder();
        }

        // The serialized values are a stand-in, not a health reading: they never serve as the hit baseline, so the
        // first live status after enabling is not mistaken for a hit.
        internal void ShowPlaceholder()
        {
            _hits.Reset();
            _pulse.Reset();
            _spellPulse.Reset();
            _glint.Reset();
            _glyphSeen = false;
            Show(new PlayerStatus(playerName, health, maxHealth, shieldCharges, maxShieldCharges));
            _hits.Reset();
            RefreshPortrait();
            _cluster?.SetPortrait(_pose, _portraitTint);
            RefreshMotion();
        }

        private void Update()
        {
            RefreshPortrait();
            RefreshMotion();
        }

        // Applies the ring motion for the current time: the portrait pulse, the spell ring pulse and the spell glint (all clear to the USS
        // resting look once they end).
        internal void RefreshMotion()
        {
            var now = Clock();
            var pulse = _pulse.Sample(now);
            _cluster?.SetPulse(pulse);
            RingMotion.ApplyScale(_spellLayers, 1f, _spellPulse.Sample(now), ref _spellPulseApplied);
            RingMotion.ApplyGlint(_spellHighlight, _glint.Sample(now), ref _glintApplied);
        }

        // The portrait suit color from the local wizard; kept so it survives the HUD being rebuilt.
        public void SetPortraitColor(Color tint)
        {
            _portraitTint = tint;
            _cluster?.SetPortrait(_pose, _portraitTint);
        }

        // Pushes the pose to the cluster only when it changes (the hit pose ends with time, not with a status).
        internal void RefreshPortrait()
        {
            var pose = _hits.PoseAt(Clock());
            if (pose == _pose) return;
            _pose = pose;
            _cluster?.SetPortrait(_pose, _portraitTint);
        }

        // The Interact prompt: a key badge and a label, shown only while something needs Interact.
        public void ShowPrompt(string key, string text) => _prompt?.Show(key, text);

        public void HidePrompt() => _prompt?.Hide();

        // The tutorial card. Until the card element lands this bridges to the one-line panel: the title and the
        // plain message over the amount, timer or done fill.
        public void ShowCard(TutorialCardModel card)
        {
            var progress = card.State != TutorialCardState.Active ? 1f : card.HasAmount ? card.AmountFill01 : card.HasTimer ? card.TimerFill01 : 0f;
            _tutorial?.Show(card.Title + ": " + TutorialMarkup.ToPlainText(card.Message), progress);
        }

        public void HideCard() => _tutorial?.Hide();

        // The ring around the crosshair: cooldown, charge or channel of the active spell, in its colour.
        public void SetSpellRing(SpellRingState state, Color color) => _ring?.SetState(state, color);

        // The current spell indicator: null clears the inline image so the USS default (arcane) shows.
        // The first glyph is the baseline; a later different one (a real spell change) starts the spell ring pulse and glint.
        public void SetSpellGlyph(Texture2D glyph)
        {
            if (_glyphSeen && glyph != _lastGlyph)
            {
                _spellPulse.Trigger(Clock());
                _glint.Trigger(Clock());
            }
            _glyphSeen = true;
            _lastGlyph = glyph;
            RefreshMotion();
            if (_spellGlyph == null) return;
            _spellGlyph.style.backgroundImage = glyph != null ? new StyleBackground(glyph) : StyleKeyword.Null;
        }

        public void Show(PlayerStatus status)
        {
            if (_cluster == null) return;
            if (_hits.Observe(status.Health, Clock())) _pulse.Trigger(Clock());
            _cluster.SetStatus(PlayerHudFormat.HealthFraction(status.Health, status.MaxHealth),
                PlayerHudFormat.Seals(status.ShieldCharges, status.MaxShieldCharges));
            _name.text = status.Name;
            _health.text = PlayerHudFormat.HealthLabel(status.Health, status.MaxHealth);
            if (_shield != null) _shield.text = PlayerHudFormat.ShieldLabel(status.ShieldCharges, status.MaxShieldCharges);
            RefreshPortrait();
        }
    }
}
