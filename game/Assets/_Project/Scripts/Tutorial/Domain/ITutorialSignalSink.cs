namespace HexFall.Tutorial
{
    // What gameplay translators depend on, instead of the sequence itself.
    public interface ITutorialSignalSink
    {
        void Raise(TutorialSignal signal);
    }
}
