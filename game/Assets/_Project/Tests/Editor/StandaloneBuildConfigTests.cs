using System;
using NUnit.Framework;
using UnityEditor;

namespace HexFall.Editor.Build.Tests
{
    public sealed class StandaloneBuildConfigTests
    {
        private const string Menu = StandaloneBuildConfig.ClientFirstScene;
        private const string Server = StandaloneBuildConfig.ServerFirstScene;
        private const string Sandbox = "Assets/_Project/Scenes/NetworkSandbox.unity";

        [Test]
        public void ResolveOutputPath_WithoutArgument_ReturnsTheGivenDefault()
        {
            var result = StandaloneBuildConfig.ResolveOutputPath(new[] { "-batchmode" }, "Builds/X/X.exe");

            Assert.AreEqual("Builds/X/X.exe", result);
        }

        [Test]
        public void ResolveOutputPath_WithArgument_ReturnsValue()
        {
            var result = StandaloneBuildConfig.ResolveOutputPath(
                new[] { "-buildOutput", "Out/Server.exe" }, "Builds/X/X.exe");

            Assert.AreEqual("Out/Server.exe", result);
        }

        [Test]
        public void ResolveOutputPath_NullArgsOrEmptyValue_ReturnsTheGivenDefault()
        {
            Assert.AreEqual("d", StandaloneBuildConfig.ResolveOutputPath(null, "d"));
            Assert.AreEqual("d", StandaloneBuildConfig.ResolveOutputPath(new[] { "-buildOutput", " " }, "d"));
            Assert.AreEqual("d", StandaloneBuildConfig.ResolveOutputPath(new[] { "-buildOutput" }, "d"));
        }

        [Test]
        public void WebGlResolveOutputPath_StillUsesItsOwnDefault()
        {
            Assert.AreEqual(WebGLBuildConfig.DefaultOutputPath, WebGLBuildConfig.ResolveOutputPath(null));
            Assert.AreEqual("Custom", WebGLBuildConfig.ResolveOutputPath(new[] { "-buildOutput", "Custom" }));
        }

        [Test]
        public void OrderScenes_MovesTheFirstSceneToTheFront_KeepingTheRestInOrder()
        {
            var result = StandaloneBuildConfig.OrderScenes(new[] { Menu, Sandbox, Server }, Server);

            CollectionAssert.AreEqual(new[] { Server, Menu, Sandbox }, result);
        }

        [Test]
        public void OrderScenes_AlreadyFirst_ReturnsSameOrder()
        {
            var result = StandaloneBuildConfig.OrderScenes(new[] { Menu, Sandbox }, Menu);

            CollectionAssert.AreEqual(new[] { Menu, Sandbox }, result);
        }

        [Test]
        public void OrderScenes_FirstSceneMissing_ThrowsNamingTheScene()
        {
            var exception = Assert.Throws<ArgumentException>(
                () => StandaloneBuildConfig.OrderScenes(new[] { Menu, Sandbox }, Server));

            StringAssert.Contains(Server, exception.Message);
        }

        [Test]
        public void OrderScenes_DoesNotChangeTheInput()
        {
            var input = new[] { Menu, Server };

            StandaloneBuildConfig.OrderScenes(input, Server);

            CollectionAssert.AreEqual(new[] { Menu, Server }, input);
        }

        [Test]
        public void CreateServerOptions_BuildsTheWindowsDedicatedServer()
        {
            var scenes = new[] { Server, Sandbox };

            var options = StandaloneBuildConfig.CreateServerOptions(scenes, "Builds/Server/HexFallServer.exe");

            Assert.AreEqual(BuildTarget.StandaloneWindows64, options.target);
            Assert.AreEqual((int)StandaloneBuildSubtarget.Server, options.subtarget);
            Assert.AreEqual("Builds/Server/HexFallServer.exe", options.locationPathName);
            CollectionAssert.AreEqual(scenes, options.scenes);
        }

        [Test]
        public void CreateLinuxServerOptions_BuildsTheLinuxDedicatedServer()
        {
            var scenes = new[] { Server, Sandbox };

            var options = StandaloneBuildConfig.CreateLinuxServerOptions(scenes, StandaloneBuildConfig.DefaultLinuxServerOutputPath);

            Assert.AreEqual(BuildTarget.StandaloneLinux64, options.target);
            Assert.AreEqual(BuildTargetGroup.Standalone, options.targetGroup);
            Assert.AreEqual((int)StandaloneBuildSubtarget.Server, options.subtarget);
            Assert.AreEqual("Builds/LinuxServer/HexFallServer.x86_64", options.locationPathName);
            CollectionAssert.AreEqual(scenes, options.scenes);
        }

        [Test]
        public void CreateLinuxServerOptions_NoScenes_Throws()
        {
            Assert.Throws<ArgumentException>(() => StandaloneBuildConfig.CreateLinuxServerOptions(null, "o"));
        }

        [Test]
        public void LinuxModuleMissingMessage_NamesTheUnityHubModule()
        {
            StringAssert.Contains("Linux Dedicated Server Build Support", StandaloneBuildConfig.LinuxModuleMissingMessage);
            StringAssert.Contains("Unity Hub", StandaloneBuildConfig.LinuxModuleMissingMessage);
        }

        [Test]
        public void CreateClientOptions_BuildsTheWindowsPlayer()
        {
            var scenes = new[] { Menu, Server, Sandbox };

            var options = StandaloneBuildConfig.CreateClientOptions(scenes, "Builds/WindowsClient/HexFall.exe");

            Assert.AreEqual(BuildTarget.StandaloneWindows64, options.target);
            Assert.AreEqual((int)StandaloneBuildSubtarget.Player, options.subtarget);
            Assert.AreEqual("Builds/WindowsClient/HexFall.exe", options.locationPathName);
            CollectionAssert.AreEqual(scenes, options.scenes);
        }

        [Test]
        public void CreateOptions_NoScenes_Throws()
        {
            Assert.Throws<ArgumentException>(() => StandaloneBuildConfig.CreateServerOptions(Array.Empty<string>(), "o"));
            Assert.Throws<ArgumentException>(() => StandaloneBuildConfig.CreateClientOptions(null, "o"));
        }
    }
}
