using HexFall.UI;
using UnityEngine;

namespace HexFall.Player
{
    // What a struck player shows, the way the training dummy does: the hit shell on its body and a damage number at
    // the hit point, both from the damage it actually took. A hit its shield absorbed completely shows neither (the
    // shield's own pulse is the feedback). Networked wizards get it from the server's hit message on every client.
    // The body recoils from the same hit (HitRecoilDriver), when the wizard has one.
    public class HitFeedback : MonoBehaviour
    {
        private HitShell _shell;
        private HitRecoilDriver _recoil;

        public void Show(HitInfo hit, int taken)
        {
            if (taken <= 0) return;
            if (_shell == null) _shell = GetComponent<HitShell>();
            if (_shell != null) _shell.Play(hit);
            if (_recoil == null) _recoil = GetComponent<HitRecoilDriver>();
            if (_recoil != null) _recoil.Kick(hit, taken);
            DamageFeed.Report(hit.Point, taken);
        }
    }
}
