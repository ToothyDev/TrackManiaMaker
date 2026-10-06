# Gap loops (task 10.7b): every block in the cells a = -3..+3 along the entry lane (a>0 past the front pipe), levels rel. to front pipe base.
from loops import *
import sys
typ=sys.argv[1]; lat=int(sys.argv[2])
R=json.load(open('rides2.json'))
want={(r['map'],r['t']) for r in R if r['typ']==typ and r['lat']==lat}
seen=set(); out=[]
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
        cell=collections.defaultdict(list)
        for b in d['blocks']:
            dx,dz=b['x']-E['x'],b['z']-E['z']; a=-(dx*fx+dz*fz); l=sgn*(dx*fz-dz*fx)
            if -3<=a<=3 and 0<=l<=lat and -3<=b['y']-base<=25:
                nm=b['n'].replace('Stadium','')
                for k,v in {'CircuitLoopStart':'C','PlatformLoopStart':'p','PlatformLoopEnd':'E','PlatformWallPub2':'2','PlatformWall':'','CircuitBase':'B','PlatformToRoad':'R','CircuitTurbo':'T','PlatformTurbo':'T','CircuitBorder':'b','Pillar':'|','Checkpoint':'K'}.items(): nm=nm.replace(k,v)
                rel='' if b['d']==E['d'] else ('o' if F[b['d']]==(-fx,-fz) else 's')
                cell[(a,l)].append(f"{b['y']-base}{nm[:6]}{rel}")
        v=[r for r in R if r['map']==d['name'] and r['typ']==typ]
        out.append((d['name'][:20],' | '.join(f"a{a}l{l}: "+' '.join(sorted(cell[(a,l)],key=lambda s:int(''.join(ch for ch in s[:3] if ch in '-0123456789') or 0))) for l in range(lat+1) for a in range(-2,3)),[(r['v0'],r['v1']) for r in v][:2]))
for o in out: print(o[0].ljust(20),o[1],o[2])
