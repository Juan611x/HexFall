# game-server

Runs the HexFall dedicated match server (the Linux Unity server in `server/Dockerfile`) on ECS Fargate behind an Application Load Balancer that only CloudFront can reach. Design context: DD-026 (matchmaking layers) and [docs/DEPLOY.md](../../../docs/DEPLOY.md#match-server-layer-2).

What it creates: an ECR repository (immutable tags, scan on push, untagged images expire after 7 days, the newest 30 tagged images kept), an ECS cluster, a log group, the task execution role `student-<project>-<env>-server-exec` (or an existing one, see `execution_role_arn`), two security groups (CloudFront prefix list to ALB on 80, ALB to tasks on 7777), the ALB with an HTTP listener (default 404; `/match` forwarded only when the origin verification header carries the secret), the target group (health check: `400` on `/match`) and, **only when `server_image_tag` is set**, the task definition and the service.

The task has no task role: the server calls no AWS API. Tasks run in public subnets with a public IP (no NAT).

Only requests that carry the header `X-HexFall-Origin-Verify: <secret>` reach the server: the listener rule for `/match` requires it and everything else gets the default 404. This stops anyone who learns the ALB address (or uses another CloudFront distribution) from bypassing our distribution. Target health checks go from the ALB to the targets directly and do not pass through listener rules, so they need no header. The secret is stored in Terraform state and in the CloudFront origin configuration, so it is a shared secret, not a credential for anything else.

The service has a deployment circuit breaker with rollback. `deployment_minimum_healthy_percent = 0` and `deployment_maximum_percent = 100` replace the single match server in place (the old task stops first), so a deploy is a short outage; the breaker restores the last completed task definition when the new tasks keep failing.

`/match` and port 7777 are constants inside the module; they must equal the image CMD (`-wsPath /match -port 7777`) and `matchServer.path` in the client `config.json`.

## Inputs

| Name | Type | Default | Description |
|---|---|---|---|
| `project` | string | `hexfall` | Feeds resource names. |
| `environment` | string | required | Feeds resource names. |
| `vpc_id` | string | required | VPC of the ALB and tasks. |
| `subnet_ids` | list(string) | required | Public subnets, at least two availability zones. |
| `server_image_tag` | string | `""` | Image tag to run. Empty: no task definition and no service. |
| `desired_count` | number | `0` | Tasks to run (0 = stopped, no Fargate cost). |
| `cpu` / `memory` | number | `1024` / `2048` | Fargate task size. |
| `health_check_grace_period_seconds` | number | `120` | Grace before ECS acts on failing health checks. |
| `idle_timeout_seconds` | number | `3600` | ALB idle timeout (max 4000). |
| `image_retention_count` | number | `30` | Tagged images kept (newest by push time). The running tag must be among them: Fargate pulls the image at every task start and a rollback needs the previous tag. |
| `untagged_image_retention_days` | number | `7` | Days an untagged image stays in ECR. |
| `origin_verify_secret` | string (sensitive) | required | Value of the origin verification header, 16 to 128 letters and digits. The env generates it with `random_password` and gives the same value to `static-site`. |
| `wait_for_steady_state` | bool | `true` | `apply` waits for the ECS deployment to settle, so a rolled-back deployment fails the apply. Set `false` to return at once. |
| `execution_role_arn` | string | `null` | Use this existing task execution role and do not create one (lab fallback: `studentEcsTaskExecutionRole`). |
| `force_delete` | bool | `false` | Let destroy delete a repository that holds images. |
| `log_retention_days` | number | `7` | Log group retention. |
| `permissions_boundary_name` | string | `null` | Boundary for the execution role (`StudentBoundary` in the lab). |
| `tags` | map(string) | `{}` | Extra tags. |

## Outputs

| Name | Description |
|---|---|
| `server_repository_url` | ECR repository URL for `tools/publish_server_image.py`. |
| `alb_dns_name` | Origin for the CloudFront `/match` behavior. |
| `cluster_name` | ECS cluster. |
| `service_name` | ECS service, null while no tag is set. |
| `origin_verify_header_name` | Header CloudFront must send (`X-HexFall-Origin-Verify`); the value is never output. |

## Tests

```bash
terraform init -backend=false
terraform test
```

Mocked provider: no credentials, no AWS calls.
