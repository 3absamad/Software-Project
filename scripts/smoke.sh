#!/usr/bin/env bash
set -euo pipefail
base="${1:-http://127.0.0.1:${PAYLINK_PORT:-8080}}"
attempts="${SMOKE_ATTEMPTS:-30}"
body=$(mktemp)
trap 'rm -f -- "$body"' EXIT

check_body() {
    python3 - "$1" "$body" <<'PY'
import json
import sys
try:
    with open(sys.argv[2], encoding="utf-8") as stream:
        payload = json.load(stream)
    route = sys.argv[1]
    if route == "health":
        valid = payload.get("status") == "up"
    elif route == "ready":
        valid = payload.get("sqlServer") == "ready" and payload.get("migrated") is True
    else:
        valid = bool(payload.get("openapi")) and all(
            "get" in payload["paths"][path] for path in ("/health", "/ready", "/api/v1/notifications", "/api/v1/support/reconciliations/alerts")
        )
except (ValueError, AttributeError, TypeError, KeyError, OSError):
    valid = False
sys.exit(0 if valid else 1)
PY
}

for route in health ready swagger/v1/swagger.json; do
    ok=false
    for ((i=1; i<=attempts; i++)); do
        if code=$(curl --silent --max-time 6 --output "$body" --write-out '%{http_code}' "$base/$route") &&
            [[ "$code" == 200 ]] && check_body "$route"; then
            echo "OK /$route"
            ok=true
            break
        fi
        if ((i < attempts)); then sleep 2; fi
    done
    if [[ "$ok" != true ]]; then
        echo "Missing or invalid response from $base/$route" >&2
        exit 1
    fi
done
