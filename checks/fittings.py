"""Checks on the finished bundle: native coupling only, service bay detection, fuel points and catalogue pages.

usage: python checks/fittings.py BUNDLE OUT.json
"""
import hashlib,json,sys
import UnityPy
env=UnityPy.load(sys.argv[1]);O={o.path_id:o for o in env.objects}
KEEP=('GameObject','Transform','RectTransform','MonoBehaviour','MonoScript','BoxCollider')
D={i:o.read_typetree() for i,o in O.items() if o.type.name in KEEP};K={i:o.type.name for i,o in O.items()}
T={d['m_GameObject']['m_PathID']:i for i,d in D.items() if K[i] in('Transform','RectTransform')}
def path(go):
    p=[];t=T.get(go)
    while t in D:
        p.append(D[D[t]['m_GameObject']['m_PathID']]['m_Name']);t=D[t]['m_Father']['m_PathID']
    return '/'.join(reversed(p))
C={}
for i,d in D.items():
    if K[i]=='MonoBehaviour':C.setdefault(D.get(d['m_Script']['m_PathID'],{}).get('m_ClassName','?'),[]).append(d)
rows=[]
def check(name,ok,detail=''):rows.append(dict(check=name,passed=bool(ok),detail=str(detail)))
cars=('dvrt_class150_a','dvrt_class150_b')
for n in('CarAutoCoupler','RigidCoupler','MISSING'):check('no '+n,not C.get(n),len(C.get(n,[])))
service=sorted(path(d['m_GameObject']['m_PathID']) for d in C.get('ServiceCollider',[]))
check('one service tag on each body box',service==[c+'_template/[colliders]/[collision]' for c in cars],service)
for c in cars:
    go=next(d['m_GameObject']['m_PathID'] for i,d in D.items() if K[i]=='BoxCollider' and path(d['m_GameObject']['m_PathID'])==c+'_template/[colliders]/[collision]')
    box=[d for i,d in D.items() if K[i]=='BoxCollider' and d['m_GameObject']['m_PathID']==go]
    check(c+' solid body box',len(box)==1 and not box[0]['m_IsTrigger'] and box[0]['m_Size']['z']>20,box and box[0]['m_Size'])
    caps=sorted(round(D[T[i]]['m_LocalPosition']['x'],2) for i,d in D.items() if K[i]=='GameObject' and d['m_Name']=='[fuel de2]' and path(i).startswith(c+'_template/'))
    check(c+' native fuel point each side',caps==[-1.42,1.42],caps)
    tanks={d['ID']:d['capacity'] for d in C['ResourceContainerProxy'] if path(d['m_GameObject']['m_PathID']).startswith(c+'_template/')}
    check(c+' own fuel, oil and sand',set(tanks)=={'fuel','oil','sand'} and all(v>0 for v in tanks.values()),tanks)
    ends=[n for n in('[coupler_rig_front]','[coupler_rig_rear]') if any(K[i]=='GameObject' and d['m_Name']==n and path(i).startswith(c+'_template/') for i,d in D.items())]
    check(c+' native coupler rig at both ends',len(ends)==2,ends)
types={d['id']:d for d in C['CustomCarType']};liveries={d['id']:d for d in C['CustomCarVariant']}
check('licence DH4',all(types[c]['GeneralLicense']=='DH4' for c in cars),[types[c]['GeneralLicense'] for c in cars])
check('MU cable',all(liveries[c]['HasMUCable'] for c in cars))
check('station spawning still off (on hold)',not any(liveries[c]['LocoSpawnGroups'] for c in cars))
hidden=[(path(d['m_GameObject']['m_PathID']),d['HideWhenUncoupled']) for d in C['CoupledAttachment']]
# each car: a cover and a bend point for either end against either end of the other car; the four far ends only follow
check('gangway tunnels hide when parted',all([sum(1 for p,h in hidden if p.startswith(c+'_template/') and h==w) for w in(1,0)]==[8,4] for c in cars),hidden)
terms={}
for d in C['ExtraTranslations']:
    for k,v in d.items():
        if isinstance(v,str) and 'catalog/tech' in v:terms['json']=v
        if k=='Terms':
            for t in v:terms[t['Term']]=t['Data']['Items'][0]['Value'] if t['Data'].get('Items') else ''
pages={}
for c in cars:
    p=D[liveries[c]['CatalogPage']['m_PathID']];pages[c]={k:v for k,v in p.items() if isinstance(v,(str,int,float)) and k not in('m_Name',)}
    check(c+' page shows ratings and price',p['ShowLoadRatings'] and not p['HidePrice'])
    check(c+' page units',p['ConsistUnits']==('1/2' if c.endswith('a') else '2/2'),p['ConsistUnits'])
    scores=[json.loads(p[k]) for k in('_easeScore','_maintScore','_haulScore','_shuntScore')]
    check(c+' scores saved',all(scores),[len(json.dumps(s)) for s in scores])
    check(c+' diagram and icon',p['DiagramLayout']['m_PathID'] and liveries[c]['icon']['m_PathID'])
out=dict(result='PASS' if all(r['passed'] for r in rows) else 'FAIL',bundle_sha256=hashlib.sha256(open(sys.argv[1],'rb').read()).hexdigest(),checks=rows,pages=pages,terms={k:v for k,v in terms.items() if k!='json'})
open(sys.argv[2],'w',encoding='utf8',newline='\n').write(json.dumps(out,indent=1)+'\n')
for r in rows:print('ok  ' if r['passed'] else 'FAIL',r['check'],r['detail'][:160])
print(out['result']);sys.exit(out['result']!='PASS')
