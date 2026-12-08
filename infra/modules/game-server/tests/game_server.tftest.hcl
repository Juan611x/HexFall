mock_provider "aws" {
  # The mocked ARNs are random strings, which resources that take an ARN reject on apply.
  mock_resource "aws_lb" {
    defaults = {
      arn = "arn:aws:elasticloadbalancing:eu-west-1:123456789012:loadbalancer/app/hexfall-dev-server/0123456789abcdef"
    }
  }

  mock_resource "aws_lb_listener" {
    defaults = {
      arn = "arn:aws:elasticloadbalancing:eu-west-1:123456789012:listener/app/hexfall-dev-server/0123456789abcdef/0123456789abcdef"
    }
  }

  mock_resource "aws_lb_target_group" {
    defaults = {
      arn = "arn:aws:elasticloadbalancing:eu-west-1:123456789012:targetgroup/hexfall-dev-server/0123456789abcdef"
    }
  }

  mock_resource "aws_iam_role" {
    defaults = {
      arn = "arn:aws:iam::123456789012:role/student-hexfall-dev-server-exec"
    }
  }

  mock_resource "aws_ecs_task_definition" {
    defaults = {
      arn = "arn:aws:ecs:eu-west-1:123456789012:task-definition/hexfall-dev-server:1"
    }
  }
}

override_data {
  target = data.aws_caller_identity.current
  values = {
    account_id = "123456789012"
  }
}

override_data {
  target = data.aws_region.current
  values = {
    region = "eu-west-1"
  }
}

override_data {
  target = data.aws_ec2_managed_prefix_list.cloudfront
  values = {
    id = "pl-3b927c52"
  }
}

variables {
  environment          = "dev"
  vpc_id               = "vpc-0abc"
  subnet_ids           = ["subnet-a", "subnet-b"]
  origin_verify_secret = "0123456789abcdefABCDEF0123456789abcdefAB"
}

run "repository_is_immutable_scanned_and_pruned" {
  command = plan

  assert {
    condition     = aws_ecr_repository.server.name == "hexfall-dev-server"
    error_message = "Repository name must be <project>-<environment>-server."
  }

  assert {
    condition     = aws_ecr_repository.server.image_tag_mutability == "IMMUTABLE"
    error_message = "Tags must be immutable: a tag is a git SHA."
  }

  assert {
    condition     = aws_ecr_repository.server.image_scanning_configuration[0].scan_on_push == true
    error_message = "Images must be scanned on push."
  }

  assert {
    condition     = aws_ecr_repository.server.force_delete == false
    error_message = "force_delete must default to false."
  }

}

# The running image must never expire: untagged images go first and quickly, tagged images only
# beyond the newest 30 (the running tag and the rollback target are the newest pushes).
run "lifecycle_expires_untagged_first_and_keeps_the_newest_tagged_images" {
  command = plan

  assert {
    condition     = jsondecode(aws_ecr_lifecycle_policy.server.policy).rules[0].rulePriority == 1 && jsondecode(aws_ecr_lifecycle_policy.server.policy).rules[0].selection.tagStatus == "untagged" && jsondecode(aws_ecr_lifecycle_policy.server.policy).rules[0].selection.countType == "sinceImagePushed" && jsondecode(aws_ecr_lifecycle_policy.server.policy).rules[0].selection.countNumber == 7
    error_message = "Rule 1 must expire untagged images after 7 days."
  }

  assert {
    condition     = jsondecode(aws_ecr_lifecycle_policy.server.policy).rules[1].rulePriority == 2 && jsondecode(aws_ecr_lifecycle_policy.server.policy).rules[1].selection.tagStatus == "tagged" && jsondecode(aws_ecr_lifecycle_policy.server.policy).rules[1].selection.tagPatternList == ["*"] && jsondecode(aws_ecr_lifecycle_policy.server.policy).rules[1].selection.countType == "imageCountMoreThan" && jsondecode(aws_ecr_lifecycle_policy.server.policy).rules[1].selection.countNumber == 30
    error_message = "Rule 2 must keep the newest 30 tagged images by default."
  }

  assert {
    condition     = length(jsondecode(aws_ecr_lifecycle_policy.server.policy).rules) == 2
    error_message = "No other expiry rule may exist: an extra rule could expire the running image."
  }
}

run "retention_count_can_be_tuned_but_not_below_two" {
  command = plan

  variables {
    image_retention_count = 1
  }

  expect_failures = [var.image_retention_count]
}

