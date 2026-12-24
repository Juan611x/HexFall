namespace HexFall.UI
{
    // The real screen mode. It is read every time, because a browser leaves fullscreen by itself.
    public interface IFullscreen
    {
        bool IsFullscreen { get; }
        void SetFullscreen(bool fullscreen);
    }
}
