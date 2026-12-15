using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

namespace HexFall.UI.Tests
{
    // PlayerHud forwards the tutorial card view calls to the card element in the HUD.
    public class PlayerHudTutorialCardTests
    {
        private GameObject _hudObject;

        [TearDown]
        public void TearDown()
        {
            if (_hudObject != null) Object.DestroyImmediate(_hudObject);
        }

        private PlayerHud NewHud(TutorialCardElement card)
        {
            _hudObject = new GameObject("Hud");
            var hud = _hudObject.AddComponent<PlayerHud>();
            typeof(PlayerHud).GetField("_card", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(hud, card);
            return hud;
        }

        [Test]
        public void ShowCardDrawsTheModelOnTheCardElement()
        {
            var card = new TutorialCardElement();
            ITutorialCardView view = NewHud(card);
            view.ShowCard(new TutorialCardModel { Eyebrow = "Tutorial", Counter = "1 / 10", Title = "Move", Message = "Walk." });

            Assert.IsTrue(card.IsShown);
            Assert.AreEqual("Move", card.Q<Label>("tutorial-card-title").text);
            Assert.AreEqual("1 / 10", card.Q<Label>("tutorial-card-counter").text);
        }

        [Test]
        public void HideCardHidesTheCardElement()
        {
            var card = new TutorialCardElement();
            ITutorialCardView view = NewHud(card);
            view.ShowCard(new TutorialCardModel { Title = "Move" });
            view.HideCard();
            Assert.IsFalse(card.IsShown);
        }

        [Test]
        public void WithoutACardElementTheCallsDoNotThrow()
        {
            ITutorialCardView view = NewHud(null);
            Assert.DoesNotThrow(() => view.ShowCard(new TutorialCardModel()));
            Assert.DoesNotThrow(() => view.HideCard());
        }
    }
}
