data "aws_caller_identity" "current" {}

# Managed policy, referenced by name so no ID is hard-coded.
data "aws_cloudfront_cache_policy" "caching_optimized" {
  name = "Managed-CachingOptimized"
}

locals {
  bucket_name = "${var.project}-${var.environment}-client-${data.aws_caller_identity.current.account_id}"

  # A separate flag, not "domain != null": the ALB name is unknown until it exists, and count and
  # for_each cannot depend on an unknown value.
  has_match_server = var.enable_match_server
}

# Managed policies for the optional match server route, looked up only when it is enabled.
data "aws_cloudfront_cache_policy" "caching_disabled" {
  count = local.has_match_server ? 1 : 0
  name  = "Managed-CachingDisabled"
}

# AllViewer forwards every viewer header, including the Sec-WebSocket-* handshake headers that
# CloudFront's WebSocket guide says must reach the origin. Host is forwarded too; the ALB ignores it.
data "aws_cloudfront_origin_request_policy" "all_viewer" {
  count = local.has_match_server ? 1 : 0
  name  = "Managed-AllViewer"
}

# ---------------------------------------------------------------------------
# Bucket: private, ACLs disabled, encrypted. Only CloudFront reads it.
# ---------------------------------------------------------------------------

resource "aws_s3_bucket" "client" {
  bucket        = local.bucket_name
  force_destroy = var.force_destroy
  tags          = var.tags
}

resource "aws_s3_bucket_public_access_block" "client" {
  bucket = aws_s3_bucket.client.id

  block_public_acls       = true
  block_public_policy     = true
  ignore_public_acls      = true
  restrict_public_buckets = true
}

resource "aws_s3_bucket_ownership_controls" "client" {
  bucket = aws_s3_bucket.client.id

  rule {
    object_ownership = "BucketOwnerEnforced"
  }
}

resource "aws_s3_bucket_server_side_encryption_configuration" "client" {
  bucket = aws_s3_bucket.client.id

  rule {
    apply_server_side_encryption_by_default {
      sse_algorithm = "AES256"
    }
  }
}

resource "aws_s3_bucket_versioning" "client" {
  bucket = aws_s3_bucket.client.id

  versioning_configuration {
    status = var.enable_versioning ? "Enabled" : "Suspended"
  }
}

# ---------------------------------------------------------------------------
# CloudFront in front of the bucket (Origin Access Control, SigV4).
# ---------------------------------------------------------------------------

resource "aws_cloudfront_origin_access_control" "client" {
  name                              = local.bucket_name
  description                       = "Signs CloudFront requests to the ${var.environment} client bucket."
  origin_access_control_origin_type = "s3"
  signing_behavior                  = "always"
  signing_protocol                  = "sigv4"
}

resource "aws_cloudfront_distribution" "client" {
  enabled             = true
  comment             = "${var.project} ${var.environment} WebGL client"
  default_root_object = var.default_root_object
  price_class         = var.price_class
  http_version        = "http2and3"
  is_ipv6_enabled     = true
  tags                = var.tags

  origin {
    origin_id                = "s3-client"
    domain_name              = aws_s3_bucket.client.bucket_regional_domain_name
    origin_access_control_id = aws_cloudfront_origin_access_control.client.id
  }

  # Optional: the dedicated match server (ALB) behind the same distribution, so the browser reaches
  # it over wss:// on the page's own host with CloudFront's certificate.
  dynamic "origin" {
    for_each = local.has_match_server ? [1] : []

    content {
      origin_id   = "match-server"
      domain_name = var.match_server_origin_domain

      # The ALB listener rule requires this header: requests that do not come through this
      # distribution (a direct hit on the ALB, another distribution) get its default 404.
      custom_header {
        name  = var.match_server_origin_header_name
        value = var.match_server_origin_secret
      }

      custom_origin_config {
        http_port              = 80
        https_port             = 443
        origin_protocol_policy = "http-only"
        origin_ssl_protocols   = ["TLSv1.2"]
      }
    }
  }

  # Only this exact path is routed to the server. A longer pattern (for example /match/*) belongs to
  # the layer 3 per-match paths and is added with them.
  dynamic "ordered_cache_behavior" {
    for_each = local.has_match_server ? [1] : []

    content {
      path_pattern             = var.match_server_path_pattern
      target_origin_id         = "match-server"
      viewer_protocol_policy   = "https-only"
      allowed_methods          = ["GET", "HEAD", "OPTIONS"]
      cached_methods           = ["GET", "HEAD"]
      cache_policy_id          = data.aws_cloudfront_cache_policy.caching_disabled[0].id
      origin_request_policy_id = data.aws_cloudfront_origin_request_policy.all_viewer[0].id
      compress                 = false
    }
  }

  default_cache_behavior {
    target_origin_id       = "s3-client"
    viewer_protocol_policy = "redirect-to-https"
    allowed_methods        = ["GET", "HEAD"]
    cached_methods         = ["GET", "HEAD"]
    cache_policy_id        = data.aws_cloudfront_cache_policy.caching_optimized.id
    # Unity ships Brotli files with their own Content-Encoding; CloudFront
    # must not try to compress them again.
    compress = false
  }

  lifecycle {
    precondition {
      condition     = !var.enable_match_server || var.match_server_origin_domain != null
      error_message = "match_server_origin_domain is required when enable_match_server is true."
    }

    precondition {
      condition     = !var.enable_match_server || (var.match_server_origin_header_name != null && var.match_server_origin_secret != null)
      error_message = "match_server_origin_header_name and match_server_origin_secret are required when enable_match_server is true: without them the ALB would accept requests from any distribution."
    }
  }

  restrictions {
    geo_restriction {
      restriction_type = "none"
    }
  }

  viewer_certificate {
    cloudfront_default_certificate = true
  }
}

# ---------------------------------------------------------------------------
# Bucket policy: only this distribution may read objects.
# ---------------------------------------------------------------------------

data "aws_iam_policy_document" "bucket" {
  statement {
    sid       = "AllowCloudFrontRead"
    effect    = "Allow"
    actions   = ["s3:GetObject"]
    resources = ["${aws_s3_bucket.client.arn}/*"]

    principals {
      type        = "Service"
      identifiers = ["cloudfront.amazonaws.com"]
    }

    # Confused-deputy guard: without it any distribution in any account
    # could be pointed at this bucket.
    condition {
      test     = "StringEquals"
      variable = "AWS:SourceArn"
      values   = [aws_cloudfront_distribution.client.arn]
    }
  }
}

resource "aws_s3_bucket_policy" "client" {
  bucket = aws_s3_bucket.client.id
  policy = data.aws_iam_policy_document.bucket.json

  depends_on = [aws_s3_bucket_public_access_block.client]
}
