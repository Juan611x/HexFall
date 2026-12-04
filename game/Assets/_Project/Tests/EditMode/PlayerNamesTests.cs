using System.Collections.Generic;
using HexFall.Net;
using NUnit.Framework;

namespace HexFall.UI.Tests
{
    public class PlayerNamesTests
    {
        private static readonly string[] None = new string[0];

        [Test]
        public void The_default_name_is_wizard_and_the_client_number_counted_from_one()
        {
            Assert.AreEqual("Wizard 1", PlayerNames.DefaultFor(0ul));
            Assert.AreEqual("Wizard 3", PlayerNames.DefaultFor(2ul));
        }

        [Test]
        public void A_valid_name_is_kept()
        {
            Assert.AreEqual("Merlin_7", PlayerNames.Resolve("Merlin_7", 4ul, None));
        }

        [Test]
        public void A_name_is_trimmed_before_it_is_checked()
        {
            Assert.AreEqual("Merlin", PlayerNames.Resolve("  Merlin  ", 4ul, None));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("ab")]
        [TestCase("a name with spaces")]
        [TestCase("Way_too_long_for_a_wizard")]
        [TestCase("Bad<name>")]
        [TestCase("Ünïcode")]
        public void An_invalid_name_falls_back_to_the_default(string requested)
        {
            Assert.AreEqual("Wizard 5", PlayerNames.Resolve(requested, 4ul, None));
        }

        [Test]
        public void A_taken_name_gets_a_number()
        {
            var taken = new List<string> { "Merlin" };

            Assert.AreEqual("Merlin2", PlayerNames.Resolve("Merlin", 1ul, taken));
        }

        [Test]
        public void The_number_keeps_counting_until_the_name_is_free_ignoring_case()
        {
            var taken = new List<string> { "Merlin", "merlin2", "MERLIN3" };

            Assert.AreEqual("Merlin4", PlayerNames.Resolve("Merlin", 1ul, taken));
        }

        [Test]
        public void A_long_name_is_cut_so_the_number_still_fits()
        {
            var longName = "ABCDEFGHIJKLMNOP"; // 16 characters, the most a wizard name can have
            var taken = new List<string> { longName };

            var result = PlayerNames.Resolve(longName, 1ul, taken);

            Assert.AreEqual("ABCDEFGHIJKLMNO2", result);
            Assert.LessOrEqual(result.Length, 16);
        }

        [Test]
        public void A_default_name_that_is_taken_is_numbered_with_a_space()
        {
            var taken = new List<string> { "Wizard 1" };

            Assert.AreEqual("Wizard 1 2", PlayerNames.Resolve("", 0ul, taken));
        }

        [Test]
        public void Showing_a_name_that_has_not_arrived_yet_uses_the_default()
        {
            Assert.AreEqual("Wizard 2", PlayerNames.Display("", 1ul));
            Assert.AreEqual("Wizard 2", PlayerNames.Display(null, 1ul));
            Assert.AreEqual("Merlin", PlayerNames.Display("Merlin", 1ul));
        }

        [Test]
        public void The_local_name_comes_from_the_source_and_is_empty_without_one()
        {
            var saved = LocalPlayerName.Source;
            try
            {
                LocalPlayerName.Source = null;
                Assert.AreEqual(string.Empty, LocalPlayerName.Current);

                LocalPlayerName.Source = () => "Merlin";
                Assert.AreEqual("Merlin", LocalPlayerName.Current);

                LocalPlayerName.Source = () => throw new System.InvalidOperationException("no session");
                Assert.AreEqual(string.Empty, LocalPlayerName.Current, "a failing source never blocks the join");
            }
            finally { LocalPlayerName.Source = saved; }
        }
    }
}
