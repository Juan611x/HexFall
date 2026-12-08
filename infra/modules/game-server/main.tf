data "aws_caller_identity" "current" {}

data "aws_region" "current" {}

# AWS-managed list of the CloudFront origin-facing addresses. Referencing it by name keeps the ALB
# closed to everything else without copying IP ranges.
data "aws_ec2_managed_prefix_list" "cloudfront" {
  name = "com.amazonaws.global.cloudfront.origin-facing"
}

locals {
  name_prefix = "${var.project}-${var.environment}-server"
  account_id  = data.aws_caller_identity.current.account_id
  # null outside the lab: AWS accounts without a StudentBoundary policy get no boundary.
  permissions_boundary = var.permissions_boundary_name == null ? null : "arn:aws:iam::${local.account_id}:policy/${var.permissions_boundary_name}"

  container_name = "server"
  # Single source of truth for the port and the WebSocket path inside this module. They must equal the
  # image CMD (`-port 7777 -wsPath /match`, server/Dockerfile) and `matchServer.path` in the client config.
  container_port = 7777
  ws_path        = "/match"

  has_image = var.server_image_tag != ""

  # CloudFront adds this header to every request it sends to the ALB; the listener rule below answers
  # only requests that carry the secret value, so the ALB ignores everyone who is not our distribution.
  origin_verify_header_name = "X-HexFall-Origin-Verify"

  create_execution_role = var.execution_role_arn == null
  execution_role_arn    = local.create_execution_role ? aws_iam_role.execution[0].arn : var.execution_role_arn
}

# ---------------------------------------------------------------------------
# ECR: one repository, immutable tags (a tag is a git SHA), scanned on push.
# ---------------------------------------------------------------------------

resource "aws_ecr_repository" "server" {
  name                 = local.name_prefix
  image_tag_mutability = "IMMUTABLE"
  force_delete         = var.force_delete
  tags                 = var.tags

  image_scanning_configuration {
    scan_on_push = true
  }
}

# Rule 1 drops untagged leftovers (failed or superseded pushes) quickly. Rule 2 keeps the newest
# `image_retention_count` tagged images by push time, so the running tag and the previous one (the
# circuit breaker rolls back to it) stay available while Fargate pulls the image at every task start.
# The running tag must therefore be among the newest N pushed: do not keep a service on a tag that
# is more than N pushes old. Lower priority numbers are evaluated first.
resource "aws_ecr_lifecycle_policy" "server" {
  repository = aws_ecr_repository.server.name

  policy = jsonencode({
    rules = [
      {
        rulePriority = 1
        description  = "Expire untagged images after ${var.untagged_image_retention_days} days"
        selection = {
          tagStatus   = "untagged"
          countType   = "sinceImagePushed"
          countUnit   = "days"
          countNumber = var.untagged_image_retention_days
        }
        action = { type = "expire" }
      },
      {
        rulePriority = 2
        description  = "Keep the newest ${var.image_retention_count} tagged images"
        selection = {
          tagStatus      = "tagged"
          tagPatternList = ["*"]
          countType      = "imageCountMoreThan"
          countNumber    = var.image_retention_count
        }
        action = { type = "expire" }
      },
    ]
  })
}

# ---------------------------------------------------------------------------
# Cluster, logs and the task execution role (pulls the image, writes logs).
# The server itself calls no AWS API, so the task has no task role. Set execution_role_arn to use an
# existing role (the lab's studentEcsTaskExecutionRole) instead of creating one.
# ---------------------------------------------------------------------------

resource "aws_ecs_cluster" "server" {
  name = local.name_prefix
  tags = var.tags
}

resource "aws_cloudwatch_log_group" "server" {
  name              = "/ecs/${local.name_prefix}"
  retention_in_days = var.log_retention_days
  tags              = var.tags
}

