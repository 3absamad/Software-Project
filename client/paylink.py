"""Local PayLink client. One HTTP attempt per operation, no redirects."""
import argparse
import getpass
import http.client
import json
import os
import re
import time
import uuid
from decimal import Decimal
from http.cookies import SimpleCookie
from urllib.parse import quote, urlsplit


class ApiError(Exception):
    def __init__(self, message, status=None):
        super().__init__(message)
        self.status = status


def password():
    value = os.getenv("PAYLINK_TEST_PASSWORD") or getpass.getpass("Synthetic account password: ")
    if not value:
        raise ApiError("Missing password")
    return value


def money(value):
    if not re.fullmatch(r"[0-9]{1,9}(?:\.[0-9]{1,2})?", str(value)) or Decimal(value) <= 0:
        raise ApiError("Enter a positive amount with at most two decimal places")
    return Decimal(value)


def encode(body):
    # Only top-level amount is numeric in the client request contract.
    fields = []
    for key, value in body.items():
        raw = str(money(value)) if isinstance(value, Decimal) else json.dumps(value)
        fields.append(json.dumps(key) + ":" + raw)
    return ("{" + ",".join(fields) + "}").encode()


class Api:
    def __init__(self, base):
        url = urlsplit(base)
        if (url.scheme not in ("http", "https") or url.hostname not in ("127.0.0.1", "localhost", "::1")
                or url.username is not None or url.query or url.fragment or url.path not in ("", "/")):
            raise ApiError("Use a loopback HTTP(S) origin without credentials or a path")
        self.origin = url
        self.headers = {"Accept": "application/json"}
        self.cookies = SimpleCookie()

    def _csrf(self, *, before_login=False):
        try:
            reply = self.call("sessions/csrf")
        except ApiError as exc:
            # Older bearer-only test hosts have no anti-forgery endpoint.
            if before_login and exc.status == 404 and not self.cookies:
                return
            raise
        token = reply.get("token") if isinstance(reply, dict) else None
        if not isinstance(token, str) or not token.strip() or not self.cookies:
            raise ApiError("Missing CSRF token or cookie")
        self.headers["X-CSRF-TOKEN"] = token

    def call(self, path, body=None, key=None, accepted=()):
        connection = (http.client.HTTPSConnection if self.origin.scheme == "https"
                      else http.client.HTTPConnection)(self.origin.hostname, self.origin.port, timeout=20)
        headers = self.headers.copy()
        if self.cookies:
            headers["Cookie"] = "; ".join(c.OutputString(attrs=[]) for c in self.cookies.values())
        if key:
            headers["Idempotency-Key"] = key
        if body is not None:
            headers["Content-Type"] = "application/json"
        try:
            connection.request("GET" if body is None else "POST", "/api/v1/" + path,
                               None if body is None else encode(body), headers)
            response = connection.getresponse()
            raw = response.read()
            if response.status not in accepted and not 200 <= response.status < 300:
                raise ApiError("HTTP " + str(response.status), response.status)
            for name, value in response.getheaders():
                if name.lower() == "set-cookie":
                    self.cookies.load(value)
            data = json.loads(raw, parse_float=Decimal) if raw else {}
            if path == "sessions":
                token = data.get("accessToken") or data.get("token")
                if token:
                    self.headers["Authorization"] = "Bearer " + token
                elif "PayLink.Session" not in self.cookies:
                    raise ApiError("No login token or session cookie")
                if data.get("csrfToken"):
                    self.headers["X-CSRF-TOKEN"] = data["csrfToken"]
                return {}
            return data
        except (http.client.HTTPException, OSError, ValueError) as exc:
            raise ApiError(type(exc).__name__) from None
        finally:
            connection.close()

    def register(self, phone, secret, name):
        self._csrf(before_login=True)
        self.call("accounts", {"phone": phone, "password": secret, "fullName": name})

    def login(self, phone, secret):
        if "X-CSRF-TOKEN" not in self.headers:
            self._csrf(before_login=True)
        self.call("sessions", {"phone": phone, "password": secret})
        if "PayLink.Session" in self.cookies:
            # A token issued to the anonymous principal is invalid after sign-in.
            self._csrf()

    def fund(self, amount):
        self.call("wallet/top-ups", {"amount": money(amount), "source": "Card"}, str(uuid.uuid4()))

    def inquire(self, provider, subscriber, amount=None):
        service = {"ElectroCo": "electricity", "AquaCo": "water", "TopUpNet": "mobile"}[provider]
        body = {"billerCode": provider, "serviceCode": service, "subscriber": subscriber}
        if service == "mobile":
            body["amount"] = money(amount)
        result = self.call("inquiries", body)
        try:
            uuid.UUID(result["inquiryId"])
            amount, fee, total = (Decimal(str(result[k])) for k in ("amount", "fee", "total"))
            if amount < 0 or fee < 0 or amount + fee != total:
                raise ValueError()
        except (KeyError, TypeError, ValueError, AttributeError, ArithmeticError):
            raise ApiError("Invalid quote") from None
        return result

    def pay(self, inquiry_id, key):
        return self.call("payments", {"inquiryId": inquiry_id}, key, accepted=(422,))

    def status(self, reference):
        if not reference or reference in (".", ".."):
            raise ApiError("Invalid reference")
        data = self.call("payments/" + quote(reference, safe=""))
        if data.get("reference") != reference:
            raise ApiError("Mismatched payment reference")
        return data


