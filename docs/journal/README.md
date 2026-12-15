# Decision Journal

These entries narrate **how** we reached a design: the questions we asked, the options we weighed, and why some were ruled out. They are written while the work is being designed, so they can describe things that are not built yet.

The final, implemented result of each decision is recorded separately in [DESIGN_DECISIONS.md](../DESIGN_DECISIONS.md), without the path that led to it.

| Entry | Topic |
|---|---|
| [client-hosting.md](client-hosting.md) | Minimum deployment of the WebGL client on S3 + CloudFront, provisioned with Terraform |
| [ci-cd.md](ci-cd.md) | Pipeline that builds, deploys and smoke-tests the client: OIDC, runtime config, upload order |
| [authentication.md](authentication.md) | Player accounts with Amazon Cognito: why not ECS or Lambda + API Gateway, how `config.json` wires it, bugs found on dev |
| [matchmaking.md](matchmaking.md) | Matchmaking without GameLift: always-on server vs a matchmaker that starts one Fargate task per match, with a cost comparison and the open questions about WSS routing |
| [ci-pr-checks.md](ci-pr-checks.md) | Pull request checks in practice: what "skipped" means, Unity tests that may never run in CI, a Terraform module CI never checks |
