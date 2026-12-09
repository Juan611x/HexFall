# These outputs are the contract with tools/deploy_webgl.py and the deploy workflow.

output "bucket_name" {
  value = module.client.bucket_name
}

output "bucket_arn" {
  value = module.client.bucket_arn
}

output "distribution_id" {
  value = module.client.distribution_id
}

output "distribution_arn" {
  value = module.client.distribution_arn
}

output "distribution_domain_name" {
  value = module.client.distribution_domain_name
}

output "url" {
  value = module.client.url
}

output "cognito_user_pool_id" {
  value = module.auth.user_pool_id
}

output "cognito_client_id" {
  value = module.auth.client_id
}

output "name_check_url" {
  value = module.auth.name_check_url
}

output "server_repository_url" {
  description = "ECR repository for tools/publish_server_image.py."
  value       = module.game_server.server_repository_url
}

# The host the client connects to for matches (HEXFALL_MATCH_SERVER_ADDRESS): the same CloudFront
# domain as the page, with port 443, secure true and path /match.
output "match_server_address" {
  value = module.client.distribution_domain_name
}

output "alb_dns_name" {
  value = module.game_server.alb_dns_name
}

output "server_cluster_name" {
  value = module.game_server.cluster_name
}

output "server_service_name" {
  value = module.game_server.service_name
}

output "aws_region" {
  value = var.aws_region
}
