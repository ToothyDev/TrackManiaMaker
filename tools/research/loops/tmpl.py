from loops import *
import sys
typ=sys.argv[1]; lats=[int(x) for x in sys.argv[2].split(',')]
R=json.load(open('rides2.json'))
want={(r['map'],r['t']) for r in R if r['typ']==typ and r['lat'] in lats}
AB={'CircuitLoopStart':'C','PlatformLoopStart':'p','PlatformLoopEnd':'E','PlatformWall1':'1','PlatformWall2':'2','PlatformWallPub2':'2','PlatformWall4':'4'}
T=collections.Counter(); TM=collections.defaultdict(set); EX={}
seen=set()
for f,d in maps(replays_only=True):
    if d['name'] in seen: continue
    rs=[t for (m,t) in want if m==d['name']]
    if not rs: continue
    seen.add(d['name'])   # one replay per map
    cols,st=structures(d); _,S,RR=rides(d)
    done=set()
    for t in rs:
        rr=[x for x in RR if abs(S[x['i0']][0]-t)<0.05][0]
        ss=[s for s in st if s['front'] in rr['cols'] and s['back'] in rr['cols']]
        s=min(ss,key=lambda s:abs(s['lat']))
        fi,bi=rr['cols'].index(s['front']),rr['cols'].index(s['back'])
        if typ=='flat': e,x=(s['front'],s['back']) if fi<bi else (s['back'],s['front'])
        else:
            # entry = the low (gapped) side's pipe column for both up and down: frame anchored on low side
            low=s['front'] if s['gap']>0 else s['back']; e=low; x=s['back'] if low==s['front'] else s['front']
        if (e,x) in done: continue
        done.add((e,x))
        E=cols[e]; fx,fz=F[E['d']]
        base=E['y'] if kind(E)!='T' else None
        if base is None:
            # pipe under
            cands=[c for c in cols if c['x']==E['x'] and c['z']==E['z'] and c['top']<=E['y'] and kind(c)=='P']
            base=max(cands,key=lambda c:c['top'])['y']
        X=cols[x]; lat=(X['x']-E['x'])*fz-(X['z']-E['z'])*fx; sgn=1 if lat>=0 else -1
        def loc(Xc,Zc): dx,dz=Xc-E['x'],Zc-E['z']; return (-(dx*fx+dz*fz), sgn*(dx*fz-dz*fx))
        cell=collections.defaultdict(list)
        for b in d['blocks']:
            nm=b['n'].replace('Stadium','')
            if nm not in AB: continue
            a,l=loc(b['x'],b['z'])
            if -1<=a<=0 and min(0,lat*0)<=l<=abs(lat):
                rel='' if b['d']==E['d'] else ('o' if F[b['d']]==(-fx,-fz) else 's')
                cell[(a,l)].append((b['y']-base,AB[nm]+rel))
        key=tuple((a,l,' '.join(f'{y}{n}' for y,n in sorted(cell[(a,l)]))) for a in (0,-1) for l in range(abs(lat)+1))
        T[key]+=1; TM[key].add(d['name']); EX[key]=(d['name'],t)
tot=sum(T.values()); print('structures',tot,'maps',len(seen))
for k,v in T.most_common(int(sys.argv[3]) if len(sys.argv)>3 else 15):
    print(v,len(TM[k]),' | '.join(f'f{a}l{l}: {s}' for a,l,s in k), '   e.g.',EX[k][0][:25])
