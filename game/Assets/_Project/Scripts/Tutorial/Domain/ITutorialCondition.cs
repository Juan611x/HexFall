namespace HexFall.Tutorial
{
    public interface ITutorialCondition
    {
        bool IsMet { get; }

        // 0..1
        float Progress { get; }

        void OnSignal(TutorialSignal signal);
        void Tick(float deltaSeconds);
        void Reset();
    }
}
