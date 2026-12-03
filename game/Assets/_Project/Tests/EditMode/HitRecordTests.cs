using HexFall.Player;
using HexFall.Player.Server;
using NUnit.Framework;
using UnityEngine;

namespace HexFall.UI.Tests
{
    public class HitRecordTests
    {
        [Test]
        public void A_record_carries_ids_and_values_only()
        {
            var r = new HitRecord(9ul, 4ul, new SpellId(2), 18, new Vector3(1f, 2f, 3f), Vector3.up, ParryGrade.Partial);
            Assert.AreEqual(9ul, r.Attacker);
            Assert.AreEqual(4ul, r.Target);
            Assert.AreEqual(new SpellId(2), r.Spell);
            Assert.AreEqual(18, r.Damage);
            Assert.AreEqual(new Vector3(1f, 2f, 3f), r.Point);
            Assert.AreEqual(Vector3.up, r.Normal);
            Assert.AreEqual(ParryGrade.Partial, r.Result);
        }

        [Test]
        public void A_record_is_built_from_a_resolved_hit()
        {
            var outcome = new HitOutcome(ParryGrade.Perfect, 0, 18, false);
            var r = HitRecord.From(1ul, 2ul, new SpellId(1), outcome, Vector3.zero, Vector3.up);
            Assert.AreEqual(ParryGrade.Perfect, r.Result);
            Assert.AreEqual(0, r.Damage);
        }
    }
}