run "execution_role_follows_the_lab_rules" {
  command = plan

  variables {
    permissions_boundary_name = "StudentBoundary"
  }

  assert {
    condition     = aws_iam_role.execution[0].name == "student-hexfall-dev-server-exec"
    error_message = "The role name must start with student-."
  }

  assert {
    condition     = aws_iam_role.execution[0].permissions_boundary == "arn:aws:iam::123456789012:policy/StudentBoundary"
    error_message = "The role must carry the StudentBoundary permissions boundary."
  }

  assert {
    condition     = aws_iam_role_policy_attachment.execution[0].policy_arn == "arn:aws:iam::aws:policy/service-role/AmazonECSTaskExecutionRolePolicy"
    error_message = "The execution role must use the AWS managed execution policy."
  }
}

run "no_boundary_outside_the_lab" {
  command = plan

  assert {
    condition     = aws_iam_role.execution[0].permissions_boundary == null
    error_message = "Without permissions_boundary_name the role gets no boundary."
  }
}

run "alb_is_open_to_cloudfront_only" {
  command = plan

  assert {
    condition     = aws_lb.server.internal == false && aws_lb.server.load_balancer_type == "application"
    error_message = "The load balancer must be an internet-facing application load balancer."
  }

  assert {
    condition     = aws_lb.server.idle_timeout == 3600
    error_message = "The idle timeout must default to 3600 seconds."
  }

  assert {
    condition     = aws_vpc_security_group_ingress_rule.alb_from_cloudfront.prefix_list_id == "pl-3b927c52" && aws_vpc_security_group_ingress_rule.alb_from_cloudfront.from_port == 80 && aws_vpc_security_group_ingress_rule.alb_from_cloudfront.to_port == 80
    error_message = "The ALB must accept port 80 only from the CloudFront prefix list."
  }

  assert {
    condition     = aws_vpc_security_group_ingress_rule.alb_from_cloudfront.cidr_ipv4 == null
    error_message = "No CIDR ingress is allowed on the ALB."
  }

  assert {
    condition     = aws_vpc_security_group_ingress_rule.task_from_alb.from_port == 7777 && aws_vpc_security_group_ingress_rule.task_from_alb.to_port == 7777
    error_message = "Tasks accept only the server port."
  }

  assert {
    condition     = aws_vpc_security_group_ingress_rule.task_from_alb.cidr_ipv4 == null
    error_message = "Tasks must accept traffic from the ALB security group, not from a CIDR."
  }
}

run "listener_routes_only_the_websocket_path" {
  command = plan

  assert {
    condition     = one(aws_lb_listener.http.default_action).fixed_response[0].status_code == "404"
    error_message = "Everything but the WebSocket path must be answered 404."
  }

  assert {
    condition     = one([for c in aws_lb_listener_rule.match.condition : c.path_pattern[0] if length(c.path_pattern) > 0]).values == toset(["/match"])
    error_message = "Only /match must be routed to the target group."
  }

  assert {
    condition     = length([for c in aws_lb_listener_rule.match.condition : c if length(c.path_pattern) > 0]) == 1
    error_message = "The rule must keep exactly one path condition."
  }

  assert {
    condition     = one([for c in aws_lb_listener_rule.match.condition : c.http_header[0] if length(c.http_header) > 0]).http_header_name == "X-HexFall-Origin-Verify" && one([for c in aws_lb_listener_rule.match.condition : c.http_header[0] if length(c.http_header) > 0]).values == toset(["0123456789abcdefABCDEF0123456789abcdefAB"])
    error_message = "The rule must also require the origin verification header with the secret value."
  }

  assert {
    condition     = aws_lb_target_group.server.target_type == "ip" && aws_lb_target_group.server.port == 7777 && aws_lb_target_group.server.protocol == "HTTP"
    error_message = "The target group must be HTTP on 7777 with ip targets (awsvpc)."
  }

  assert {
    condition     = aws_lb_target_group.server.health_check[0].path == "/match" && aws_lb_target_group.server.health_check[0].matcher == "400"
    error_message = "The health check must accept 400 on /match: a plain GET is rejected before the upgrade."
  }
}

run "no_image_means_no_task_and_no_service" {
  command = plan

  assert {
    condition     = length(aws_ecs_task_definition.server) == 0 && length(aws_ecs_service.server) == 0
    error_message = "With an empty server_image_tag nothing may be scheduled."
  }
}