resource "aws_iam_role" "execution" {
  count = local.create_execution_role ? 1 : 0

  # The lab only lets us create roles named student-* with the StudentBoundary boundary.
  name                 = "student-${local.name_prefix}-exec"
  permissions_boundary = local.permissions_boundary
  tags                 = var.tags

  assume_role_policy = jsonencode({
    Version = "2012-10-17"
    Statement = [{
      Effect    = "Allow"
      Principal = { Service = "ecs-tasks.amazonaws.com" }
      Action    = "sts:AssumeRole"
    }]
  })
}

resource "aws_iam_role_policy_attachment" "execution" {
  count = local.create_execution_role ? 1 : 0

  role       = aws_iam_role.execution[0].name
  policy_arn = "arn:aws:iam::aws:policy/service-role/AmazonECSTaskExecutionRolePolicy"
}

# ---------------------------------------------------------------------------
# Security groups: CloudFront -> ALB (80) -> tasks (7777). Nothing else is open.
# ---------------------------------------------------------------------------

resource "aws_security_group" "alb" {
  name        = "${local.name_prefix}-alb"
  description = "Match server ALB: HTTP from CloudFront only"
  vpc_id      = var.vpc_id
  tags        = merge(var.tags, { Name = "${local.name_prefix}-alb" })
}

# The managed list counts as about 55 rules against the default quota of 60 per security group,
# so this group must not get any other ingress rule.
resource "aws_vpc_security_group_ingress_rule" "alb_from_cloudfront" {
  security_group_id = aws_security_group.alb.id
  description       = "HTTP from the CloudFront origin-facing addresses"
  ip_protocol       = "tcp"
  from_port         = 80
  to_port           = 80
  prefix_list_id    = data.aws_ec2_managed_prefix_list.cloudfront.id
}

resource "aws_vpc_security_group_egress_rule" "alb_to_tasks" {
  security_group_id            = aws_security_group.alb.id
  description                  = "Forward to the match server tasks"
  ip_protocol                  = "tcp"
  from_port                    = local.container_port
  to_port                      = local.container_port
  referenced_security_group_id = aws_security_group.task.id
}

resource "aws_security_group" "task" {
  name        = "${local.name_prefix}-task"
  description = "Match server tasks: the server port from the ALB only"
  vpc_id      = var.vpc_id
  tags        = merge(var.tags, { Name = "${local.name_prefix}-task" })
}

resource "aws_vpc_security_group_ingress_rule" "task_from_alb" {
  security_group_id            = aws_security_group.task.id
  description                  = "Match server port from the ALB"
  ip_protocol                  = "tcp"
  from_port                    = local.container_port
  to_port                      = local.container_port
  referenced_security_group_id = aws_security_group.alb.id
}

# Tasks sit in public subnets without NAT: they reach ECR and CloudWatch through their public IP.
resource "aws_vpc_security_group_egress_rule" "task_all" {
  security_group_id = aws_security_group.task.id
  description       = "Pull the image and ship logs"
  ip_protocol       = "-1"
  cidr_ipv4         = "0.0.0.0/0"
}

# ---------------------------------------------------------------------------
# ALB: internet-facing but reachable only from CloudFront. TLS ends at CloudFront, so the
# listener is plain HTTP and only the WebSocket path is routed.
# ---------------------------------------------------------------------------

resource "aws_lb" "server" {
  name               = local.name_prefix
  load_balancer_type = "application"
  internal           = false
  subnets            = var.subnet_ids
  security_groups    = [aws_security_group.alb.id]
  idle_timeout       = var.idle_timeout_seconds
  tags               = var.tags
}

resource "aws_lb_target_group" "server" {
  name                 = local.name_prefix
  vpc_id               = var.vpc_id
  target_type          = "ip"
  protocol             = "HTTP"
  port                 = local.container_port
  deregistration_delay = 30
  tags                 = var.tags

  # The Unity server speaks only WebSocket: a plain GET without upgrade headers is answered 400
  # before the path is even compared (com.unity.transport WebSocket.cs), so 400 means "alive".
  health_check {
    protocol            = "HTTP"
    path                = local.ws_path
    matcher             = "400"
    interval            = 30
    timeout             = 5
    healthy_threshold   = 2
    unhealthy_threshold = 3
  }
}

