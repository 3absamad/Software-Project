"""Isolated PayLink upgrade rehearsal. Run at repository root. Requires local mock images."""
from pathlib import Path
import http.client, http.cookies, json, os, secrets, subprocess, tempfile, uuid, zipfile, sys, re

def check(ok, message):
    if not ok: raise RuntimeError(message)

def run(*args,cwd=None,read=False,stdin=None,env=None):
    result=subprocess.run(args,cwd=cwd,env=env,input=stdin,check=True,stdout=subprocess.PIPE if read else None)
    if read: return result.stdout.decode(errors='replace').strip()

def api():
    jar={}
    token=None
    def call(path,data=None,key=None):
        h={'Cookie':'; '.join(k+'='+v for k,v in jar.items())}
        if data is not None: h.update({'Content-Type':'application/json','X-CSRF-TOKEN':token})
        if key: h['Idempotency-Key']=key
        c=http.client.HTTPConnection('127.0.0.1',18086,timeout=45)
        try:
            c.request('GET' if data is None else 'POST','/api/v1/'+path,None if data is None else json.dumps(data),h)
            r=c.getresponse()
            payload=r.read()
            check(r.status in (200,201),path+' HTTP '+str(r.status))
            for cookie in r.headers.get_all('Set-Cookie',[]):
                jar.update({k:v.value for k,v in http.cookies.SimpleCookie(cookie).items()})
            return json.loads(payload)
        finally: c.close()
    def login(user,create=False):
        nonlocal token
        token=call('sessions/csrf')['token']
        if create: call('accounts',user)
        account=call('sessions',user)
        token=call('sessions/csrf')['token']
        return account['id']
    return call,login

def wallet(call,amount):
    w=call('wallet')
    check(w['available']==amount and w['held']==0 and w['currency']=='EGP','Wallet mismatch')
    print('Wallet:',amount,'EGP, zero held',flush=True)

