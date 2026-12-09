variable "project" {
  description = "Project name. Feeds every resource name."
  type        = string
  default     = "hexfall"
}

variable "environment" {
  description = "Environment name (dev, prod). Feeds every resource name."
  type        = string
}

variable "vpc_id" {
  description = "VPC that holds the load balancer and the tasks (the default VPC in dev)."
  type        = string
}

variable "subnet_ids" {
  description = "Public subnets in at least two availability zones: the ALB needs two, and tasks get a public IP there (no NAT)."
  type        = list(string)

  validation {
    condition     = length(var.subnet_ids) >= 2
    error_message = "subnet_ids needs at least two subnets (an ALB requires two availability zones)."
  }
}

variable "server_image_tag" {
  description = "Tag of the image in the ECR repository to run. Empty (the default) creates the repository, load balancer and cluster but no task definition and no service, so apply once empty, publish the image, then apply with the tag."
  type        = string
  default     = ""
}

variable "desired_count" {
  description = "Number of match server tasks. 0 keeps the service defined but stopped (no Fargate cost). Ignored while server_image_tag is empty."
  type        = number
  default     = 0

  validation {
    condition     = var.desired_count >= 0 && var.desired_count == floor(var.desired_count)
    error_message = "desired_count must be a whole number, 0 or more."
  }
}

variable "cpu" {
  description = "Fargate task CPU units (1024 = 1 vCPU). Must be a valid Fargate pair with memory."
  type        = number
  default     = 1024
}

variable "memory" {
  description = "Fargate task memory in MiB."
  type        = number
  default     = 2048
}

variable "health_check_grace_period_seconds" {
  description = "Time ECS ignores failing load balancer health checks after a task starts (the Unity server needs a while to boot)."
  type        = number
  default     = 120
}

variable "idle_timeout_seconds" {
  description = "ALB idle timeout. A WebSocket with no traffic for this long is closed by the ALB, so keep it above the longest silent stretch of a match (AWS allows up to 4000). CloudFront closes its own idle WebSocket connections independently."
  type        = number
  default     = 3600

  validation {
    condition     = var.idle_timeout_seconds >= 1 && var.idle_timeout_seconds <= 4000
    error_message = "idle_timeout_seconds must be between 1 and 4000."
  }
}

variable "image_retention_count" {
  description = "How many tagged images the ECR lifecycle policy keeps (newest by push time); older ones expire. The running tag must be among the newest ones, because Fargate pulls the image at every task start and a rollback needs the previous tag."
  type        = number
  default     = 30

  validation {
    condition     = var.image_retention_count >= 2 && var.image_retention_count == floor(var.image_retention_count)
    error_message = "image_retention_count must be a whole number of at least 2 (the running image and the one to roll back to)."
  }
}

variable "untagged_image_retention_days" {
  description = "Days an untagged image stays in ECR before it expires."
  type        = number
  default     = 7

  validation {
    condition     = var.untagged_image_retention_days >= 1 && var.untagged_image_retention_days == floor(var.untagged_image_retention_days)
    error_message = "untagged_image_retention_days must be a whole number of days, 1 or more."
  }
}

variable "origin_verify_secret" {
  description = "Secret value of the origin verification header. CloudFront sends it to the ALB and the listener rule for the WebSocket path requires it, so only our distribution reaches the server. Generate it (random_password) and pass the same value to the static-site module."
  type        = string
  sensitive   = true

  validation {
    condition     = length(var.origin_verify_secret) >= 16 && length(var.origin_verify_secret) <= 128 && can(regex("^[A-Za-z0-9]+$", var.origin_verify_secret))
    error_message = "origin_verify_secret must be 16 to 128 letters and digits (a header value; ALB rules accept at most 128 characters)."
  }
}

variable "wait_for_steady_state" {
  description = "Make terraform apply wait until the ECS deployment is steady, so a failed rollout (the circuit breaker rolled back) fails the apply instead of passing silently. Costs apply time (up to the provider's 20 minute timeout); set false to return as soon as the service is updated."
  type        = bool
  default     = true
}

variable "execution_role_arn" {
  description = "ARN of an existing task execution role to use instead of creating one. Fallback for accounts where the boundary blocks the created role from pulling the image or writing logs: in the lab, the pre-provisioned studentEcsTaskExecutionRole. Null (the default) creates student-<name>-exec."
  type        = string
  default     = null
}

variable "force_delete" {
  description = "Allow terraform destroy to delete an ECR repository that still holds images."
  type        = bool
  default     = false
}

variable "log_retention_days" {
  description = "Retention of the server log group."
  type        = number
  default     = 7
}

variable "permissions_boundary_name" {
  description = "Name of a permissions boundary policy attached to the task execution role. The lab account requires \"StudentBoundary\" (and the \"student-\" role prefix, which this module always uses); leave null in accounts without such a policy."
  type        = string
  default     = null
}

variable "tags" {
  description = "Extra tags merged with the provider default tags."
  type        = map(string)
  default     = {}
}
