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
  description = "How many images the ECR lifecycle policy keeps; older ones expire."
  type        = number
  default     = 10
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
