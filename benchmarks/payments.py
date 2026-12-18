"""NFR-02. Synthetic local mock stack only. No automatic payment retries."""
import argparse
import concurrent.futures as futures
import datetime
import json
import math
import os
from pathlib import Path
import platform
import sys
import threading
import time
import uuid
from collections import Counter
from decimal import Decimal

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "client"))
from paylink import Api, ApiError, balances, password


def stats(values):
    ordered = sorted(values)
    return {f"p{p}": round(ordered[math.ceil(len(values) * p / 100) - 1] * 1000, 2)
            if values else None for p in (50, 95, 99)}


def summarize(rows, seconds):
    buckets = [0] * seconds
    seen = set()
    errors = Counter()
    latencies = []
    for at, latency, reference, error in sorted(rows, key=lambda row: row[0]):
        if error:
            errors[error] += 1
        elif not reference:
            errors["missing reference"] += 1
        elif reference in seen:
            errors["duplicate reference"] += 1
        else:
            seen.add(reference)
            if 0 <= at < seconds:
                buckets[int(at)] += 1
                latencies.append(latency)
            else:
                errors["outside window"] += 1
    return {
        "completed_per_second": buckets, "unique_completed": sum(buckets),
        "minimum_per_second": min(buckets), "mean_per_second": round(sum(buckets) / seconds, 3),
        "errors_or_exclusions": dict(errors), "successful_payment_latency_ms": stats(latencies),
        "sustained_target": seconds == 60 and min(buckets) >= 100,
    }


def run(clients, rate, seconds, warmup, workers, meter_start):
    quotes = set()
    lock = threading.Lock()
    count = rate * (seconds + warmup)
    if len(clients) * 5 < count:
        raise ApiError("Insufficient accounts for velocity rule")

    def attempt(i):
        api = clients[i % len(clients)]
        phase = "inquiry"
        try:
            if time.monotonic() - start - i / rate > 1:
                raise ApiError("driver queue delay over one second")
            bill = api.inquire("ElectroCo", f"{meter_start + i:010d}")
            if Decimal(str(bill["amount"])) != 350 or Decimal(str(bill["total"])) > Decimal("352.50"):
                raise ApiError("unexpected quote")
            inquiry = str(uuid.UUID(bill["inquiryId"]))
            with lock:
                if inquiry in quotes:
                    raise ApiError("duplicate inquiry")
                quotes.add(inquiry)
            key = str(uuid.uuid4())
            phase = "payment"
            sent = time.monotonic()
            payment = api.pay(inquiry, key)
            end = time.monotonic()
            if payment.get("state") != "Completed":
                raise ApiError("not completed")
            reference = payment.get("reference")
            if not isinstance(reference, str) or not reference.strip():
                raise ApiError("missing reference")
            return end - start - warmup, end - sent, reference, None
        except ApiError as exc:
            return time.monotonic() - start - warmup, 0, None, phase + " " + str(exc)

    with futures.ThreadPoolExecutor(max_workers=workers) as pool:
        jobs = []
        start = time.monotonic()
        for i in range(count):
            time.sleep(max(0, start + i / rate - time.monotonic()))
            jobs.append(pool.submit(attempt, i))
        rows = [job.result() for job in jobs]
    measured = rows[rate * warmup:]
    warm_refs = {row[2] for row in rows[:rate * warmup] if row[2]}
    measured = [(at, lat, ref, "warmup reference" if ref in warm_refs else err)
                for at, lat, ref, err in measured]
    report = summarize(measured, seconds)
    report.update({"measurement_attempts": len(measured), "warmup_attempts": rate * warmup,
                   "warmup_errors": sum(bool(row[3]) for row in rows[:rate * warmup]),
                   "elapsed_with_warmup_and_drain": round(time.monotonic() - start, 3)})
    return report


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("action", choices=["seed", "run"])
    parser.add_argument("--base", default="http://127.0.0.1:5243")
    parser.add_argument("--local-mocks", action="store_true", required=True)
    parser.add_argument("--rate", type=int, default=120)
    parser.add_argument("--seconds", type=int, default=60)
    parser.add_argument("--warmup", type=int, default=2)
    parser.add_argument("--workers", type=int, default=64)
    parser.add_argument("--first-phone", default="01090000000")
    parser.add_argument("--first-meter", type=int, default=7000000000)
    parser.add_argument("--stack", help="Non-sensitive API, SQL, hardware and mock versions")
    parser.add_argument("--output", type=Path)
    args = parser.parse_args()
    if not (1 <= args.rate <= 500 and 1 <= args.seconds <= 60 and 0 <= args.warmup <= 10
            and 1 <= args.workers <= 256):
        parser.error("Invalid rate (1-500), seconds (1-60), warmup (0-10) or workers (1-256)")
    attempts = args.rate * (args.seconds + args.warmup)
    accounts = math.ceil(attempts / 5)
    if not (len(args.first_phone) == 11 and args.first_phone.isascii() and args.first_phone.isdigit()
            and args.first_phone.startswith(("010", "011", "012", "015"))
            and str(int(args.first_phone) + accounts - 1).zfill(11)[:3] == args.first_phone[:3]
            and 0 < args.first_meter <= 9999999999 - attempts):
        parser.error("Invalid synthetic phone or meter range")
    if args.action == "run" and (not args.stack or not args.output or args.output.exists()
                                 or not args.output.parent.is_dir()):
        parser.error("Set --stack and --output to a new file in an existing directory")
    Api(args.base)
    secret = password()

    def prepare(index):
        api = Api(args.base)
        phone = str(int(args.first_phone) + index).zfill(11)
        if args.action == "seed":
            api.register(phone, secret, "PayLink Test Customer")
        api.login(phone, secret)
        if args.action == "seed":
            api.fund("2000")
        available, held = balances(api.call("wallet"))
        if available < Decimal("1762.50") or held != 0:
            raise ApiError("Insufficient or busy test wallet")
        return api

    print(f"{accounts} synthetic wallets, {attempts} scheduled attempts including warmup")
    # Probe a single account before starting any concurrent setup.
    clients = [prepare(0)]
    with futures.ThreadPoolExecutor(max_workers=min(12, args.workers)) as pool:
        clients.extend(pool.map(prepare, range(1, accounts)))
    if args.action == "seed":
        print("Wallet setup complete. No payments submitted.")
        return 0
    started = datetime.datetime.now(datetime.timezone.utc).isoformat()
    result = run(clients, args.rate, args.seconds, args.warmup, args.workers, args.first_meter)
    result.update({"started_utc": started, "stack": args.stack, "client_os": platform.platform(),
                   "python": platform.python_version(), "cpu_count": os.cpu_count(),
                   "provider": "ElectroCo", "accounts": accounts, "workers": args.workers,
                   "seconds": args.seconds, "scheduled_per_second": args.rate,
                   "warmup_seconds": args.warmup, "first_meter": args.first_meter})
    with args.output.open("x") as output:
        json.dump(result, output, indent=2)
    print(json.dumps(result, indent=2))
    return 0 if result["sustained_target"] or args.seconds < 60 else 1


if __name__ == "__main__":
    try:
        sys.exit(main())
    except ApiError as exc:
        raise SystemExit(f"Setup failed: {exc}. Check partial setup before retrying.") from None