resource "aws_lb_listener" "http" {
  load_balancer_arn = aws_lb.server.arn
  port              = 80
  protocol          = "HTTP"
  tags              = var.tags

  default_action {
    type = "fixed-response"

    fixed_response {
      content_type = "text/plain"
      message_body = "Not found"
      status_code  = "404"
    }
  }
}

resource "aws_lb_listener_rule" "match" {
  listener_arn = aws_lb_listener.http.arn
  priority     = 10
  tags         = var.tags

  condition {
    path_pattern {
      values = [local.ws_path]
    }
  }

  # Health checks go from the ALB straight to the targets and never pass through listener rules, so
  # they need no header; only traffic that arrives through the listener is checked.
  condition {
    http_header {
      http_header_name = local.origin_verify_header_name
      values           = [var.origin_verify_secret]
    }
  }

  action {
    type             = "forward"
    target_group_arn = aws_lb_target_group.server.arn
  }
}

# ---------------------------------------------------------------------------
# Task definition and service: only once an image tag is given, so no task is ever started
# against an image that does not exist yet.
# ---------------------------------------------------------------------------

resource "aws_ecs_task_definition" "server" {
  count = local.has_image ? 1 : 0

  family                   = local.name_prefix
  requires_compatibilities = ["FARGATE"]
  network_mode             = "awsvpc"
  cpu                      = var.cpu
  memory                   = var.memory
  execution_role_arn       = local.execution_role_arn
  tags                     = var.tags

  runtime_platform {
    operating_system_family = "LINUX"
    cpu_architecture        = "X86_64"
  }

  # No command override: the image CMD already passes -port, -wsPath and -logFile -.
  container_definitions = jsonencode([{
    name      = local.container_name
    image     = "${aws_ecr_repository.server.repository_url}:${var.server_image_tag}"
    essential = true
    portMappings = [{
      containerPort = local.container_port
      protocol      = "tcp"
    }]
    logConfiguration = {
      logDriver = "awslogs"
      options = {
        "awslogs-group"         = aws_cloudwatch_log_group.server.name
        "awslogs-region"        = data.aws_region.current.region
        "awslogs-stream-prefix" = "server"
      }
    }
  }])
}

resource "aws_ecs_service" "server" {
  count = local.has_image ? 1 : 0

  name            = local.name_prefix
  cluster         = aws_ecs_cluster.server.id
  task_definition = aws_ecs_task_definition.server[0].arn
  launch_type     = "FARGATE"
  desired_count   = var.desired_count
  tags            = var.tags

  # One match server: replace it in place instead of running two side by side. min 0 / max 100 means
  # the old task stops before the new one starts (a short outage per deploy, and a second task would
  # not fit the single match server model). The circuit breaker fails a deployment whose tasks keep
  # dying and rolls back to the last completed task definition, so a bad image does not leave the
  # service with no running task. With wait_for_steady_state, terraform apply waits for the outcome
  # and reports a failed rollout instead of returning while ECS is still retrying.
  deployment_minimum_healthy_percent = 0
  deployment_maximum_percent         = 100
  wait_for_steady_state              = var.wait_for_steady_state
  health_check_grace_period_seconds  = var.health_check_grace_period_seconds

  deployment_circuit_breaker {
    enable   = true
    rollback = true
  }

  network_configuration {
    subnets          = var.subnet_ids
    security_groups  = [aws_security_group.task.id]
    assign_public_ip = true
  }

  load_balancer {
    target_group_arn = aws_lb_target_group.server.arn
    container_name   = local.container_name
    container_port   = local.container_port
  }

  depends_on = [aws_lb_listener_rule.match]
}
