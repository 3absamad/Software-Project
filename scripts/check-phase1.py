"""Check the PayLink requirements and UML baseline using the Python standard library."""
from pathlib import Path
import re
import xml.etree.ElementTree as ET

from zipfile import ZipFile

if not __debug__:
    raise SystemExit("Run this evidence check without Python optimization.")

docs = Path(__file__).resolve().parents[1] / "docs"
read = lambda name: (docs / name).read_text(encoding="utf-8")
req = read("requirements.md")
trace = read("requirements-traceability.md")
rows = re.findall(r"^\| FR-(\d+) \| [^|]+ \| (Must|Should|Could) \|", req, re.M)
assert len(rows) == 28
assert [sum(p == kind for _, p in rows) for kind in ("Must", "Should", "Could")] == [19, 7, 2]
# Compare every priority to the supplied brief. Totals alone miss a swap.
with ZipFile(next((docs / "brief").glob("*.docx"))) as z:
    assignment = ET.fromstring(z.read("word/document.xml"))
brief_rows = []
for row in assignment.findall(".//{*}tr"):
    cells = ["".join(cell.itertext()).strip() for cell in row.findall("./{*}tc")]
    if len(cells) == 3 and re.fullmatch(r"FR-\d+", cells[0]):
        brief_rows.append((cells[0][3:], cells[2]))
assert rows == brief_rows, "Priority or FR order differs from the assignment"


def table_rows(text, prefix):
    return [[x.strip() for x in line.strip("|").split("|")]
            for line in text.splitlines() if line.startswith("| " + prefix)]


spec = table_rows(req, "FR-")
matrix = table_rows(trace, "FR-")
cases = table_rows(req, "HC")
assert len(matrix) == 28
assert cases == table_rows(trace, "HC"), "Hard case descriptions disagree"
assert table_rows(req, "AMB-") == table_rows(read("requirements-decisions.md"), "AMB-")
assert [r[0] for r in table_rows(trace, "NFR-")] == [r[0] for r in table_rows(req, "NFR-")]
for i, (number, priority) in enumerate(rows, 1):
    assert int(number) == i
    block = req.split(f"### US-{i:02}:", 1)[1].split("### US-")[0].split("## 4.")[0]
    assert f"`FR-{i}`" in block and f"**{priority}**" in block
    assert f"| FR-{i} | {priority} | US-{i:02} |" in trace
    scenarios = re.split(r"(?m)^\* \*\*Scenario ", block)[1:]
    assert len(scenarios) == 3
    labels = []
    for k, part in enumerate(scenarios, 1):
        match = re.match(rf"{k} \((.+)\):\*\*", part)
        assert match, f"Missing scenario {i}.{k}"
        labels.append(f"{k}. {match[1]}")
        assert re.findall(r"\*\*(Given|When|Then)\*\* +\S", part) == ["Given", "When", "Then"]
    hard = [row[0] for row in cases if f"FR-{i}" in row[2].split(", ")]
    actual = matrix[i-1]
    assert actual[3] == spec[i-1][3] and actual[4] == " · ".join(labels), f"FR-{i} mapping"
    assert actual[5] == (", ".join(hard) or "—"), f"FR-{i} hard case mapping"
    assert len(actual) == 8 and all(actual[6:]), f"FR-{i} missing owner or evidence status"
    for word in ["Given", "When", "Then"]:
        assert block.count(f"**{word}**") == 3
for label, count in [("NFR-", 6), ("HC", 8), ("AMB-", 14)]:
    assert len(re.findall(rf"^\| {label}\d+ \|", req, re.M)) == count
assert (docs / "requirements.pdf").read_bytes().startswith(b"%PDF-")
assert len(re.findall(r"^\| 2026-", read("prompt-log.md"), re.M)) >= 5
log = read("prompt-log.md")
entries = table_rows(log, "2026-")
assert all(len(row) == 7 and all(row) for row in entries[:7])
corrections = re.findall(r"^- Entries (\d+) and (\d+) ", log, re.M)
assert len(corrections) >= 2
for old, new in corrections:
    assert entries[int(old)-1][4] != entries[int(new)-1][4]
    assert "Fixed" in entries[int(new)-1][6], "Prompt log disagrees with feedback list"
required = {"domain-class", "use-case", "payment-state", "sequence-pay-bill",
            "sequence-refund-failed-payment", "er-diagram"}
assert required <= {p.stem for p in (docs / "design").glob("*.puml")}
for path in (docs / "design").glob("*.puml"):
    source = path.read_text()
    assert source.count("@startuml") == source.count("@enduml") == 1
    preview = ET.parse(path.parent / "preview" / (path.stem + ".svg")).getroot()
    assert preview.tag.endswith("svg") and preview.get("data-diagram-type")
state = read("design/payment-state.puml")
edges = re.findall(r"^(\w+) --> (\w+) : T(\d+)", state, re.M)
expected = [
    ("Initiated", "FundsHeld"), ("Initiated", "Rejected"),
    ("FundsHeld", "SentToBiller"), ("SentToBiller", "Completed"),
    ("SentToBiller", "Failed"), ("SentToBiller", "Unknown"),
    ("Unknown", "Completed"), ("Unknown", "Failed"), ("Failed", "Refunded")
]
assert edges == [(a, b, str(i)) for i, (a, b) in enumerate(expected, 1)]
arrows = re.findall(r"^\s*(\w+|\[\*\])\s*-+>\s*(\w+|\[\*\])", state, re.M)
assert len(arrows) == len(expected) + 4 and ("[*]", "Initiated") in arrows
assert [(a, b) for a, b in arrows if "[*]" not in (a, b)] == expected
model = read("design/domain-class.puml")
ports = (docs.parent / "PayLink/Contracts/Ports.cs").read_text()
members = re.search(r"enum PaymentState\s*\{([^}]+)\}", ports).group(1)
states = {item.strip() for item in members.split(",") if item.strip()}
assert states == {state for pair in expected for state in pair}
assert set(re.search(r"enum PaymentStatus\s*\{([^}]+)\}", model).group(1).split()) == states
assert 'Payment "1" -- "0..1" Hold' in model
for i, (a, b) in enumerate(expected, 1):
    assert re.search(rf"^\| T{i} \| {a} \| [^|]+ \| {b} \|", req, re.M)
assert set(re.findall(r"^(\w+) --> \[\*\]", state, re.M)) == {"Rejected", "Refunded", "Completed"}
erd = read("design/er-diagram.puml")
assert len(re.findall(r"^entity ", erd, re.M)) == 23
assert not any(x in erd for x in ("JSONB", "TIMESTAMP WITH TIME ZONE", "BOOLEAN"))
assert "Filtered unique payment_id" in erd and "Unique (account_id, idempotency_key)" in erd
pay = read("design/sequence-pay-bill.puml")
assert "+1, +5 and +15 minutes" in pay and "10 seconds" in pay
assert "break Repeated key" in pay and "alt Repeated delivery" in pay
assert pay.index("Commit FundsHeld") < pay.index("Send once with stable reference")
assert "Roll back" in read("design/sequence-refund-failed-payment.puml")
print("OK: 28 stories, 84 scenarios, 6 targets, 8 hard cases, 14 decisions, 6 diagrams, 9 transitions, 23 ER entities")
