namespace HexFall.UI
{
    // Averages the frame rate over short windows, so the number can be read.
    public sealed class FpsMeter
    {
        public const float WindowSeconds = 0.25f;

        private int _frames;
        private float _seconds;

        public int Fps { get; private set; }

        // True when a window was completed and Fps holds its average.
        public bool Sample(float deltaSeconds)
        {
            if (deltaSeconds <= 0f) return false;
            _frames++;
            _seconds += deltaSeconds;
            if (_seconds < WindowSeconds) return false;

            Fps = (int)(_frames / _seconds + 0.5f);
            _frames = 0;
            _seconds = 0f;
            return true;
        }
    }
}