def main(tmp):
    project='plupgrade'+secrets.token_hex(7)
    versions=['3811364','6f528b0']
    images=[]
    stacks=[]
    print('Isolated project',project,flush=True)
    for name in ('aquaco','electroco','topupnet'):
        run('docker','image','inspect','paylink-review-'+name+':latest','--format','{{.Id}}',read=True)
    for ref in versions:
        folder=tmp/ref
        folder.mkdir()
        archive=tmp/(ref+'.zip')
        run('git','archive','--format=zip','-o',str(archive),ref)
        with zipfile.ZipFile(archive) as z: z.extractall(folder)
        override=folder/'upgrade.json'
        override.write_text(json.dumps({'services':{name:{'image':'paylink-review-'+name+':latest'} for name in ('aquaco','electroco','topupnet')}}))
        tag=project+'-'+ref
        env=dict(os.environ,PAYLINK_PORT='18086',PAYLINK_REVISION=tag,PAYLINK_MESSAGING='false',PAYLINK_RABBIT='true',MSSQL_SA_PASSWORD='')
        def dc(*args,cwd=folder,env=env,**kw):
            return run('docker','compose','-p',project,'-f','compose.yaml','-f','upgrade.json',*args,cwd=cwd,env=env,**kw)
        cfg=json.loads(dc('config','--format','json',read=True))
        check(all(v.get('name')==project+'_'+k and not v.get('external') for k,v in cfg['volumes'].items()),'Unexpected volumes')
        services=cfg['services']
        check(any(v.get('source')=='paylink_db' and v['target']=='/var/opt/mssql' for v in services['sql']['volumes']),'SQL storage mismatch')
        image='paylink-api:'+tag
        check(services['api']['image']==image,'API tag mismatch')
        if ref==versions[1]:
            check(services['migrate']['image']==image and services['api']['environment']['PayLink__VerifyRuntime'].lower()=='true','Runtime checks missing')
        stacks.append(dc)
        images.append(image)
    old,new=stacks
    started=False
    built=[]
    def sql(query):
        return new('exec','-T','sql','/bin/bash','-ec','export SQLCMDPASSWORD="$(cat /run/paylink/sa-password)"; exec /opt/mssql-tools18/bin/sqlcmd -C -S localhost -U sa -d PayLinkDB -b -h -1 -W',read=True,stdin=('SET NOCOUNT ON;\n'+query+'\nGO\n').encode())
    def digest():
        result=sql("""
        IF (SELECT COUNT(*) FROM dbo.payments WHERE State='Completed')<>1 THROW 51001,'Payment count mismatch',1;
        IF (SELECT COUNT(*) FROM dbo.ledger_transactions)<>3 THROW 51002,'Unexpected ledger count',1;
        IF (SELECT COUNT(*) FROM dbo.audit_logs WHERE LedgerId IS NOT NULL)<>3 THROW 51003,'Audit linkage mismatch',1;
        SELECT CONVERT(varchar(64),HASHBYTES('SHA2_256',(SELECT * FROM dbo.ledger_entries ORDER BY Id FOR JSON PATH)),2);
        SELECT CONVERT(varchar(64),HASHBYTES('SHA2_256',(SELECT * FROM dbo.ledger_transactions ORDER BY Id FOR JSON PATH)),2);
        SELECT CONVERT(varchar(64),HASHBYTES('SHA2_256',(SELECT Id,Actor,[Action],[Reference],Reason,[At],LedgerId FROM dbo.audit_logs ORDER BY Id FOR JSON PATH)),2);
        SELECT CONVERT(varchar(64),HASHBYTES('SHA2_256',(SELECT Id,[Reference],CustomerAccountId,InquiryId,TotalAmount,State FROM dbo.payments ORDER BY Id FOR JSON PATH)),2);
        """)
        hashes=re.findall(r'(?im)^([0-9a-f]{64})\s*$',result)
        check(len(hashes)==4,'Incomplete SQL fingerprints')
        return hashes
    up=('up','-d','--no-build','--pull','never','--wait','--wait-timeout','300','api')
    try:
        for ref,image in zip(versions,images):
            run('docker','build','--pull=false','-t',image,'.',cwd=tmp/ref)
            built.append(image)
        started=True
        old(*up)
        sql("IF COL_LENGTH('dbo.audit_logs','Role') IS NOT NULL OR EXISTS(SELECT 1 FROM dbo.accounts) THROW 51004,'Unexpected starting schema or data',1;")
        user={'phone':'010'+str(secrets.randbelow(90000000)+10000000),'password':'Up!3'+secrets.token_hex(12)}
        call,login=api()
        uid=login(user,True)
        call('wallet/top-ups',{'amount':1000,'source':'Card'},str(uuid.uuid4()))
        inquiry=call('inquiries',{'billerCode':'ElectroCo','serviceCode':'electricity','subscriber':'1234567890'})
        body={'inquiryId':inquiry['inquiryId']}
        key=str(uuid.uuid4())
        payment=call('payments',body,key)
        check(payment['state']=='Completed' and payment['total']==352.50,'Unexpected payment')
        wallet(call,647.50)
        before=digest()
        print('PASS: payment on old schema. Upgrading same disposable database.',flush=True)
        old('stop','api')
        new(*up)
        sql("""IF NOT EXISTS(SELECT 1 FROM dbo.__EFMigrationsHistory WHERE MigrationId='20261217182913_ProtectAuditLog') THROW 51005,'Migration missing',1;
        IF COL_LENGTH('dbo.audit_logs','Role') IS NULL THROW 51006,'Role missing',1;""")
        check(before==digest(),'Historical rows changed during upgrade')
        call,login=api()
        check(login(user)==uid,'Account mismatch')
        wallet(call,647.50)
        replay=call('payments',body,key)
        check(replay['state']=='Completed' and replay['reference']==payment['reference'],'Payment replay mismatch')
        wallet(call,647.50)
        check(before==digest(),'Replay changed historical records')
        call('wallet/top-ups',{'amount':10,'source':'Card'},str(uuid.uuid4()))
        wallet(call,657.50)
        sql("""IF (SELECT COUNT(*) FROM dbo.audit_logs WHERE [Role]='Customer' AND [Action]='top_up')<>1 THROW 51007,'New role missing',1;
        IF (SELECT COUNT(*) FROM dbo.audit_logs WHERE LedgerId IS NOT NULL AND [Role] IS NULL)<>3 THROW 51008,'Historical roles changed',1;""")
    finally:
        if started: new('down','-v')
        for image in built: subprocess.run(['docker','image','rm',image],check=False)
    print('PASS UPGRADE: historical rows preserved, login and payment replay passed, new top-up audited. No repository edits.')
if __name__=='__main__':
    try:
        with tempfile.TemporaryDirectory(prefix='plupgrade') as t: main(Path(t).resolve())
    except (OSError,subprocess.CalledProcessError,RuntimeError,ValueError,KeyError) as exc:
        sys.exit('STOP: '+str(exc))
