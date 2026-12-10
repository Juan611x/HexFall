namespace HexFall.Tutorial
{
    // Open-ended gameplay fact ("jumped", "moved" + metres). Ids are free-form so new translators never edit the core.
    public readonly struct TutorialSignal
    {
        public string Id { get; }
        public float Amount { get; }

        public TutorialSignal(string id, float amount = 1f)
        {
            Id = id;
            Amount = amount;
        }
    }
}
