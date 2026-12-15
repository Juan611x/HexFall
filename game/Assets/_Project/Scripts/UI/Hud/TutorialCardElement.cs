using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace HexFall.UI
{
    // The tutorial step card of the HUD, top left. It builds its own children (the look is TutorialCard.uss) and shows
    // a TutorialCardModel: header, picture well, title, message, objectives, note, amount or timer bar and pips.
    // Children are rebuilt only when the content changes; bar progress is updated in place. One scheduler on the card
    // drives every looping key, mouse glyph and pickup from a single clock.
    [UxmlElement]
    public partial class TutorialCardElement : VisualElement
    {
        private const string ShownClass = "tutorial-card";
        private const float TickMilliseconds = 16f;

        // Keys of the WASD cluster: column, row and loop delay (the mockup staggers them by 0.6 s).
        private static readonly (string Label, int Column, int Row, float Delay)[] Cluster =
        {
            ("W", 1, 0, 0f), ("A", 0, 1, 0.6f), ("S", 1, 1, 1.2f), ("D", 2, 1, 1.8f),
        };

        private const float ClusterCellX = 56f;
        private const float ClusterCellY = 59f;

        private readonly VisualElement _panel;
        private readonly Label _eyebrow;
        private readonly Label _counter;
        private readonly VisualElement _well;
        private readonly Label _title;
        private readonly VisualElement _message;
        private readonly VisualElement _objectives;
        private readonly Label _note;
        private readonly VisualElement _bar;
        private readonly VisualElement _fill;
        private readonly VisualElement _amount;
        private readonly Label _amountLabel;
        private readonly Label _amountText;
        private readonly VisualElement _pips;

        private readonly List<TutorialKeyElement> _keys = new List<TutorialKeyElement>();
        private readonly List<TutorialMouseElement> _mice = new List<TutorialMouseElement>();
        private readonly List<VisualElement> _bobbers = new List<VisualElement>();
        private readonly IVisualElementScheduledItem _ticker;

        // What the children were last built from; null until the first show.
        private TutorialCardModel _shown;

        // Seconds for the loop animations; unscaled so they still play while Time.timeScale is 0. A test seam.
        internal Func<float> Clock = () => Time.unscaledTime;

        // How many times the children were rebuilt; a test seam for "unchanged content does not rebuild".
        internal int RebuildCount;

        public TutorialCardElement()
        {
            pickingMode = PickingMode.Ignore;
            style.display = DisplayStyle.None;
            AddToClassList(ShownClass);

            Add(Part("tutorial-card__shadow", new VisualElement()));
            Add(Part("tutorial-card__glow", new VisualElement()));
            _panel = Part("tutorial-card__panel", new VisualElement());
            _panel.name = "tutorial-card-panel";
            Add(_panel);

            var top = Part("tutorial-card__top", new VisualElement());
            _eyebrow = Named(Part("tutorial-card__eyebrow", new Label()), "tutorial-card-eyebrow");
            _counter = Named(Part("tutorial-card__counter", new Label()), "tutorial-card-counter");
            top.Add(_eyebrow);
            top.Add(_counter);
            _panel.Add(top);

            _well = Named(Part("tutorial-card__well", new VisualElement()), "tutorial-card-well");
            _title = Named(Part("tutorial-card__title", new Label()), "tutorial-card-title");
            _message = Named(Part("tutorial-card__message", new VisualElement()), "tutorial-card-message");
            _objectives = Named(Part("tutorial-card__objectives", new VisualElement()), "tutorial-card-objectives");
            _note = Named(Part("tutorial-card__note", new Label()), "tutorial-card-note");
            _bar = Named(Part("tutorial-card__bar", new VisualElement()), "tutorial-card-bar");
            _fill = Named(Part("tutorial-card__fill", new VisualElement()), "tutorial-card-fill");
            _bar.Add(_fill);
            _amount = Named(Part("tutorial-card__amount", new VisualElement()), "tutorial-card-amount");
            _amountLabel = Named(Part("tutorial-card__amount-label", new Label()), "tutorial-card-amount-label");
            _amountText = Named(Part("tutorial-card__amount-text", new Label()), "tutorial-card-amount-text");
            _amount.Add(_amountLabel);
            _amount.Add(_amountText);
            _pips = Named(Part("tutorial-card__pips", new VisualElement()), "tutorial-card-pips");

            _panel.Add(_well);
            _panel.Add(_title);
            _panel.Add(_message);
            _panel.Add(_objectives);
            _panel.Add(_note);
            _panel.Add(_bar);
            _panel.Add(_amount);
            _panel.Add(_pips);

            _ticker = schedule.Execute(() => Tick()).Every((long)TickMilliseconds);
            _ticker.Pause();
        }

        public bool IsShown => style.display == DisplayStyle.Flex;

        public void ShowCard(TutorialCardModel card)
        {
            if (card == null)
            {
                HideCard();
                return;
            }

            if (_shown == null || ContentDiffers(_shown, card))
            {
                Rebuild(card);
                _shown = Copy(card);
            }

            UpdateProgress(card);
            style.display = DisplayStyle.Flex;
            _ticker.Resume();
        }

        public void HideCard()
        {
            style.display = DisplayStyle.None;
            _ticker.Pause();
        }

        // Advances every loop animation to the card clock's current time.
        internal void Tick() => Tick(Clock());

        // Advances every loop animation to time t (seconds).
        internal void Tick(float t)
        {
            foreach (var key in _keys) key.Animate(t);
            foreach (var mouse in _mice) mouse.Animate(t);
            if (_bobbers.Count == 0) return;
            var lift = TutorialCardMotion.Bob(t);
            foreach (var bobber in _bobbers) bobber.style.translate = new Translate(0f, -lift);
        }

        // ---- Building ----

        private void Rebuild(TutorialCardModel card)
        {
            RebuildCount++;
            _keys.Clear();
            _mice.Clear();
            _bobbers.Clear();

            var done = card.State == TutorialCardState.Done;
            EnableInClassList("tutorial-card--wide", card.Wide);
            EnableInClassList("tutorial-card--done", done);
            EnableInClassList("tutorial-card--complete", card.State == TutorialCardState.Complete);

            // The mockup uppercases the eyebrow with CSS; USS has no text-transform.
            _eyebrow.text = (card.Eyebrow ?? string.Empty).ToUpperInvariant();
            _counter.text = card.Counter ?? string.Empty;
            _title.text = card.Title ?? string.Empty;
            _title.EnableInClassList("tutorial-card__title--fire", card.TitleAccent == TutorialAccent.Fire);
            _title.EnableInClassList("tutorial-card__title--water", card.TitleAccent == TutorialAccent.Water);
            _title.EnableInClassList("tutorial-card__title--earth", card.TitleAccent == TutorialAccent.Earth);

            BuildWell(card.Picture, done);
            BuildMessage(card.Message, done);
            BuildObjectives(card.Objectives, done);

            var note = card.Note ?? string.Empty;
            _note.text = note;
            _note.style.display = note.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;

            BuildPips(card);
        }

        private void BuildWell(TutorialPicture picture, bool done)
        {
            _well.Clear();
            _well.style.display = picture == TutorialPicture.None ? DisplayStyle.None : DisplayStyle.Flex;
            switch (picture)
            {
                case TutorialPicture.WasdKeys:
                    var cluster = Part("tutorial-card__cluster", new VisualElement());
                    foreach (var (label, column, row, delay) in Cluster)
                    {
                        var key = new TutorialKeyElement(label, TutorialKeySize.Large, TutorialCardMotion.KeyPeriod, delay);
                        key.style.left = column * ClusterCellX;
                        key.style.top = row * ClusterCellY;
                        Register(key, done);
                        cluster.Add(key);
                    }
                    _well.Add(cluster);
                    break;
                case TutorialPicture.SpaceKey:
                    var space = new TutorialKeyElement("Space", TutorialKeySize.Space, TutorialCardMotion.KeyPeriod, 0f);
                    Register(space, done);
                    _well.Add(space);
                    break;
                case TutorialPicture.HealthPotion:
                    AddSprite("tutorial-card__sprite--potion");
                    break;
                case TutorialPicture.ShieldRefill:
                    AddSprite("tutorial-card__sprite--shield");
                    break;
                case TutorialPicture.Dummy:
                    var dummy = new TutorialPixelArtElement(TutorialPixelArt.Dummy, TutorialPixelArt.DummyGrid);
                    dummy.AddToClassList("tutorial-card__art--dummy");
                    _well.Add(dummy);
                    break;
                case TutorialPicture.Check:
                    var check = new TutorialPixelArtElement(TutorialPixelArt.Check, TutorialPixelArt.CheckGrid);
                    check.AddToClassList("tutorial-card__art--check");
                    _well.Add(check);
                    break;
            }
        }

        private void AddSprite(string cls)
        {
            var sprite = Part("tutorial-card__sprite", new VisualElement());
            sprite.AddToClassList(cls);
            _bobbers.Add(sprite);
            _well.Add(sprite);
        }

        private void BuildMessage(string markup, bool done)
        {
            _message.Clear();
            var runs = TutorialMarkup.Parse(markup);
            _message.style.display = runs.Count > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            if (runs.Count == 0) return;

            if (TutorialCardFlow.IsPlain(runs))
            {
                var text = Part("tutorial-card__text", new Label(markup));
                _message.Add(text);
                return;
            }

            _message.Add(BuildFlow(runs, TutorialCardMotion.InlineKeyPeriod, done, false));
        }

        private void BuildObjectives(IReadOnlyList<TutorialObjectiveModel> objectives, bool stepDone)
        {
            _objectives.Clear();
            var count = objectives?.Count ?? 0;
            _objectives.style.display = count > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            for (var i = 0; i < count; i++)
            {
                var objective = objectives[i];
                var row = Part("tutorial-card__objective", new VisualElement());
                row.EnableInClassList("tutorial-card__objective--done", objective.Done);

                var box = Part("tutorial-card__box", new VisualElement());
                box.EnableInClassList("tutorial-card__box--on", objective.Done);
                row.Add(box);

                var orb = OrbClass(objective.Icon);
                if (orb != null)
                {
                    var orbElement = Part("tutorial-card__orb", new VisualElement());
                    orbElement.AddToClassList(orb);
                    row.Add(orbElement);
                }

                // A finished objective stops its key and strikes its words; the step's own done state holds keys down.
                var runs = TutorialMarkup.Parse(objective.Text);
                var flow = BuildFlow(runs, TutorialCardMotion.KeyPeriod, stepDone, objective.Done);
                flow.AddToClassList("tutorial-card__objective-text");
                row.Add(flow);
                _objectives.Add(row);
            }
        }

        // A wrapping row of words, key caps and mouse glyphs. A struck flow draws a line through each word and keeps
        // its glyphs still; a held flow shows its keys held down.
        private VisualElement BuildFlow(IReadOnlyList<TutorialMarkupRun> runs, float keyPeriod, bool held, bool struck)
        {
            var flow = Part("tutorial-card__flow", new VisualElement());
            foreach (var token in TutorialCardFlow.Tokenize(runs))
            {
                VisualElement item;
                switch (token.Kind)
                {
                    case TutorialFlowKind.Key:
                        var key = new TutorialKeyElement(token.Text,
                            token.Text.Length > 1 ? TutorialKeySize.InlineWide : TutorialKeySize.Inline, keyPeriod, 0f);
                        if (struck) key.MakeStill();
                        else Register(key, held);
                        item = key;
                        item.AddToClassList("tutorial-card__glyph");
                        break;
                    case TutorialFlowKind.Mouse:
                        var mouse = new TutorialMouseElement(token.Button, token.Hold, 0f, TutorialCardMotion.KeyPeriod);
                        if (struck || held) mouse.MakeStill();
                        else _mice.Add(mouse);
                        item = mouse;
                        item.AddToClassList("tutorial-card__glyph");
                        break;
                    default:
                        var word = Part("tutorial-card__word", new Label(token.Text));
                        word.EnableInClassList("tutorial-card__word--bold", token.Kind == TutorialFlowKind.BoldWord);
                        item = struck ? Struck(word) : word;
                        break;
                }

                item.EnableInClassList("tutorial-card__gap", token.SpaceAfter);
                flow.Add(item);
            }

            return flow;
        }

        // A word with a line through it. The line is the word's sibling, never its child: a label with children
        // stops measuring its text and collapses to zero width, piling the words of the row on top of each other.
        private static VisualElement Struck(Label word)
        {
            var wrap = Part("tutorial-card__struck", new VisualElement());
            wrap.Add(word);
            wrap.Add(Part("tutorial-card__strike", new VisualElement()));
            return wrap;
        }

        private void BuildPips(TutorialCardModel card)
        {
            _pips.Clear();
            _pips.style.display = card.PipCount > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            for (var i = 0; i < card.PipCount; i++)
            {
                var pip = Part("tutorial-card__pip", new VisualElement());
                pip.EnableInClassList("tutorial-card__pip--done", i < card.PipsDone && i != card.PipCurrent);
                pip.EnableInClassList("tutorial-card__pip--now", i == card.PipCurrent);
                _pips.Add(pip);
            }
        }

        // A held key is pressed and still; any other key loops.
        private void Register(TutorialKeyElement key, bool held)
        {
            if (held) key.MakeHeld();
            else _keys.Add(key);
        }

        // ---- Progress ----

        // The parts of the card that change while its content does not: the bar fill and the amount text.
        private void UpdateProgress(TutorialCardModel card)
        {
            var showBar = card.HasAmount || card.HasTimer;
            _bar.style.display = showBar ? DisplayStyle.Flex : DisplayStyle.None;
            _fill.EnableInClassList("tutorial-card__fill--time", !card.HasAmount && card.HasTimer);
            var progress = card.HasAmount ? card.AmountFill01 : card.TimerFill01;
            _fill.style.width = Length.Percent(Unit(progress) * 100f);

            _amount.style.display = card.HasAmount ? DisplayStyle.Flex : DisplayStyle.None;
            _amountLabel.text = card.AmountLabel ?? string.Empty;
            _amountText.text = card.AmountText ?? string.Empty;
        }

        private static float Unit(float value) => float.IsNaN(value) ? 0f : Mathf.Clamp01(value);

        // ---- Change detection ----

        // Everything that shapes the children. The amount text and bar fractions are left out: they update in place.
        private static bool ContentDiffers(TutorialCardModel a, TutorialCardModel b)
        {
            if (a.State != b.State || a.Eyebrow != b.Eyebrow || a.Counter != b.Counter || a.Title != b.Title
                || a.TitleAccent != b.TitleAccent || a.Message != b.Message || a.Note != b.Note || a.Picture != b.Picture
                || a.Wide != b.Wide || a.HasAmount != b.HasAmount || a.HasTimer != b.HasTimer
                || a.PipCount != b.PipCount || a.PipsDone != b.PipsDone || a.PipCurrent != b.PipCurrent)
                return true;

            var countA = a.Objectives?.Count ?? 0;
            var countB = b.Objectives?.Count ?? 0;
            if (countA != countB) return true;
            for (var i = 0; i < countA; i++)
            {
                var x = a.Objectives[i];
                var y = b.Objectives[i];
                if (x.Text != y.Text || x.Icon != y.Icon || x.Done != y.Done) return true;
            }

            return false;
        }

        // A private copy, so a caller reusing and mutating its model cannot hide a change.
        private static TutorialCardModel Copy(TutorialCardModel m)
        {
            var objectives = new TutorialObjectiveModel[m.Objectives?.Count ?? 0];
            for (var i = 0; i < objectives.Length; i++)
            {
                var o = m.Objectives[i];
                objectives[i] = new TutorialObjectiveModel { Text = o.Text, Icon = o.Icon, Done = o.Done };
            }

            return new TutorialCardModel
            {
                State = m.State, Eyebrow = m.Eyebrow, Counter = m.Counter, Title = m.Title, TitleAccent = m.TitleAccent,
                Message = m.Message, Note = m.Note, Picture = m.Picture, Wide = m.Wide, Objectives = objectives,
                HasAmount = m.HasAmount, HasTimer = m.HasTimer,
                PipCount = m.PipCount, PipsDone = m.PipsDone, PipCurrent = m.PipCurrent,
            };
        }

        private static string OrbClass(TutorialObjectiveIcon icon)
        {
            switch (icon)
            {
                case TutorialObjectiveIcon.OrbFire: return "tutorial-card__orb--fire";
                case TutorialObjectiveIcon.OrbWater: return "tutorial-card__orb--water";
                case TutorialObjectiveIcon.OrbEarth: return "tutorial-card__orb--earth";
                default: return null;
            }
        }

        private static T Part<T>(string cls, T element) where T : VisualElement
        {
            element.AddToClassList(cls);
            element.pickingMode = PickingMode.Ignore;
            return element;
        }

        private static T Named<T>(T element, string name) where T : VisualElement
        {
            element.name = name;
            return element;
        }
    }
}
