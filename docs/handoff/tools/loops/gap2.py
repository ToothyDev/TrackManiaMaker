# Pipe loops (tasks 10.7e, 10.7h): both lanes, all blocks, per structure. Args: up|down, lateral offset, optional surfaces (variants.py, e.g. "plat>road").
import sys; sys.path.insert(0,'/home/user/TrackManiaMaker/docs/handoff/tools/loops')
from loops import *
typ=sys.argv[1]; lat=int(sys.argv[2]); surf=sys.argv[3] if len(sys.argv)>3 else None
V=json.load(open("variants.json"))
R=json.load(open('rides2.json'))
want={(r['map'],r['t']) for r in R if r['typ']==typ and r['lat']==lat and (surf is None or any(v[3]==r['map'] and abs(v[4]-r['t'])<0.05 and v[1]==surf for v in V))}
CH={'StadiumCircuitLoopStart':'C','StadiumPlatformLoopStart':'p','StadiumPlatformLoopEnd':'E','StadiumPlatformWall1':'1','StadiumPlatformWall2':'2','StadiumPlatformWallPub2':'P','StadiumPlatformWall4':'4','StadiumPlatformWallBorder':'b','StadiumCircuitBase':'B','StadiumPlatformToRoadMain':'R','StadiumCircuitTurbo':'T','StadiumPlatformTurbo':'T','StadiumRoadMain':'r','StadiumPlatformToRoad':'q','StadiumPlatformBase':'F','StadiumCircuitRampSmall1x1':'m'}
unk=collections.Counter()
seen=set()
for f,d in maps(replays_only=True):
    rs=[t for (m,t) in want if m==d['name']]
    if not rs: continue
    cols,st=structures(d); _,S,RR=rides(d)
    for t in rs:
        rr=[x for x in RR if abs(S[x['i0']][0]-t)<0.05][0]
        ss=[s for s in st if s['front'] in rr['cols'] and s['back'] in rr['cols'] and abs(s['lat'])==lat]
        s=ss[0]; low=s['front'] if s['gap']>0 else s['back']; high=s['back'] if low==s['front'] else s['front']
        E=cols[low]; fx,fz=F[E['d']]
        P=max([c for c in cols if c['x']==E['x'] and c['z']==E['z'] and c['top']<=E['y'] and kind(c)=='P'],key=lambda c:c['top']); base=P['y']
        key=(d['name'],E['x'],E['z'])
        if key in seen: continue
        seen.add(key)
        X=cols[high]
        latv=(X['x']-E['x'])*fz-(X['z']-E['z'])*fx; sgn=1 if latv>=0 else -1
        top=E['top']-base
        g={}
        for b in d['blocks']:
            dx,dz=b['x']-E['x'],b['z']-E['z']; a=-(dx*fx+dz*fz); l=sgn*(dx*fz-dz*fx)
            if -3<=a<=3 and -1<=l<=2:
                ch=CH.get(b['n'])
                if ch is None: ch='?'; unk[b['n']]+=1
                for c in b['c']:
                    y=c[1]-base
                    if -2<=y<=top+1:
                        k=(a,l,y)
                        if k not in g or ch in 'rqR': g[k]=ch
        # car samples during the ride, in this frame
        seg=S[rr['i0']-8:rr['i1']+8]
        trail=[]
        for x in seg[::3]:
            cx,cy,cz=math.floor(x[1]/32),x[2]/8,math.floor(x[3]/32)
            dx,dz=cx-E['x'],cz-E['z']; trail.append((-(dx*fx+dz*fz),sgn*(dx*fz-dz*fx),round(cy-base,1)))
        rid=[r for r in R if r['map']==d['name'] and abs(r['t']-t)<0.05][0]
        print('==',d['name'][:40],'dy',s['dy'],'side',s['side'],'v',rid['v0'],rid['v1'],'ya',rid['ya']-base,'yb',rid['yb']-base)
        for l in (-1,0,1,2):
            print(f' l{l:2}', '  '.join(f"a{a}:"+''.join(g.get((a,l,y),'.') for y in range(-2,top+2)) for a in range(-3,4)))
        print('  car', trail)
print(unk.most_common(20))
