using HexFall.Net;
using NUnit.Framework;

namespace HexFall.UI.Tests
{
    public class ClientTransportPlanTests
    {
        [Test]
        public void A_plain_ticket_stays_on_an_unencrypted_root_path()
        {
            var plan = ClientTransportPlan.For(new MatchTicket("192.168.1.20", 7777));
            Assert.AreEqual("192.168.1.20", plan.Address);
            Assert.AreEqual(7777, plan.Port);
            Assert.AreEqual("/", plan.WebSocketPath);
            Assert.IsFalse(plan.UseEncryption);
            Assert.IsNull(plan.ServerCommonName);
        }

        [Test]
        public void A_secure_ticket_encrypts_and_checks_the_certificate_of_its_host()
        {
            var plan = ClientTransportPlan.For(new MatchTicket("d123.cloudfront.net", 443, true, "/match"));
            Assert.AreEqual("d123.cloudfront.net", plan.Address);
            Assert.AreEqual(443, plan.Port);
            Assert.AreEqual("/match", plan.WebSocketPath);
            Assert.IsTrue(plan.UseEncryption);
            Assert.AreEqual("d123.cloudfront.net", plan.ServerCommonName);
        }

        [Test]
        public void The_path_of_a_plain_ticket_is_carried_too()
        {
            var plan = ClientTransportPlan.For(new MatchTicket("10.0.0.5", 80, false, "/match"));
            Assert.AreEqual("/match", plan.WebSocketPath);
            Assert.IsFalse(plan.UseEncryption);
        }

        [Test]
        public void A_ticket_with_an_invalid_path_falls_back_to_the_root()
        {
            var ticket = new MatchTicket("10.0.0.5", 80, true, "match");
            Assert.AreEqual("/", ticket.Path);
            Assert.AreEqual("/", ClientTransportPlan.For(ticket).WebSocketPath);
        }
    }
}
