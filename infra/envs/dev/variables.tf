variable "aws_region" {
  description = "AWS region. The lab SCP allows only eu-west-1."
  type        = string
  default     = "eu-west-1"
}

variable "server_image_tag" {
  description = "Tag of the match server image in ECR (the git SHA printed by tools/publish_server_image.py). Empty creates the infrastructure without a service; publish an image first, then apply with the tag."
  type        = string
  default     = ""
}

variable "server_desired_count" {
  description = "Match server tasks to run. 0 stops the server (no Fargate cost) while keeping everything defined; ignored while server_image_tag is empty."
  type        = number
  default     = 0
}
