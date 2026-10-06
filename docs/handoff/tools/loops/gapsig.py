# Gap loops: per-level signature of the columns a=-2..2 along the entry lane (a>0 past the front pipe); level 0 = front pipe base.
from loops import *
import sys
typ=sys.argv[1]; lat=int(sys.argv[2])
R=json.load(open('rides2.json'))
want={(r['map'],r['t']) for r in R if r['typ']==typ and r['lat']==lat}
CH={'StadiumCircuitLoopStart':'C','StadiumPlatformLoopStart':'p','StadiumPlatformLoopEnd':'E','StadiumPlatformWall1':'w','StadiumPlatformWall2':'w','StadiumPlatformWallPub2':'w','StadiumPlatformWall4':'w','StadiumPlatformWallBorder':'b','StadiumCircuitBase':'B','StadiumPlatformToRoadMain':'R','StadiumCircuitTurbo':'T','StadiumPlatformTurbo':'T'}
seen=set(); out=collections.Counter(); ex={}; vs=collections.defaultdict(list)
for f,d in maps(replays_only=True):
    if d['name'] in seen: continue
    rs=[t for (m,t) in want if m==d['name']]
    if not rs: continue
    seen.add(d['name'])
    cols,st=structures(d); _,S,RR=rides(d)
    done=set()
    for t in rs:
        rr=[x for x in RR if abs(S[x['i0']][0]-t)<0.05][0]
        ss=[s for s in st if s['front'] in rr['cols'] and s['back'] in rr['cols'] and abs(s['lat'])==lat]
        s=ss[0]; low=s['front'] if s['gap']>0 else s['back']
        E=cols[low]; fx,fz=F[E['d']]
        P=max([c for c in cols if c['x']==E['x'] and c['z']==E['z'] and c['top']<=E['y'] and kind(c)=='P'],key=lambda c:c['top']); base=P['y']
        if (E['x'],E['z']) in done: continue
        done.add((E['x'],E['z']))
        X=cols[s['back'] if low==s['front'] else s['front']]
        latv=(X['x']-E['x'])*fz-(X['z']-E['z'])*fx; sgn=1 if latv>=0 else -1
        top=E['top']-base
        g={}
        for b in d['blocks']:
            dx,dz=b['x']-E['x'],b['z']-E['z']; a=-(dx*fx+dz*fz); l=sgn*(dx*fz-dz*fx)
            if -2<=a<=2 and l==(lat if a<0 else 0):
                ch=CH.get(b['n'],'r' if b['n']=='StadiumRoadMain' else '?')
                if b['n']=='StadiumRoadMain': ch='r'
                for c in b['c']:
                    y=c[1]-base
                    if -1<=y<top: 
                        k=(a,y)
                        # road beats pipe (shares the cell)
                        if k not in g or ch=='r': g[k]=ch
        sig=' '.join(f"a{a}:"+''.join(g.get((a,y),'.') for y in range(-1,top)) for a in (-2,-1,0,1,2))
        out[sig]+=1; ex[sig]=d['name'][:22]
        vs[sig].append([(r['v0'],r['v1']) for r in R if r['map']==d['name'] and r['typ']==typ][0])
print('levels -1..top; a-1 = back column (over the entry lane), a0 = front column, a1 = past it')
for k,v in out.most_common(40): print(v,k,ex[k],vs[k][:3])
