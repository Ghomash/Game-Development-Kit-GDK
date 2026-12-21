#!/usr/bin/env python3
"""Read-only request client for the Unity Editor GDK Asset Intelligence Agent Gateway.
The Unity Editor must be open, have a fresh scan, a current published catalog, and the Gateway enabled.
"""
import argparse, json, os, re, sys, time, uuid
from pathlib import Path

def main():
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument('--project',type=Path,default=Path.cwd())
    p.add_argument('--timeout',type=int,default=30)
    p.add_argument('--include-unapproved',action='store_true')
    sub=p.add_subparsers(dest='action',required=True)
    sub.add_parser('capabilities')
    s=sub.add_parser('search'); s.add_argument('query'); s.add_argument('--category',default=''); s.add_argument('--group',default=''); s.add_argument('--limit',type=int,default=20)
    sub.add_parser('groups')
    for name in ('get_asset','validate_asset','similar'):
        q=sub.add_parser(name); q.add_argument('object_key'); q.add_argument('--limit',type=int,default=20)
    a=p.parse_args()
    if not 1<=a.timeout<=300: raise ValueError('timeout must be 1..300 seconds')
    if hasattr(a,'limit') and not 1<=a.limit<=100: raise ValueError('limit must be 1..100')
    root=a.project.resolve()/'ProjectSettings/GDK/AssetIntelligence/agent_gateway'
    inbox=root/'inbox'; outbox=root/'outbox'; inbox.mkdir(parents=True,exist_ok=True); outbox.mkdir(parents=True,exist_ok=True)
    rid=uuid.uuid4().hex
    req={'requestId':rid,'action':a.action,'limit':getattr(a,'limit',20),'includeUnapproved':a.include_unapproved}
    for src,dst in [('query','query'),('object_key','objectKey'),('category','unityCategory'),('group','groupId')]:
        if getattr(a,src,None): req[dst]=getattr(a,src)
    tmp=inbox/('req-'+rid+'.tmp'); target=inbox/('req-'+rid+'.json')
    tmp.write_text(json.dumps(req,ensure_ascii=False),encoding='utf-8'); os.replace(tmp,target)
    response=outbox/('res-'+rid+'.json'); deadline=time.monotonic()+a.timeout
    while time.monotonic()<deadline:
        if response.exists():
            raw=response.read_text(encoding='utf-8-sig')
            if len(raw)>8*1024*1024: raise ValueError('Gateway response exceeds 8 MiB')
            envelope=json.loads(raw)
            if envelope.get('requestId')!=rid: raise ValueError('Response request ID mismatch')
            if envelope.get('status')!='success': raise RuntimeError(envelope.get('message','Gateway request failed'))
            payload=json.loads(envelope.get('json') or '{}')
            print(json.dumps({'schemaVersion':envelope.get('schemaVersion'), 'catalogSignature':envelope.get('catalogSignature'), 'generatedUtc':envelope.get('generatedUtc'), 'resultCount':envelope.get('resultCount'), 'data':payload},ensure_ascii=False,indent=2))
            response.unlink(missing_ok=True); return
        time.sleep(.15)
    raise TimeoutError('No Unity Editor response. Open Asset Intelligence Studio, scan, build/publish catalog, verify Retrieval, then start Agent Gateway.')
if __name__=='__main__':
    try: main()
    except Exception as e: print('GDK Agent Gateway: '+str(e),file=sys.stderr); sys.exit(1)
