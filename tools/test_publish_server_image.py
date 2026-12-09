import io
import os
import tempfile
import unittest

import publish_server_image as p

REPO = "123456789012.dkr.ecr.eu-west-1.amazonaws.com/hexfall-dev-server"
REGISTRY = "123456789012.dkr.ecr.eu-west-1.amazonaws.com"
FULL_SHA = "abc123def4560123456789abcdef0123456789ab"
assert len(FULL_SHA) == 40
SHA = FULL_SHA[:12]


class FakeRunner:
    """Records every command; answers the git and aws queries the script makes."""

    def __init__(self, dirty="", sha=FULL_SHA, password="s3cret-token", fail_on=None):
        self.calls = []
        self.inputs = []
        self.dirty = dirty
        self.sha = sha
        self.password = password
        self.fail_on = fail_on

    def __call__(self, command, input_text=None):
        self.calls.append(command)
        self.inputs.append(input_text)
        if self.fail_on and command[:2] == self.fail_on:
            raise p.CommandFailed(command, 1, "boom")
        if "rev-parse" in command:
            return self.sha + "\n"
        if "status" in command:
            return self.dirty
        if command[:3] == ["aws", "ecr", "get-login-password"]:
            return self.password + "\n"
        return ""

    def named(self, first, second=None):
        return [c for c in self.calls if c[0] == first and (second is None or c[1] == second)]


class RepositoryUrlTests(unittest.TestCase):
    def test_splits_registry_name_and_region(self):
        self.assertEqual(p.parse_repository_url(REPO), (REGISTRY, "hexfall-dev-server", "eu-west-1"))

    def test_nested_repository_names_are_kept(self):
        self.assertEqual(
            p.parse_repository_url(REGISTRY + "/team/hexfall-server")[1], "team/hexfall-server"
        )

    def test_rejects_urls_that_are_not_ecr_repositories(self):
        for bad in ("", "hexfall-dev-server", "docker.io/library/debian",
                    REGISTRY, "https://" + REPO, REPO + ":latest"):
            with self.subTest(url=bad):
                with self.assertRaises(p.PublishError):
                    p.parse_repository_url(bad)


class TagTests(unittest.TestCase):
    def test_accepts_docker_tags(self):
        for good in ("abc123def456", "v1.2.3", "a_b-c"):
            p.validate_tag(good)

    def test_rejects_invalid_tags(self):
        for bad in ("", "-x", "a b", "a/b", "a:b", "x" * 129):
            with self.subTest(tag=bad):
                with self.assertRaises(p.PublishError):
                    p.validate_tag(bad)


class CommandTests(unittest.TestCase):
    def test_build_uses_the_server_dockerfile_and_the_build_folder_as_context(self):
        self.assertEqual(
            p.build_command("/repo/server/Dockerfile", "/repo/game/Builds/LinuxServer", REPO + ":" + SHA),
            ["docker", "build", "--platform", "linux/amd64", "-f", "/repo/server/Dockerfile", "-t",
             REPO + ":" + SHA, "/repo/game/Builds/LinuxServer"],
        )

    def test_build_targets_linux_amd64_because_fargate_runs_x86_64(self):
        command = p.build_command("D", "C", "I")
        self.assertEqual(command[command.index("--platform") + 1], "linux/amd64")

    def test_password_command_selects_region_and_optional_profile(self):
        self.assertEqual(p.password_command("eu-west-1", None),
                         ["aws", "ecr", "get-login-password", "--region", "eu-west-1"])
        self.assertEqual(p.password_command("eu-west-1", "commit-lab"),
                         ["aws", "ecr", "get-login-password", "--region", "eu-west-1",
                          "--profile", "commit-lab"])

    def test_login_reads_the_password_from_stdin(self):
        command = p.login_command(REGISTRY)
        self.assertEqual(command, ["docker", "login", "--username", "AWS", "--password-stdin", REGISTRY])

    def test_push_command(self):
        self.assertEqual(p.push_command("repo:tag"), ["docker", "push", "repo:tag"])


