#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
case "${1:-}" in
    1|2) export M3_ELECTRO_CHECK="$1" ;;
    *) echo "Usage: bash scripts/check-electroco.sh 1|2" >&2; exit 2 ;;
esac
export NO_PROXY="127.0.0.1,localhost,${NO_PROXY:-}" no_proxy="127.0.0.1,localhost,${no_proxy:-}"
dotnet build mocks/electroco/ElectroCo.Mock.csproj -c Release
dotnet build tests/PayLink.BillerSmoke/PayLink.BillerSmoke.csproj -c Release
dotnet tests/PayLink.BillerSmoke/bin/Release/net8.0/PayLink.BillerSmoke.dll
