using UnityEngine.UIElements;

namespace HexFall.UI
{
    // The frame rate in a corner of the screen. Whoever shows it samples it once per frame.
    [UxmlElement]
    public partial class FpsCounterElement : Label
    {
        private readonly FpsMeter _meter = new FpsMeter();
        private int _shown;

        // The text is rebuilt only when the average changes, so a steady frame rate allocates nothing.
        public void Tick(float deltaSeconds)
        {
            if (!_meter.Sample(deltaSeconds) || _meter.Fps == _shown) return;
            _shown = _meter.Fps;
            text = _shown + " FPS";
        }
    }
}
