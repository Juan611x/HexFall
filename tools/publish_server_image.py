"""Build the match server image and push it to ECR with an immutable tag.

Usage:
  python tools/publish_server_image.py --repository-url <ecr-repo-url> [--tag <tag>] \
      [--profile <aws-profile>] [--region <region>] [--build-dir game/Builds/LinuxServer] \
      [--allow-dirty] [--dry-run]

The repository URL is the Terraform output `server_repository_url`; it can also come
from HEXFALL_SERVER_REPOSITORY_URL. The region is the one in the URL (override with
--region); the profile defaults to AWS_PROFILE.

The tag defaults to the short git SHA (12 characters), so it identifies the code the image
was built from; a working tree with uncommitted changes (now or when the build ran) is refused
unless --allow-dirty, and then the default tag gets a "-dirty" suffix so it never reuses the clean tag of that commit.
Build the Linux server first: `powershell -File tools/build.ps1 -Target LinuxServer`. That
script writes build-commit.txt (the HEAD commit, plus a "dirty" line when the tree had
uncommitted changes at build time) into the build folder; the publish refuses a build without it
or made from another commit, so the image always matches HEAD. A dirty build is refused unless
--allow-dirty, and is then tagged -dirty like a dirty tree. There is no override for a stale
build: rebuild after committing.

The image is built from server/Dockerfile with the Linux build folder as the Docker build
context. The ECR password is requested from the AWS CLI and handed to `docker login`
through stdin; it is never part of a command line and never printed. When the Docker config
(DOCKER_CONFIG, else ~/.docker/config.json) maps the registry to the Amazon ECR credential helper
(`"credHelpers": {"<registry>": "ecr-login"}`), the login is skipped: Docker gets a fresh token on
every push and the script passes --profile to docker as AWS_PROFILE. That is the fix for
Windows, where `docker login` fails with "The stub received bad data" (see docs/DEPLOY.md). The script ends by
printing the follow-up `terraform -chdir=infra/envs/dev apply -var server_image_tag=<tag>`.

Planning is pure (functions returning commands); only run_command touches the outside
world, so everything else is unit-tested without Docker or AWS.
"""
import argparse
import json
import os
import re
import shlex
import subprocess
import sys

REPO_ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
DOCKERFILE = os.path.join(REPO_ROOT, "server", "Dockerfile")
DEFAULT_BUILD_DIR = os.path.join(REPO_ROOT, "game", "Builds", "LinuxServer")
SERVER_BINARY = "HexFallServer.x86_64"
BUILD_COMMIT_FILE = "build-commit.txt"  # written next to the binary by tools/build.ps1 -Target LinuxServer
ECR_HELPER = "ecr-login"  # docker-credential-ecr-login, shipped with Docker Desktop
_LOGIN_STORE_FAILURES = ("stub received bad data", "error storing credentials")
BUILD_HINT = "Rebuild it: powershell -File tools/build.ps1 -Target LinuxServer"
PLATFORM = "linux/amd64"  # Fargate tasks run on x86_64 here

_REPOSITORY_URL = re.compile(
    r"^(?P<registry>(?P<account>\d{12})\.dkr\.ecr\.(?P<region>[a-z0-9-]+)\.amazonaws\.com(?:\.cn)?)/(?P<name>[a-z0-9][a-z0-9._/-]*)$"
)
_TAG = re.compile(r"^[A-Za-z0-9_][A-Za-z0-9_.-]{0,127}$")


class PublishError(Exception):
    """A problem the user can fix; printed without a traceback."""


class CommandFailed(PublishError):
    def __init__(self, command, returncode, stderr):
        super().__init__(
            f"Command failed ({returncode}): {' '.join(command)}\n{stderr}".rstrip()
        )
        self.command = command


def parse_repository_url(url):
    """(registry host, repository name, region) of an ECR repository URL."""
    match = _REPOSITORY_URL.match(url or "")
    if not match:
        raise PublishError(
            f"'{url}' is not an ECR repository URL "
            "(expected <account>.dkr.ecr.<region>.amazonaws.com/<name>, without scheme or tag)."
        )
    return match["registry"], match["name"], match["region"]


