"""Run only in the disposable GitHub-hosted Compose project."""
import os
from pathlib import Path
import re
import runpy
import secrets
import time
import uuid

demo = runpy.run_path(str(Path(__file__).with_name("demo-phase2.py")))
check = demo["check"]


def sql(statement):
    # Keep the password inside the SQL container and out of command arguments.
    return demo["run"](
        "docker", "compose", "exec", "-T", "sql", "bash", "-ec",
        'export SQLCMDPASSWORD="$(cat /run/paylink/sa-password)" && '
        'exec /opt/mssql-tools18/bin/sqlcmd -C -S localhost -U sa -d PayLinkDB -b -h -1 -W',
        stdin=("SET NOCOUNT ON;\n" + statement + "\nGO\n").encode(), read=True)


def upload(admin, day, ref):
    boundary = uuid.uuid4().hex
    fields = {"billerCode": "AquaCo", "settlementDate": day, "isComplete": "false"}
    parts = [f'Content-Disposition: form-data; name="{key}"\r\n\r\n{value}'
             for key, value in fields.items()]
    parts.append('Content-Disposition: form-data; name="file"; filename="batch.csv"\r\n'
                 f'Content-Type: text/csv\r\n\r\nreference,amount,status\n{ref},350.00,paid\n')
    data = "".join(f"--{boundary}\r\n{part}\r\n" for part in parts) + f"--{boundary}--\r\n"
    return admin("admin/reconciliations", data.encode(),
                 content_type=f"multipart/form-data; boundary={boundary}")


def verify_inbox(call, refs):
    deadline = time.monotonic() + 140
    while time.monotonic() < deadline:
        notices = call("notifications")
        if len(notices) == 4 and all(n["status"] != "Pending" for n in notices):
            break
        time.sleep(1)
    else:
        raise RuntimeError("Expected four final deliveries")
    for company, ref in refs.items():
        rows = [n for n in notices if ref in n["body"]]
        check({(n["channel"], n["status"], n["attempts"]) for n in rows} ==
              {("Sms", "Undelivered", 4), ("Push", "Delivered", 1)}, "Unexpected delivery")
        if company == "AquaCo":
            check(all("outstanding balance" in n["body"].lower() for n in rows), "Missing refusal reason")
    check(call("payments/" + refs["ElectroCo"])["state"] == "Completed", "Payment changed")
    demo["wallet"](call, 647.5)
    print("HC5 passed. SMS exhausted four attempts, push succeeded and payment stayed Completed.")


def verify_conflict(call, ref):
    check(re.fullmatch(r"PL-\d{8}-[A-F0-9]{10}", ref), "Unexpected payment reference")
    day = sql("SELECT CONVERT(char(10), CreatedAt AT TIME ZONE 'Egypt Standard Time', 23) "
              f"FROM payments WHERE Reference='{ref}' AND State='Refunded'")
    check(re.fullmatch(r"\d{4}-\d{2}-\d{2}", day), "Missing refunded payment")
    # Seed an admin only for a newly generated account in this disposable database.
    user = {"phone": "011" + str(secrets.randbelow(90000000) + 10000000),
            "password": "Fixture!9" + secrets.token_hex(12)}
    _, register = demo["api"](8080)
    actor = uuid.UUID(register(user, True))
    sql(f"UPDATE accounts SET Role='Admin' WHERE Id='{actor}' AND Phone='{user['phone']}' "
        "AND Role='Customer'; IF @@ROWCOUNT <> 1 THROW 50001, 'Fixture setup failed', 1;")
    admin, login = demo["api"](8080)
    login(user)
    count = "SELECT COUNT(*) FROM ledger_entries"
    before = sql(count)
    report = upload(admin, day, ref)
    batch = uuid.UUID(report["id"])
    check(upload(admin, day, ref)["id"] == report["id"], "Replay created another batch")
    check(sum(a["batchId"] == report["id"] and a["reference"] == ref and
              a["type"] == "StateConflict" and a["critical"]
              for a in admin("support/reconciliations/alerts")) == 1, "Expected one critical alert")
    check(sql(f"SELECT COUNT(*) FROM audit_logs WHERE Action='settlement_import' "
              f"AND Actor='{actor}' AND Reference='{batch}'") == "1", "Incorrect audit count")
    check(sql(count) == before and call("payments/" + ref)["state"] == "Refunded", "Money moved")
    demo["wallet"](call, 647.5)
    print("HC7 passed. One audited import, critical conflict, unchanged ledger count and wallet.")


if __name__ == "__main__":
    project = "paylink_ci_" + os.environ["GITHUB_RUN_ID"] + "_" + os.environ["GITHUB_RUN_ATTEMPT"]
    check(os.environ.get("M4_RUNNER") == "github-hosted"
          and os.environ.get("COMPOSE_PROJECT_NAME") == project
          and os.environ.get("COMPOSE_FILE") == "compose.yaml:compose.ci.yaml",
          "Requires the temporary CI stack")
    customer, sign_in = demo["api"](8080)
    # Confirm payment and refund complete while the broker is unavailable.
    demo["run"]("docker", "compose", "stop", "rabbit")
    try:
        references = demo["demonstrate"](customer, sign_in, lambda _: None)
        check(not customer("notifications"), "Unexpected delivery while broker was offline")
    finally:
        demo["run"]("docker", "compose", "start", "rabbit")
    verify_inbox(customer, references)
    verify_conflict(customer, references["AquaCo"])
