# game-server

Runs the HexFall dedicated match server (the Linux Unity server in `server/Dockerfile`) on ECS Fargate behind an Application Load Balancer that only CloudFront can reach. Design context: DD-026 (matchmaking layers) and [docs/DEPLOY.md](../../../docs/DEPLOY.md#match-server-layer-2).

What it creates: an ECR repository (immutable tags, scan on push, last N images kept), an ECS cluster, a log group, the task execution role `student-<project>-<env>-server-exec`, two security groups (CloudFront prefix list to ALB on 80, ALB to tasks on 7777), the ALB with an HTTP listener (default 404, `/match` forwarded), the target group (health check: `400` on `/match`) and, **only when `server_image_tag` is set**, the task definition and the service.

The task has no task role: the server calls no AWS API. Tasks run in public subnets with a public IP (no NAT).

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
| `image_retention_count` | number | `10` | Images kept by the ECR lifecycle policy. |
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

## Tests

```bash
terraform init -backend=false
terraform test
```

Mocked provider: no credentials, no AWS calls.
