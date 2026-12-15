# Journal: Matchmaking (finding a match and getting a server)

This journal entry tells how we decided to build matchmaking for HexFall: what we needed, why the managed AWS service for it is off the table, the two ways we considered, a small cost comparison, and why we chose a matchmaker that starts one server per match. Like the [client hosting](client-hosting.md) entry, it describes a design: nothing here is deployed yet, and what could not be verified is listed in [What is still open](#what-is-still-open).

The picture lives in [architecture.drawio](../diagrams/architecture.drawio), which now shows the target system including the matchmaker and the per-match servers. Open it in [diagrams.net](https://app.diagrams.net) or with the VS Code Draw.io extension. The decision is recorded in [DD-026](../DESIGN_DECISIONS.md#dd-026-matchmaker-service-with-one-fargate-task-per-match); the server it builds on is in [DD-005](../DESIGN_DECISIONS.md#dd-005-websockets-through-an-alb), [DD-006](../DESIGN_DECISIONS.md#dd-006-authoritative-server-on-ecs-fargate) and [DD-023](../DESIGN_DECISIONS.md#dd-023-netcode-for-gameobjects-over-websockets-with-a-headless-unity-server).

## What we needed

The menu already has a Lobby with a "Find match" button and a search timer, but the button only counts seconds: there is nothing to find. The networking code exists (the `NetworkSandbox` scene has a development Host/Client/Server panel), yet there is no deployed server and nothing that puts players together. The next goal is a real "Find match" that two people can use from two different PCs: both press it, both end up in the same match, on a server we run.

A match is free-for-all with 2 to 8 players and 3-minute rounds (DD-022). One Netcode for GameObjects server process hosts one match at a time. So the question is not only "where does the server run" (DD-006 answered that: ECS Fargate) but "how does a player learn which server to connect to".

## Why not GameLift

AWS has a service for exactly this, Amazon GameLift, with matchmaking (FlexMatch) and fleet management. It is not available to us: the lab account denies GameLift in every region ([AWS_ENVIRONMENT.md](../AWS_ENVIRONMENT.md)). DD-006 already recorded the consequence when it chose Fargate: "Matchmaking and server lifecycle must be built by hand instead of using GameLift". This entry is that work.

What is allowed in `eu-west-1` is what we need to build it by hand: API Gateway, Lambda, DynamoDB, ECS, ECR and Elastic Load Balancing were verified with read-only calls. Creating resources was not checked, so the first `terraform apply` is the real test.

## Two ways to do it

### Option 1: one always-on server

A single Fargate task runs all the time behind the ALB. "Find match" connects the player to that fixed address. The server keeps a waiting room and starts a match when two or more players are in.

It is the smallest thing that works: no API, no Lambda, no table, and it exercises everything the real system needs (the server build, the container, the WSS path through the ALB, the waiting room). Its limit is structural: one NGO process is one match at a time. Running several fixed tasks does not fix it, because something would have to decide which task each player joins, and that something is a matchmaker.

### Option 2: a matchmaker that starts one server per match

A small service sits in front of the servers. The client asks to be matched; the service groups players, starts one Fargate task for that match with `ECS RunTask`, and tells each client the address of its server. When the match ends, the task stops.

The pieces are an API Gateway HTTP API, a matchmaker Lambda, a DynamoDB table for tickets and matches, the ECS task launch and teardown, and the ECR image the tasks run. It is more to build and more that can fail. A Unity server image also has to start on demand, so players wait for a cold start that option 1 never has (how long is not measured yet).

## A mini cost analysis

The question is whether the extra pieces of option 2 pay for themselves. Prices are public on-demand rates for `eu-west-1`, checked on 2026-12-04.

**Sources.** The AWS pricing web pages ([Fargate](https://aws.amazon.com/fargate/pricing/), [Elastic Load Balancing](https://aws.amazon.com/elasticloadbalancing/pricing/), [Lambda](https://aws.amazon.com/lambda/pricing/), [API Gateway](https://aws.amazon.com/api-gateway/pricing/), [DynamoDB on-demand](https://aws.amazon.com/dynamodb/pricing/on-demand/)) did not expose the Ireland tables to our fetch, so the figures come from the AWS Price List bulk files, which are the same data per region, for example `https://pricing.us-east-1.amazonaws.com/offers/v1.0/aws/AmazonECS/current/eu-west-1/index.json` (the ECS file reports publication date 2026-11-25). The other files follow the same pattern with `AWSELB`, `AWSLambda`, `AmazonApiGateway` and `AmazonDynamoDB`.

| Item | Price in eu-west-1 |
|---|---|
| Fargate Linux/x86 vCPU | $0.04048 per vCPU-hour |
| Fargate Linux/x86 memory | $0.004445 per GB-hour |
| Fargate Linux/ARM vCPU, memory | $0.03238 per vCPU-hour, $0.00356 per GB-hour |
| Application Load Balancer | $0.0252 per hour, plus $0.008 per LCU-hour |
| Lambda | $0.20 per million requests, $0.0000166667 per GB-second (x86) |
| API Gateway HTTP API | $1.11 per million requests (first 300 million) |
| DynamoDB on-demand | $0.705 per million writes, $0.1415 per million reads |

**Assumptions (to be measured, not facts).** A server task of 1 vCPU and 2 GB: $0.04048 + 2 × $0.004445 = $0.04937 per hour. A match occupies its task for 8 minutes: the 3-minute round plus about 5 minutes of image start, lobby and shutdown. Each match makes about 30 control-plane calls (tickets, polling, match lookup) with a 128 MB, 100 ms Lambda, a few DynamoDB writes and about 30 reads: that comes to about $0.00006 per match, around 1% of the compute, so it is rounded into the table. Free tiers are ignored. ARM would be about 20% cheaper on compute; whether the Unity Linux server runs on ARM was not verified, so the table uses x86. Public IPv4 addresses, logs and data transfer are not included.

**Both options.** The ALB is on in both: 720 hours × $0.0252 = $18.14 per month, plus LCU charges that depend on traffic (at most about $5.76 per month if it averaged one LCU, an assumption). It is common cost, so it does not change the comparison.

**The game server task, per 30-day month:**

| Case | Task hours | Monthly cost |
|---|---|---|
| Option 1: always on | 720 | $35.55 |
| Option 2 with 50 matches per day | 200 | about $10.0 |
| Option 2 with 180 matches per day | 720 | about $35.9 |
| Option 2 with 500 matches per day | 2000 | about $99.6 |

**Break-even.** Option 2 costs as much as option 1 when its tasks add up to 720 task-hours a month, which is about 5,400 matches (180 per day) at 8 minutes each. That number is also the most one server can host: 24 hours of back-to-back 8-minute matches is exactly 180. Below it, option 2 pays only for the time matches really run, so the cost scales with use; at 50 matches a day it is about 28% of option 1. Above it, option 1 cannot keep up at all and would need a second server and a matchmaker anyway, so the comparison stops being fair to it.

**Where option 2 is not cheaper.** A server that is busy nearly all day costs the same in both, and the control plane adds a little. Keeping a warm spare task to hide the cold start adds a full always-on task ($35.55 a month) on top of the per-match tasks. And the cost that this table does not show is ours: more code, more Terraform and more failure modes to test.

## Why option 2

The user chose option 2. It scales to several matches at once, and it is cheaper whenever one server would not be saturated, because compute is paid only while matches run. Option 1 is not wasted: it is the stepping stone. The server build, the container, the WSS path and the waiting-room logic are exactly what option 2 reuses; only the way a client learns the server address changes (a fixed URL becomes a matchmaker answer).

## How a match comes together

This is the design intent, the part that DD-026 records:

1. The client calls the matchmaker API to ask for a match (a ticket) and then polls the ticket.
2. The matchmaker Lambda keeps tickets and matches in DynamoDB. When enough players are waiting (2 to 8, DD-022), it creates a match and starts one Fargate task for it from the ECR image.
3. Each polling client receives the address of its match server and connects to it with WSS, as DD-005 and DD-023 describe.
4. The task runs the match and stops when it ends.

The existing `MatchSearchTimer` covers the waiting time, including the cold start.

## What is still open

These are not verified and should be settled when building, not assumed:

- **A valid certificate for WSS.** A browser on the HTTPS client page needs `wss://` with a valid certificate. DD-005 and DD-023 put TLS at the ALB with certificates in AWS Certificate Manager, which requires a domain name we control. AWS_ENVIRONMENT.md already warns that custom domains and ACM certificates may be blocked by the lab (it names the CloudFront case). Until a first `apply` shows whether an ALB HTTPS listener with a certificate is possible, the WSS path is a design, not a fact. A candidate fallback to evaluate is placing CloudFront (default `*.cloudfront.net` domain) in front of the ALB.
- **Routing to the right task.** With one task per match, the ALB must send each connection to the task of its match. The design follows DD-005: the matchmaker gives each match its own path on the ALB, backed by a per-match target group and listener rule, and returns that path in the address. To verify: that a task started with `RunTask` has to be registered by our own code (ECS services do it automatically, standalone tasks, as far as we know, do not), the ALB limits on rules and target groups, how long registration takes, cleanup when the match ends, and whether the lab allows it.
- **Cold start.** How long a Unity server image takes to pull and boot on Fargate is unknown. If it is too long for the search screen, warm spare tasks cost an always-on task each.
- **Who may ask for a match.** Registered players have Cognito tokens (DD-014); guests are local-only and have none. Whether and how the API authenticates callers is not decided.
- **Permissions.** The Lambda role must be named `student-*` with `StudentBoundary`, and passing a task role to ECS is allowed only for `student-*` roles and the pre-provisioned `studentEcsTaskExecutionRole` (AWS_ENVIRONMENT.md). Only the first apply confirms the create permissions.
- **Task size.** 1 vCPU and 2 GB is a guess; the real size comes from measuring a headless Unity server with 8 players.
