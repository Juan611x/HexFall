using NUnit.Framework;

namespace HexFall.UI.Tests
{
    public class MatchServerPathTests
    {
        [TestCase("/")]
        [TestCase("/match")]
        [TestCase("/match/abc-123_x.y")]
        [TestCase("  /match  ")]
        public void A_rooted_path_without_spaces_or_a_query_is_valid(string value)
        {
            Assert.IsTrue(MatchServerPath.IsValid(value));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        [TestCase("match")]
        [TestCase("/a b")]
        [TestCase("/a?x=1")]
        [TestCase("/a#top")]
        [TestCase("ws://host/match")]
        public void Anything_else_is_not_valid(string value)
        {
            Assert.IsFalse(MatchServerPath.IsValid(value));
        }

        [Test]
        public void A_valid_path_is_kept_trimmed()
        {
            Assert.AreEqual("/match", MatchServerPath.OrDefault("  /match "));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("match")]
        [TestCase("/a?x=1")]
        public void An_invalid_path_becomes_the_root(string value)
        {
            Assert.AreEqual("/", MatchServerPath.OrDefault(value));
        }
    }
}
