#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
dotnet test tests/PayLink.Tests/PayLink.Tests.csproj -c Release
for provider in ElectroCo AquaCo TopUpNet; do
    dotnet build "mocks/${provider,,}/$provider.Mock.csproj" -c Release
done
dotnet build tests/PayLink.BillerSmoke/PayLink.BillerSmoke.csproj -c Release
export NO_PROXY="127.0.0.1,localhost,${NO_PROXY:-}" no_proxy="127.0.0.1,localhost,${no_proxy:-}"
dotnet tests/PayLink.BillerSmoke/bin/Release/net8.0/PayLink.BillerSmoke.dll
git diff --cached --check
git diff --cached --stat
