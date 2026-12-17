#!/usr/bin/env bash
set -euo pipefail
export COMPOSE_PROJECT_NAME=paylink_team
revision=${1:?Provide the release commit SHA}
[[ "$revision" =~ ^[0-9a-f]{40}$ ]] || exit 2
previous=$(docker compose ps -q api)
old_image=""
if [[ -n "$previous" ]]; then
    old_image=$(docker inspect --format '{{.Config.Image}}' "$previous")
fi
export PAYLINK_REVISION="$revision"
if [[ ${2:-} == --rollback ]]; then
    docker image inspect "paylink-api:$revision" >/dev/null
    docker compose up -d --no-build --no-deps api
    bash scripts/smoke.sh
    exit 0
fi
[[ "$(git rev-parse HEAD)" == "$revision" ]] || exit 2
docker compose config --quiet
docker compose build
echo "Previous image: $old_image"
if docker compose up -d --no-build --wait --wait-timeout 240 && bash scripts/smoke.sh; then
    echo "Healthy release $revision"
    exit 0
fi
if [[ "$old_image" =~ ^paylink-api:([0-9a-f]{40})$ && "${PAYLINK_ROLLBACK_SAFE:-false}" == true ]]; then
    bash scripts/deploy.sh "${old_image#paylink-api:}" --rollback
else
    echo "Check schema compatibility and the previous image before manual recovery." >&2
fi
exit 1
