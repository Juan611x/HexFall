using HexFall.Net;
using NUnit.Framework;

namespace HexFall.UI.Tests
{
    public class ServerLaunchOptionsTests
    {
        private static ServerLaunchOptions Parse(bool dedicated, params string[] args) =>
            ServerLaunchOptions.Parse(args, dedicated);

        [Test]
        public void A_plain_launch_is_not_a_server()
        {
            Assert.IsFalse(Parse(false, "HexFall.exe").IsServer);
        }

        [Test]
        public void The_server_flag_makes_a_server()
        {
            Assert.IsTrue(Parse(false, "HexFall.exe", "-server").IsServer);
        }

        [Test]
        public void A_dedicated_process_is_a_server_without_the_flag()
        {
            Assert.IsTrue(Parse(true, "HexFall.exe").IsServer);
        }

        [Test]
        public void Defaults_to_all_interfaces_on_7777_without_warnings()
        {
            var options = Parse(false, "-server");
            Assert.AreEqual(7777, options.Port);
            Assert.AreEqual("0.0.0.0", options.ListenAddress);
            Assert.IsEmpty(options.Warnings);
        }

        [Test]
        public void The_websocket_path_defaults_to_the_root()
        {
            Assert.AreEqual("/", Parse(false, "-server").WebSocketPath);
        }

        [Test]
        public void Reads_the_websocket_path()
        {
            var options = Parse(false, "-server", "-wsPath", "/match");
            Assert.AreEqual("/match", options.WebSocketPath);
            Assert.IsEmpty(options.Warnings);
        }

        [Test]
        public void The_websocket_flag_is_case_insensitive()
        {
            Assert.AreEqual("/match", Parse(false, "-server", "-WSPATH", "/match").WebSocketPath);
        }

        [TestCase("match")]
        [TestCase("/a b")]
        [TestCase("/a?x=1")]
        public void An_invalid_websocket_path_keeps_the_root_and_warns(string value)
        {
            var options = Parse(false, "-server", "-wsPath", value);
            Assert.AreEqual("/", options.WebSocketPath);
            Assert.AreEqual(1, options.Warnings.Count);
            StringAssert.Contains("-wsPath", options.Warnings[0]);
        }

        [Test]
        public void A_websocket_flag_without_a_value_keeps_the_root_and_warns()
        {
            var options = Parse(false, "-server", "-wsPath");
            Assert.AreEqual("/", options.WebSocketPath);
            Assert.AreEqual(1, options.Warnings.Count);
        }

        [Test]
        public void Reads_the_port()
        {
            var options = Parse(false, "-server", "-port", "9000");
            Assert.AreEqual(9000, options.Port);
            Assert.IsEmpty(options.Warnings);
        }

        [TestCase("1", 1)]
        [TestCase("65535", 65535)]
        public void Accepts_the_ends_of_the_port_range(string value, int expected)
        {
            Assert.AreEqual(expected, Parse(false, "-server", "-port", value).Port);
        }

        [TestCase("0")]
        [TestCase("65536")]
        [TestCase("-5")]
        [TestCase("abc")]
        [TestCase("80.5")]
        public void An_invalid_port_falls_back_to_the_default_and_warns(string value)
        {
            var options = Parse(false, "-server", "-port", value);
            Assert.AreEqual(7777, options.Port);
            Assert.AreEqual(1, options.Warnings.Count);
            StringAssert.Contains(value, options.Warnings[0]);
            StringAssert.Contains("-port", options.Warnings[0]);
        }

        [Test]
        public void A_port_flag_without_a_value_falls_back_and_warns()
        {
            var options = Parse(false, "-server", "-port");
            Assert.AreEqual(7777, options.Port);
            Assert.AreEqual(1, options.Warnings.Count);
        }

        [Test]
        public void A_port_flag_followed_by_another_flag_does_not_swallow_it()
        {
            var options = Parse(false, "-port", "-server");
            Assert.AreEqual(7777, options.Port);
            Assert.IsTrue(options.IsServer);
            Assert.AreEqual(1, options.Warnings.Count);
        }

        [Test]
        public void Reads_the_listen_address()
        {
            var options = Parse(false, "-server", "-listen", "192.168.1.20");
            Assert.AreEqual("192.168.1.20", options.ListenAddress);
            Assert.IsEmpty(options.Warnings);
        }

        [TestCase("::1")]
        [TestCase("fe80::1")]
        [TestCase("2001:db8::8a2e:370:7334")]
        public void An_ipv6_literal_is_accepted(string value)
        {
            var options = Parse(false, "-server", "-listen", value);
            Assert.AreEqual(value, options.ListenAddress);
            Assert.IsEmpty(options.Warnings);
        }

        [TestCase("localhost")]
        [TestCase("not an ip")]
        [TestCase("999.1.1.1")]
        [TestCase("10.1")]
        [TestCase("1.2.3")]
        [TestCase("127.1")]
        [TestCase("1.2.3.4.5")]
        [TestCase("1.2.3.")]
        public void A_listen_address_that_is_not_an_ip_falls_back_and_warns(string value)
        {
            var options = Parse(false, "-server", "-listen", value);
            Assert.AreEqual("0.0.0.0", options.ListenAddress);
            Assert.AreEqual(1, options.Warnings.Count);
            StringAssert.Contains("-listen", options.Warnings[0]);
        }

        [Test]
        public void Flags_are_matched_case_insensitively_and_unknown_ones_ignored()
        {
            var options = Parse(false, "-batchmode", "-SERVER", "-nographics", "-Port", "8123");
            Assert.IsTrue(options.IsServer);
            Assert.AreEqual(8123, options.Port);
            Assert.IsEmpty(options.Warnings);
        }

        [Test]
        public void Null_arguments_are_a_plain_launch()
        {
            var options = ServerLaunchOptions.Parse(null, false);
            Assert.IsFalse(options.IsServer);
            Assert.AreEqual(7777, options.Port);
        }
    }
}
