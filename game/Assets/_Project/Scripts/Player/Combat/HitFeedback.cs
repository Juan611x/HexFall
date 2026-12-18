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
        private HitShell _shieldShell;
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

        // A hit the shield blocked or parried: the shell plays on the shield at the impact point (the shield's own
        // HitShell, on the MagicShield object), not on the body. Does nothing when the wizard has no shield shell.
        public void ShowShield(HitInfo hit)
        {
            if (_shieldShell == null) _shieldShell = FindShieldShell();
            if (_shieldShell != null) _shieldShell.Play(hit);
        }

        private HitShell FindShieldShell()
        {
            foreach (var shell in GetComponentsInChildren<HitShell>(true))
                if (shell.Target == HitShell.ShellTarget.Shield) return shell;
            return null;
        }
    }
}
