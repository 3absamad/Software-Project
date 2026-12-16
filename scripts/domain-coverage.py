"""Count unique source lines, including compiler-generated async state machines."""
from pathlib import Path
import sys
from xml.etree import ElementTree

lines = {}
for report in Path(sys.argv[1]).rglob("coverage.cobertura.xml"):
    for node in ElementTree.parse(report).iter("class"):
        name = node.attrib["name"].split("/")[0]
        if not name.startswith("PayLink.Modules."):
            continue
        if ".Messaging." in name:
            if name.split(".")[-1] not in {
                "NotificationDeliveryService", "PaymentNotificationHandler", "ReconciliationService"
            }:
                continue
        elif name.endswith(("Registration", "Configuration", "Controller")):
            continue
        for line in node.findall("./lines/line"):
            key = (node.attrib["filename"], int(line.attrib["number"]))
            lines[key] = lines.get(key, False) or int(line.attrib["hits"]) > 0

if not lines:
    raise SystemExit("Missing PayLink domain line coverage")
hit = sum(lines.values())
print(f"Domain lines covered: {hit}/{len(lines)} ({hit/len(lines):.2%})")
if hit * 100 <= 70 * len(lines):
    raise SystemExit("Domain line coverage must exceed 70%")
