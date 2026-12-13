#!/usr/bin/env bash
set -euo pipefail
umask 077

# Compose runs this branch once before SQL Server. Only this step mounts the volume read-write.
if [[ ${1:-} == --volume ]]; then
    dir=${2:-/run/paylink}
    file="$dir/sa-password"
    if [[ -e "$file" || -L "$file" ]]; then
        [[ -f "$file" && -s "$file" && ! -L "$file" ]] || { echo "Invalid saved SQL credential." >&2; exit 1; }
        if [[ -n ${MSSQL_SA_PASSWORD:-} && $(<"$file") != "$MSSQL_SA_PASSWORD" ]]; then
            echo "Existing SQL volume and supplied password disagree. Restore the matching configuration." >&2
            exit 1
        fi
        exit 0
    fi
    secret=${MSSQL_SA_PASSWORD:-}
    if [[ -z "$secret" ]]; then
        random=$(od -An -N 24 -tx1 /dev/urandom | tr -d '[:space:]')
        [[ ${#random} == 48 ]] || exit 1
        secret="Pl9!$random"
    fi
    [[ "$secret" != *$'\n'* && "$secret" != *$'\r'* ]] || { echo "SQL password must be a single line." >&2; exit 1; }
    temp=$(mktemp "$dir/.sa-XXXXXXXX")
    trap 'rm -f -- "$temp"' EXIT
    printf '%s' "$secret" > "$temp"
    chgrp "${3:-20001}" "$temp"
    chmod 0440 "$temp"
    # An atomic link refuses to overwrite a key created by a competing initializer.
    ln "$temp" "$file"
    exit 0
fi

# Optional compatibility path for existing .env-based clones, used before first launch only.
cd "$(dirname "$0")/.."
if [[ -e .env || -L .env ]]; then
    echo "Existing .env left unchanged."
    exit 0
fi
set -o noclobber
random="$(openssl rand -hex 20)"
printf 'MSSQL_SA_PASSWORD=Pl9!%s\n' "$random" > .env
echo "Created private .env. Keep it paired with the same local SQL volume."
