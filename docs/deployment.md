# Deployment and recovery

## Team machine

Use a dedicated Linux runner with Docker Compose v2, Bash, curl and Python 3. Restrict the runner group to the approved main workflow, protect main, and limit the paylink-local environment to main. Register the label paylink-deploy. Do not expose this runner to pull requests. Set the repository variable PAYLINK_DEPLOY_ENABLED=true only after isolating the runner. Pull requests build and run on GitHub-hosted machines.

On a main push, the deployment job builds paylink-api tagged with the reviewed commit SHA under the persistent paylink_team Compose project. The job waits for service health and probes liveness, readiness and Swagger. It rebuilds locally and does not attest that the image digest matches CI. SQL and RabbitMQ credentials are generated separately on first start. Keep their volumes with their matching data volumes. Do not commit secrets.

Compose defaults PAYLINK_MESSAGING to true. Verify migrated=true on /ready and check that no deployment override disables delivery. Use the bundled simulated billers. Record the release SHA, run URL, sample transaction reference and actual health responses. The current health probe alone cannot prove a payment works.

## Rollback

Record the previous image printed in the deployment log. Keep its image locally. Back up SQL before schema changes. Use PAYLINK_ROLLBACK_SAFE=true only for confirmed backward-compatible releases. It permits automatic fallback on failed startup or health. For manual application recovery, run the following in the same team checkout with the previous 40-character SHA.

    bash scripts/deploy.sh PREVIOUS_SHA --rollback

This recreates only the API against existing volumes. Verify the health responses and a synthetic payment. For an incompatible schema, stop writes and coordinate a forward fix or reviewed restore with M1. Reverting the image cannot reverse a database change.

## Deployment comparison

| Option | Cost | Scaling | Risk |
|---|---|---|---|
| Team machine | Existing hardware and electricity | One host, limited by local memory and CPU | Laptop downtime interrupts service. Keep backups outside the host. |
| Cloud VM | Compute time, disks, backups and network traffic | Resize or add nodes and a load balancer | Team owns patching, firewall configuration and database recovery. |
| Managed containers | Runtime usage, logs, networking and separate persistent services | Replicate stateless workers using queue depth | More configuration, provider dependence and unexpected usage charges. |

Use the team machine for the graded demo. A managed platform would require separate persistent SQL and broker services and a single migration job before scaling replicas. No prices or real deployment results are assumed.

## Isolated CI fixture

The GitHub-hosted runner starts a fresh stack with messaging enabled, simulated SMS offline and the AquaCo refusal fixture. The separate integration container reads the SQL and broker credentials from mounted volumes and creates a unique test database using EF EnsureCreated. It rolls back one event, commits another, and checks both consumer receipts, delivery attempts and settlement state. The temporary runner is discarded. The fixture uses unique queues and restarts its consumers after publishing a duplicate. The separate scripts/m4-evidence.py check uses the migrated API, cookies, CSRF and synthetic wallets. It stops RabbitMQ during payment and refund, restarts it, checks the inbox, then imports a conflicting partial file twice with a temporary admin. The fixture grants that role only to a new synthetic account in the disposable CI database. Keep compose.ci.yaml out of deployment. Record the two step results and run URL before claiming success.
