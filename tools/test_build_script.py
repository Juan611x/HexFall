import os
import re
import shutil
import subprocess
import tempfile
import unittest

TOOLS = os.path.dirname(os.path.abspath(__file__))
SCRIPT = os.path.join(TOOLS, "build.ps1")
BUILD_CONFIG = os.path.join(os.path.dirname(TOOLS), "game", "Assets", "_Project", "Editor", "Build", "StandaloneBuildConfig.cs")

WEBGL = "HexFall.Editor.Build.WebGLBuilder.BuildFromCommandLine"
STANDALONE = "HexFall.Editor.Build.StandaloneBuilder."


needs_powershell = unittest.skipUnless(shutil.which("powershell"), "Windows PowerShell is not available")


def dry_run(*extra):
    """Run build.ps1 -DryRun and return (exit code, output lines).

    Non-interactive with no stdin and a timeout, so a missing mandatory parameter fails instead of prompting.
    """
    result = subprocess.run(
        ["powershell", "-NoProfile", "-NonInteractive", "-File", SCRIPT, "-DryRun", *extra],
        capture_output=True,
        text=True,
        stdin=subprocess.DEVNULL,
        timeout=120,
    )
    return result.returncode, (result.stdout + result.stderr).splitlines()


def split_command_line(line):
    """Split a Windows-style command line: space-separated, arguments with spaces in double quotes."""
    return [quoted if quoted else bare for quoted, bare in re.findall(r'"([^"]*)"|(\S+)', line)]


def unity_args(target, *extra):
    """Arguments of the printed Unity command line (everything after the executable)."""
    code, lines = dry_run("-Target", target, *extra)
    assert code == 0, lines
    command = next(line for line in lines if "-executeMethod" in line)
    return split_command_line(command)[1:]


def flag(args, name):
    return args[args.index(name) + 1] if name in args else None


@needs_powershell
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


@needs_powershell
class OutputPathTests(unittest.TestCase):
    def test_output_path_is_passed_as_build_output(self):
        args = unity_args("LinuxServer", "-OutputPath", "Builds/Custom/Server.x86_64")
        self.assertEqual(flag(args, "-buildOutput"), "Builds/Custom/Server.x86_64")

    def test_an_output_path_with_spaces_is_one_quoted_argument(self):
        code, lines = dry_run("-Target", "LinuxServer", "-OutputPath", "Builds/My Out/Server.x86_64")
        self.assertEqual(code, 0, lines)
        command = next(line for line in lines if "-executeMethod" in line)
        self.assertIn('-buildOutput "Builds/My Out/Server.x86_64"', command)
        self.assertEqual(flag(split_command_line(command), "-buildOutput"), "Builds/My Out/Server.x86_64")

    def test_no_build_output_without_output_path(self):
        self.assertNotIn("-buildOutput", unity_args("WebGL"))


@needs_powershell
class InvalidTargetTests(unittest.TestCase):
    def test_unknown_target_is_rejected(self):
        code, _ = dry_run("-Target", "Dreamcast")
        self.assertNotEqual(code, 0)

    def test_missing_target_is_rejected(self):
        code, _ = dry_run()
        self.assertNotEqual(code, 0)


@needs_powershell
class DryRunTests(unittest.TestCase):
    def test_dry_run_exits_zero_without_launching_unity(self):
        code, lines = dry_run("-Target", "WebGL")
        self.assertEqual(code, 0)
        self.assertFalse(any("HEXFALL_BUILD_RESULT" in line for line in lines))


