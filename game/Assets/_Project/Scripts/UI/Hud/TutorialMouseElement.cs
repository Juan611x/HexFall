using UnityEngine;
using UnityEngine.UIElements;

namespace HexFall.UI
{
    // A mouse glyph with one button that flashes (a click) or stays lit for most of the loop (a held button).
    public sealed class TutorialMouseElement : VisualElement
    {
        private static readonly Color Rest = new Color32(0x4c, 0x44, 0x76, 0xff);
        private static readonly Color Lit = new Color32(0x44, 0xc3, 0xaf, 0xff);

        private readonly VisualElement _lit;
        private bool _still;
        private float _applied = -1f;

        public TutorialMouseElement(TutorialMouseButton button, bool hold, float delay, float period)
        {
            Button = button;
            Hold = hold;
            Delay = delay;
            Period = period;
            pickingMode = PickingMode.Ignore;
            AddToClassList("tutorial-mouse");

            Add(Part("tutorial-mouse__shadow"));
            var body = Part("tutorial-mouse__body");
            var left = Part("tutorial-mouse__left");
            var right = Part("tutorial-mouse__right");
            body.Add(left);
            body.Add(right);
            body.Add(Part("tutorial-mouse__wheel"));
            Add(body);
            _lit = button == TutorialMouseButton.Left ? left : right;
        }

        public TutorialMouseButton Button { get; }

        public bool Hold { get; }

        public float Delay { get; }

        public float Period { get; }

        // 0 (rest) to 1 (lit).
        public float Flash { get; private set; }

        public void Animate(float t)
        {
            if (_still) return;
            SetFlash(Hold ? TutorialCardMotion.MouseHold(t, Period, Delay) : TutorialCardMotion.MouseFlash(t, Period, Delay));
        }

        // The glyph rests and never animates (a finished step or objective).
        public void MakeStill() => _still = true;

        private void SetFlash(float flash)
        {
            flash = Mathf.Clamp01(flash);
            Flash = flash;
            var steps = Mathf.Round(flash * 100f);
            if (steps == _applied) return;
            _applied = steps;
            _lit.style.backgroundColor = Color.Lerp(Rest, Lit, flash);
        }

        private static VisualElement Part(string cls)
        {
            var element = new VisualElement { pickingMode = PickingMode.Ignore };
            element.AddToClassList(cls);
            return element;
        }
    }
}
