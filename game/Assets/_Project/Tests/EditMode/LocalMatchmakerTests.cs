using NUnit.Framework;

namespace HexFall.UI.Tests
{
    public class LocalMatchmakerTests
    {
        private static readonly PlayerSession Player = new PlayerSession("Ash_Mage", false);

        [Test]
        public void AnswersWithTheConfiguredServer()
        {
            var matchmaker = new LocalMatchmaker("192.168.1.20", 9000);
            MatchResult result = default;
            var calls = 0;
            matchmaker.FindMatch(Player, r => { result = r; calls++; });
            Assert.AreEqual(1, calls);
            Assert.IsTrue(result.Success);
            Assert.AreEqual("192.168.1.20", result.Ticket.Address);
            Assert.AreEqual(9000, result.Ticket.Port);
        }

        [Test]
        public void CancelBeforeASearchDoesNotBlockTheNextOne()
        {
            var matchmaker = new LocalMatchmaker("127.0.0.1", 7777);
            matchmaker.Cancel();
            var calls = 0;
            matchmaker.FindMatch(Player, r => calls++);
            Assert.AreEqual(1, calls);
        }

        [Test]
        public void CancelFromInsideTheCallbackIsHarmless()
        {
            var matchmaker = new LocalMatchmaker("127.0.0.1", 7777);
            var calls = 0;
            matchmaker.FindMatch(Player, r => { calls++; matchmaker.Cancel(); });
            Assert.AreEqual(1, calls);
        }

        [Test]
        public void NoMatchLauncherReportsThatOnlinePlayIsUnavailable()
        {
            string error = null;
            new NoMatchLauncher().Launch(new MatchTicket("127.0.0.1", 7777), Player, e => error = e);
            Assert.AreEqual(NoMatchLauncher.Message, error);
        }
    }
}