def check_build_commit(build_dir, head):
    """Refuse a Linux build that was not made from the commit being published.

    Returns True when the build was made from a dirty tree (the stamp's second line is "dirty").
    """
    stamp_path = os.path.join(build_dir, BUILD_COMMIT_FILE)
    try:
        with open(stamp_path, encoding="ascii") as handle:
            lines = handle.read().split()
    except (OSError, UnicodeDecodeError):
        lines = []
    if not lines:
        raise PublishError(
            f"{BUILD_COMMIT_FILE} is missing or empty in {build_dir}, so the build cannot be tied to a commit. "
            + BUILD_HINT
        )
    stamped = lines[0].lower()
    if stamped != head.lower():
        raise PublishError(
            f"The Linux build was made from {stamped[:12]} but HEAD is {head[:12]}. " + BUILD_HINT
        )
    return lines[1:2] == ["dirty"]


def validate_tag(tag):
    if not _TAG.match(tag or ""):
        raise PublishError(f"'{tag}' is not a valid Docker tag (letters, digits, '_', '.', '-'; max 128).")


def build_command(dockerfile, context, image):
    return ["docker", "build", "--platform", PLATFORM, "-f", dockerfile, "-t", image, context]


def password_command(region, profile):
    command = ["aws", "ecr", "get-login-password", "--region", region]
    if profile:
        command += ["--profile", profile]
    return command


def login_command(registry):
    return ["docker", "login", "--username", "AWS", "--password-stdin", registry]


def push_command(image):
    return ["docker", "push", image]


def docker_config_file(env):
    """Path of the Docker client config, or None when neither DOCKER_CONFIG nor a home folder is known."""
    folder = env.get("DOCKER_CONFIG")
    if folder:
        return os.path.join(folder, "config.json")
    home = env.get("USERPROFILE") or env.get("HOME")
    return os.path.join(home, ".docker", "config.json") if home else None


def uses_ecr_credential_helper(registry, env):
    """True when the Docker config hands the registry to the Amazon ECR credential helper.

    Tolerant: a missing, unreadable or malformed config means "not configured".
    """
    path = docker_config_file(env)
    if not path:
        return False
    try:
        with open(path, encoding="utf-8-sig") as handle:
            config = json.load(handle)
    except (OSError, ValueError):
        return False
    if not isinstance(config, dict):
        return False
    helpers = config.get("credHelpers")
    if isinstance(helpers, dict) and helpers.get(registry) == ECR_HELPER:
        return True
    return config.get("credsStore") == ECR_HELPER


def login_store_failure_message(registry):
    return (
        "docker login could not store the ECR password. On Windows, Docker Desktop saves logins in "
        "Credential Manager, which rejects secrets over about 2.5 KB, and the ECR password made from "
        "temporary (SSO) credentials is longer. Fix it once by using the Amazon ECR credential helper for "
        "this registry: add\n"
        f'  "credHelpers": {{ "{registry}": "{ECR_HELPER}" }}\n'
        "to %USERPROFILE%\\.docker\\config.json (docker-credential-ecr-login ships with Docker Desktop). "
        "Then run this script again: it skips docker login and uses --profile through AWS_PROFILE. "
        'Details: docs/DEPLOY.md, "ECR credentials on Windows".'
    )


def run_command(command, input_text=None, env=None):
    """Run a command and return its stdout. Raises CommandFailed on a non-zero exit.

    env holds extra variables for the child process; they are added to the current environment.
    """
    child_env = {**os.environ, **env} if env else None
    result = subprocess.run(command, input=input_text, capture_output=True, text=True, env=child_env)
    if result.returncode != 0:
        raise CommandFailed(command, result.returncode, result.stderr.strip())
    return result.stdout


