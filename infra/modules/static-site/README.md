# static-site

Private S3 bucket plus a CloudFront distribution (Origin Access Control) that serves the Unity WebGL client over HTTPS. The design and the reason for each setting are in [docs/journal/client-hosting.md](../../../docs/journal/client-hosting.md).

Terraform owns the infrastructure only. Files are uploaded by `tools/deploy_webgl.py`, which reads the outputs below.

## Inputs

| Name | Type | Default | Description |
|---|---|---|---|
| `project` | string | `hexfall` | Feeds the bucket name. |
| `environment` | string | required | Feeds the bucket name (`<project>-<environment>-client-<account id>`). |
| `price_class` | string | `PriceClass_100` | One of `PriceClass_100`, `PriceClass_200`, `PriceClass_All`. |
| `enable_versioning` | bool | `false` | Bucket versioning `Enabled` or `Suspended`. |
| `force_destroy` | bool | `false` | Let `terraform destroy` delete a non-empty bucket. |
| `default_root_object` | string | `index.html` | Object served for the bare URL. |
| `tags` | map(string) | `{}` | Extra tags. |
| `enable_match_server` | bool | `false` | Add the match server origin and the `/match` behavior. Off: the distribution is exactly the client-only site. |
| `match_server_origin_domain` | string | `null` | ALB DNS name (HTTP on port 80). Required when `enable_match_server` is true. |
| `match_server_origin_header_name` | string | `null` | Header CloudFront adds to requests for the match server origin (game-server output `origin_verify_header_name`). Required with `enable_match_server`. |
| `match_server_origin_secret` | string (sensitive) | `null` | Value of that header; the ALB rule requires it, so only this distribution reaches the server. Required with `enable_match_server`. |
| `match_server_path_pattern` | string | `/match` | Path routed to the match server; must equal the server's `-wsPath`. |

With the match server on, the viewer side is https-only (`viewer_protocol_policy = https-only`, so the page opens `wss://`), while the origin side is plain HTTP on port 80 (`http-only`: the ALB has no certificate, and the CloudFront to ALB leg is accepted for layer 2). The path goes to the ALB with `GET/HEAD/OPTIONS`, the managed `CachingDisabled` cache policy and the managed `AllViewer` origin request policy (AWS's WebSocket guide asks for all viewer headers, or at least `Sec-WebSocket-Key` and `Sec-WebSocket-Version`, to reach the origin).

## Outputs

| Name | Description |
|---|---|
| `bucket_name` | Upload target. |
| `bucket_arn` | Bucket ARN. |
| `distribution_id` | Target of the cache invalidation. |
| `distribution_arn` | Distribution ARN. |
| `distribution_domain_name` | The `dxxxx.cloudfront.net` host. |
| `url` | `https://<domain>`. |

## Tests

```bash
terraform init -backend=false
terraform test
```

The tests use `mock_provider "aws"`, so they need no credentials and touch no AWS API.
