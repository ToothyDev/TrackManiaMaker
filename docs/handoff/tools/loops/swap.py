# Road lane-swap loops: the 2x2 block in the entry pipe's frame, all levels from the entry pipe base -1 to +10.
import sys; sys.path.insert(0,'/home/user/TrackManiaMaker/docs/handoff/tools/loops')
from loops import *
R=json.load(open('surf.json'))
want=collections.defaultdict(list)
for r in R:
    if r['typ']=='flat' and r['lat']==1: want[r['map']].append(r)
AB={'RoadMain':'r','PlatformToRoad':'t','PlatformLoopStart':'p','CircuitLoopStart':'C','PlatformLoopEnd':'E','PlatformWall1':'1','PlatformWall2':'2','PlatformWall4':'4','PlatformWallPub2':'P','PlatformWallBorder':'b','CircuitBase':'B','RoadMainTurbo':'r','RoadMainCheckpoint':'r'}
C=collections.Counter(); EX=collections.defaultdict(list); seen=set()
for f,d in maps(replays_only=True):
    if d['name'] not in want or d['name'] in seen: continue
    seen.add(d['name'])
    occ=collections.defaultdict(list)
    for b in d['blocks']:
        n=b['n'][7:]
        if n not in AB: continue
        for i,c in enumerate(b['c']): occ[tuple(c)].append(AB[n] if i==0 or n in('PlatformToRoad','RoadMain') else AB[n].lower() if AB[n].isalpha() else '|')
    cols,st=structures(d); _,S,RR=rides(d); done=set()
    for r in want[d['name']]:
        rr=[x for x in RR if abs(S[x['i0']][0]-r['t'])<0.05][0]
        s=[s for s in st if s['front'] in rr['cols'] and s['back'] in rr['cols'] and abs(s['lat'])==1][0]
        fi,bi=rr['cols'].index(s['front']),rr['cols'].index(s['back'])
        e,x=(s['front'],s['back']) if fi<bi else (s['back'],s['front'])
        if (e,x) in done: continue
        done.add((e,x))
        E=cols[e]; X=cols[x]; fx,fz=F[E['d']]
        if not (E['parts'][0].endswith('PlatformLoopStart') and X['parts'][0].endswith('PlatformLoopStart')): continue
        lv=(X['x']-E['x'])*fz-(X['z']-E['z'])*fx; sg=1 if lv>=0 else -1
        def col(a,l):
            wx=E['x']-fx*a+fz*l*sg; wz=E['z']-fz*a-fx*l*sg
            return ''.join((''.join(sorted(occ.get((wx,E['y']+y,wz),[]))) or '.')[:2].ljust(1) for y in range(-1,12))
        sig='  '.join(f"{n}:{col(a,l)}" for n,a,l in (('in-2',-2,0),('in-1',-1,0),('entry',0,0),('exit',-1,1),('out+1',0,1),('out+2',1,1)))
        C[sig]+=1; EX[sig].append(d['name'][:16])
print('levels -1..11 from the entry pipe base; t PlatformToRoad, r road, p road-level pipe, E loop end, 1/2/4/P walls, b border; lowercase = upper units')
for k,v in C.most_common(): print(v,k,EX[k][:3])
