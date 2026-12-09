import io
import json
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

    def __init__(self, dirty="", sha=FULL_SHA, password="s3cret-token", fail_on=None, fail_message="boom"):
        self.calls = []
        self.inputs = []
        self.envs = []
        self.fail_message = fail_message
        self.dirty = dirty
        self.sha = sha
        self.password = password
        self.fail_on = fail_on

    def __call__(self, command, input_text=None, env=None):
        self.calls.append(command)
        self.inputs.append(input_text)
        self.envs.append(env)
        if self.fail_on and command[:2] == self.fail_on:
            raise p.CommandFailed(command, 1, self.fail_message)
        if "rev-parse" in command:
            return self.sha + "\n"
        if "status" in command:
            return self.dirty
        if command[:3] == ["aws", "ecr", "get-login-password"]:
            return self.password + "\n"
        return ""

    def named(self, first, second=None):
        return [c for c in self.calls if c[0] == first and (second is None or c[1] == second)]

    def env_of(self, command):
        return self.envs[self.calls.index(command)]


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


class DockerConfigTests(unittest.TestCase):
    def setUp(self):
        self.dir = tempfile.TemporaryDirectory()
        self.addCleanup(self.dir.cleanup)

    def write(self, content, folder=None):
        folder = folder or self.dir.name
        os.makedirs(folder, exist_ok=True)
        with open(os.path.join(folder, "config.json"), "w", encoding="utf-8") as handle:
            handle.write(content if isinstance(content, str) else json.dumps(content))

    def configured(self, env=None):
        return p.uses_ecr_credential_helper(REGISTRY, {"DOCKER_CONFIG": self.dir.name} if env is None else env)

    def test_a_cred_helper_entry_for_the_registry_is_detected(self):
        self.write({"credsStore": "desktop", "credHelpers": {REGISTRY: "ecr-login"}})
        self.assertTrue(self.configured())

    def test_a_cred_helper_for_another_registry_does_not_count(self):
        self.write({"credHelpers": {"999999999999.dkr.ecr.eu-west-1.amazonaws.com": "ecr-login"}})
        self.assertFalse(self.configured())

    def test_another_helper_for_the_registry_does_not_count(self):
        self.write({"credHelpers": {REGISTRY: "desktop"}})
        self.assertFalse(self.configured())

    def test_a_global_ecr_login_creds_store_counts(self):
        self.write({"credsStore": "ecr-login"})
        self.assertTrue(self.configured())

    def test_the_desktop_creds_store_alone_does_not_count(self):
        self.write({"credsStore": "desktop"})
        self.assertFalse(self.configured())

    def test_a_missing_config_is_not_configured(self):
        self.assertFalse(self.configured())

    def test_an_invalid_config_is_not_configured(self):
        for content in ("{not json", "[]", '{"credHelpers": "ecr-login"}', ""):
            with self.subTest(content=content):
                self.write(content)
                self.assertFalse(self.configured())

    def test_docker_config_points_at_a_folder_with_config_json(self):
        self.assertEqual(p.docker_config_file({"DOCKER_CONFIG": "/x/cfg"}), os.path.join("/x/cfg", "config.json"))

    def test_without_docker_config_the_file_is_under_the_home_folder(self):
        self.assertEqual(p.docker_config_file({"USERPROFILE": "/u/me"}),
                         os.path.join("/u/me", ".docker", "config.json"))
        self.assertEqual(p.docker_config_file({"HOME": "/h/me"}),
                         os.path.join("/h/me", ".docker", "config.json"))

    def test_docker_config_wins_over_the_home_folder(self):
        self.write({"credHelpers": {REGISTRY: "ecr-login"}})
        home = os.path.join(self.dir.name, "home")
        self.write({}, folder=os.path.join(home, ".docker"))
        self.assertTrue(self.configured({"DOCKER_CONFIG": self.dir.name, "HOME": home}))

    def test_the_home_config_is_read_when_docker_config_is_unset(self):
        home = os.path.join(self.dir.name, "home")
        self.write({"credHelpers": {REGISTRY: "ecr-login"}}, folder=os.path.join(home, ".docker"))
        self.assertTrue(p.uses_ecr_credential_helper(REGISTRY, {"HOME": home}))

    def test_no_home_and_no_docker_config_is_not_configured(self):
        self.assertFalse(p.uses_ecr_credential_helper(REGISTRY, {}))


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

    def helper_env(self, **extra):
        folder = os.path.join(self.dir.name, "docker-config")
        os.makedirs(folder)
        with open(os.path.join(folder, "config.json"), "w", encoding="utf-8") as handle:
            json.dump({"credHelpers": {REGISTRY: "ecr-login"}}, handle)
        return {"DOCKER_CONFIG": folder, **extra}

    def test_with_the_ecr_helper_no_password_is_requested_and_docker_login_is_skipped(self):
        code, runner, out, _ = self.run_main("--repository-url", REPO, env=self.helper_env())
        self.assertEqual(code, 0)
        self.assertEqual([c[1] for c in runner.named("docker")], ["build", "push"])
        self.assertEqual(runner.named("aws"), [])
        self.assertIn("ECR credential helper", out)

    def test_with_the_ecr_helper_docker_build_and_push_get_the_profile_in_their_environment(self):
        _, runner, _, _ = self.run_main("--repository-url", REPO, "--profile", "commit-lab", env=self.helper_env())
        for step in ("build", "push"):
            env = runner.env_of(runner.named("docker", step)[0])
            self.assertEqual(env, {"AWS_PROFILE": "commit-lab"})

    def test_with_the_ecr_helper_the_profile_from_the_environment_is_passed_on_too(self):
        _, runner, _, _ = self.run_main("--repository-url", REPO, env=self.helper_env(AWS_PROFILE="from-env"))
        self.assertEqual(runner.env_of(runner.named("docker", "push")[0]), {"AWS_PROFILE": "from-env"})

    def test_with_the_ecr_helper_and_no_profile_the_environment_is_left_alone(self):
        _, runner, _, _ = self.run_main("--repository-url", REPO, env=self.helper_env())
        self.assertIsNone(runner.env_of(runner.named("docker", "push")[0]))

    def test_without_the_ecr_helper_the_login_stays_and_no_environment_is_set(self):
        _, runner, out, _ = self.run_main("--repository-url", REPO, "--profile", "commit-lab")
        self.assertEqual([c[1] for c in runner.named("docker")], ["build", "login", "push"])
        self.assertTrue(all(env is None for env in runner.envs))
        self.assertNotIn("ECR credential helper", out)

    def test_dry_run_with_the_ecr_helper_shows_no_login_and_the_profile(self):
        code, runner, out, _ = self.run_main("--repository-url", REPO, "--profile", "commit-lab",
                                             "--dry-run", env=self.helper_env())
        self.assertEqual(code, 0)
        self.assertNotIn("--password-stdin", out)
        self.assertNotIn("get-login-password", out)
        self.assertIn("ECR credential helper", out)
        self.assertIn("AWS_PROFILE=commit-lab", out)
        self.assertEqual(runner.named("docker"), [])

    def test_the_wincred_size_failure_explains_the_cause_and_the_fix(self):
        runner = FakeRunner(
            fail_on=["docker", "login"],
            fail_message="Error saving credentials: error storing credentials - err: exit status 1, "
                         "out: `The stub received bad data.`")
        code, runner, _, err = self.run_main("--repository-url", REPO, runner=runner)
        self.assertNotEqual(code, 0)
        self.assertIn("credHelpers", err)
        self.assertIn(f'"{REGISTRY}": "ecr-login"', err)
        self.assertIn("docs/DEPLOY.md", err)
        self.assertEqual(runner.named("docker", "push"), [])

    def test_the_error_storing_credentials_message_alone_gets_the_same_explanation(self):
        runner = FakeRunner(fail_on=["docker", "login"], fail_message="Error saving credentials: error storing credentials")
        _, _, _, err = self.run_main("--repository-url", REPO, runner=runner)
        self.assertIn("ecr-login", err)

    def test_another_docker_login_failure_is_reported_as_is(self):
        runner = FakeRunner(fail_on=["docker", "login"], fail_message="unauthorized: bad token")
        _, _, _, err = self.run_main("--repository-url", REPO, runner=runner)
        self.assertIn("unauthorized: bad token", err)
        self.assertNotIn("credHelpers", err)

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