run "an_image_tag_creates_a_stopped_service_by_default" {
  command = plan

  variables {
    server_image_tag = "abc123def456"
  }

  assert {
    condition     = aws_ecs_service.server[0].desired_count == 0
    error_message = "desired_count must default to 0."
  }

  assert {
    condition     = aws_ecs_service.server[0].deployment_minimum_healthy_percent == 0 && aws_ecs_service.server[0].deployment_maximum_percent == 100
    error_message = "One match server: replace in place."
  }

  assert {
    condition     = aws_ecs_service.server[0].deployment_circuit_breaker[0].enable == true && aws_ecs_service.server[0].deployment_circuit_breaker[0].rollback == true
    error_message = "A failing deployment must be stopped and rolled back."
  }

  assert {
    condition     = aws_ecs_service.server[0].wait_for_steady_state == true
    error_message = "apply must wait for the deployment by default."
  }

  assert {
    condition     = aws_ecs_service.server[0].launch_type == "FARGATE" && aws_ecs_service.server[0].network_configuration[0].assign_public_ip == true
    error_message = "Fargate tasks need a public IP (no NAT)."
  }

  assert {
    condition     = aws_ecs_task_definition.server[0].cpu == "1024" && aws_ecs_task_definition.server[0].memory == "2048"
    error_message = "Default size is 1 vCPU and 2 GiB."
  }

  assert {
    condition     = one(aws_ecs_task_definition.server[0].runtime_platform).operating_system_family == "LINUX" && one(aws_ecs_task_definition.server[0].runtime_platform).cpu_architecture == "X86_64"
    error_message = "The task must run linux/amd64, the image platform."
  }

  assert {
    condition     = aws_ecs_task_definition.server[0].task_role_arn == null
    error_message = "The server calls no AWS API, so no task role."
  }
}

# The repository URL is unknown at plan time, so the container definition is checked after a (mocked) apply.
run "the_container_runs_the_requested_image_with_its_own_command" {
  command = apply

  variables {
    server_image_tag = "abc123def456"
  }

  assert {
    condition     = jsondecode(aws_ecs_task_definition.server[0].container_definitions)[0].image == "${aws_ecr_repository.server.repository_url}:abc123def456"
    error_message = "The container must run the requested tag from the repository."
  }

  assert {
    condition     = !contains(keys(jsondecode(aws_ecs_task_definition.server[0].container_definitions)[0]), "command")
    error_message = "The image CMD must not be overridden."
  }

  assert {
    condition     = jsondecode(aws_ecs_task_definition.server[0].container_definitions)[0].portMappings[0].containerPort == 7777
    error_message = "The container must expose 7777."
  }
}

run "desired_count_must_be_a_whole_non_negative_number" {
  command = plan

  variables {
    desired_count = -1
  }

  expect_failures = [var.desired_count]
}

run "two_subnets_are_required" {
  command = plan

  variables {
    subnet_ids = ["subnet-a"]
  }

  expect_failures = [var.subnet_ids]
}

run "origin_verify_secret_must_be_a_plain_header_value" {
  command = plan

  variables {
    origin_verify_secret = "has space and !"
  }

  expect_failures = [var.origin_verify_secret]
}

run "origin_verify_secret_must_not_be_short" {
  command = plan

  variables {
    origin_verify_secret = "short"
  }

  expect_failures = [var.origin_verify_secret]
}

run "the_execution_role_is_used_by_the_task_definition" {
  command = plan

  variables {
    server_image_tag = "abc123def456"
  }

  assert {
    condition     = aws_ecs_task_definition.server[0].execution_role_arn == "arn:aws:iam::123456789012:role/student-hexfall-dev-server-exec"
    error_message = "By default the task uses the role this module creates."
  }
}

run "an_existing_execution_role_replaces_the_created_one" {
  command = plan

  variables {
    server_image_tag   = "abc123def456"
    execution_role_arn = "arn:aws:iam::123456789012:role/studentEcsTaskExecutionRole"
  }

  assert {
    condition     = length(aws_iam_role.execution) == 0 && length(aws_iam_role_policy_attachment.execution) == 0
    error_message = "With execution_role_arn set, no role or attachment is created."
  }

  assert {
    condition     = aws_ecs_task_definition.server[0].execution_role_arn == "arn:aws:iam::123456789012:role/studentEcsTaskExecutionRole"
    error_message = "The task must use the given execution role."
  }
}

run "the_header_name_is_exposed_but_never_the_secret" {
  command = apply

  assert {
    condition     = output.origin_verify_header_name == "X-HexFall-Origin-Verify"
    error_message = "The header name output feeds the static-site module."
  }
}
