namespace HexFall.UI
{
    // Notices a pointer lock the game still wants being taken away (Esc in a browser).
    public sealed class PointerLockWatcher
    {
        // A browser can report the lock and refuse it a moment later (a re-lock right after Esc), and that refusal
        // is not a loss: only a lock held this long counts.
        public const float ArmSeconds = 0.5f;

        private float _heldSeconds;

        // True once, when a lock that was really held is gone while still wanted.
        public bool Tick(bool wanted, bool locked, float deltaSeconds)
        {
            if (wanted && locked)
            {
                _heldSeconds += deltaSeconds;
                return false;
            }

            var lost = wanted && _heldSeconds >= ArmSeconds;
            _heldSeconds = 0f;
            return lost;
        }
    }
}
