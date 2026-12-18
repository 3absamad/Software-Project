"""Exercise the real command lines over loopback with disposable test doubles."""
from decimal import Decimal
from http.cookies import SimpleCookie
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
import json
import os
from pathlib import Path
import subprocess
import sys
import tempfile
import threading
import unittest
import uuid

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "benchmarks"))
from payments import summarize
from paylink import Api, ApiError, encode, money


class Fixture(BaseHTTPRequestHandler):
    def log_message(self, *args):
        pass

    def reply(self, data, status=200, cookie=None):
        self.send_response(status)
        self.send_header("Content-Type", "application/json")
        if cookie:
            self.send_header("Set-Cookie", cookie + "; Path=/; HttpOnly; SameSite=Strict")
        self.end_headers()
        self.wfile.write(json.dumps(data, default=str).encode())

    def do_GET(self):
        self.do_POST()

    def do_POST(self):
        body = json.loads(self.rfile.read(int(self.headers.get("Content-Length", 0))) or b"{}", parse_float=Decimal)
        path = self.path.removeprefix("/api/v1/")
        s = self.server
        with s.lock:
            cookies = SimpleCookie(self.headers.get("Cookie", ""))
            session = cookies.get("PayLink.Session")
            user = session.value if session else None
            if s.cookie_mode:
                # The request token is bound to the identity at the time of issuance.
                expected = "signed-" + user if user else "anonymous"
                if path == "sessions/csrf" and self.command == "GET":
                    return self.reply({"token": expected}, cookie="PayLink.TestCsrf=demo")
                if self.command == "POST" and (
                    "PayLink.TestCsrf" not in cookies or cookies["PayLink.TestCsrf"].value != "demo"
                    or self.headers.get("X-CSRF-TOKEN") != expected
                ):
                    return self.reply({"title": "Invalid CSRF token"}, 400)
            elif path == "sessions/csrf":
                return self.reply({}, 404)
            if path == "accounts":
                s.wallets[body["phone"]] = 0
                return self.reply({}, 201)
            if path == "sessions":
                if s.cookie_mode:
                    return self.reply({"id": str(uuid.uuid4()), "role": "Customer", "phone": body["phone"]},
                                      cookie="PayLink.Session=" + body["phone"])
                return self.reply({"accessToken": body["phone"]})
            if not s.cookie_mode:
                user = self.headers.get("Authorization", "").removeprefix("Bearer ")
            if user not in s.wallets:
                return self.reply({}, 401)
            if path == "wallet":
                return self.reply({"available": s.wallets[user], "held": 0})
            if path == "wallet/top-ups":
                s.wallets[user] += body["amount"]
                return self.reply({})
            if path == "wallet/transactions":
                return self.reply([{"type": "FixtureHistory"}])
            if path == "inquiries":
                inquiry = str(uuid.uuid4())
                s.quotes[inquiry] = (user, body["billerCode"])
                return self.reply({"inquiryId": inquiry, "amount": 350, "fee": "2.50", "total": "352.50"})
            if path == "payments":
                key = self.headers.get("Idempotency-Key")
                if not key or key in s.keys or uuid.UUID(key).version != 4 or list(body) != ["inquiryId"]:
                    return self.reply({}, 409)
                s.keys.add(key)
                owner, provider = s.quotes.pop(body["inquiryId"])
                if user != owner:
                    return self.reply({}, 403)
                if provider == "AquaCo":
                    return self.reply({"reference": key, "state": "Failed"}, 202)
                s.wallets[user] -= Decimal("352.50")
                return self.reply({"reference": key, "state": "Completed"})
            if path.startswith("payments/"):
                return self.reply({"reference": path.split("/")[1], "state": "Refunded", "reason": "Overpayment"})
            return self.reply({}, 404)


class Checks(unittest.TestCase):
    def test_counting(self):
        rows = [(second + i / 100, .02, f"{second}-{i}", None)
                for second in range(60) for i in range(100)]
        self.assertTrue(summarize(rows, 60)["sustained_target"])
        rows[-1] = (.25, .02, "extra", None)
        self.assertFalse(summarize(rows, 60)["sustained_target"])
        report = summarize([(0, .1, "a", None), (1, .2, "a", None),
                            (2, .1, "b", None), (1, 0, None, "pending")], 2)
        self.assertEqual([1, 0], report["completed_per_second"])
        self.assertEqual(3, sum(report["errors_or_exclusions"].values()))

    def test_local_only_and_money(self):
        for url in ["https://example.invalid", "http://localhost@remote.invalid", "http://127.0.0.1/a"]:
            with self.assertRaises(ApiError):
                Api(url)
        self.assertEqual(b'{"amount":350.25}', encode({"amount": money("350.25")}))
        for amount in ["-1", "0", "350.001", "NaN"]:
            with self.assertRaises(ApiError):
                money(amount)

    def test_cookie_and_csrf(self):
        self.exercise(True)

    def test_loopback(self):
        self.exercise(False)

    def exercise(self, cookie_mode):
        with ThreadingHTTPServer(("127.0.0.1", 0), Fixture) as server, tempfile.TemporaryDirectory() as folder:
            server.cookie_mode = cookie_mode
            server.wallets, server.quotes, server.keys, server.lock = {}, {}, set(), threading.Lock()
            thread = threading.Thread(target=server.serve_forever, daemon=True)
            thread.start()
            self.addCleanup(thread.join, 2)
            self.addCleanup(server.shutdown)
            base = f"http://127.0.0.1:{server.server_port}"

            def invoke(script, *args, stdin=""):
                result = subprocess.run([sys.executable, "-B", str(ROOT / script), "--base", base, *args],
                                        input=stdin, capture_output=True, text=True, timeout=15,
                                        env={**os.environ, "PAYLINK_TEST_PASSWORD": "fixture-only"})
                self.assertEqual(0, result.returncode, result.stderr)
                self.assertNotIn("fixture-only", result.stdout)
                return result.stdout

            cli = ["client/paylink.py", "--phone", "01000000001"]
            invoke(*cli, "register", "Test Customer")
            invoke(*cli, "topup", "1000")
            output = invoke(*cli, "demo", stdin="PAY\nPAY\n")
            for marker in ("Verified Completed", "Verified Refunded", "FixtureHistory"):
                self.assertIn(marker, output)
            self.assertEqual(Decimal("647.50"), server.wallets["01000000001"])
            report = Path(folder) / "trial.json"
            options = ["--local-mocks", "--rate", "6", "--seconds", "1", "--warmup", "0"]
            invoke("benchmarks/payments.py", "seed", *options)
            invoke("benchmarks/payments.py", "run", *options, "--stack", "fixture", "--output", str(report))
            data = json.loads(report.read_text())
            self.assertEqual(2, data["accounts"])
            self.assertFalse(data["sustained_target"])
            self.assertEqual(8, len(server.keys))
            self.assertEqual(6, data["unique_completed"] + data["errors_or_exclusions"].get("outside window", 0))


if __name__ == "__main__":
    unittest.main()
