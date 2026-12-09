using System;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace HexFall.Editor.Build
{
    /// <summary>
    /// Editor glue for the Windows and Linux dedicated servers and the Windows player. Verified by running real builds.
    /// </summary>
    public static class StandaloneBuilder
    {
        /// <summary>Batch-mode entry point for the server. Exits the editor with 0 on success, 1 otherwise.</summary>
        public static void BuildServerFromCommandLine()
        {
            Exit(() => BuildServer(
                StandaloneBuildConfig.ResolveOutputPath(
                    Environment.GetCommandLineArgs(), StandaloneBuildConfig.DefaultServerOutputPath)));
        }

        /// <summary>Batch-mode entry point for the Windows player. Exits the editor with 0 on success, 1 otherwise.</summary>
        public static void BuildClientFromCommandLine()
        {
            Exit(() => BuildClient(
                StandaloneBuildConfig.ResolveOutputPath(
                    Environment.GetCommandLineArgs(), StandaloneBuildConfig.DefaultClientOutputPath)));
        }

        /// <summary>Batch-mode entry point for the Linux server. Exits the editor with 0 on success, 1 otherwise.</summary>
        public static void BuildLinuxServerFromCommandLine()
        {
            Exit(() => BuildLinuxServer(
                StandaloneBuildConfig.ResolveOutputPath(
                    Environment.GetCommandLineArgs(), StandaloneBuildConfig.DefaultLinuxServerOutputPath)));
        }

        [MenuItem("HexFall/Build/Windows Dedicated Server")]
        public static void BuildServerFromMenu()
        {
            BuildServer(StandaloneBuildConfig.DefaultServerOutputPath);
        }

        [MenuItem("HexFall/Build/Linux Dedicated Server")]
        public static void BuildLinuxServerFromMenu()
        {
            BuildLinuxServer(StandaloneBuildConfig.DefaultLinuxServerOutputPath);
        }

        [MenuItem("HexFall/Build/Windows Client")]
        public static void BuildClientFromMenu()
        {
            BuildClient(StandaloneBuildConfig.DefaultClientOutputPath);
        }

        private static void Exit(Func<BuildResult> build)
        {
            var exitCode = 1;
            try
            {
                exitCode = build() == BuildResult.Succeeded ? 0 : 1;
            }
            catch (Exception exception)
            {
                Debug.LogError($"HEXFALL_BUILD_RESULT Exception {exception}");
            }

            EditorApplication.Exit(exitCode);
        }

        // The server boots into the waiting scene, so MatchServer goes first in its build list.
        private static BuildResult BuildServer(string outputPath)
        {
            var scenes = StandaloneBuildConfig.OrderScenes(EnabledScenes(), StandaloneBuildConfig.ServerFirstScene);
            return Run(StandaloneBuildConfig.CreateServerOptions(scenes, outputPath));
        }

        // Needs the Linux Dedicated Server module; without it the build would fail late with an obscure error.
        private static BuildResult BuildLinuxServer(string outputPath)
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, BuildTarget.StandaloneLinux64))
            {
                Debug.LogError($"HEXFALL_BUILD_RESULT Failed {StandaloneBuildConfig.LinuxModuleMissingMessage}");
                return BuildResult.Failed;
            }

            var scenes = StandaloneBuildConfig.OrderScenes(EnabledScenes(), StandaloneBuildConfig.ServerFirstScene);
            return Run(StandaloneBuildConfig.CreateLinuxServerOptions(scenes, outputPath));
        }

        // The menu is the entry point of the player. The other scenes stay in the list because NGO scene
        // synchronization resolves scenes by path hash against the scenes of the local build.
        private static BuildResult BuildClient(string outputPath)
        {
            var scenes = StandaloneBuildConfig.OrderScenes(EnabledScenes(), StandaloneBuildConfig.ClientFirstScene);
            return Run(StandaloneBuildConfig.CreateClientOptions(scenes, outputPath));
        }

        private static string[] EnabledScenes()
        {
            return WebGLBuildConfig.EnabledScenePaths(EditorBuildSettings.scenes);
        }

        private static BuildResult Run(BuildPlayerOptions options)
        {
            var summary = BuildPipeline.BuildPlayer(options).summary;

            Debug.Log(
                $"HEXFALL_BUILD_RESULT {summary.result} errors={summary.totalErrors} " +
                $"size={summary.totalSize} output={summary.outputPath}");
            return summary.result;
        }
    }
}
