variable "project" {
  description = "Project name. Feeds the bucket name."
  type        = string
  default     = "hexfall"
}

variable "environment" {
  description = "Environment name (dev, prod). Feeds the bucket name."
  type        = string
}

variable "price_class" {
  description = "CloudFront price class."
  type        = string
  default     = "PriceClass_100"

  validation {
    condition     = contains(["PriceClass_100", "PriceClass_200", "PriceClass_All"], var.price_class)
    error_message = "price_class must be PriceClass_100, PriceClass_200 or PriceClass_All."
  }
}

variable "enable_versioning" {
  description = "Keep old object versions in the bucket (rollback of bad uploads)."
  type        = bool
  default     = false
}

variable "force_destroy" {
  description = "Allow terraform destroy to delete a bucket that still holds files."
  type        = bool
  default     = false
}

variable "default_root_object" {
  description = "Object served for the bare URL."
  type        = string
  default     = "index.html"
}

variable "tags" {
  description = "Extra tags merged with the provider default tags."
  type        = map(string)
  default     = {}
}

variable "enable_match_server" {
  description = "Route match_server_path_pattern to the match server: adds a second origin and a cache behavior. False (the default) leaves the distribution exactly as a client-only site. A separate flag because the ALB name is unknown at plan time."
  type        = bool
  default     = false
}

variable "match_server_origin_domain" {
  description = "DNS name of the match server load balancer, the second origin (plain HTTP on port 80: the ALB sits behind CloudFront). Required when enable_match_server is true."
  type        = string
  default     = null
}

variable "match_server_origin_header_name" {
  description = "Name of the custom header CloudFront adds to every request sent to the match server origin (the game-server module output origin_verify_header_name). Required when enable_match_server is true."
  type        = string
  default     = null
}

variable "match_server_origin_secret" {
  description = "Value of that header. The ALB answers the match server path only when it carries this value, so only this distribution reaches the server. Required when enable_match_server is true; the same value goes to the game-server module."
  type        = string
  default     = null
  sensitive   = true
}

variable "match_server_path_pattern" {
  description = "Path routed to the match server. It must equal the server's -wsPath and matchServer.path in config.json; CloudFront matches the path without the query string."
  type        = string
  default     = "/match"

  validation {
    condition     = startswith(var.match_server_path_pattern, "/")
    error_message = "match_server_path_pattern must start with '/'."
  }
}