def balances(wallet):
    def read(field):
        for key in (field, field + "Balance", field + "_balance"):
            if key in wallet:
                return Decimal(str(wallet[key]))
        raise ApiError("Missing " + field + " balance")
    return read("available"), read("held")


def show(data):
    print(json.dumps(data, default=str, indent=2))


def checkout(api, provider, subscriber, amount=None, expected=None):
    before = balances(api.call("wallet"))
    bill = api.inquire(provider, subscriber, amount)
    show(bill)
    if Decimal(str(bill["amount"])) <= 0:
        raise ApiError("No outstanding amount")
    if input("Type PAY to submit this quote: ") != "PAY":
        raise ApiError("Cancelled before payment")
    key = str(uuid.uuid4())
    print("Idempotency-Key", key, flush=True)
    result = api.pay(bill["inquiryId"], key)
    show(result)
    reference = result.get("reference")
    if not reference:
        raise ApiError("No payment reference. Check history before any further action")
    deadline = time.monotonic() + 25
    while result.get("state") in ("Initiated", "FundsHeld", "SentToBiller", "Unknown", "Failed", "Processing"):
        if time.monotonic() >= deadline:
            break
        time.sleep(1)
        result = api.status(reference)
        show(result)
    after = balances(api.call("wallet"))
    print("Available / held before", *before, "after", *after)
    if expected:
        if result.get("state") != expected:
            raise ApiError("Expected " + expected + ". Check the existing reference")
        debit = Decimal(str(bill["total"])) if expected == "Completed" else Decimal(0)
        if after != (before[0] - debit, before[1]):
            raise ApiError("Unexpected wallet movement")
        if expected == "Refunded" and not result.get("reason"):
            raise ApiError("Missing refusal reason")
        print("Verified", expected, "and wallet balances")


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--base", default="http://127.0.0.1:5243")
    parser.add_argument("--phone", required=True)
    commands = parser.add_subparsers(dest="action", required=True)
    commands.add_parser("register").add_argument("name")
    commands.add_parser("wallet")
    commands.add_parser("history")
    commands.add_parser("topup").add_argument("amount")
    commands.add_parser("status").add_argument("reference")
    for action in ("inquire", "pay"):
        command = commands.add_parser(action)
        command.add_argument("provider", choices=["ElectroCo", "AquaCo", "TopUpNet"])
        command.add_argument("subscriber")
        command.add_argument("--amount")
    demo = commands.add_parser("demo")
    demo.add_argument("--meter", default="1234567890")
    demo.add_argument("--invoice", default="W-ADJUST")
    args = parser.parse_args()
    api = Api(args.base)
    secret = password()
    if args.action == "register":
        api.register(args.phone, secret, args.name)
    api.login(args.phone, secret)
    print("Signed in")
    if args.action in ("register", "wallet"):
        show(api.call("wallet"))
    elif args.action == "topup":
        api.fund(args.amount)
        show(api.call("wallet"))
    elif args.action == "history":
        show(api.call("wallet/transactions"))
    elif args.action == "status":
        show(api.status(args.reference))
    elif args.action == "inquire":
        show(api.inquire(args.provider, args.subscriber, args.amount))
    elif args.action == "pay":
        checkout(api, args.provider, args.subscriber, args.amount)
    elif args.action == "demo":
        checkout(api, "ElectroCo", args.meter, expected="Completed")
        checkout(api, "AquaCo", args.invoice, expected="Refunded")
        show(api.call("wallet/transactions"))


if __name__ == "__main__":
    try:
        main()
    except (ApiError, ValueError, ArithmeticError, EOFError) as exc:
        raise SystemExit(str(exc) + ". Do not resubmit an uncertain payment.") from None
