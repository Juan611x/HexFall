using System;

namespace HexFall.UI
{
    public enum SoundChannel { Music, Effects, Ambience }

    public readonly struct SoundSettingsState
    {
        public SoundSettingsState(bool masterMuted, int musicLevel, bool musicMuted, int effectsLevel, bool effectsMuted,
            int masterLevel = SoundSettings.MaxLevel, int ambienceLevel = SoundSettings.MaxLevel, bool ambienceMuted = false)
        {
            MasterMuted = masterMuted;
            MusicLevel = musicLevel;
            MusicMuted = musicMuted;
            EffectsLevel = effectsLevel;
            EffectsMuted = effectsMuted;
            MasterLevel = masterLevel;
            AmbienceLevel = ambienceLevel;
            AmbienceMuted = ambienceMuted;
        }

        public static SoundSettingsState Default =>
            new SoundSettingsState(false, SoundSettings.MaxLevel, false, SoundSettings.MaxLevel, false);

        public bool MasterMuted { get; }
        public int MusicLevel { get; }
        public bool MusicMuted { get; }
        public int EffectsLevel { get; }
        public bool EffectsMuted { get; }
        public int MasterLevel { get; }
        public int AmbienceLevel { get; }
        public bool AmbienceMuted { get; }
    }

    // Levels are multipliers on the current mix, so the defaults (100%, unmuted) sound exactly like before.
    public sealed class SoundSettings
    {
        public const int MaxLevel = 100;
        public const int LevelStep = 5;

        private static readonly int ChannelCount = Enum.GetValues(typeof(SoundChannel)).Length;

        private readonly int[] _levels = new int[ChannelCount];
        private readonly bool[] _muted = new bool[ChannelCount];

        public SoundSettings() : this(SoundSettingsState.Default)
        {
        }

        public SoundSettings(SoundSettingsState state)
        {
            Apply(state);
        }

        public event Action Changed;

        public bool MasterMuted { get; private set; }

        public int MasterLevel { get; private set; }

        public float MusicMultiplier => Multiplier(SoundChannel.Music);

        public float EffectsMultiplier => Multiplier(SoundChannel.Effects);

        public float AmbienceMultiplier => Multiplier(SoundChannel.Ambience);

        public bool IsSilent => MusicMultiplier <= 0f && EffectsMultiplier <= 0f && AmbienceMultiplier <= 0f;

        public int GetLevel(SoundChannel channel) => _levels[(int)channel];

        public bool IsChannelMuted(SoundChannel channel) => _muted[(int)channel];

        public bool IsChannelEffectivelyMuted(SoundChannel channel) => MasterMuted || _muted[(int)channel];

        public float Multiplier(SoundChannel channel) =>
            IsChannelEffectivelyMuted(channel)
                ? 0f
                : MasterLevel / (float)MaxLevel * (_levels[(int)channel] / (float)MaxLevel);

        public void SetMasterLevel(int level)
        {
            var normalized = Normalize(level);
            if (MasterLevel == normalized && !MasterMuted)
            {
                return;
            }

            MasterLevel = normalized;
            MasterMuted = false;
            Changed?.Invoke();
        }

        public void SetLevel(SoundChannel channel, int level)
        {
            var index = (int)channel;
            var normalized = Normalize(level);
            if (_levels[index] == normalized && !_muted[index])
            {
                return;
            }

            _levels[index] = normalized;
            _muted[index] = false;
            Changed?.Invoke();
        }

        public void SetChannelMuted(SoundChannel channel, bool muted)
        {
            var index = (int)channel;
            if (_muted[index] == muted)
            {
                return;
            }

            _muted[index] = muted;
            Changed?.Invoke();
        }

        public void ToggleChannelMuted(SoundChannel channel) => SetChannelMuted(channel, !_muted[(int)channel]);

        public void SetMasterMuted(bool muted)
        {
            if (MasterMuted == muted)
            {
                return;
            }

            MasterMuted = muted;
            Changed?.Invoke();
        }

        public void ToggleMasterMuted() => SetMasterMuted(!MasterMuted);

        public void ResetToDefaults()
        {
            if (IsDefault())
            {
                return;
            }

            Apply(SoundSettingsState.Default);
            Changed?.Invoke();
        }

        public SoundSettingsState ToState() => new SoundSettingsState(
            MasterMuted,
            _levels[(int)SoundChannel.Music],
            _muted[(int)SoundChannel.Music],
            _levels[(int)SoundChannel.Effects],
            _muted[(int)SoundChannel.Effects],
            MasterLevel,
            _levels[(int)SoundChannel.Ambience],
            _muted[(int)SoundChannel.Ambience]);

        private void Apply(SoundSettingsState state)
        {
            MasterMuted = state.MasterMuted;
            MasterLevel = Normalize(state.MasterLevel);
            Set(SoundChannel.Music, state.MusicLevel, state.MusicMuted);
            Set(SoundChannel.Effects, state.EffectsLevel, state.EffectsMuted);
            Set(SoundChannel.Ambience, state.AmbienceLevel, state.AmbienceMuted);
        }

        private void Set(SoundChannel channel, int level, bool muted)
        {
            _levels[(int)channel] = Normalize(level);
            _muted[(int)channel] = muted;
        }

        private bool IsDefault()
        {
            if (MasterMuted || MasterLevel != MaxLevel)
            {
                return false;
            }

            for (var i = 0; i < ChannelCount; i++)
            {
                if (_muted[i] || _levels[i] != MaxLevel)
                {
                    return false;
                }
            }

            return true;
        }

        private static int Normalize(int level)
        {
            var clamped = Math.Max(0, Math.Min(MaxLevel, level));
            return (int)Math.Round(clamped / (double)LevelStep, MidpointRounding.AwayFromZero) * LevelStep;
        }
    }
}
