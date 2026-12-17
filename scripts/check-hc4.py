"""PayLink HC4. Run from C:\\PayLink with Python 3.10+ and the local review images."""
import concurrent.futures, http.client, http.cookies, json, os, pathlib, re, secrets
import subprocess, tempfile, threading, time, uuid

def require(ok, message):
    if not ok:
        raise RuntimeError(message)

def race(port):
    cookies = {}
    def request(path, data=None, key=None, gate=None):
        headers = {"Cookie": "; ".join(f"{k}={v}" for k,v in cookies.items())}
        if data is not None:
            headers.update({"Content-Type":"application/json","X-CSRF-TOKEN":token})
        if key:
            headers["Idempotency-Key"]=key
        c=http.client.HTTPConnection("127.0.0.1",port,timeout=45)
        try:
            c.connect()
            if gate:
                gate.wait(timeout=10)
            start=time.monotonic()
            c.request("GET" if data is None else "POST","/api/v1/"+path,
                      None if data is None else json.dumps(data),headers)
            r=c.getresponse()
            raw=r.read()
            end=time.monotonic()
            if not gate:
                for s in r.headers.get_all("Set-Cookie",[]):
                    cookies.update({k:v.value for k,v in http.cookies.SimpleCookie(s).items()})
            require(r.status in ((200,402) if gate else (200,201)), f"{path}: HTTP {r.status} {raw[:180]!r}")
            obj=json.loads(raw)
            return (r.status,obj,start,end) if gate else obj
        finally:
            c.close()
    token=request("sessions/csrf")["token"]
    user=dict(phone="010"+str(secrets.randbelow(90000000)+10000000),password="Hc4!"+secrets.token_hex(12))
    request("accounts",user)
    request("sessions",user)
    token=request("sessions/csrf")["token"]
    request("wallet/top-ups",dict(amount=500,source="Card"),str(uuid.uuid4()))
    w=request("wallet")
    print("Initial wallet:",w)
    require(w["available"]==500 and w["held"]==0,"Incorrect fixture")
    qs=[request("inquiries",dict(billerCode="ElectroCo",serviceCode="electricity",subscriber=x)) for x in ("7123456781","7123456782")]
    require(all(q["total"]==400 for q in qs) and qs[0]["inquiryId"]!=qs[1]["inquiryId"],"Expected two distinct EGP 400 inquiries")
    gate=threading.Barrier(2)
    with concurrent.futures.ThreadPoolExecutor(2) as pool:
        tasks=[pool.submit(request,"payments",dict(inquiryId=q["inquiryId"]),str(uuid.uuid4()),gate) for q in qs]
        results=[t.result() for t in tasks]
    for code,p,_,_ in results:
        print(code,p)
    w=request("wallet")
    print("Final wallet:",w)
    require(max(x[2] for x in results)<min(x[3] for x in results),"Client requests did not overlap")
    require(sorted((code,p["state"]) for code,p,_,_ in results)==[(200,"Completed"),(402,"Rejected")],"Unexpected payment states")
    require(next(p for code,p,_,_ in results if code==402)["reason"]=="insufficient_funds","Wrong rejection reason")
    require(w["available"]==100 and w["held"]==0,"Wallet mismatch")
    rows=request("wallet/transactions")["items"]
    require(sorted(x["operation"] for x in rows)==["capture","hold","top_up"],"Unexpected ledger entries")
    a=h=0
    for row in sorted(rows,key=lambda x:x["at"]):
        a+=row["availableChange"]
        h+=row["heldChange"]
        print(row["operation"],"available",a,"held",h)
        require(min(a,h)>=0,"Negative ledger balance")
    require((a,h)==(100,0),"History mismatch")

def main():
    require(pathlib.Path("compose.yaml").is_file(),"Run from the PayLink root")
    project="hc4"+secrets.token_hex(6)
    env=dict(os.environ,PAYLINK_PORT="18084",PAYLINK_REVISION="local",PAYLINK_MESSAGING="false",MSSQL_SA_PASSWORD="")
    with tempfile.TemporaryDirectory() as tmp:
        override=pathlib.Path(tmp)/"hc4.json"
        override.write_text(json.dumps({"services":{n:{"image":"paylink-review-"+n+":latest"} for n in ("electroco","topupnet","aquaco")}}))
        def dc(*args,capture=False,stdin=None):
            return subprocess.run(["docker","compose","-p",project,"-f","compose.yaml","-f",str(override),*args],env=env,check=True,text=True,input=stdin,stdout=subprocess.PIPE if capture else None).stdout
        config=json.loads(dc("config","--format","json",capture=True))
        require(all(v.get("name","").startswith(project+"_") and not v.get("external") for v in config["volumes"].values()),"Expected private volumes")
        require(any(v.get("source")=="paylink_db" and v["target"]=="/var/opt/mssql" for v in config["services"]["sql"]["volumes"]),"Expected isolated SQL volume")
        print("Temporary stack",project,flush=True)
        try:
            dc("up","-d","--no-build","--pull","never","--wait","--wait-timeout","300","api")
            dc("exec","-T","sql","/bin/bash","-ec",'export SQLCMDPASSWORD="$(cat /run/paylink/sa-password)"; exec /opt/mssql-tools18/bin/sqlcmd -C -S localhost -U sa -d PayLinkDB -b',stdin="""IF EXISTS (SELECT 1 FROM accounts) THROW 51000, 'Expected empty fixture', 1;
UPDATE fee_rules SET FixedAmount=50 WHERE ServiceCode='electricity' AND FeeType='Fixed';
IF @@ROWCOUNT <> 1 THROW 51001, 'Missing fixture fee', 1;
GO
""")
            race(18084)
            log=dc("logs","--no-color","electroco",capture=True)
            n=len(re.findall(r"Request starting [^\n]* POST [^\s]+/v2/payments\b",log))
            print("ElectroCo payment requests observed:",n)
            require(n==1,"Cannot confirm exactly one dispatch from mock logs")
            print("PASS HC4: one Completed, one Rejected, one dispatch, EGP 100 available, zero held.")
        finally:
            dc("down","-v")
if __name__=="__main__":
    main()
