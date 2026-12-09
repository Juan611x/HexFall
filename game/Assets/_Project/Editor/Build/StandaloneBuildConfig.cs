using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;

namespace HexFall.Editor.Build
{
    /// <summary>
    /// Pure standalone build configuration: the Windows and Linux dedicated servers and the Windows player.
    /// Has no side effects, so it is unit-testable without running a build.
    /// </summary>
    public static class StandaloneBuildConfig
    {
        public const string DefaultServerOutputPath = "Builds/Server/HexFallServer.exe";
        public const string DefaultLinuxServerOutputPath = "Builds/LinuxServer/HexFallServer.x86_64";
        public const string DefaultClientOutputPath = "Builds/WindowsClient/HexFall.exe";
        public const string ServerFirstScene = "Assets/_Project/Scenes/MatchServer.unity";
        public const string ClientFirstScene = "Assets/_Project/Scenes/MainMenu.unity";

        public static string ResolveOutputPath(string[] commandLineArgs, string defaultPath)
        {
            return BuildArguments.ResolveOutputPath(commandLineArgs, defaultPath);
        }

        /// <summary>
        /// Returns the scenes with <paramref name="firstScene"/> at index 0 and the rest in their original order.
        /// Only the order of the build list changes, never the editor build settings.
        /// </summary>
        public static string[] OrderScenes(string[] scenes, string firstScene)
        {
            if (scenes == null || Array.IndexOf(scenes, firstScene) < 0)
            {
                throw new ArgumentException(
                    $"The scene '{firstScene}' must be enabled in the build settings.", nameof(scenes));
            }

            var ordered = new List<string>(scenes.Length) { firstScene };
            ordered.AddRange(scenes.Where(scene => scene != firstScene));
            return ordered.ToArray();
        }

        /// <summary>Windows dedicated server: headless, always runs as the match server (UNITY_SERVER).</summary>
        public static BuildPlayerOptions CreateServerOptions(string[] scenes, string outputPath)
        {
            return Create(scenes, outputPath, StandaloneBuildSubtarget.Server, BuildTarget.StandaloneWindows64);
        }

        public const string LinuxModuleMissingMessage =
            "The Linux Dedicated Server Build Support module is not installed for this editor. " +
            "Add it in Unity Hub (Installs > Add modules) and build again.";

        /// <summary>Linux dedicated server (for the container image): headless, always runs as the match server.</summary>
        public static BuildPlayerOptions CreateLinuxServerOptions(string[] scenes, string outputPath)
        {
            return Create(scenes, outputPath, StandaloneBuildSubtarget.Server, BuildTarget.StandaloneLinux64);
        }

        public static BuildPlayerOptions CreateClientOptions(string[] scenes, string outputPath)
        {
            return Create(scenes, outputPath, StandaloneBuildSubtarget.Player, BuildTarget.StandaloneWindows64);
        }

        private static BuildPlayerOptions Create(string[] scenes, string outputPath, StandaloneBuildSubtarget subtarget, BuildTarget target)
        {
            if (scenes == null || scenes.Length == 0)
            {
                throw new ArgumentException("At least one scene is required to build.", nameof(scenes));
            }

            return new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = outputPath,
                target = target,
                targetGroup = BuildTargetGroup.Standalone,
                subtarget = (int)subtarget,
                options = BuildOptions.None,
            };
        }
    }
}
