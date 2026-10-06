# Which pipe-loop rides are built from roads at both ends (task 10.7d); writes road/rides2.json (the rides2 rows kept,
# with the build) and prints the builds and climbs.
import sys,os; sys.path.insert(0,'/home/user/TrackManiaMaker/docs/handoff/tools/loops')
from loops import *
R=json.load(open('rides2.json'))
by=collections.defaultdict(list)
for r in R: by[r['map']].append(r)
RD=('StadiumPlatformToRoad','StadiumRoadMain','StadiumRoadMainTurbo','StadiumRoadMainCheckpoint')
keep=[]; C=collections.Counter(); M=collections.defaultdict(set); seen=set()
for f,d in maps(replays_only=True):
    if d['name'] not in by or d['name'] in seen: continue
    seen.add(d['name'])
    occ=collections.defaultdict(set)
    for b in d['blocks']:
        for c in b['c']: occ[tuple(c)].add(b['n'])
    road=lambda x,y,z: bool(occ.get((x,y,z),set())&set(RD))
    plat=lambda x,y,z: any(n.startswith(('StadiumCircuit','StadiumPlatform')) and 'Loop' not in n and 'Wall' not in n for n in occ.get((x,y,z),()))
    cols,st=structures(d); _,S,RR=rides(d)
    for r in by[d['name']]:
        if r['lat']>1 or (r['typ']!='flat' and r['lat']!=0) or (r['typ']=='flat' and r['lat']!=1): continue
        rr=[x for x in RR if abs(S[x['i0']][0]-r['t'])<0.05][0]
        ss=[s for s in st if s['front'] in rr['cols'] and s['back'] in rr['cols'] and abs(s['lat'])==r['lat']]
        if not ss: continue
        s=ss[0]; PL='StadiumPlatformLoopStart'
        if r['typ']=='flat':
            fi,bi=rr['cols'].index(s['front']),rr['cols'].index(s['back'])
            e,x=(s['front'],s['back']) if fi<bi else (s['back'],s['front'])
            E=cols[e]; X=cols[x]; fx,fz=F[E['d']]; gx,gz=F[X['d']]
            if E['parts'][0]!=PL or X['parts'][0]!=PL: continue
            i=road(E['x']+fx,E['y'],E['z']+fz); o=road(X['x']+gx,X['y'],X['z']+gz)
            if not i and not o: continue
            b=('road' if i else 'plat')+'>'+('road' if o else 'plat'); k=X['y']-E['y']
        else:
            low=s['front'] if s['gap']>0 else s['back']; E=cols[low]; X=cols[s['back'] if low==s['front'] else s['front']]
            fx,fz=F[E['d']]
            P=max([c for c in cols if c['x']==E['x'] and c['z']==E['z'] and c['top']<=E['y'] and kind(c)=='P'],key=lambda c:c['top'])
            lo=road(E['x']+fx,P['y'],E['z']+fz)  # under the high pipe at the low level
            if r['typ']=='up':
                hi=road(E['x']-fx,X['y']-1,E['z']-fz); hp=plat(E['x']-fx,X['y']-1,E['z']-fz) or plat(E['x']-fx,X['y']-2,E['z']-fz)
            else:
                hi=road(E['x']-fx,X['y'],E['z']-fz); hp=plat(E['x']-fx,X['y']-1,E['z']-fz)
            if not lo and not hi: continue
            gaprd=road(E['x'],X['y'],E['z'])
            hpipe=X['parts'][0][7:]
            b=('road' if lo else 'other')+'/'+('road' if hi else 'plat' if hp else 'other')+(' gaproad' if gaprd else '')+' '+P['parts'][0][7:9]+'/'+hpipe[:2]
            k=X['y']-P['y']
        r2=dict(r); r2['build']=b; r2['k']=k; keep.append(r2)
        key=(r['typ'],b); C[key]+=1; M[key].add(d['name'])
os.makedirs('road',exist_ok=True)
if not os.path.exists('road/json'): os.symlink(os.path.abspath('json'),'road/json')
json.dump(keep,open('road/rides2.json','w'))
for k,v in sorted(C.items()): print(v,len(M[k]),k, 'k:',dict(collections.Counter(r['k'] for r in keep if (r['typ'],r['build'])==k)))
