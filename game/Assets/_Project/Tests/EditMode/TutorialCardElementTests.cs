using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace HexFall.UI.Tests
{
    // The tutorial step card of the HUD: it lives in Hud.uxml, is hidden until a model is shown, draws each model
    // field (header, picture well, title, message, objectives, note, bars, pips) and only rebuilds its children when the
    // content changes; the loop animations are driven from one clock.
    public class TutorialCardElementTests
    {
        private const string HudUxmlPath = "Assets/_Project/UI/Hud/Hud.uxml";
        private const string HudUssPath = "Assets/_Project/UI/Hud/Hud.uss";

        private readonly List<Object> _made = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _made) if (o != null) Object.DestroyImmediate(o);
            _made.Clear();
        }

        private static VisualElement CloneHud()
        {
            var tree = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(HudUxmlPath);
            Assert.IsNotNull(tree, HudUxmlPath);
            var root = new VisualElement();
            tree.CloneTree(root);
            return root;
        }

        private static TutorialCardElement Card() => CloneHud().Q<TutorialCardElement>("tutorial-card");

        private static TutorialCardModel Model(string title = "Climb") => new TutorialCardModel
        {
            Eyebrow = "Tutorial", Counter = "3 / 10", Title = title, Message = "Run at the ledge.", PipCount = 10, PipsDone = 2, PipCurrent = 2,
        };

        private static Label LabelOf(VisualElement root, string name) => root.Q<Label>(name);

        private static List<TutorialKeyElement> Keys(VisualElement root) => root.Query<TutorialKeyElement>().ToList();

        // ---- In the HUD ----

        [Test]
        public void TheCardIsInTheHudHiddenByDefaultAndIgnoresThePointer()
        {
            var card = Card();
            Assert.IsNotNull(card);
            Assert.IsFalse(card.IsShown);
            Assert.AreEqual(DisplayStyle.None, card.style.display.value);
            Assert.AreEqual(PickingMode.Ignore, card.pickingMode);
            Assert.IsTrue(card.ClassListContains("tutorial-card"));
        }

        [Test]
        public void TheOldOneLinePanelIsGone() =>
            Assert.IsNull(CloneHud().Q("tutorial-panel"));

        [Test]
        public void TheHudStylesTheCardFromItsOwnStyleSheet()
        {
            var uxml = System.IO.File.ReadAllText("Assets/_Project/UI/Hud/Hud.uxml");
            StringAssert.Contains("TutorialCard.uss", uxml);
            var uss = AssetDatabase.LoadAssetAtPath<StyleSheet>("Assets/_Project/UI/Hud/TutorialCard.uss");
            Assert.IsNotNull(uss);
            StringAssert.DoesNotContain("hud-tutorial", System.IO.File.ReadAllText(HudUssPath));
        }

        [Test]
        public void ThePlayerHudIsATutorialCardView() =>
            Assert.IsTrue(typeof(ITutorialCardView).IsAssignableFrom(typeof(PlayerHud)));

        // ---- Header, title, message ----

        [Test]
        public void ShowingAModelFillsTheHeaderTitleAndMessage()
        {
            var card = Card();
            card.ShowCard(Model());

            Assert.IsTrue(card.IsShown);
            Assert.AreEqual("TUTORIAL", LabelOf(card, "tutorial-card-eyebrow").text);
            Assert.AreEqual("3 / 10", LabelOf(card, "tutorial-card-counter").text);
            Assert.AreEqual("Climb", LabelOf(card, "tutorial-card-title").text);
            Assert.AreEqual("Run at the ledge.", card.Q("tutorial-card-message").Q<Label>().text);
        }

        [Test]
        public void ATitleAccentTintsTheTitleWithItsSpellColour()
        {
            var card = Card();
            var title = LabelOf(card, "tutorial-card-title");
            foreach (var (accent, cls) in new[]
                     {
                         (TutorialAccent.Fire, "tutorial-card__title--fire"), (TutorialAccent.Water, "tutorial-card__title--water"),
                         (TutorialAccent.Earth, "tutorial-card__title--earth"),
                     })
            {
                var m = Model();
                m.TitleAccent = accent;
                card.ShowCard(m);
                Assert.IsTrue(title.ClassListContains(cls), cls);
            }
            card.ShowCard(Model());
            Assert.IsFalse(title.ClassListContains("tutorial-card__title--fire"));
            Assert.IsFalse(title.ClassListContains("tutorial-card__title--water"));
            Assert.IsFalse(title.ClassListContains("tutorial-card__title--earth"));
        }

        [Test]
        public void AMessageWithGlyphsIsBuiltFromWordsKeysAndMouseGlyphs()
        {
            var card = Card();
            var m = Model("Base spell");
            m.Message = "Click {LMB} to *fire* [E] now";
            card.ShowCard(m);

            var message = card.Q("tutorial-card-message");
            Assert.AreEqual(1, message.Query<TutorialMouseElement>().ToList().Count);
            Assert.AreEqual(1, Keys(message).Count);
            var words = message.Query<Label>(className: "tutorial-card__word").ToList().Select(l => l.text).ToArray();
            Assert.AreEqual(new[] { "Click", "to", "fire", "now" }, words);
            Assert.IsTrue(message.Query<Label>(className: "tutorial-card__word--bold").ToList().Single().text == "fire");
        }

        [Test]
        public void AMessageWithoutGlyphsIsOneLabel()
        {
            var card = Card();
            card.ShowCard(Model());
            Assert.AreEqual(1, card.Q("tutorial-card-message").childCount);
        }

        [Test]
        public void AnEmptyNoteIsHiddenAndANoteShows()
        {
            var card = Card();
            card.ShowCard(Model());
            var note = LabelOf(card, "tutorial-card-note");
            Assert.AreEqual(DisplayStyle.None, note.style.display.value);

            var m = Model();
            m.Note = "Short cooldown.";
            card.ShowCard(m);
            Assert.AreEqual(DisplayStyle.Flex, note.style.display.value);
            Assert.AreEqual("Short cooldown.", note.text);
        }

        // ---- Pips ----

        [Test]
        public void PipsAreDoneUntilTheCurrentOneThenAhead()
        {
            var card = Card();
            card.ShowCard(Model());
            var pips = card.Q("tutorial-card-pips").Children().ToList();
            Assert.AreEqual(10, pips.Count);
            for (var i = 0; i < 10; i++)
            {
                Assert.AreEqual(i < 2, pips[i].ClassListContains("tutorial-card__pip--done"), "done " + i);
                Assert.AreEqual(i == 2, pips[i].ClassListContains("tutorial-card__pip--now"), "now " + i);
            }
        }

        [Test]
        public void WithNoCurrentPipTheyAreAllDone()
        {
            var card = Card();
            var m = Model();
            m.PipsDone = 10;
            m.PipCurrent = -1;
            card.ShowCard(m);
            var pips = card.Q("tutorial-card-pips").Children().ToList();
            Assert.IsTrue(pips.All(p => p.ClassListContains("tutorial-card__pip--done")));
            Assert.IsFalse(pips.Any(p => p.ClassListContains("tutorial-card__pip--now")));
        }

        [Test]
        public void NoPipsHidesTheRow()
        {
            var card = Card();
            var m = Model();
            m.PipCount = 0;
            m.PipsDone = 0;
            m.PipCurrent = -1;
            card.ShowCard(m);
            Assert.AreEqual(DisplayStyle.None, card.Q("tutorial-card-pips").style.display.value);
        }

        // ---- Objectives, width, states ----

        private static TutorialCardModel SpellModel()
        {
            var m = Model("Water spell");
            m.TitleAccent = TutorialAccent.Water;
            m.Wide = true;
            m.Message = "";
            m.Objectives = new[]
            {
                new TutorialObjectiveModel { Text = "At the water orb, press [E] to swap", Icon = TutorialObjectiveIcon.OrbWater, Done = true },
                new TutorialObjectiveModel { Text = "Hold {LMB-hold} to pour a stream" },
            };
            return m;
        }

        [Test]
        public void ObjectivesGetABoxAnOptionalOrbAndTheirText()
        {
            var card = Card();
            card.ShowCard(SpellModel());

            var rows = card.Q("tutorial-card-objectives").Children().ToList();
            Assert.AreEqual(2, rows.Count);
            Assert.IsTrue(rows[0].Q(className: "tutorial-card__box").ClassListContains("tutorial-card__box--on"));
            Assert.IsFalse(rows[1].Q(className: "tutorial-card__box").ClassListContains("tutorial-card__box--on"));
            Assert.IsNotNull(rows[0].Q(className: "tutorial-card__orb--water"));
            Assert.IsNull(rows[1].Q(className: "tutorial-card__orb"));
            Assert.IsTrue(rows[0].ClassListContains("tutorial-card__objective--done"));
            Assert.AreEqual(1, rows[1].Query<TutorialMouseElement>().ToList().Count);
        }

        [Test]
        public void ADoneObjectiveStrikesItsWordsAndItsKeyStopsLooping()
        {
            var card = Card();
            card.ShowCard(SpellModel());
            var done = card.Q("tutorial-card-objectives").Children().First();
            var words = done.Query<Label>(className: "tutorial-card__word").ToList();
            Assert.IsTrue(words.Count > 0);
            foreach (var w in words)
            {
                // A child would stop the label measuring its text (it collapses to zero width), so the line is a sibling.
                Assert.AreEqual(0, w.childCount, w.text);
                Assert.IsNotNull(w.parent.Q(className: "tutorial-card__strike"), w.text);
            }

            var key = Keys(done).Single();
            card.Tick(0.3f);
            Assert.AreEqual(0f, key.Press, "a ticked key stays at rest");
            Assert.IsFalse(key.ClassListContains("tutorial-key--held"));

            var open = card.Q("tutorial-card-objectives").Children().Last();
            Assert.IsNull(open.Q(className: "tutorial-card__strike"));
        }

        [Test]
        public void WideTogglesTheWidthClass()
        {
            var card = Card();
            card.ShowCard(SpellModel());
            Assert.IsTrue(card.ClassListContains("tutorial-card--wide"));
            card.ShowCard(Model());
            Assert.IsFalse(card.ClassListContains("tutorial-card--wide"));
        }

        [Test]
        public void TheDoneAndCompleteStatesGetTheirClasses()
        {
            var card = Card();
            card.ShowCard(Model());
            Assert.IsFalse(card.ClassListContains("tutorial-card--done"));
            Assert.IsFalse(card.ClassListContains("tutorial-card--complete"));

            var done = Model();
            done.State = TutorialCardState.Done;
            done.Eyebrow = "Done";
            card.ShowCard(done);
            Assert.IsTrue(card.ClassListContains("tutorial-card--done"));
            Assert.IsFalse(card.ClassListContains("tutorial-card--complete"));
            Assert.AreEqual("DONE", LabelOf(card, "tutorial-card-eyebrow").text);

            var complete = Model("Tutorial complete");
            complete.State = TutorialCardState.Complete;
            complete.Picture = TutorialPicture.Check;
            card.ShowCard(complete);
            Assert.IsFalse(card.ClassListContains("tutorial-card--done"));
            Assert.IsTrue(card.ClassListContains("tutorial-card--complete"));

            card.ShowCard(Model());
            Assert.IsFalse(card.ClassListContains("tutorial-card--complete"));
        }

        [Test]
        public void ADoneCardShowsItsKeysHeldDownAndStill()
        {
            var card = Card();
            var m = Model("Crouch");
            m.State = TutorialCardState.Done;
            m.Message = "Press [C] to crouch";
            card.ShowCard(m);

            var key = Keys(card).Single();
            Assert.IsTrue(key.ClassListContains("tutorial-key--held"));
            Assert.AreEqual(1f, key.Press);
            card.Tick(5f);
            Assert.AreEqual(1f, key.Press, "a held key ignores the loop");
        }

        [Test]
        public void HidingTheCardHidesItAgain()
        {
            var card = Card();
            card.ShowCard(Model());
            card.HideCard();
            Assert.IsFalse(card.IsShown);
            Assert.AreEqual(DisplayStyle.None, card.style.display.value);
        }

        [Test]
        public void ANullModelHidesTheCard()
        {
            var card = Card();
            card.ShowCard(Model());
            card.ShowCard(null);
            Assert.IsFalse(card.IsShown);
        }

        // ---- Bars ----

        [Test]
        public void AnAmountShowsTheBarItsLabelAndItsText()
        {
            var card = Card();
            var m = Model("Move");
            m.HasAmount = true;
            m.AmountLabel = "Distance";
            m.AmountText = "6.0 / 10 m";
            m.AmountFill01 = 0.6f;
            card.ShowCard(m);

            Assert.AreEqual(DisplayStyle.Flex, card.Q("tutorial-card-bar").style.display.value);
            Assert.AreEqual(DisplayStyle.Flex, card.Q("tutorial-card-amount").style.display.value);
            Assert.AreEqual("Distance", LabelOf(card, "tutorial-card-amount-label").text);
            Assert.AreEqual("6.0 / 10 m", LabelOf(card, "tutorial-card-amount-text").text);
            var fill = card.Q("tutorial-card-fill");
            Assert.AreEqual(LengthUnit.Percent, fill.style.width.value.unit);
            Assert.AreEqual(60f, fill.style.width.value.value, 0.001f);
            Assert.IsFalse(fill.ClassListContains("tutorial-card__fill--time"));
        }

        [Test]
        public void ATimerShowsALavenderBarWithoutTheAmountRow()
        {
            var card = Card();
            var m = Model("Training dummy");
            m.Counter = "Intro";
            m.HasTimer = true;
            m.TimerFill01 = 0.25f;
            card.ShowCard(m);

            Assert.AreEqual(DisplayStyle.Flex, card.Q("tutorial-card-bar").style.display.value);
            Assert.AreEqual(DisplayStyle.None, card.Q("tutorial-card-amount").style.display.value);
            var fill = card.Q("tutorial-card-fill");
            Assert.IsTrue(fill.ClassListContains("tutorial-card__fill--time"));
            Assert.AreEqual(25f, fill.style.width.value.value, 0.001f);
        }

        [Test]
        public void WithoutAmountOrTimerTheBarIsHidden()
        {
            var card = Card();
            card.ShowCard(Model());
            Assert.AreEqual(DisplayStyle.None, card.Q("tutorial-card-bar").style.display.value);
        }

        [Test]
        public void TheFillIsClamped()
        {
            var card = Card();
            var m = Model();
            m.HasAmount = true;
            m.AmountFill01 = 3f;
            card.ShowCard(m);
            Assert.AreEqual(100f, card.Q("tutorial-card-fill").style.width.value.value, 0.001f);
            m.AmountFill01 = float.NaN;
            card.ShowCard(m);
            Assert.AreEqual(0f, card.Q("tutorial-card-fill").style.width.value.value, 0.001f);
        }

        // ---- Rebuilds ----

        [Test]
        public void ShowingEqualContentAgainKeepsTheChildren()
        {
            var card = Card();
            card.ShowCard(SpellModel());
            var rebuilds = card.RebuildCount;
            var row = card.Q("tutorial-card-objectives").Children().First();
            var message = card.Q("tutorial-card-message").Children().ToList();

            card.ShowCard(SpellModel());
            card.ShowCard(SpellModel());

            Assert.AreEqual(rebuilds, card.RebuildCount);
            Assert.AreSame(row, card.Q("tutorial-card-objectives").Children().First());
            CollectionAssert.AreEqual(message, card.Q("tutorial-card-message").Children().ToList());
        }

        [Test]
        public void ChangedContentRebuilds()
        {
            var card = Card();
            card.ShowCard(Model());
            var rebuilds = card.RebuildCount;
            card.ShowCard(Model("Heal"));
            Assert.AreEqual(rebuilds + 1, card.RebuildCount);
            Assert.AreEqual("Heal", LabelOf(card, "tutorial-card-title").text);
        }

        [Test]
        public void BarProgressUpdatesInPlaceWithoutARebuild()
        {
            var card = Card();
            var m = Model("Move");
            m.HasAmount = true;
            m.AmountLabel = "Distance";
            m.AmountText = "1.0 / 10 m";
            m.AmountFill01 = 0.1f;
            card.ShowCard(m);
            var rebuilds = card.RebuildCount;

            var next = Model("Move");
            next.HasAmount = true;
            next.AmountLabel = "Distance";
            next.AmountText = "4.0 / 10 m";
            next.AmountFill01 = 0.4f;
            card.ShowCard(next);

            Assert.AreEqual(rebuilds, card.RebuildCount);
            Assert.AreEqual(40f, card.Q("tutorial-card-fill").style.width.value.value, 0.001f);
            Assert.AreEqual("4.0 / 10 m", LabelOf(card, "tutorial-card-amount-text").text);
        }

        // ---- Picture well ----

        [Test]
        public void WithoutAPictureTheWellIsHidden()
        {
            var card = Card();
            card.ShowCard(Model());
            Assert.AreEqual(DisplayStyle.None, card.Q("tutorial-card-well").style.display.value);
        }

        [Test]
        public void TheWasdPictureIsAClusterOfFourStaggeredKeys()
        {
            var card = Card();
            var m = Model("Move");
            m.Picture = TutorialPicture.WasdKeys;
            card.ShowCard(m);

            var well = card.Q("tutorial-card-well");
            Assert.AreEqual(DisplayStyle.Flex, well.style.display.value);
            var keys = Keys(well);
            CollectionAssert.AreEqual(new[] { "W", "A", "S", "D" }, keys.Select(k => k.Caption).ToArray());
            CollectionAssert.AreEqual(new[] { 0f, 0.6f, 1.2f, 1.8f }, keys.Select(k => k.Delay).ToArray());
            Assert.IsTrue(keys.All(k => k.Period == TutorialCardMotion.KeyPeriod));
        }

        [Test]
        public void TheSpacePictureIsOneWideKey()
        {
            var card = Card();
            var m = Model();
            m.Picture = TutorialPicture.SpaceKey;
            card.ShowCard(m);
            var key = Keys(card.Q("tutorial-card-well")).Single();
            Assert.AreEqual("Space", key.Caption);
            Assert.IsTrue(key.ClassListContains("tutorial-key--space"));
        }

        [TestCase(TutorialPicture.HealthPotion, "tutorial-card__sprite--potion")]
        [TestCase(TutorialPicture.ShieldRefill, "tutorial-card__sprite--shield")]
        public void APickupPictureIsABobbingSprite(TutorialPicture picture, string cls)
        {
            var card = Card();
            var m = Model();
            m.Picture = picture;
            card.ShowCard(m);
            var sprite = card.Q("tutorial-card-well").Q(className: cls);
            Assert.IsNotNull(sprite);

            card.Tick(0.9f);
            Assert.AreEqual(-6f, sprite.style.translate.value.y.value, 0.01f);
            card.Tick(1.8f);
            Assert.AreEqual(0f, sprite.style.translate.value.y.value, 0.01f);
        }

        [TestCase(TutorialPicture.Dummy, 16)]
        [TestCase(TutorialPicture.Check, 11)]
        public void ThePixelArtPicturesDrawTheirShapeOnTheirGrid(TutorialPicture picture, int grid)
        {
            var card = Card();
            var m = Model();
            m.Picture = picture;
            card.ShowCard(m);
            var art = card.Q("tutorial-card-well").Q<TutorialPixelArtElement>();
            Assert.IsNotNull(art);
            Assert.AreEqual(grid, art.Grid);
            Assert.IsNotEmpty(art.Rects);
        }

        // ---- Animation ----

        [Test]
        public void TickingPressesTheKeysOnTheirOwnDelays()
        {
            var card = Card();
            var m = Model("Move");
            m.Picture = TutorialPicture.WasdKeys;
            card.ShowCard(m);
            var keys = Keys(card);

            card.Tick(0.3f);
            Assert.AreEqual(1f, keys[0].Press, 0.001f, "W is down");
            Assert.AreEqual(0f, keys[1].Press, 0.001f, "A waits for 0.6 s");
            Assert.AreEqual(5f, keys[0].Body.style.translate.value.y.value, 0.01f, "the cap moves 5 px");

            card.Tick(0.9f);
            Assert.AreEqual(0f, keys[0].Press, 0.001f);
            Assert.AreEqual(1f, keys[1].Press, 0.001f);
        }

        [Test]
        public void AnInlineKeyLoopsEvery1600MillisecondsAndPressesThreePixels()
        {
            var card = Card();
            var m = Model("Crouch");
            m.Message = "Press [C] to crouch";
            card.ShowCard(m);
            var key = Keys(card).Single();
            Assert.AreEqual(TutorialCardMotion.InlineKeyPeriod, key.Period);
            card.Tick(0.2f);
            Assert.AreEqual(1f, key.Press, 0.001f);
            Assert.AreEqual(3f, key.Body.style.translate.value.y.value, 0.01f);
            card.Tick(1.6f + 0.2f);
            Assert.AreEqual(1f, key.Press, 0.001f);
        }

        [Test]
        public void ClickAndHoldFlashTheirButton()
        {
            var card = Card();
            var m = Model("Spell");
            m.Message = "Click {LMB} then hold {LMB-hold} then {RMB}";
            card.ShowCard(m);
            var mice = card.Query<TutorialMouseElement>().ToList();
            Assert.AreEqual(3, mice.Count);

            card.Tick(0.3f);
            Assert.AreEqual(1f, mice[0].Flash, 0.001f);
            Assert.AreEqual(1f, mice[1].Flash, 0.001f);
            card.Tick(1.0f);
            Assert.AreEqual(0f, mice[0].Flash, 0.001f, "a click is a short flash");
            Assert.AreEqual(1f, mice[1].Flash, 0.001f, "a hold stays lit until 62%");
            Assert.AreEqual(TutorialMouseButton.Right, mice[2].Button);
        }

        [Test]
        public void TheSchedulerReadsTheCardClock()
        {
            var card = Card();
            var now = 0.2f;
            card.Clock = () => now;
            var m = Model("Crouch");
            m.Message = "Press [C]";
            card.ShowCard(m);
            card.Tick();
            Assert.AreEqual(1f, Keys(card).Single().Press, 0.001f);
            now = 1.0f;
            card.Tick();
            Assert.AreEqual(0f, Keys(card).Single().Press, 0.001f);
        }

        [Test]
        public void AKeyInAnObjectiveKeepsTheDefaultPeriod()
        {
            var card = Card();
            var m = SpellModel();
            m.Objectives = new[] { new TutorialObjectiveModel { Text = "Press [E] to swap" } };
            card.ShowCard(m);
            Assert.AreEqual(TutorialCardMotion.KeyPeriod, Keys(card).Single().Period);
        }
    }
}
