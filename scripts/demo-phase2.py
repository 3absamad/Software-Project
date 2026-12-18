"""PayLink isolated demo with local Compose mocks and synthetic accounts."""
from pathlib import Path
import http.client, http.cookies, json, os, secrets, subprocess, tempfile, uuid, zipfile, sys, re

def check(ok, message):
    if not ok: raise RuntimeError(message)

def run(*args,cwd=None,read=False,stdin=None,env=None):
    result=subprocess.run(args,cwd=cwd,env=env,input=stdin,check=True,stdout=subprocess.PIPE if read else None)
    if read: return result.stdout.decode(errors='replace').strip()

def api(port=18093):
    jar={}
    token=None
    def call(path,data=None,key=None,content_type='application/json'):
        h={'Cookie':'; '.join(k+'='+v for k,v in jar.items())}
        if data is not None: h.update({'Content-Type':content_type,'X-CSRF-TOKEN':token})
        if key: h['Idempotency-Key']=key
        c=http.client.HTTPConnection('127.0.0.1',port,timeout=45)
        try:
            c.request('GET' if data is None else 'POST','/api/v1/'+path,data if data is None or isinstance(data,bytes) else json.dumps(data),h)
            r=c.getresponse()
            payload=r.read()
            check(r.status in (200,201) or (path=="payments" and r.status==422),path+' HTTP '+str(r.status))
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

import time
def demonstrate(call,login,pause):
    login({'phone':'010'+str(secrets.randbelow(90000000)+10000000),'password':'Demo!9a'+secrets.token_hex(12)},True)
    call('wallet/top-ups',{'amount':1000,'source':'Card'},str(uuid.uuid4()))
    wallet(call,1000)
    references={}
    for company,service,number,expected in [('ElectroCo','electricity','1234567890','Completed'),('AquaCo','water','W-ADJUST','Refunded')]:
        pause('Enter to show '+company+' quote ')
        quote=call('inquiries',{'billerCode':company,'serviceCode':service,'subscriber':number})
        print(company,'EGP',quote['amount'],'+ fee',quote['fee'],'=',quote['total'])
        check(quote['amount']==350 and quote['fee']==2.5 and quote['total']==352.5,'Unexpected demo quote')
        body={'inquiryId':quote['inquiryId']}
        key=str(uuid.uuid4())
        pause('Enter to submit simulated payment ')
        reply=call('payments',body,key)
        references[company]=reply['reference']
        print(reply['reference'],reply['state'],reply.get('reason'))
        check(reply['state']==expected and reply['total']==352.5,'Unexpected payment response')
        wallet(call,647.5)
        if company=='ElectroCo':
            replay=call('payments',body,key)
            check(replay['reference']==reply['reference'] and replay['state']==expected,'Replay mismatch')
            print('Same key returned',replay['reference'])
            wallet(call,647.5)
    print('PASS: payment, replay and refund balances.')
    for i in range(10):
        notices=call('notifications')
        if any('fail' in str(n.get('body','')).lower() or 'refund' in str(n.get('body','')).lower() for n in notices):break
        time.sleep(1)
    print('Inspect delivery separately. Inbox rows:',len(notices))
    for n in notices:print(n.get('channel'),n.get('status'),n.get('body'))

    return references

def main():
    check(Path('compose.yaml').is_file(),'Run at repository root')
    project='pldemo'+secrets.token_hex(7)
    env=dict(os.environ,PAYLINK_REVISION=project,PAYLINK_PORT='18093',PAYLINK_MESSAGING='true',PAYLINK_RABBIT='true',PAYLINK_SMS_OFFLINE='false')
    pause=input if '--pause' in sys.argv else lambda _:None
    with tempfile.TemporaryDirectory() as folder:
        overlay=Path(folder)/'demo.json'
        overlay.write_text(json.dumps({'services':{'aquaco':{'environment':{'AdjustedInvoice':'W-ADJUST'}}}}))
        def dc(*args,**kw):return run('docker','compose','-p',project,'-f','compose.yaml','-f',str(overlay),*args,env=env,**kw)
        cfg=json.loads(dc('config','--format','json',read=True))
        check(all(v.get('name')==project+'_'+k and not v.get('external') for k,v in cfg['volumes'].items()),'Unexpected volumes')
        check(cfg['services']['api']['image']=='paylink-api:'+project,'Unexpected API tag')
        check(any(str(p.get('published'))=='18093' and p.get('host_ip')=='127.0.0.1' for p in cfg['services']['api']['ports']),'Unexpected binding')
        print('Disposable stack',project,flush=True)
        try:
            dc('build','api','aquaco','electroco','topupnet')
            dc('up','-d','--no-build','--wait','--wait-timeout','300')
            conn=http.client.HTTPConnection('127.0.0.1',18093,timeout=20)
            conn.request('GET','/swagger/v1/swagger.json')
            result=conn.getresponse()
            if result.status==200:
                paths=json.loads(result.read())['paths']
                operations=sorted(m.upper()+' '+p for p,methods in paths.items() for m in methods if m in ('get','post','put','delete','patch') and p.startswith('/api/v1/'))
                print('Documented v1 operations:',len(operations))
                if len(operations)<20:print('REVIEW: fewer than 20 documented operations')
                print(*operations,sep='\n')
            else:print('OpenAPI unavailable:',result.status)
            conn.close()
            demonstrate(*api(),pause)
            pause('Enter to clean up the disposable stack ')
        finally:
            dc('down','--volumes','--timeout','10')
            for image in ['paylink-api:'+project]+[project+'-'+x+':latest' for x in ('aquaco','electroco','topupnet')]:
                subprocess.run(['docker','image','rm',image],stdout=subprocess.DEVNULL,stderr=subprocess.DEVNULL)
if __name__=='__main__':main()
