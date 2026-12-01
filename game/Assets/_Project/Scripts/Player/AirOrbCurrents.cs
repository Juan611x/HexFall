using System;
using UnityEngine;

namespace HexFall.Player
{
    // Runs the wind cords of the air orb: the shield's WindCurrents (pooled AirCurrentRing bands, WindCurrentScheduler,
    // WindCurrentArc) with the build gate held fully open, so they circle the orb for as long as it is shown and no
    // MagicShield is needed. Each frame it steps the currents by the frame time.
    //
    // Hide() keeps the cords off across later Steps until Show(). A bad serialized value (WindCurrents validates them
    // when its scheduler is built) is reported once and disables this component instead of throwing every frame.
    public class AirOrbCurrents : MonoBehaviour
    {
        [SerializeField] private WindCurrents currents;

        private bool _hidden;
        private bool _broken;

        private void Update()
        {
            if (_broken) return;
            try
            {
                Step(Time.deltaTime);
            }
            catch (Exception e)
            {
                _broken = true;
                Debug.LogError("AirOrbCurrents disabled: " + e.Message, this);
                enabled = false;
            }
        }

        // Test and prefab seam; a fixed configuration brings back a driver that a bad value disabled.
        public void Configure(WindCurrents windCurrents)
        {
            currents = windCurrents;
            _broken = false;
            enabled = true;
        }

        public void Hide()
        {
            _hidden = true;
            if (currents != null) currents.Hide();
        }

        public void Show() => _hidden = false;

        public void Step(float deltaTime)
        {
            if (currents == null) throw new InvalidOperationException("AirOrbCurrents needs a WindCurrents");
            if (_hidden) return;
            currents.Step(deltaTime, 1f);
        }
    }
}