def _parse_args(argv, env):
    parser = argparse.ArgumentParser(description=__doc__.split("\n\n")[0])
    parser.add_argument("--repository-url", default=env.get("HEXFALL_SERVER_REPOSITORY_URL"))
    parser.add_argument("--region", help="default: the region in the repository URL")
    parser.add_argument("--profile", default=env.get("AWS_PROFILE"))
    parser.add_argument("--tag", help="default: the short git SHA of HEAD")
    parser.add_argument("--build-dir", default=DEFAULT_BUILD_DIR)
    parser.add_argument("--allow-dirty", action="store_true",
                        help="publish even with uncommitted changes (the tag then does not identify the code)")
    parser.add_argument("--dry-run", action="store_true",
                        help="print the docker and aws commands without running them")
    return parser.parse_args(argv)


def _run(runner, command, env):
    """Pass env only when there is one, so runners that do not take it keep working."""
    return runner(command, env=env) if env else runner(command)


def publish(args, runner, out, env=None):
    env = os.environ if env is None else env
    if not args.repository_url:
        raise PublishError(
            "Missing repository: pass --repository-url or set HEXFALL_SERVER_REPOSITORY_URL "
            "(the Terraform output server_repository_url)."
        )
    registry, _, url_region = parse_repository_url(args.repository_url)
    # AWS_REGION is deliberately not read: the registry lives in the URL's region and a stray variable would break the login.
    region = args.region or url_region
    if not os.path.isfile(os.path.join(args.build_dir, SERVER_BINARY)):
        raise PublishError(
            f"{SERVER_BINARY} not found in {args.build_dir}. "
            "Build it first: powershell -File tools/build.ps1 -Target LinuxServer"
        )

    git = ["git", "-C", REPO_ROOT]
    tree_dirty = bool(runner(git + ["status", "--porcelain"]).strip())
    if tree_dirty and not args.allow_dirty:
        raise PublishError(
            "The working tree has uncommitted changes, so the tag would not identify the code. "
            "Commit them or pass --allow-dirty."
        )
    head = runner(git + ["rev-parse", "HEAD"]).strip()
    build_dirty = check_build_commit(args.build_dir, head)
    if build_dirty and not args.allow_dirty:
        raise PublishError(
            f"The Linux build was made from a working tree with uncommitted changes, so it is not the code of {head[:12]}. "
            "Commit them and rebuild, or pass --allow-dirty. " + BUILD_HINT
        )
    dirty = tree_dirty or build_dirty
    tag = args.tag or head[:12] + ("-dirty" if dirty else "")
    validate_tag(tag)
    image = f"{args.repository_url}:{tag}"

    build = build_command(DOCKERFILE, args.build_dir, image)
    password = password_command(region, args.profile)
    login = login_command(registry)
    push = push_command(image)

    helper = uses_ecr_credential_helper(registry, env)
    # The ECR helper reads the AWS SDK credential chain, not --profile, so hand the profile over as AWS_PROFILE.
    docker_env = {"AWS_PROFILE": args.profile} if helper and args.profile else None
    helper_note = f"Using the ECR credential helper for {registry}: no docker login."

    if args.dry_run:
        out.write(shlex.join(build) + "\n")
        if helper:
            out.write(f"# {helper_note}\n")
            if docker_env:
                out.write(f"# docker build and push run with AWS_PROFILE={args.profile}\n")
        else:
            out.write(f"{shlex.join(password)} | {shlex.join(login)}\n")
        out.write(shlex.join(push) + "\n")
    else:
        _run(runner, build, docker_env)
        if helper:
            out.write(helper_note + "\n")
        else:
            token = runner(password).strip()
            try:
                runner(login, input_text=token)
            except CommandFailed as error:
                if any(text in str(error).lower() for text in _LOGIN_STORE_FAILURES):
                    raise PublishError(login_store_failure_message(registry)) from error
                raise
        _run(runner, push, docker_env)

    out.write(f"Image: {image}\n")
    out.write(f"Next: terraform -chdir=infra/envs/dev apply -var server_image_tag={tag}\n")


def main(argv=None, env=None, runner=run_command, out=None, err=None):
    env = os.environ if env is None else env
    out = out or sys.stdout
    err = err or sys.stderr
    try:
        publish(_parse_args(argv, env), runner, out, env)
    except PublishError as error:
        err.write(f"error: {error}\n")
        return 2
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
