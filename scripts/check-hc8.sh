#!/usr/bin/env bash
set -euo pipefail
cd "$(git rev-parse --show-toplevel)"
sandbox=$(mktemp -d)
trap 'rm -rf -- "$sandbox"' EXIT
# Use the staged snapshot, including the two new files before their commit.
git checkout-index --all --prefix="$sandbox/"
cd "$sandbox"
fixture=tests/fixtures/hc8
destination=PayLink/Modules/Billers/Integration/GasCo
mkdir -p "$destination"
cp "$fixture/GasCoAdapter.cs" "$destination/"
cp "$fixture/GasCoTests.cs" tests/PayLink.Tests/Billers/
export HC8_CONFIG="$sandbox/$fixture/gasco.json"
dotnet test tests/PayLink.Tests/PayLink.Tests.csproj -c Release \
    --filter 'FullyQualifiedName~PayLink.Tests.Billers.' \
    --logger 'trx;LogFileName=hc8.trx' --results-directory "$sandbox/results"
python3 - "$sandbox/results/hc8.trx" <<'PY'
import sys
from xml.etree import ElementTree
rows = ElementTree.parse(sys.argv[1]).findall(".//{*}UnitTestResult")
for suite in ("GasCoTests", "AquaCoAdapterTests", "BillerGatewayTests", "ProviderFlowTests", "AdapterRegistryTests"):
    group = [row for row in rows if ("." + suite + ".") in row.attrib["testName"]]
    if not group or any(row.attrib["outcome"] != "Passed" for row in group):
        sys.exit("Missing or incomplete suite: " + suite)
    print("PASS", suite, len(group))
PY
