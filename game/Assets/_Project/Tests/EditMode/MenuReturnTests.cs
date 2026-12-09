using NUnit.Framework;

namespace HexFall.UI.Tests
{
    public class MenuReturnTests
    {
        [SetUp]
        public void SetUp() => MenuReturn.Clear();

        [TearDown]
        public void TearDown() => MenuReturn.Clear();

        [Test]
        public void NothingWaitsByDefault()
        {
            Assert.IsFalse(MenuReturn.TryTake(out var session, out var notice));
            Assert.IsNull(session);
            Assert.IsNull(notice);
        }

        [Test]
        public void TheSessionAndNoticeAreHandedOver()
        {
            var player = new PlayerSession("Ash_Mage", true);
            MenuReturn.Set(player, "Disconnected from the match server.");
            Assert.IsTrue(MenuReturn.TryTake(out var session, out var notice));
            Assert.AreSame(player, session);
            Assert.AreEqual("Disconnected from the match server.", notice);
        }

        [Test]
        public void TheyAreConsumedOnce()
        {
            MenuReturn.Set(new PlayerSession("Ash_Mage", true), "x");
            MenuReturn.TryTake(out _, out _);
            Assert.IsFalse(MenuReturn.TryTake(out _, out _));
        }

        [Test]
        public void ClearForgetsAPendingReturn()
        {
            MenuReturn.Set(new PlayerSession("Ash_Mage", true), "x");
            MenuReturn.Clear();
            Assert.IsFalse(MenuReturn.TryTake(out _, out _));
        }

        [Test]
        public void ASetWithoutASessionIsNotAReturn()
        {
            MenuReturn.Set(null, "x");
            Assert.IsFalse(MenuReturn.TryTake(out _, out _));
        }
    }
}