@needs_powershell
@unittest.skipUnless(os.name == "nt" and shutil.which("git"), "needs Windows (a .cmd stands in for Unity) and git")
class BuildCommitStampTests(unittest.TestCase):
    """Runs a copy of build.ps1 inside a scratch repository whose 'Unity' is a .cmd file.

    A copy, because the script derives the project from its own location: this keeps the real
    game/Builds untouched and ignores whether the real editor is open.
    """

    def setUp(self):
        self.dir = tempfile.TemporaryDirectory()
        self.addCleanup(self.dir.cleanup)
        self.root = self.dir.name
        os.makedirs(os.path.join(self.root, "tools"))
        os.makedirs(os.path.join(self.root, "game", "ProjectSettings"))
        shutil.copy(SCRIPT, os.path.join(self.root, "tools", "build.ps1"))
        # The script reads the default Linux output path from the editor's build config.
        config_dir = os.path.join(self.root, "game", "Assets", "_Project", "Editor", "Build")
        os.makedirs(config_dir)
        shutil.copy(BUILD_CONFIG, os.path.join(config_dir, "StandaloneBuildConfig.cs"))
        self.fake_unity_dir = tempfile.TemporaryDirectory()  # outside the repo: it must not dirty the tree
        self.addCleanup(self.fake_unity_dir.cleanup)
        with open(os.path.join(self.root, "game", "ProjectSettings", "ProjectVersion.txt"), "w") as handle:
            handle.write("m_EditorVersion: 6000.0.0f1\n")
        self.git("init", "-q")
        self.git("add", "-A")
        self.git("-c", "user.name=t", "-c", "user.email=t@example.com", "commit", "-q", "-m", "init")
        self.head = self.git("rev-parse", "HEAD").strip()
        self.output = os.path.join(self.root, "out", "HexFallServer.x86_64")

    def git(self, *args):
        return subprocess.run(["git", "-C", self.root, *args], capture_output=True, text=True, check=True).stdout

    def fake_unity(self, exit_code):
        path = os.path.join(self.fake_unity_dir.name, f"unity{exit_code}.cmd")
        with open(path, "w") as handle:
            handle.write(f"@exit /b {exit_code}\r\n")
        return path

    def build(self, target, exit_code, *extra, output=True):
        env = dict(os.environ, UNITY_EDITOR=self.fake_unity(exit_code))
        output_args = ["-OutputPath", self.output] if output else []
        return subprocess.run(
            ["powershell", "-NoProfile", "-NonInteractive", "-File", os.path.join(self.root, "tools", "build.ps1"),
             "-Target", target, *output_args, *extra],
            capture_output=True, text=True, stdin=subprocess.DEVNULL, timeout=120, env=env,
        )

    @property
    def stamp(self):
        return os.path.join(os.path.dirname(self.output), "build-commit.txt")

    def read_stamp(self, path=None):
        with open(path or self.stamp, encoding="ascii") as handle:
            return handle.read().split()

    def test_a_successful_linux_build_stamps_the_head_commit_next_to_the_binary(self):
        result = self.build("LinuxServer", 0)
        self.assertEqual(result.returncode, 0, result.stdout + result.stderr)
        self.assertEqual(self.read_stamp(), [self.head])

    def test_a_build_from_a_dirty_tree_adds_a_dirty_marker_line(self):
        with open(os.path.join(self.root, "scratch.txt"), "w") as handle:
            handle.write("uncommitted")
        result = self.build("LinuxServer", 0)
        self.assertEqual(result.returncode, 0, result.stdout + result.stderr)
        self.assertEqual(self.read_stamp(), [self.head, "dirty"])

    def test_the_default_output_folder_comes_from_the_editor_build_config(self):
        config = os.path.join(self.root, "game", "Assets", "_Project", "Editor", "Build", "StandaloneBuildConfig.cs")
        with open(config, encoding="utf-8") as handle:
            text = handle.read()
        text = text.replace("Builds/LinuxServer/HexFallServer.x86_64", "Builds/Elsewhere/Server.x86_64")
        with open(config, "w", encoding="utf-8") as handle:
            handle.write(text)
        self.git("add", "-A")
        self.git("-c", "user.name=t", "-c", "user.email=t@example.com", "commit", "-q", "-m", "config")
        result = self.build("LinuxServer", 0, output=False)
        self.assertEqual(result.returncode, 0, result.stdout + result.stderr)
        stamp = os.path.join(self.root, "game", "Builds", "Elsewhere", "build-commit.txt")
        self.assertEqual(self.read_stamp(stamp), [self.git("rev-parse", "HEAD").strip()])

    def test_a_failed_build_leaves_no_stamp_and_removes_an_old_one(self):
        os.makedirs(os.path.dirname(self.output))
        with open(self.stamp, "w") as handle:
            handle.write("0" * 40)
        result = self.build("LinuxServer", 3)
        self.assertEqual(result.returncode, 3, result.stdout + result.stderr)
        self.assertFalse(os.path.exists(self.stamp))

    def test_other_targets_write_no_stamp(self):
        result = self.build("WindowsServer", 0)
        self.assertEqual(result.returncode, 0, result.stdout + result.stderr)
        self.assertFalse(os.path.exists(self.stamp))


if __name__ == "__main__":
    unittest.main()
