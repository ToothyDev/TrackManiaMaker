# Lane-swap / gap loops: what lies in the entry lane before the entry pipe and in the exit lane after the exit pipe,
# at the pipes' base level and one below. Prints counts of signatures.
import sys; sys.path.insert(0,'/home/user/TrackManiaMaker/docs/handoff/tools/loops')
from loops import *
typ,lat=sys.argv[1],int(sys.argv[2])
R=json.load(open('surf.json'))
want=collections.defaultdict(list)
for r in R:
    if r['typ']==typ and r['lat']==lat: want[r['map']].append(r)
SKIP=('Border','Pillar','Sculpt','Airship','Light','Control','Fabric','Tube','Deco','Pub','Wall')
AB={'RoadMain':'r','PlatformToRoad':'t','PlatformToRoad2':'T','PlatformToRoad2Mirror':'T','CircuitBase':'B','PlatformLoopStart':'p','CircuitLoopStart':'C','PlatformLoopEnd':'E','CircuitTurbo':'B','PlatformTurbo':'B','RoadMainTurbo':'r','RoadMainCheckpoint':'r','CircuitToRoadMain':'x'}
def ab(n):
    return AB.get(n, n[:6])
C=collections.Counter(); EX=collections.defaultdict(list); seen=set()
for f,d in maps(replays_only=True):
    if d['name'] not in want or d['name'] in seen: continue
    seen.add(d['name'])
    occ=collections.defaultdict(list)
    for b in d['blocks']:
        if any(s in b['n'] for s in SKIP) and 'LoopStart' not in b['n']: continue
        for c in b['c']: occ[tuple(c)].append((b['n'][7:],b['d']))
    cols,st=structures(d); _,S,RR=rides(d)
    done=set()
    for r in want[d['name']]:
        rr=[x for x in RR if abs(S[x['i0']][0]-r['t'])<0.05][0]
        s=[s for s in st if s['front'] in rr['cols'] and s['back'] in rr['cols'] and abs(s['lat'])==lat][0]
        fi,bi=rr['cols'].index(s['front']),rr['cols'].index(s['back'])
        e,x=(s['front'],s['back']) if fi<bi else (s['back'],s['front'])
        if (e,x) in done: continue
        done.add((e,x))
        E=cols[e]; X=cols[x]; fx,fz=F[E['d']]
        lv=(X['x']-E['x'])*fz-(X['z']-E['z'])*fx; sg=1 if lv>=0 else -1
        def cell(a,l,y):
            wx=E['x']-fx*a+fz*l*sg; wz=E['z']-fz*a-fx*l*sg
            L=occ.get((wx,y,wz),[])
            return ''.join(sorted(set(ab(n) for n,_ in L))) or '.'
        # entry pipe base; entry lane a=-3..-1 at levels base-1, base
        eb=E['y']; xb=X['y']
        # exit pipe sits at a = -1 for lane-swap (one back) in lane lat; gap loops: other column a=+1
        ent=' '.join(cell(a,0,eb-1)+'/'+cell(a,0,eb) for a in (-3,-2,-1))
        xa=-(( X['x']-E['x'])*fx+(X['z']-E['z'])*fz)
        ext=' '.join(cell(a,lat,xb-1)+'/'+cell(a,lat,xb) for a in (xa+1,xa+2,xa+3))
        sig=f"{E['parts'][0][7:9]}>{X['parts'][0][7:9]} dy{xb-eb:+d} | {ent} || {ext}"
        C[sig]+=1; EX[sig].append(d['name'][:18])
print('entry lane a-3..-1 (below/at pipe base) || exit lane past the exit pipe; r road, t PlatformToRoad, T PlatformToRoad2, B circuit floor, p/C pipes')
for k,v in C.most_common(int(sys.argv[3]) if len(sys.argv)>3 else 40): print(v,k,EX[k][:2])
