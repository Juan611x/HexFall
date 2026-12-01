using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HexFall.Player;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace HexFall.UI.Tests
{
    // The wind cords of the air orb: the shield's WindCurrents (pooled AirCurrentRing bands, WindCurrentScheduler and
    // WindCurrentArc) run by AirOrbCurrents with the build gate fully open and no MagicShield. The cords hug the orb at
    // each current's height. Lessons from the band/chunk advisories: Hide persists across steps, bad serialized values
    // fail once, surplus renderers stay disabled.
    public class AirOrbCurrentsTests
    {
        private const string MaterialPath = "Assets/_Project/VFX/WindShield/Materials/M_WindCurrent.mat";

        private readonly List<Object> _made = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _made) if (o != null) Object.DestroyImmediate(o);
            _made.Clear();
        }

        private (WindCurrents currents, AirOrbCurrents driver, Renderer[] rings) New(int count = 5, int seed = 3)
        {
            var go = new GameObject("AirOrbCurrents");
            _made.Add(go);
            var rings = new Renderer[count];
            for (int i = 0; i < count; i++)
            {
                var child = GameObject.CreatePrimitive(PrimitiveType.Quad);
                child.transform.SetParent(go.transform, false);
                rings[i] = child.GetComponent<Renderer>();
                rings[i].sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            }
            var currents = go.AddComponent<WindCurrents>();
            currents.Configure(rings, new System.Random(seed));
            var driver = go.AddComponent<AirOrbCurrents>();
            driver.Configure(currents);
            return (currents, driver, rings);
        }

        private static void SetField(Object target, string name, object value)
        {
            target.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(target, value);
        }

        [Test]
        public void The_gate_is_fully_open_from_the_first_step_without_a_shield()
        {
            var (currents, driver, rings) = New();
            for (int i = 0; i < 12; i++) driver.Step(0.1f);

            Assert.AreEqual(1f, currents.BuildProgress, 1e-5f);
            Assert.IsTrue(rings.Any(r => r.enabled), "some cord is visible while the orb is held");
        }

        [Test]
        public void Cords_keep_circling_for_many_seconds()
        {
            var (_, driver, rings) = New();
            int visibleSteps = 0;
            for (int i = 0; i < 400; i++)
            {
                driver.Step(0.05f);
                if (rings.Any(r => r.enabled)) visibleSteps++;
            }
            Assert.Greater(visibleSteps, 380, "the scheduler keeps respawning currents: there is nearly always a cord");
        }

        [Test]
        public void Cords_hug_the_orb_at_their_height()
        {
            var (currents, driver, rings) = New();
            const float orb = 0.5f;
            int checkedRings = 0;
            for (int step = 0; step < 60; step++)
            {
                driver.Step(0.05f);
                for (int i = 0; i < rings.Length; i++)
                {
                    if (!rings[i].enabled) continue;
                    checkedRings++;
                    var t = rings[i].transform;
                    float h = currents.States[i].Height;
                    Assert.AreEqual(h * orb, t.localPosition.y, 1e-4f, "at the current's height on the orb");
                    float ringRadius = t.localScale.x * 0.5f; // the ring mesh is built at radius 0.5
                    float surface = Mathf.Sqrt(Mathf.Max(0f, orb * orb - t.localPosition.y * t.localPosition.y));
                    Assert.GreaterOrEqual(ringRadius, surface - 1e-4f, "outside the surface");
                    Assert.LessOrEqual(ringRadius, surface * 1.08f + 1e-4f, "hugging, not floating away");
                }
            }
            Assert.Greater(checkedRings, 20, "the check really looked at visible cords");
        }

        [Test]
        public void Hide_persists_across_steps_until_Show()
        {
            var (_, driver, rings) = New();
            for (int i = 0; i < 10; i++) driver.Step(0.1f);
            driver.Hide();
            Assert.IsTrue(rings.All(r => !r.enabled));

            for (int i = 0; i < 10; i++) driver.Step(0.1f);
            Assert.IsTrue(rings.All(r => !r.enabled), "a later Step does not undo Hide");

            driver.Show();
            for (int i = 0; i < 10; i++) driver.Step(0.1f);
            Assert.IsTrue(rings.Any(r => r.enabled), "Show brings the cords back");
        }

        [Test]
        public void Surplus_renderers_beyond_the_maximum_stay_disabled()
        {
            var (_, driver, rings) = New(10);
            foreach (var r in rings) r.enabled = true; // as a misconfigured prefab could leave them
            for (int i = 0; i < 20; i++) driver.Step(0.1f);
            for (int i = 8; i < rings.Length; i++) Assert.IsFalse(rings[i].enabled, "surplus " + i);
        }

        [Test]
        public void Bad_serialized_values_fail_once_and_disable_the_driver_instead_of_spamming()
        {
            var (currents, driver, _) = New();
            SetField(currents, "sphereRadius", float.NaN);
            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("AirOrbCurrents disabled"));

            var update = typeof(AirOrbCurrents).GetMethod("Update", BindingFlags.NonPublic | BindingFlags.Instance);
            update.Invoke(driver, null);
            update.Invoke(driver, null); // a second frame would log again if it kept running

            Assert.IsFalse(driver.enabled);
        }

        [Test]
        public void Configure_re_enables_a_driver_that_a_bad_value_disabled()
        {
            var (currents, driver, rings) = New();
            SetField(currents, "minLifetime", 0f);
            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("AirOrbCurrents disabled"));
            typeof(AirOrbCurrents).GetMethod("Update", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(driver, null);
            Assert.IsFalse(driver.enabled);

            SetField(currents, "minLifetime", 0.6f);
            currents.Configure(rings, new System.Random(1));
            driver.Configure(currents);

            Assert.IsTrue(driver.enabled);
            Assert.DoesNotThrow(() => driver.Step(0.1f));
        }

        [Test]
        public void The_shield_currents_still_validate_and_hide_as_before()
        {
            var (currents, _, rings) = New();
            currents.Step(0.2f, 1f);
            currents.Hide();
            Assert.IsTrue(rings.All(r => !r.enabled));
            SetField(currents, "sphereRadius", 0f);
            currents.Configure(rings, new System.Random(2));
            Assert.Throws<ArgumentException>(() => currents.Step(0.1f, 1f));
        }
    }
}
