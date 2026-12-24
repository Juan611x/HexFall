using System;

namespace HexFall.UI
{
    // Where the menu was opened from: it decides the banner, the main button and the way back to the lobby.
    public enum OptionsContext { Lobby, Match, Tutorial }

    public enum OptionsTab { Sound, Controls, Display }

    public readonly struct SoundChannelState
    {
        public SoundChannelState(int level, bool muted, bool dimmed, string valueText)
        {
            Level = level;
            Muted = muted;
            Dimmed = dimmed;
            ValueText = valueText;
        }

        public int Level { get; }
        public bool Muted { get; }
        public bool Dimmed { get; }
        public string ValueText { get; }
    }

    public sealed class OptionsMenuState
    {
        public bool IsOpen;
        public OptionsTab Tab;
        // Null when the game is not running behind the menu.
        public string Banner;
        public string MainLabel;
        public bool CanLeave;
        public bool ConfirmOpen;
        public string ConfirmTitle;
        public string ConfirmText;
        public SoundChannelState Master;
        public SoundChannelState Music;
        public SoundChannelState Effects;
        public SoundChannelState Ambience;
        public float Sensitivity;
        public string SensitivityText;
        public bool InvertY;
        public bool Fullscreen;
        public int FieldOfView;
        public string FieldOfViewText;
        public bool ShowFps;
    }

    public interface IOptionsMenuView
    {
        event Action<OptionsTab> TabSelected;
        event Action ResumeRequested;
        event Action ResetRequested;
        event Action LeaveAsked;
        event Action LeaveCancelled;
        event Action LeaveConfirmed;
        event Action BackRequested;
        event Action MasterMuteToggled;
        event Action<int> MasterLevelChanged;
        event Action<SoundChannel> ChannelMuteToggled;
        event Action<SoundChannel, int> ChannelLevelChanged;
        event Action<float> SensitivityChanged;
        event Action InvertYToggled;
        event Action FullscreenToggled;
        event Action<int> FieldOfViewChanged;
        event Action ShowFpsToggled;

        void Render(OptionsMenuState state);
        void Tick(float deltaSeconds);
    }
}
