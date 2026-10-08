# Lane-swap loops between platform and road (task 10.7d): the floor in front of the entry pipe and past the exit pipe,
# their levels, the pipes, the walls under the loop ends and the roof. Run from the folder holding json/ and rides2.json.
import sys; sys.path.insert(0,'/home/user/TrackManiaMaker/docs/handoff/tools/loops')
from loops import *
R=json.load(open('rides2.json'))
want=collections.defaultdict(list)
for r in R:
    if r['typ']=='flat' and r['lat']==1: want[r['map']].append(r)
def kindat(occ,x,y,z):
    n=occ.get((x,y,z),set())
    if n & {'StadiumPlatformToRoad'}: return 't'
    if n & {'StadiumRoadMain','StadiumRoadMainTurbo','StadiumRoadMainCheckpoint'}: return 'r'
    if any(m.startswith('StadiumCircuit') and 'Loop' not in m or m.startswith('StadiumPlatformCheckpoint') or m=='StadiumPlatformTurbo' for m in n): return 'B'
    return None
C=collections.Counter(); EX=collections.defaultdict(list); seen=set()
for f,d in maps(replays_only=True):
    if d['name'] not in want or d['name'] in seen: continue
    seen.add(d['name'])
    occ=collections.defaultdict(set)
    for b in d['blocks']:
        for c in b['c']: occ[tuple(c)].add(b['n'])
    cols,st=structures(d); _,S,RR=rides(d); done=set()
    for r in want[d['name']]:
        rr=[x for x in RR if abs(S[x['i0']][0]-r['t'])<0.05][0]
        s=[s for s in st if s['front'] in rr['cols'] and s['back'] in rr['cols'] and abs(s['lat'])==1][0]
        fi,bi=rr['cols'].index(s['front']),rr['cols'].index(s['back'])
        e,x=(s['front'],s['back']) if fi<bi else (s['back'],s['front'])
        if (e,x) in done: continue
        done.add((e,x))
        E=cols[e]; X=cols[x]; fx,fz=F[E['d']]; gx,gz=F[X['d']]
        ki=kindat(occ,E['x']+fx,E['y'],E['z']+fz); ko=kindat(occ,X['x']+gx,X['y'],X['z']+gz)
        if not ki or not ko or (ki in 'tr')==(ko in 'tr'): continue
        pi,po=E['parts'][0][7:9],X['parts'][0][7:9]
        # walls: parts between pipe and loop end
        wi=[p[13:] for p in E['parts'][1:-1]]; wo=[p[13:] for p in X['parts'][1:-1]]
        key=(f"{'road' if ki in 'tr' else 'plat'}>{'road' if ko in 'tr' else 'plat'}", pi+ki, po+ko, 'floor dy', X['y']-E['y'], 'walls in', '+'.join(wi) or '-', 'out', '+'.join(wo) or '-')
        C[key]+=1; EX[key].append((d['name'][:14],r['v0']))
for k,v in sorted(C.items()): print(v,k,EX[k][:3])
