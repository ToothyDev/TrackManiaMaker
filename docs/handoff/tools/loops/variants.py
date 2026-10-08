# Task 10.7h: which pipe-loop variants exist in the user's replays: every ride (lane swap: lateral 1; gap loop: lateral 0),
# the surface the car drives on before and after it (road / platform), and the climb (car level on that surface after minus
# before). Prints (kind, surfaces) -> climb: rides (maps).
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
    if 'PlatformToRoad' in s or 'RoadToPlatform' in s or 'Road' in s: return 'road'
    if 'Circuit' in s or 'Platform' in s: return 'plat'
    return 'other'
res=[]; seen=set()
for f,d in maps(replays_only=True):
    if d['name'] not in by or d['name'] in seen: continue
    seen.add(d['name'])
    occ=collections.defaultdict(list)
    for b in d['blocks']:
        for c in b['c']: occ[tuple(c)].append(b['n'].replace('Stadium',''))
    cols,S,RR=rides(d)
    for r in by[d['name']]:
        if r['lat']>1: continue
        kind_='swap' if r['lat']==1 else ('gap '+r['typ'] if r['typ']!='flat' else None)
        if kind_ is None: continue
        rr=[x for x in RR if abs(S[x['i0']][0]-r['t'])<0.05][0]
        t0=S[rr['i0']][0]; t1=S[rr['i1']][0]
        # the loop's own cells (its columns: the gap road, the pipes) don't count as the surface before or after it
        own={(cols[i]['x'],cols[i]['z']) for i in rr['cols']}
        out=lambda x:(math.floor(x[1]/32),math.floor(x[3]/32)) not in own
        bef=[(cls(under(occ,x)),x) for x in S if t0-0.8<=x[0]<t0 and out(x)]
        aft=[(cls(under(occ,x)),x) for x in S if t1<x[0]<=t1+0.8 and out(x)]
        b=next(((c,x) for c,x in reversed(bef) if c in ('road','plat')),None)
        a=next(((c,x) for c,x in aft if c in ('road','plat')),None)
        if not b or not a: continue
        climb=round((a[1][2]-b[1][2])/8)
        res.append((kind_,b[0]+">"+a[0],climb,d["name"],r["t"]))
C=collections.defaultdict(lambda: collections.defaultdict(set)); N=collections.Counter()
for k,s,c,m,_ in res: C[(k,s)][c].add(m); N[(k,s,c)]+=1
for key in sorted(C):
    print(key, '  '.join(f"{c:+d}:{N[(key[0],key[1],c)]}({len(C[key][c])})" for c in sorted(C[key])))
json.dump(res,open('variants.json','w'))