class MainTests(unittest.TestCase):
    def setUp(self):
        self.dir = tempfile.TemporaryDirectory()
        self.addCleanup(self.dir.cleanup)
        with open(os.path.join(self.dir.name, p.SERVER_BINARY), "wb") as handle:
            handle.write(b"x")
        self.stamp(FULL_SHA)

    def stamp(self, commit, dirty=False):
        with open(os.path.join(self.dir.name, p.BUILD_COMMIT_FILE), "w", encoding="ascii") as handle:
            handle.write(commit + "\n" + ("dirty\n" if dirty else ""))

    def run_main(self, *argv, env=None, runner=None, build_dir=True):
        out, err = io.StringIO(), io.StringIO()
        runner = runner or FakeRunner()
        args = list(argv)
        if build_dir:
            args += ["--build-dir", self.dir.name]
        code = p.main(args, env=env or {}, runner=runner, out=out, err=err)
        return code, runner, out.getvalue(), err.getvalue()

    def test_full_run_builds_logs_in_pushes_in_that_order(self):
        code, runner, out, _ = self.run_main("--repository-url", REPO)
        self.assertEqual(code, 0)
        docker = [c[1] for c in runner.named("docker")]
        self.assertEqual(docker, ["build", "login", "push"])
        self.assertLess(runner.calls.index(runner.named("aws")[0]), runner.calls.index(runner.named("docker", "login")[0]))
        self.assertEqual(runner.named("docker", "push")[0], ["docker", "push", f"{REPO}:{SHA}"])

    def test_the_password_goes_to_docker_login_through_stdin_only(self):
        _, runner, out, err = self.run_main("--repository-url", REPO)
        login = runner.calls.index(runner.named("docker", "login")[0])
        self.assertEqual(runner.inputs[login], "s3cret-token")
        for command in runner.calls:
            self.assertNotIn("s3cret-token", " ".join(command))
        self.assertNotIn("s3cret-token", out + err)

    def test_tag_defaults_to_the_first_twelve_characters_of_head(self):
        _, runner, out, _ = self.run_main("--repository-url", REPO)
        self.assertIn(["git", "-C", p.REPO_ROOT, "rev-parse", "HEAD"], runner.calls)
        self.assertIn(f"{REPO}:{SHA}", out)
        self.assertEqual(runner.named("docker", "push")[0][-1], f"{REPO}:{FULL_SHA[:12]}")

    def test_explicit_tag_wins(self):
        _, runner, out, _ = self.run_main("--repository-url", REPO, "--tag", "v7")
        self.assertEqual(runner.named("docker", "push")[0][-1], f"{REPO}:v7")

    def test_prints_the_image_uri_and_the_terraform_follow_up(self):
        _, _, out, _ = self.run_main("--repository-url", REPO)
        self.assertIn(f"Image: {REPO}:{SHA}", out)
        self.assertIn(f"terraform -chdir=infra/envs/dev apply -var server_image_tag={SHA}", out)

    def test_region_comes_from_the_url_unless_overridden(self):
        _, runner, _, _ = self.run_main("--repository-url", REPO)
        self.assertIn("eu-west-1", runner.named("aws")[0])
        _, runner, _, _ = self.run_main("--repository-url", REPO, "--region", "us-east-1")
        self.assertIn("us-east-1", runner.named("aws")[0])

    def test_profile_comes_from_the_flag_or_the_environment(self):
        _, runner, _, _ = self.run_main("--repository-url", REPO, "--profile", "commit-lab")
        self.assertEqual(runner.named("aws")[0][-2:], ["--profile", "commit-lab"])
        _, runner, _, _ = self.run_main("--repository-url", REPO, env={"AWS_PROFILE": "from-env"})
        self.assertEqual(runner.named("aws")[0][-2:], ["--profile", "from-env"])
        _, runner, _, _ = self.run_main("--repository-url", REPO)
        self.assertNotIn("--profile", runner.named("aws")[0])

    def test_repository_url_can_come_from_the_environment(self):
        code, runner, _, _ = self.run_main(env={"HEXFALL_SERVER_REPOSITORY_URL": REPO})
        self.assertEqual(code, 0)
        self.assertEqual(runner.named("docker", "push")[0][-1], f"{REPO}:{SHA}")

    def test_missing_repository_url_is_a_clear_error(self):
        code, runner, _, err = self.run_main()
        self.assertNotEqual(code, 0)
        self.assertIn("HEXFALL_SERVER_REPOSITORY_URL", err)
        self.assertEqual(runner.calls, [])

    def test_a_dirty_tree_is_refused_before_anything_is_built(self):
        runner = FakeRunner(dirty=" M tools/build.ps1\n")
        code, runner, _, err = self.run_main("--repository-url", REPO, runner=runner)
        self.assertNotEqual(code, 0)
        self.assertIn("uncommitted", err)
        self.assertIn("--allow-dirty", err)
        self.assertEqual(runner.named("docker"), [])

    def test_allow_dirty_publishes_anyway(self):
        runner = FakeRunner(dirty=" M tools/build.ps1\n")
        code, runner, _, _ = self.run_main("--repository-url", REPO, "--allow-dirty", runner=runner)
        self.assertEqual(code, 0)
        self.assertEqual(len(runner.named("docker", "push")), 1)

    def test_allow_dirty_without_a_tag_never_reuses_the_clean_sha_tag(self):
        runner = FakeRunner(dirty=" M tools/build.ps1\n")
        code, runner, out, _ = self.run_main("--repository-url", REPO, "--allow-dirty", runner=runner)
        self.assertEqual(code, 0)
        self.assertEqual(runner.named("docker", "push")[0][-1], f"{REPO}:{SHA}-dirty")
        self.assertIn(f"server_image_tag={SHA}-dirty", out)

    def test_allow_dirty_on_a_clean_tree_keeps_the_plain_tag(self):
        _, runner, _, _ = self.run_main("--repository-url", REPO, "--allow-dirty")
        self.assertEqual(runner.named("docker", "push")[0][-1], f"{REPO}:{SHA}")

    def test_an_explicit_tag_is_kept_even_with_allow_dirty(self):
        runner = FakeRunner(dirty=" M x\n")
        _, runner, _, _ = self.run_main("--repository-url", REPO, "--allow-dirty", "--tag", "v7", runner=runner)
        self.assertEqual(runner.named("docker", "push")[0][-1], f"{REPO}:v7")

    def test_a_build_made_from_a_dirty_tree_is_refused_even_if_the_tree_is_clean_now(self):
        self.stamp(FULL_SHA, dirty=True)
        code, runner, _, err = self.run_main("--repository-url", REPO)
        self.assertNotEqual(code, 0)
        self.assertIn("uncommitted", err)
        self.assertIn("--allow-dirty", err)
        self.assertEqual(runner.named("docker"), [])
        self.assertEqual(runner.named("aws"), [])

    def test_a_dirty_build_is_refused_on_a_dry_run_too(self):
        self.stamp(FULL_SHA, dirty=True)
        code, runner, _, _ = self.run_main("--repository-url", REPO, "--dry-run")
        self.assertNotEqual(code, 0)

    def test_allow_dirty_publishes_a_dirty_build_under_the_dirty_tag(self):
        self.stamp(FULL_SHA, dirty=True)
        code, runner, out, _ = self.run_main("--repository-url", REPO, "--allow-dirty")
        self.assertEqual(code, 0)
        self.assertEqual(runner.named("docker", "push")[0][-1], f"{REPO}:{SHA}-dirty")
        self.assertIn(f"server_image_tag={SHA}-dirty", out)

    def test_a_dirty_build_still_needs_the_matching_commit(self):
        self.stamp("f" * 40, dirty=True)
        code, runner, _, err = self.run_main("--repository-url", REPO, "--allow-dirty")
        self.assertNotEqual(code, 0)
        self.assertEqual(runner.named("docker"), [])

    def test_a_build_without_a_commit_stamp_is_refused(self):
        os.remove(os.path.join(self.dir.name, p.BUILD_COMMIT_FILE))
        code, runner, _, err = self.run_main("--repository-url", REPO)
        self.assertNotEqual(code, 0)
        self.assertIn(p.BUILD_COMMIT_FILE, err)
        self.assertIn("build.ps1 -Target LinuxServer", err)
        self.assertEqual(runner.named("docker"), [])
        self.assertEqual(runner.named("aws"), [])

    def test_a_build_from_another_commit_is_refused_with_both_commits_named(self):
        self.stamp("f" * 40)
        code, runner, _, err = self.run_main("--repository-url", REPO)
        self.assertNotEqual(code, 0)
        self.assertIn("f" * 12, err)
        self.assertIn(SHA, err)
        self.assertIn("build.ps1 -Target LinuxServer", err)
        self.assertEqual(runner.named("docker"), [])

    def test_a_stale_build_is_refused_even_with_allow_dirty_and_dry_run(self):
        self.stamp("f" * 40)
        for extra in (["--allow-dirty"], ["--dry-run"]):
            with self.subTest(extra=extra):
                code, runner, _, _ = self.run_main("--repository-url", REPO, *extra)
                self.assertNotEqual(code, 0)
                self.assertEqual(runner.named("docker"), [])

    def test_a_blank_stamp_is_refused(self):
        self.stamp("")
        code, _, _, err = self.run_main("--repository-url", REPO)
        self.assertNotEqual(code, 0)
        self.assertIn(p.BUILD_COMMIT_FILE, err)

    def test_a_missing_linux_build_is_refused_before_anything_runs(self):
        os.remove(os.path.join(self.dir.name, p.SERVER_BINARY))
        code, runner, _, err = self.run_main("--repository-url", REPO)
        self.assertNotEqual(code, 0)
        self.assertIn(p.SERVER_BINARY, err)
        self.assertIn("build.ps1 -Target LinuxServer", err)
        self.assertEqual(runner.named("docker"), [])
        self.assertEqual(runner.named("aws"), [])

    def test_dry_run_prints_the_plan_and_runs_no_docker_or_aws(self):
        code, runner, out, _ = self.run_main("--repository-url", REPO, "--dry-run")
        self.assertEqual(code, 0)
        self.assertEqual(runner.named("docker"), [])
        self.assertEqual(runner.named("aws"), [])
        self.assertIn("docker build", out)
        self.assertIn("get-login-password", out)
        self.assertIn("--password-stdin", out)
        self.assertIn("docker push", out)
        self.assertLess(out.index("docker build"), out.index("docker login"))
        self.assertLess(out.index("docker login"), out.index("docker push"))
        self.assertIn(f"terraform -chdir=infra/envs/dev apply -var server_image_tag={SHA}", out)

    def test_a_failing_command_stops_the_publish(self):
        runner = FakeRunner(fail_on=["docker", "build"])
        code, runner, _, err = self.run_main("--repository-url", REPO, runner=runner)
        self.assertNotEqual(code, 0)
        self.assertIn("boom", err)
        self.assertEqual(runner.named("docker", "push"), [])

    def test_a_failing_password_request_never_reaches_docker_login(self):
        runner = FakeRunner(fail_on=["aws", "ecr"])
        code, runner, _, _ = self.run_main("--repository-url", REPO, runner=runner)
        self.assertNotEqual(code, 0)
        self.assertEqual(runner.named("docker", "login"), [])
        self.assertEqual(runner.named("docker", "push"), [])


if __name__ == "__main__":
    unittest.main()
