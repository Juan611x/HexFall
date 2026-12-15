using UnityEngine;
using UnityEngine.UIElements;

namespace HexFall.UI
{
    public enum TutorialKeySize { Large, Space, Inline, InlineWide }

    // A keyboard cap that presses itself in a loop. The USS gradients and soft shadows of the mockup are flat colours
    // here: a hard shadow block under a body that slides down when pressed, and a lighter cap and label on the body.
    public sealed class TutorialKeyElement : VisualElement
    {
        private static readonly Color Rest = new Color32(0xec, 0xe8, 0xff, 0xff);
        private static readonly Color Lit = new Color32(0x5e, 0xea, 0xd4, 0xff);

        private readonly Label _glyph;
        private readonly float _depth;
        private bool _still;
        private float _applied = -1f;

        public TutorialKeyElement(string label, TutorialKeySize size, float period, float delay)
        {
            Caption = label ?? string.Empty;
            Period = period;
            Delay = delay;
            pickingMode = PickingMode.Ignore;
            AddToClassList("tutorial-key");
            foreach (var cls in ClassOf(size).Split(' ')) AddToClassList(cls);
            _depth = size == TutorialKeySize.Inline || size == TutorialKeySize.InlineWide ? 3f : 5f;

            Add(Part("tutorial-key__shadow", new VisualElement()));
            Body = Part("tutorial-key__body", new VisualElement());
            Body.Add(Part("tutorial-key__cap", new VisualElement()));
            _glyph = (Label)Part("tutorial-key__label", new Label(Caption));
            Body.Add(_glyph);
            Add(Body);
        }

        public string Caption { get; }

        public float Period { get; }

        public float Delay { get; }

        // 0 (up) to 1 (fully down).
        public float Press { get; private set; }

        // The part that slides down when the key is pressed.
        public VisualElement Body { get; }

        // Follows the loop at clock time t; a still or held key ignores it.
        public void Animate(float t)
        {
            if (!_still) SetPress(TutorialCardMotion.KeyPress(t, Period, Delay));
        }

        // The key stays up and never animates (a finished objective).
        public void MakeStill() => _still = true;

        // The key stays pressed down and lit (a finished step).
        public void MakeHeld()
        {
            _still = true;
            AddToClassList("tutorial-key--held");
            SetPress(1f);
        }

        private void SetPress(float press)
        {
            press = Mathf.Clamp01(press);
            Press = press;
            // Quantized so an idle frame writes no style.
            var steps = Mathf.Round(press * 100f);
            if (steps == _applied) return;
            _applied = steps;
            Body.style.translate = new Translate(0f, press * _depth);
            _glyph.style.color = Color.Lerp(Rest, Lit, press);
        }

        private static string ClassOf(TutorialKeySize size)
        {
            switch (size)
            {
                case TutorialKeySize.Space: return "tutorial-key--space";
                case TutorialKeySize.Inline: return "tutorial-key--inline";
                case TutorialKeySize.InlineWide: return "tutorial-key--inline tutorial-key--inline-wide";
                default: return "tutorial-key--large";
            }
        }

        private static VisualElement Part(string cls, VisualElement element)
        {
            foreach (var c in cls.Split(' ')) element.AddToClassList(c);
            element.pickingMode = PickingMode.Ignore;
            return element;
        }
    }
}
