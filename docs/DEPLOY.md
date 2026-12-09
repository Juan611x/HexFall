# Deploying the WebGL client

The client is hosted on S3 + CloudFront (design: [client-hosting journal](journal/client-hosting.md)). Terraform creates the infrastructure and `tools/deploy_webgl.py` publishes each build.

> **Status:** deploys run **by hand** from a developer machine. Automated deployment (CI/CD) is parked: the lab account gives GitHub Actions no way to authenticate to AWS (see [CI/CD status](#cicd-status)). Pull request checks (`ci.yml`) still run, because they never touch AWS.

## The flow at a glance

```
Once per AWS account     1. Bootstrap ............ state bucket            (infra/bootstrap, local state)
Once per environment     2. Infrastructure ....... bucket + CloudFront     (infra/envs/<env>, state in S3)
Every new game build     3. Build ................ tools/build.ps1 -Target WebGL   (Unity closed)
                         4. Publish .............. tools/deploy_webgl.py   (upload + invalidate)
                         5. Check ................ open the URL
```

Infrastructure changes (Terraform code under `infra/`) mean re-running step 2. A new game build is only steps 3 to 5.

| What | Where |
|---|---|
| Bootstrap state | `infra/bootstrap/terraform.tfstate` on the machine that applied it (git-ignored) |
| Environment state | S3 bucket `<project>-tfstate-<account-id>`, key `hexfall/<env>/client.tfstate` |
| Backend settings | `infra/envs/<env>/backend.hcl` (git-ignored; copy of `backend.hcl.example`) |
| Bucket name, distribution id, URL | `terraform -chdir=infra/envs/<env> output` |
| Build output | `game/Builds/WebGL` (git-ignored) |

## Before you start

You need an AWS account, Terraform 1.10 or later, the AWS CLI and Python 3. The commands below use the lab account's profile `commit-lab` ([AWS_ENVIRONMENT.md](AWS_ENVIRONMENT.md)) as the example; use your own profile name in another account. Outside the lab, also remove `permissions_boundary_name = "StudentBoundary"` from `infra/envs/dev/main.tf`, since that policy only exists in the lab.

The Terraform providers do not name a profile, so the shell must select it. Without it Terraform falls back to the default credential chain and fails with `InvalidClientTokenId` if those credentials are stale.

```powershell
# Windows PowerShell
aws sso login --profile commit-lab
$env:AWS_PROFILE = "commit-lab"
aws sts get-caller-identity   # must show the account you deploy to
```

```bash
# bash / zsh
aws sso login --profile commit-lab
export AWS_PROFILE=commit-lab
aws sts get-caller-identity
```

All commands below run from the repository root.

### ECR credentials on Windows

Needed only to push the match server image ([Match server](#match-server-layer-2)). Without it, `docker login` fails with:

```text
Error saving credentials: error storing credentials - err: exit status 1, out: `The stub received bad data.`
```

**Why**: Docker Desktop saves logins in Windows Credential Manager, which rejects secrets over about 2.5 KB. The ECR password made from temporary (SSO) credentials is longer, so it fails on every login. The fix is to let the Amazon ECR credential helper fetch a fresh token on every push or pull. Nothing is stored and `docker login` is not needed (the helper cannot store logins, so `docker login` would fail).

1. Check the helper exists. It ships with Docker Desktop in `C:\Program Files\Docker\Docker\resources\bin`:

   ```powershell
   where.exe docker-credential-ecr-login
   ```

2. Get the registry host: the part of the repository URL before the first `/`.

   ```powershell
   (terraform -chdir=infra/envs/dev output -raw server_repository_url).Split("/")[0]
   ```

3. Add a `credHelpers` entry to `%USERPROFILE%\.docker\config.json`. Keep the other keys (for example `"credsStore": "desktop"`):

   ```json
   {
     "credHelpers": {
       "<account id>.dkr.ecr.<region>.amazonaws.com": "ecr-login"
     }
   }
   ```

4. Select the AWS profile in the shell (`$env:AWS_PROFILE = "commit-lab"`, see above). The helper reads the standard AWS credential chain, not the `--profile` flag. `tools/publish_server_image.py` sets `AWS_PROFILE` from `--profile` for its own docker calls; a manual `docker push` needs the variable set.

5. Check it. In PowerShell 5.1 pipe through `cmd` (no space before the `|`), because PowerShell 5.1 adds a byte-order mark that the helper cannot parse:

   ```powershell
   cmd /c "echo <registry>| docker-credential-ecr-login get"   # prints JSON with Username "AWS"
   docker pull <server_repository_url>:<tag>                    # works without docker login
   ```

   Setting `$OutputEncoding = [System.Text.UTF8Encoding]::new($false)` first also works. Docker itself is not affected. The helper always prints the generic `credentials not found in native keychain`; the real error is in `%USERPROFILE%\.ecr\log\ecr-login.log`.

**macOS and Linux**: the same `credHelpers` entry in `~/.docker/config.json` works. Install the helper with your package manager (for example `brew install docker-credential-helper-ecr` or `apt install amazon-ecr-credential-helper`); the `docker login` size problem is Windows-only, so the script's login also works there without it.

## 1. Bootstrap (once per account)

Creates the bucket that holds Terraform state for every other configuration. It keeps its own state locally, which is why a person applies it once.

```bash
terraform -chdir=infra/bootstrap init
terraform -chdir=infra/bootstrap apply
terraform -chdir=infra/bootstrap output state_bucket_name
```

The local state file (`infra/bootstrap/terraform.tfstate`) is git-ignored. Keep it somewhere safe, or you cannot change the bootstrap later.

CI access (OIDC provider, CI role and policy) is behind `enable_ci_access`, off by default. Leave it off in the lab account; see [CI/CD status](#cicd-status).

## 2. Infrastructure for an environment

Copy the backend example and replace `<account-id>` with the account id (the end of `state_bucket_name`). `backend.hcl` is git-ignored because it names the account.

```powershell
# Windows PowerShell
Copy-Item infra/envs/dev/backend.hcl.example infra/envs/dev/backend.hcl
```

```bash
# bash / zsh
cp infra/envs/dev/backend.hcl.example infra/envs/dev/backend.hcl
```

Then, in either shell:

```bash
terraform -chdir=infra/envs/dev init "-backend-config=backend.hcl"   # quotes: PowerShell splits -flag=a.b otherwise
terraform -chdir=infra/envs/dev plan
terraform -chdir=infra/envs/dev apply
terraform -chdir=infra/envs/dev output url
```

Re-run `apply` only when the infrastructure code changes. A new game build does not need it.

## 3. Build

With the Unity editor closed ([BUILD.md](BUILD.md)):

```powershell
powershell -File tools/build.ps1 -Target WebGL
```

Restore the files a batch build re-serializes before committing anything (BUILD.md, "Build side effects").

## 4. Publish

```powershell
# Windows PowerShell
$env:HEXFALL_ENVIRONMENT = "dev"
$env:HEXFALL_REGION = "eu-west-1"
$Bucket = terraform -chdir=infra/envs/dev output -raw bucket_name
$Dist = terraform -chdir=infra/envs/dev output -raw distribution_id
$env:HEXFALL_REGION = terraform -chdir=infra/envs/dev output -raw aws_region
$env:HEXFALL_COGNITO_USER_POOL_ID = terraform -chdir=infra/envs/dev output -raw cognito_user_pool_id
$env:HEXFALL_COGNITO_CLIENT_ID = terraform -chdir=infra/envs/dev output -raw cognito_client_id
$env:HEXFALL_API_BASE_URL = terraform -chdir=infra/envs/dev output -raw name_check_url

python tools/deploy_webgl.py --build-dir game/Builds/WebGL --bucket $Bucket --distribution-id $Dist --dry-run
python tools/deploy_webgl.py --build-dir game/Builds/WebGL --bucket $Bucket --distribution-id $Dist
```

```bash
# bash / zsh
export HEXFALL_ENVIRONMENT=dev HEXFALL_REGION=eu-west-1
BUCKET=$(terraform -chdir=infra/envs/dev output -raw bucket_name)
DIST=$(terraform -chdir=infra/envs/dev output -raw distribution_id)
export HEXFALL_REGION=$(terraform -chdir=infra/envs/dev output -raw aws_region)
export HEXFALL_COGNITO_USER_POOL_ID=$(terraform -chdir=infra/envs/dev output -raw cognito_user_pool_id)
export HEXFALL_COGNITO_CLIENT_ID=$(terraform -chdir=infra/envs/dev output -raw cognito_client_id)
export HEXFALL_API_BASE_URL=$(terraform -chdir=infra/envs/dev output -raw name_check_url)

python tools/deploy_webgl.py --build-dir game/Builds/WebGL --bucket "$BUCKET" --distribution-id "$DIST" --dry-run
python tools/deploy_webgl.py --build-dir game/Builds/WebGL --bucket "$BUCKET" --distribution-id "$DIST"
```

The Cognito and name check values come from `terraform output`, so apply the infrastructure first.

> **The variables live only in the current shell session.** A new terminal starts empty, so repeat the block above (or at least the `HEXFALL_*` lines) before every publish. **Empty Cognito values publish without any error**: the game then falls back to the in-memory fake accounts and nobody can really sign up. An empty `HEXFALL_API_BASE_URL` also publishes silently: guests then enter without the name check.

Check the values before running `deploy_webgl.py`:

```powershell
# Windows PowerShell
"AWS_PROFILE=$env:AWS_PROFILE"
"HEXFALL_REGION=$env:HEXFALL_REGION"
"HEXFALL_COGNITO_USER_POOL_ID=$env:HEXFALL_COGNITO_USER_POOL_ID"
"HEXFALL_COGNITO_CLIENT_ID=$env:HEXFALL_COGNITO_CLIENT_ID"
"HEXFALL_API_BASE_URL=$env:HEXFALL_API_BASE_URL"
"Bucket=$Bucket"
"Distribution=$Dist"
```

```bash
# bash / zsh
echo "AWS_PROFILE=$AWS_PROFILE"
echo "HEXFALL_REGION=$HEXFALL_REGION"
echo "HEXFALL_COGNITO_USER_POOL_ID=$HEXFALL_COGNITO_USER_POOL_ID"
echo "HEXFALL_COGNITO_CLIENT_ID=$HEXFALL_COGNITO_CLIENT_ID"
echo "HEXFALL_API_BASE_URL=$HEXFALL_API_BASE_URL"
echo "Bucket=$BUCKET"
echo "Distribution=$DIST"
```

All seven lines must have a value.

Run it only after the build has finished: `build.ps1` prints `HEXFALL_BUILD_RESULT Succeeded`. A half-written build (for example a 0-byte `WebGL.wasm.br`) would be published as is.

`--dry-run` prints every command without running it. Folders ending in `_DoNotShip` (Unity debug output such as Burst symbols) are never uploaded. `HEXFALL_BUCKET` and `HEXFALL_DISTRIBUTION_ID` can replace the flags.

Order of operations: assets, then `config.json` and `index.html` (never cached), then deletion of files no longer in the build, then a `/*` invalidation.

`config.json` is generated from `HEXFALL_ENVIRONMENT`, `HEXFALL_REGION`, `HEXFALL_API_BASE_URL`, `HEXFALL_REALTIME_URL`, `HEXFALL_COGNITO_USER_POOL_ID` and `HEXFALL_COGNITO_CLIENT_ID`; unset values become empty strings. The client fetches it at startup, next to `index.html`. When `region`, `cognito.userPoolId` and `cognito.clientId` are all set it signs players in through Amazon Cognito; otherwise it uses the in-memory fake accounts. The Unity Editor reads a local `config.json` instead (see below), so it uses the fake accounts only when that file has no Cognito values. Backend URLs can be changed without rebuilding the game.

An optional `matchServer` section (`{"address": "192.168.1.20", "port": 7777}`) tells the lobby which game server "Find match" connects to. Two more optional fields describe a server behind TLS: `secure` (boolean, default `false`) connects over `wss://`, and `path` (default `/`) is the WebSocket URL path. For a server reached through CloudFront on the same host as the page: `{"address": "dxxxx.cloudfront.net", "port": 443, "secure": true, "path": "/match"}`. The path must start with `/` (anything else falls back to `/`) and must equal the `-wsPath` the server was started with, because the server matches it exactly. When `secure` is `true` the address must be a host name that the certificate covers. Missing fields keep the plain `ws://<address>:<port>/` behavior. It is written only when `HEXFALL_MATCH_SERVER_ADDRESS` and/or `HEXFALL_MATCH_SERVER_PORT` are set (the port must be a number from 1 to 65535); a missing address or port falls back to `127.0.0.1` and `7777`, and an older `config.json` without the section behaves the same way.

Outside WebGL the game reads `config.json` from disk instead of fetching it: next to the executable in a standalone build, and in the `game/` project folder (git-ignored) in the Editor. The file is optional; without it the defaults above apply and the in-memory fake accounts are used.

## 5. Check

Open the `url` output. CloudFront can take a few minutes to serve a brand-new distribution and to apply an invalidation. Audio starts after the first click.

```powershell
# Windows PowerShell (curl.exe, not the curl alias of Invoke-WebRequest)
$Url = terraform -chdir=infra/envs/dev output -raw url
curl.exe -sI "$Url/"                     # first line: HTTP/1.1 200 or HTTP/2 200
curl.exe -sI "$Url/Build/WebGL.wasm.br"  # must include content-encoding: br
curl.exe -s "$Url/config.json"           # environment "dev", region "eu-west-1", cognito ids filled in
```

```bash
# bash / zsh
URL=$(terraform -chdir=infra/envs/dev output -raw url)
curl -sI "$URL/" | head -1
curl -sI "$URL/Build/WebGL.wasm.br" | grep -i content-encoding
curl -s "$URL/config.json"
```

`config.json` must show a non-empty `cognito.userPoolId`, `cognito.clientId` and `apiBaseUrl` (the name check URL, ending in `.lambda-url.eu-west-1.on.aws/`), not only `environment` and `region`. Empty ids mean the build was published with the fake accounts; set the variables and publish again. Then try the accounts as described in [Accounts (Cognito)](#accounts-cognito).

## Releases

Builds are published as GitHub Release assets, never committed. One build works in any environment because it reads `config.json` at startup.

**Package a build** (after step 3, once it printed `HEXFALL_BUILD_RESULT Succeeded`):

```powershell
# Windows PowerShell
$Version = "v0.1.0"
$Items = Get-ChildItem game/Builds/WebGL | Where-Object { $_.Name -notlike "*_DoNotShip" }
Compress-Archive -Path $Items.FullName -DestinationPath "HexFall-WebGL-$Version.zip" -Force
```

```bash
# bash / zsh
VERSION=v0.1.0
(cd game/Builds/WebGL && zip -r "../../../HexFall-WebGL-$VERSION.zip" . -x '*_DoNotShip/*')
```

Unity writes debug folders ending in `_DoNotShip` (for example Burst symbols) inside the build output; the commands above leave them out, as the publish step does. The build has no `config.json`: the publish step generates it for each environment.

**Publish the release**: tag the commit the build came from (`git tag v0.1.0`, then `git push origin v0.1.0`), open **Releases → Draft a new release** on GitHub, choose the tag and attach the zip. Note the Unity version and the commit in the release notes.

**Use a release**: unzip it anywhere and pass that folder to the publish step, `python tools/deploy_webgl.py --build-dir <unzipped folder> --bucket ... --distribution-id ...` (step 4). No Unity installation is needed.

## Match server (layer 2)

The dedicated match server runs as a container on AWS Fargate behind an ALB. The browser reaches it over WSS through the same CloudFront distribution as the client (a `/match` behavior that forwards to the ALB), so there is no custom domain and no extra certificate. Terraform owns the infrastructure and the task definition; the image is published separately and Terraform is told which tag to run.

**Prerequisites**: Docker Desktop running, the **Linux Dedicated Server Build Support** module for the editor ([BUILD.md](BUILD.md#container-image-linux-server)), and an AWS CLI profile with ECR access (`commit-lab` below). **On Windows, set up the ECR credential helper once** ([ECR credentials on Windows](#ecr-credentials-on-windows)); the publish script then skips `docker login` and says so.

**Release order** (everything from the same git SHA, with a clean working tree):

```powershell
# Windows PowerShell
# 1. Build the Linux server (Unity closed): game/Builds/LinuxServer/HexFallServer.x86_64 plus build-commit.txt
powershell -File tools/build.ps1 -Target LinuxServer

# 2. Build and push the image; the tag is the 12-character git SHA. Prints the next command.
python tools/publish_server_image.py --repository-url <server_repository_url> --profile commit-lab
#    Add --dry-run to print the docker and aws commands without running them.

# 3. Roll the service to that image
terraform -chdir=infra/envs/dev apply -var server_image_tag=<sha>

# 4. Build the client and publish it, pointing it at the CloudFront domain
powershell -File tools/build.ps1 -Target WebGL
$env:HEXFALL_MATCH_SERVER_ADDRESS = "<match_server_address>"   # the dxxxx.cloudfront.net host, no scheme: terraform output -raw match_server_address
$env:HEXFALL_MATCH_SERVER_PORT = "443"
$env:HEXFALL_MATCH_SERVER_SECURE = "true"
$env:HEXFALL_MATCH_SERVER_PATH = "/match"
python tools/deploy_webgl.py --build-dir game/Builds/WebGL --bucket <bucket_name> --distribution-id <distribution_id>
```

```bash
# bash / zsh (step 1 is the same PowerShell command: the build script is PowerShell)
# 2.
python tools/publish_server_image.py --repository-url <server_repository_url> --profile commit-lab
# 3.
terraform -chdir=infra/envs/dev apply -var server_image_tag=<sha>
# 4. (after building the client)
export HEXFALL_MATCH_SERVER_ADDRESS=<match_server_address> HEXFALL_MATCH_SERVER_PORT=443
export HEXFALL_MATCH_SERVER_SECURE=true HEXFALL_MATCH_SERVER_PATH=/match
python tools/deploy_webgl.py --build-dir game/Builds/WebGL --bucket <bucket_name> --distribution-id <distribution_id>
```

`build.ps1 -Target LinuxServer` also writes `build-commit.txt` next to the binary: the full HEAD commit, plus a second line `dirty` when `git status` listed changes when the build started. `publish_server_image.py` refuses a build without that file or made from another commit, always: there is no override, so commit first and build after (a later commit makes the build stale and means building again). A build made from a dirty tree (even if the tree is clean by now) is refused too, unless you pass `--allow-dirty`. With `--allow-dirty` and no `--tag`, the tag gets a `-dirty` suffix (a dirty tree or a dirty build) so it never takes the clean tag of that commit; the printed `terraform apply` line carries whichever tag was pushed.

**Smoke test the container before pushing** (Docker Desktop running; `<image>` is any local tag, for example `hexfall-server:local`):

```powershell
# Windows PowerShell
docker build --platform linux/amd64 -f server/Dockerfile -t hexfall-server:local game/Builds/LinuxServer
docker run --rm -p 7777:7777 hexfall-server:local
# in a second terminal (curl.exe, not the PowerShell alias):
curl.exe -i http://127.0.0.1:7777/match
curl.exe -i --max-time 3 -H "Connection: Upgrade" -H "Upgrade: websocket" -H "Sec-WebSocket-Version: 13" -H "Sec-WebSocket-Key: dGhlIHNhbXBsZSBub25jZQ==" http://127.0.0.1:7777/match
curl.exe -i --max-time 3 -H "Connection: Upgrade" -H "Upgrade: websocket" -H "Sec-WebSocket-Version: 13" -H "Sec-WebSocket-Key: dGhlIHNhbXBsZSBub25jZQ==" http://127.0.0.1:7777/other
```

```bash
# bash / zsh
docker build --platform linux/amd64 -f server/Dockerfile -t hexfall-server:local game/Builds/LinuxServer
docker run --rm -p 7777:7777 hexfall-server:local
# in a second terminal:
curl -i http://127.0.0.1:7777/match
curl -i --max-time 3 -H "Connection: Upgrade" -H "Upgrade: websocket" -H "Sec-WebSocket-Version: 13" -H "Sec-WebSocket-Key: dGhlIHNhbXBsZSBub25jZQ==" http://127.0.0.1:7777/match
curl -i --max-time 3 -H "Connection: Upgrade" -H "Upgrade: websocket" -H "Sec-WebSocket-Version: 13" -H "Sec-WebSocket-Key: dGhlIHNhbXBsZSBub25jZQ==" http://127.0.0.1:7777/other
```

Expected:

- The container log shows `[Server] Listening on 0.0.0.0:7777 (WebSockets)`. A container that exits at start-up with a missing shared library needs that library added to `server/Dockerfile`.
- A plain GET (no upgrade headers) answers `400 Bad Request` on any path: the transport checks the headers before the path. This is also what the ALB health check relies on (matcher `400` on `/match`).
- A proper upgrade request on `/match` answers `101 Switching Protocols` (curl then waits for frames, hence `--max-time`); on another path it answers `404`, because the server matches the path exactly.

Then stop it (Ctrl+C) and push with step 2.

The image is pushed before `terraform apply` so the task definition never points at a tag that does not exist, and the client is published last so no visitor is sent to a server that is not running yet.

**First time (bootstrap order).** The ECR repository must exist before an image can be pushed, and the task definition must not name an image that is not there. So `server_image_tag` defaults to empty: with it empty the apply creates the repository, the ALB, the target group, the cluster, the log group and the CloudFront route, but no task definition and no service.

1. `terraform -chdir=infra/envs/dev apply` (empty tag; also adds the `/match` behavior to the distribution, which takes a few minutes to deploy).
2. `terraform -chdir=infra/envs/dev output -raw server_repository_url`, then build and push the image (steps 1 and 2 above).
3. `terraform -chdir=infra/envs/dev apply -var server_image_tag=<sha> -var server_desired_count=1` creates the service and starts one task.

**Run and stop.** The service exists only while a tag is given, and `server_desired_count` (default 0) decides whether a task runs:

```bash
# start (or roll to a new image)
terraform -chdir=infra/envs/dev apply -var server_image_tag=<sha> -var server_desired_count=1
# stop paying for the task, keep everything else
terraform -chdir=infra/envs/dev apply -var server_image_tag=<sha> -var server_desired_count=0
```

Pass the same tag when stopping: omitting it removes the service and the task definition (also fine, the next apply recreates them). Variables do not persist between runs, so repeat both on every apply, or put them in a git-ignored `terraform.tfvars`.

**Cost.** The ALB bills by the hour for as long as it exists, running task or not (a few dollars a month in `eu-west-1`); a running 1 vCPU / 2 GiB Fargate task bills per second on top. `terraform destroy` removes everything, including the ECR repository with its images (`force_delete` is on in dev).

**Terraform outputs** (`terraform -chdir=infra/envs/dev output`): `server_repository_url` (ECR repository, input of `publish_server_image.py`), `match_server_address` (the CloudFront host for `HEXFALL_MATCH_SERVER_ADDRESS`; the same value as `distribution_domain_name`), `alb_dns_name` (the ALB itself; it only answers requests that come through CloudFront), `server_cluster_name` and `server_service_name` (empty until a tag is applied), plus the existing `bucket_name` and `distribution_id`.

**Routing.** The viewer connects to `wss://<match_server_address>/match`. CloudFront matches the `/match` path (the path without any query string) to the ALB origin, caching disabled and every viewer header forwarded (the `AllViewer` managed policy, which AWS names for WebSocket so the `Sec-WebSocket-*` headers reach the server), HTTPS only on the viewer side; CloudFront reaches the ALB over plain HTTP on port 80. The ALB accepts port 80 only from the CloudFront origin-facing address list and forwards `/match` to the task on 7777 only with the origin secret header (below); anything else gets 404. The ALB idle timeout is 3600 seconds, but CloudFront closes a WebSocket that stays silent for its own idle limit, so a quiet match depends on game traffic or heartbeats (check this in the browser test).

**Origin secret.** The ALB is reachable from the internet in principle (the security group only admits CloudFront's address list, but every CloudFront distribution in the world is in that list). So CloudFront adds a custom origin header `X-HexFall-Origin-Verify` to the `/match` origin and the ALB listener rule forwards `/match` only when the header carries the secret; everything else gets the default 404. Terraform generates the secret (`random_password.origin_verify` in `infra/envs/dev`, 40 letters and digits) and gives the same value to both modules; it is never an output, never needs typing, and lives in the state (sensitive) and in the distribution's origin configuration. ALB health checks go straight from the ALB to the targets and do not pass through listener rules, so they need no header. Rotate it with `terraform -chdir=infra/envs/dev apply -replace=random_password.origin_verify`: the ALB rule updates at once while the distribution takes a few minutes to deploy, so `/match` answers 404 for that window (do it between matches). This is a shared secret on a plain-HTTP hop, not strong authentication; layer 3 revisits the hop with a custom domain and TLS.

**Deployments.** The service has a deployment circuit breaker with rollback: if a new task keeps failing to start or to pass its health check, ECS stops the deployment and goes back to the last completed task definition instead of retrying forever. `apply` waits for the deployment to settle (`wait_for_steady_state`, default true), so a rolled-back deployment fails the apply with a message instead of passing silently; this can take several minutes (the grace period is 120 seconds, and the provider gives up at 20 minutes). Set `wait_for_steady_state = false` on the module to return at once. Deployments use minimum healthy 0% and maximum 100%: the single match server stops before its replacement starts (a short gap with no server per deploy; there is only one task by design, and a second one would split players over two servers), and a rollback needs the previous task definition and image, so the previous tag must still be in ECR.

**ECR retention.** Untagged images expire after 7 days; tagged images beyond the newest 30 (by push time) expire. The running tag, and the one a rollback would use, are the newest pushes, so they are not at risk; but Fargate pulls the image at every task start, so do not keep a service on a tag that is more than 30 pushes old (publish again, or raise `image_retention_count`). Pushing 31 builds of other commits while an old tag runs would remove it.

**If apply fails.** Two lab-specific failures are possible on the first apply:

- **ELB service-linked role.** Creating the first ALB in an account also creates the `AWSServiceRoleForElasticLoadBalancing` service-linked role, and the lab only allows service-linked roles for ECS and EFS. Check with `aws iam get-role --role-name AWSServiceRoleForElasticLoadBalancing --profile commit-lab`: if it exists, the ALB creates fine; if not and the apply fails on `aws_lb`, ask the lab admins to create it.
- **AccessDenied when a task starts.** The task execution role is created by Terraform as `student-hexfall-dev-server-exec` with `StudentBoundary`; if the boundary denies the ECR pull or CloudWatch Logs actions the role needs, the task stops with an `AccessDenied` in its stopped reason (ECS console, service events). Switch to the pre-provisioned role with one variable: `terraform -chdir=infra/envs/dev apply -var server_image_tag=<sha> -var server_desired_count=1 -var server_execution_role_arn=arn:aws:iam::<account id>:role/studentEcsTaskExecutionRole`. That skips creating `student-hexfall-dev-server-exec` (Terraform removes it if it already exists); repeat the variable on every apply.

The ECR repository has immutable tags: pushing a tag that already exists fails, so each build needs a new commit (or an explicit new `--tag`). After pulling this change, run `terraform -chdir=infra/envs/dev init "-backend-config=backend.hcl"` once: it adds the `hashicorp/random` provider.

**One value must match on both sides**: the container's `-wsPath` (default `/match`, set in `server/Dockerfile`) must equal `HEXFALL_MATCH_SERVER_PATH` (`matchServer.path` in `config.json`). The server compares the path exactly and answers any other with 404, and CloudFront forwards the path unchanged.

`HEXFALL_MATCH_SERVER_SECURE` accepts only `true` or `false`; the path must start with `/` and contain no whitespace, control characters, `?` or `#` (the same rule as the client). Leave these variables unset to keep the local-server defaults (`ws://localhost:7777`).

`deploy_webgl.py` stays S3 and CloudFront only: it never builds or pushes the image.

## Accounts (Cognito)

Player accounts live in the Cognito user pool `hexfall-dev-players` (design: [DD-014](DESIGN_DECISIONS.md#dd-014-cognito-user-pool-called-directly-by-the-client) and the [authentication journal](journal/authentication.md)). Terraform creates it with the rest of `infra/envs/dev`; the deploy script only copies its ids into `config.json`.

### Smoke test in the browser

After a publish, open the `url` output and walk through:

1. **Sign up** with a real email you can read, a wizard name and a password with 8+ characters, upper and lower case, a number and a symbol.
2. An email titled **HexFall verification code** arrives (check spam; the default sender is limited to about 50 emails a day). Enter the code: you land in the lobby.
3. **Log out and log in** again with the same email and password: lobby.
4. **Wrong password**: log in with a bad one. The message is `Incorrect email or password.`
5. **Closed tab before verifying**: sign up with another email, close the tab without entering the code, reopen the page and log in. The game sends a fresh code and opens the Verify screen; enter it and you land in the lobby.
6. **Reload keeps the session**: while in the lobby, reload the page (F5). You land in the lobby again, not on the title screen.
7. **Log out, then reload**: log out and reload. The title screen shows.
8. **Forgot password**: on Login choose **Forgot password?**. Enter the email, read the code from the email, enter it with a new password: the game signs you in and opens the lobby. Log out and log in with the new password to confirm.
9. **Duplicate wizard name**: sign up with the wizard name `Merlin`, then try another email with `merlin`. The register screen shows `That wizard name is already taken.` (see [Unique wizard names](#unique-wizard-names)).
10. **Guest with a registered name**: on the title screen choose **PLAY AS GUEST**, type `Merlin` (a registered name, any capitalisation) and press enter. The button shows `CHECKING...`, then the screen shows `That wizard name is already taken.` Press the random-name button a few times: each name appears after a short check and entering with it opens the lobby.

If sign-up never sends an email, check `config.json` first (previous section): the game is probably using the fake accounts.

### View and reset users

Console: Amazon Cognito in `eu-west-1` → user pool `hexfall-dev-players` → **Users**. Status `Confirmed` means the code was entered; `Unconfirmed` means sign-up finished but verification did not.

CLI (same profile as the rest of this runbook):

```powershell
# Windows PowerShell
$PoolId = terraform -chdir=infra/envs/dev output -raw cognito_user_pool_id
aws cognito-idp list-users --region eu-west-1 --user-pool-id $PoolId `
  --query "Users[].{email:Attributes[?Name=='email']|[0].Value,wizard:Attributes[?Name=='preferred_username']|[0].Value,status:UserStatus}" --output table

# Delete a test account so the email can sign up again
aws cognito-idp admin-delete-user --region eu-west-1 --user-pool-id $PoolId --username someone@example.com
```

```bash
# bash / zsh
POOL_ID=$(terraform -chdir=infra/envs/dev output -raw cognito_user_pool_id)
aws cognito-idp list-users --region eu-west-1 --user-pool-id "$POOL_ID"   --query "Users[].{email:Attributes[?Name=='email']|[0].Value,wizard:Attributes[?Name=='preferred_username']|[0].Value,status:UserStatus}" --output table

# Delete a test account so the email can sign up again
aws cognito-idp admin-delete-user --region eu-west-1 --user-pool-id "$POOL_ID" --username someone@example.com
```

The sign-in name is the email address. Deleting a user is permanent.

### Unique wizard names

The apply also creates the Pre Sign-up trigger ([DD-018](DESIGN_DECISIONS.md#dd-018-unique-wizard-names-reserved-by-a-pre-sign-up-trigger)): the DynamoDB table `hexfall-dev-wizard-names`, the Lambda `hexfall-dev-names-trigger`, its log group and the IAM role `student-hexfall-dev-names-trigger` (with the `StudentBoundary` boundary). If the apply fails creating the role or the table with an access-denied error, the boundary denies that action: stop and see the risk in the [authentication journal](journal/authentication.md).

Accounts created before this change are not in the table, so their names are not reserved. Delete the old test users (previous section) before testing, or a new player could take their names.

Check it by signing up twice with the same wizard name (any capitalisation) and different emails: the second shows `That wizard name is already taken.`

See the reservations:

```bash
aws dynamodb scan --region eu-west-1 --table-name hexfall-dev-wizard-names --query "Items[].{name:name.S,owner:owner_email.S,created:created_at.S}" --output table
```

Trigger logs are in CloudWatch under `/aws/lambda/hexfall-dev-names-trigger`.

### Guest name check

The same apply creates the guest name check ([DD-021](DESIGN_DECISIONS.md#dd-021-guest-names-checked-through-a-public-lambda-function-url)): the Lambda `hexfall-dev-name-check`, its log group, the role `student-hexfall-dev-name-check` (`StudentBoundary`, read-only on the names table), a public **Lambda Function URL** limited by CORS to the client origin, and two resource-based permissions that make the URL public. If the apply fails creating the URL or a permission with an access-denied error, the lab denies public Function URLs: stop and use the fallback in DD-021 (an API Gateway HTTP API over the same Lambda).

The client reads the URL from `apiBaseUrl` in `config.json`, so publish with `HEXFALL_API_BASE_URL` set (step 4). Check the endpoint directly:

```powershell
# Windows PowerShell
$Api = terraform -chdir=infra/envs/dev output -raw name_check_url
curl.exe -s "${Api}names/Merlin"      # {"name": "Merlin", "available": false} once Merlin has signed up
curl.exe -s "${Api}names/Free_Name"   # {"name": "Free_Name", "available": true}
curl.exe -s "${Api}names/no"          # {"error": "InvalidWizardName"}
```

```bash
# bash / zsh
API=$(terraform -chdir=infra/envs/dev output -raw name_check_url)
curl -s "${API}names/Merlin"
curl -s "${API}names/Free_Name"
curl -s "${API}names/no"
```

The output ends with a slash, so append the path without another one. Logs are under `/aws/lambda/hexfall-dev-name-check`.

## Tearing down an environment

```bash
terraform -chdir=infra/envs/dev destroy
```

`force_destroy` is on in dev, so the bucket is emptied and removed with its files. CloudFront takes a few minutes to disable and delete the distribution. The state bucket is protected (`prevent_destroy`) and is not touched; removing it means editing the bootstrap on purpose.

## Troubleshooting

| Symptom | Cause | Fix |
|---|---|---|
| `InvalidClientTokenId` on `plan` | No profile selected; Terraform used stale default credentials | `$env:AWS_PROFILE = "commit-lab"` (or `export`) |
| `ExpiredToken` / `Token has expired` | The SSO session ended (it lasts hours) | `aws sso login --profile commit-lab` |
| `Inconsistent dependency lock file` or `provider hashicorp/random` missing after pulling | The match server origin secret added the `random` provider | Re-run `terraform -chdir=infra/envs/dev init "-backend-config=backend.hcl"` |
| `Module not installed` after pulling infra changes | A new module (for example `user-pool`) was added since the last `init` | Re-run `terraform -chdir=infra/envs/dev init "-backend-config=backend.hcl"` |
| Sign-up never sends an email code | `config.json` has empty Cognito ids, so the client uses the fake accounts | Set the `HEXFALL_COGNITO_*` variables (new shell?) and publish again |
| `No positional arguments are expected` | PowerShell split `-backend-config=backend.hcl` at the dot | Quote it: `"-backend-config=backend.hcl"` |
| `AccessDenied` creating IAM resources | The lab only allows roles/policies `student-*`; no OIDC providers or users | Expected; see [CI/CD status](#cicd-status) |
| `S3 bucket "hexfall-tfstate-<account>" does not exist` on `init` | The account was wiped and the state bucket went with it | Start again from [Bootstrap](#1-bootstrap-once-per-account); move the stale `infra/bootstrap/terraform.tfstate` aside first, it still lists the deleted bucket |
| `EntityAlreadyExists` (409) creating a resource, for example `student-hexfall-dev-name-check` | The resource survived while the state was lost, so Terraform tries to create it again | Adopt it instead of deleting it: `terraform -chdir=infra/envs/dev import <address> <name>` (the address is in the error, e.g. `module.auth.aws_iam_role.name_check`), then `apply` again |
| `docker login` fails with `The stub received bad data` | Docker stores the ECR password in Windows Credential Manager, which rejects secrets over 2560 bytes; ECR passwords from SSO credentials are longer | Set up the ECR credential helper once: [ECR credentials on Windows](#ecr-credentials-on-windows) (`"credHelpers": { "<registry>": "ecr-login" }` in `%USERPROFILE%\.docker\config.json`) |
| `credentials not found in native keychain` from `docker-credential-ecr-login get` or on `docker push` | The helper hides the real error. When you test by hand in PowerShell 5.1 it is a byte-order mark in the piped registry name; otherwise usually no AWS profile or an expired SSO session | Read `%USERPROFILE%\.ecr\log\ecr-login.log`; use `cmd /c "echo <registry>\| docker-credential-ecr-login get"`; set `$env:AWS_PROFILE` and run `aws sso login` |
| The page shows the previous build | CloudFront or the browser cache | Wait 1–2 minutes for the invalidation; hard refresh (Ctrl+F5) |
| `403 AccessDenied` (XML) for a file | The file is not in the bucket (no `s3:ListBucket`, so missing files answer 403, not 404) | Check the path in the build and re-run publish |
| The game fails to load, `.wasm` errors in the console | Wrong `Content-Encoding`/`Content-Type` on an object, or a half-written build was published | Re-run publish after a finished build; check headers with `curl.exe -sI` |
| Settings files show as modified after a build | Batch builds re-serialize them | `git restore game/Assets/Settings game/ProjectSettings/ProjectSettings.asset` and delete `game/Data` (BUILD.md) |

## CI/CD status

Parked on 2026-11-18. The pipeline code exists and its tests pass, but it cannot authenticate to AWS in the lab account:

| Tried | Result |
|---|---|
| Create the GitHub OIDC provider (`iam:CreateOpenIDConnectProvider`) | `AccessDenied`: no identity-based policy allows it |
| Reuse an existing provider | none in the account (`list-open-id-connect-providers` is empty) |
| IAM user with access keys (`iam:CreateUser`) | `AccessDenied` |

Ways forward, when CI/CD is picked up again:

1. **Ask the lab admins to create the GitHub OIDC provider** (`token.actions.githubusercontent.com`, audience `sts.amazonaws.com`). Then apply the bootstrap with `-var enable_ci_access=true -var create_github_oidc_provider=false` and restore the `push` trigger in `deploy-dev.yml`. Nothing else changes.
2. **Run the deploy in AWS CodeBuild** with our own role `student-*` trusted by `codebuild.amazonaws.com` (roles `student-*` are allowed; only the GitHub trust is blocked), triggered by a GitHub webhook. Needs verifying that the lab allows CodeBuild and a GitHub connection, and building Unity inside CodeBuild.

When CI access exists, GitHub also needs: Environment `dev` with variables `AWS_REGION`, `AWS_ROLE_ARN`, `TF_STATE_BUCKET`, `TF_STATE_KEY` (`hexfall/dev/client.tfstate`), the `HEXFALL_*` variables above, and secrets `UNITY_LICENSE`, `UNITY_EMAIL`, `UNITY_PASSWORD` (also as repository secrets for `ci.yml`). The Unity Personal license is obtained with the [GameCI activation steps](https://game.ci/docs/github/activation).

## What the workflows do

### `ci.yml` (pull requests to `develop` and `main`) — active

A `changes` job (dorny/paths-filter) decides what to run, so a docs-only PR costs nothing.

| Job | Runs when | Does |
|---|---|---|
| `terraform` | `infra/**` changed | `fmt -check`, `init -backend=false` + `validate` in the module, bootstrap and dev, then `terraform test` (mocked provider, no credentials) |
| `python` | `tools/**` changed | `python -m unittest discover -s tools -p "test_*.py"` |
| `unity-tests` | `game/**` changed | Unity EditMode tests with GameCI; skipped with a warning if `UNITY_LICENSE` is missing |

Changing a workflow file runs all three.

### `deploy-dev.yml` — parked (manual trigger only)

Runs the same four steps as a manual deploy, in the `dev` environment, one at a time:

1. **infra**: assumes the CI role, `terraform init` with the backend from variables, `terraform apply -auto-approve`, exports the outputs.
2. **build**: GameCI builds WebGL through `WebGLBuilder.BuildFromCommandLine` with `-buildOutput /github/workspace/build/WebGL` (where the action mounts the repository), and uploads the build as an artifact.
3. **deploy**: downloads the artifact and runs `tools/deploy_webgl.py`.
4. **smoke**: `curl` checks `/` and `/config.json` return 200 and the `.wasm.br` answers with `Content-Encoding: br`.

## Known risks

- **Lab permissions for creating CloudFront and S3 resources** were only verified for reads. The first `apply` of `infra/envs/dev` is the real test.
- **GameCI image for Unity `6000.5.3f1`** and **Unity Personal license activation in CI** are unverified (only relevant once CI/CD resumes).
- **Backend `use_lockfile`** needs Terraform 1.10 or later.
