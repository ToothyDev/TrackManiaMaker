# Gap loops (1 wide): the lane along the gap column's frame (a-1 back column, a0 front column) at the lower level
# (front pipe base) and the upper level (back pipe base), one below each too.
import sys; sys.path.insert(0,'/home/user/TrackManiaMaker/docs/handoff/tools/loops')
from loops import *
typ=sys.argv[1]
R=json.load(open('surf.json'))
want=collections.defaultdict(list)
for r in R:
    if r['typ']==typ and r['lat']==0: want[r['map']].append(r)
SKIP=('Border','Pillar','Sculpt','Airship','Light','Control','Fabric','Tube','Deco')
AB={'RoadMain':'r','PlatformToRoad':'t','PlatformToRoad2':'T','PlatformToRoad2Mirror':'T','CircuitBase':'B','PlatformLoopStart':'p','CircuitLoopStart':'C','PlatformLoopEnd':'E','CircuitTurbo':'B','PlatformTurbo':'B','RoadMainTurbo':'r','RoadMainCheckpoint':'r','PlatformWall1':'w','PlatformWall2':'w','PlatformWall4':'w','PlatformWallPub2':'w','PlatformWallBorder':'b','CircuitRampSmall1x1':'m','CircuitToRoadMain':'x','CircuitBaseCheckpoint':'B'}
ab=lambda n: AB.get(n,'?')
C=collections.Counter(); EX=collections.defaultdict(list); seen=set()
for f,d in maps(replays_only=True):
    if d['name'] not in want or d['name'] in seen: continue
    seen.add(d['name'])
    occ=collections.defaultdict(list)
    for b in d['blocks']:
        if any(s in b['n'] for s in SKIP) and 'Wall' not in b['n']: continue
        for c in b['c']: occ[tuple(c)].append((b['n'][7:],b['d'],b['v']))
    cols,st=structures(d); _,S,RR=rides(d)
    done=set()
    for r in want[d['name']]:
        rr=[x for x in RR if abs(S[x['i0']][0]-r['t'])<0.05][0]
        s=[s for s in st if s['front'] in rr['cols'] and s['back'] in rr['cols'] and s['lat']==0][0]
        low=s['front'] if s['gap']>0 else s['back']; hi=s['back'] if low==s['front'] else s['front']
        if (low,hi) in done: continue
        done.add((low,hi))
        E=cols[low]; fx,fz=F[E['d']]; X=cols[hi]
        P=max([c for c in cols if c['x']==E['x'] and c['z']==E['z'] and c['top']<=E['y'] and kind(c)=='P'],key=lambda c:c['top'])
        lb=P['y']; ub=X['y']
        def cell(a,y):
            wx=E['x']-fx*a; wz=E['z']-fz*a
            return ''.join(sorted(set(ab(n) for n,_,_ in occ.get((wx,y,wz),[])))) or '.'
        lo=' '.join(cell(a,lb-1)+cell(a,lb) for a in range(-3,4))
        up=' '.join(cell(a,ub-1)+cell(a,ub) for a in range(-3,4))
        sig=f"{P['parts'][0][7:9]}/{X['parts'][0][7:9]} k{ub-lb:+d} low[{lo}] up[{up}]"
        C[sig]+=1; EX[sig].append((d['name'][:16],r['v0']))
print('a -3..+3 (a-1 back column, a0 front); each cell: one level below + at the level')
for k,v in C.most_common(60): print(v,k,EX[k][:2])
