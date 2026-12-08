import os
import subprocess
import unittest

TOOLS = os.path.dirname(os.path.abspath(__file__))
SCRIPT = os.path.join(TOOLS, "build.ps1")

WEBGL = "HexFall.Editor.Build.WebGLBuilder.BuildFromCommandLine"
STANDALONE = "HexFall.Editor.Build.StandaloneBuilder."


def dry_run(*extra):
    """Run build.ps1 -DryRun and return (exit code, output lines)."""
    result = subprocess.run(
        ["powershell", "-NoProfile", "-File", SCRIPT, "-DryRun", *extra],
        capture_output=True,
        text=True,
    )
    return result.returncode, (result.stdout + result.stderr).splitlines()


def unity_args(target, *extra):
    """Arguments of the printed Unity command line (the line after the executable)."""
    code, lines = dry_run("-Target", target, *extra)
    assert code == 0, lines
    command = next(line for line in lines if "-executeMethod" in line)
    return command.split()


def flag(args, name):
    return args[args.index(name) + 1] if name in args else None


class TargetMappingTests(unittest.TestCase):
    def test_webgl_uses_the_webgl_builder_and_target(self):
        args = unity_args("WebGL")
        self.assertEqual(flag(args, "-executeMethod"), WEBGL)
        self.assertEqual(flag(args, "-buildTarget"), "WebGL")
        self.assertNotIn("-standaloneBuildSubtarget", args)

    def test_linux_server_uses_linux64_and_the_server_subtarget(self):
        args = unity_args("LinuxServer")
        self.assertEqual(flag(args, "-executeMethod"), STANDALONE + "BuildLinuxServerFromCommandLine")
        self.assertEqual(flag(args, "-buildTarget"), "Linux64")
        self.assertEqual(flag(args, "-standaloneBuildSubtarget"), "Server")

    def test_windows_server_uses_win64_and_the_server_subtarget(self):
        args = unity_args("WindowsServer")
        self.assertEqual(flag(args, "-executeMethod"), STANDALONE + "BuildServerFromCommandLine")
        self.assertEqual(flag(args, "-buildTarget"), "Win64")
        self.assertEqual(flag(args, "-standaloneBuildSubtarget"), "Server")

    def test_windows_client_uses_win64_and_the_player_subtarget(self):
        args = unity_args("WindowsClient")
        self.assertEqual(flag(args, "-executeMethod"), STANDALONE + "BuildClientFromCommandLine")
        self.assertEqual(flag(args, "-buildTarget"), "Win64")
        self.assertEqual(flag(args, "-standaloneBuildSubtarget"), "Player")

    def test_every_target_runs_headless_and_quits(self):
        for target in ("WebGL", "LinuxServer", "WindowsServer", "WindowsClient"):
            args = unity_args(target)
            for expected in ("-batchmode", "-nographics", "-quit"):
                self.assertIn(expected, args, target)

    def test_each_target_logs_to_its_own_file_under_builds(self):
        logs = {
            target: flag(unity_args(target), "-logFile")
            for target in ("WebGL", "LinuxServer", "WindowsServer", "WindowsClient")
        }
        self.assertEqual(len(set(logs.values())), 4)
        for log in logs.values():
            self.assertIn("Builds", log)
            self.assertTrue(log.endswith(".log"))


class OutputPathTests(unittest.TestCase):
    def test_output_path_is_passed_as_build_output(self):
        args = unity_args("LinuxServer", "-OutputPath", "Builds/Custom/Server.x86_64")
        self.assertEqual(flag(args, "-buildOutput"), "Builds/Custom/Server.x86_64")

    def test_no_build_output_without_output_path(self):
        self.assertNotIn("-buildOutput", unity_args("WebGL"))


class InvalidTargetTests(unittest.TestCase):
    def test_unknown_target_is_rejected(self):
        code, _ = dry_run("-Target", "Dreamcast")
        self.assertNotEqual(code, 0)

    def test_missing_target_is_rejected(self):
        code, _ = dry_run()
        self.assertNotEqual(code, 0)


class DryRunTests(unittest.TestCase):
    def test_dry_run_exits_zero_without_launching_unity(self):
        code, lines = dry_run("-Target", "WebGL")
        self.assertEqual(code, 0)
        self.assertFalse(any("HEXFALL_BUILD_RESULT" in line for line in lines))


if __name__ == "__main__":
    unittest.main()
