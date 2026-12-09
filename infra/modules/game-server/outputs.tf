output "server_repository_url" {
  description = "ECR repository URL, input of tools/publish_server_image.py."
  value       = aws_ecr_repository.server.repository_url
}

output "alb_dns_name" {
  description = "DNS name of the load balancer, the CloudFront origin of the /match behavior."
  value       = aws_lb.server.dns_name
}

output "cluster_name" {
  description = "ECS cluster name."
  value       = aws_ecs_cluster.server.name
}

output "service_name" {
  description = "ECS service name, or null while server_image_tag is empty (no service yet)."
  value       = one(aws_ecs_service.server[*].name)
}

output "origin_verify_header_name" {
  description = "Name of the header CloudFront must send to the ALB (the secret value is never output). Pass it to the static-site module."
  value       = local.origin_verify_header_name
}
