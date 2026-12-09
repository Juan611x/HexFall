provider "aws" {
  region = var.aws_region

  default_tags {
    tags = {
      Project     = "hexfall"
      Environment = "dev"
      ManagedBy   = "terraform"
    }
  }
}

# The match server runs in the default VPC's public subnets (no NAT, tasks get a public IP).
data "aws_vpc" "default" {
  default = true
}

data "aws_subnets" "default" {
  filter {
    name   = "vpc-id"
    values = [data.aws_vpc.default.id]
  }

  filter {
    name   = "default-for-az"
    values = ["true"]
  }
}

# Shared secret between CloudFront and the match server ALB: CloudFront sends it as a custom origin
# header and the ALB rule for /match requires it. It lives in state (sensitive, never output).
# Rotate it with: terraform apply -replace=random_password.origin_verify
resource "random_password" "origin_verify" {
  length  = 40
  special = false
}

module "game_server" {
  source = "../../modules/game-server"

  project     = "hexfall"
  environment = "dev"
  vpc_id      = data.aws_vpc.default.id
  subnet_ids  = data.aws_subnets.default.ids

  server_image_tag = var.server_image_tag
  desired_count    = var.server_desired_count
  force_delete     = true

  origin_verify_secret = random_password.origin_verify.result
  execution_role_arn   = var.server_execution_role_arn

  # The lab account requires this boundary on every role (docs/AWS_ENVIRONMENT.md).
  permissions_boundary_name = "StudentBoundary"
}

module "client" {
  source = "../../modules/static-site"

  project       = "hexfall"
  environment   = "dev"
  force_destroy = true

  # CloudFront routes /match to the match server's ALB (wss:// on the page's own host).
  enable_match_server             = true
  match_server_origin_domain      = module.game_server.alb_dns_name
  match_server_origin_header_name = module.game_server.origin_verify_header_name
  match_server_origin_secret      = random_password.origin_verify.result
}

module "auth" {
  source = "../../modules/user-pool"

  project             = "hexfall"
  environment         = "dev"
  deletion_protection = "INACTIVE"

  # The lab account requires this boundary on every role (docs/AWS_ENVIRONMENT.md).
  permissions_boundary_name = "StudentBoundary"

  pre_sign_up_source_dir = "${path.root}/../../../services/wizard_names"
  name_check_source_dir  = "${path.root}/../../../services/name_check"
  name_check_origins     = [module.client.url]
}
