# For each pipe-loop ride (rides2.json): the surface under the car just before the ride and just after.
import sys; sys.path.insert(0,'/home/user/TrackManiaMaker/docs/handoff/tools/loops')
from loops import *
R=json.load(open('rides2.json'))
by=collections.defaultdict(list)
for r in R: by[r['map']].append(r)
def under(occ,x):
    cx,cy,cz=math.floor(x[1]/32),math.floor(x[2]/8),math.floor(x[3]/32)
    for dy in (0,-1):
        n=occ.get((cx,cy+dy,cz))
        if n: return n
    return None
def cls(names):
    if not names: return 'air'
    s=' '.join(names)
    if 'Loop' in s: return 'pipe'
    if 'PlatformToRoad' in s or 'RoadToPlatform' in s: return 'P2R'
    if 'Road' in s: return 'road'
    if 'Circuit' in s or 'Platform' in s: return 'plat'
    return 'other:'+names[0]
res=[]; seen=set()
for f,d in maps(replays_only=True):
    if d['name'] not in by or d['name'] in seen: continue
    seen.add(d['name'])
    occ=collections.defaultdict(list)
    for b in d['blocks']:
        for c in b['c']: occ[tuple(c)].append(b['n'].replace('Stadium',''))
    _,S,RR=rides(d)
    for r in by[d['name']]:
        rr=[x for x in RR if abs(S[x['i0']][0]-r['t'])<0.05][0]
        t0=S[rr['i0']][0]; t1=S[rr['i1']][0]
        bef=[cls(under(occ,x)) for x in S if t0-0.6<=x[0]<t0]
        aft=[cls(under(occ,x)) for x in S if t1<x[0]<=t1+0.6]
        r2=dict(r); r2['bef']=collections.Counter(bef).most_common(2); r2['aft']=collections.Counter(aft).most_common(2)
        r2['b']=next((c for c in reversed(bef) if c not in('air','pipe')),'-'); r2['a']=next((c for c in aft if c not in('air','pipe')),'-')
        res.append(r2)
json.dump(res,open('surf.json','w'))
C=collections.Counter((r['typ'],r['lat'],r['b'],r['a']) for r in res)
for k,v in sorted(C.items()): print(k,v,len({r['map'] for r in res if (r['typ'],r['lat'],r['b'],r['a'])==k}))
