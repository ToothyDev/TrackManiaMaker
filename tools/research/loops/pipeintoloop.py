import re,collections
from common import *
# Head-on build in every map: the column right in front of a loop half's top (decision 165's half), its foot, surface, signs; and its rides.
def cl(s): return re.sub(r'\$([0-9a-fA-F]{3}|.)','',s).replace('\ufeff','').strip()[:22]
def halves(d):
    cols=columns(d)
    for b in d['blocks']:
        if b['n'] not in('StadiumLoopLeft','StadiumLoopRight'): continue
        xs=[c[0] for c in b['c']]; zs=[c[2] for c in b['c']]; cx=(min(xs)+max(xs))/2; cz=(min(zs)+max(zs))/2
        fx,fz=F[b['d']]; s=-1 if b['n'].endswith('Left') else 1
        px=cx-1.5*fx-s*fz; pz=cz-1.5*fz+s*fx; px=round(px); pz=round(pz)
        for c in cols:
            if (c['x'],c['z'])==(px,pz) and c['top']==b['y']+11 and c['parts'][-1].endswith('LoopEnd') and c['d']==b['d']: yield b,c,(fx,fz),s
seen=set(); n=collections.Counter(); par=collections.Counter(); skins=collections.Counter(); fr=collections.Counter(); wide=0
for f,d in maps():
    cell=collections.defaultdict(list)
    for b in d['blocks']:
        for c in b['c']: cell[tuple(c)].append(b)
    for b,c,(fx,fz),s in halves(d):
        t='road' if c['parts'][0]=='StadiumPlatformLoopStart' else 'plat' if c['parts'][0]=='StadiumCircuitLoopStart' else '?'
        r=c['y']-b['y']; climb=-r if t=='road' else -(r+1) if t=='plat' else None
        # the column faces the car: the cell in front of its foot lies on its direction's side
        fro=[q['n'][7:] for q in cell[(c['x']+fx,c['y'],c['z']+fz)]]
        key=(d['name'],b['n'],climb)
        n[(t,climb)]+=1; par[tuple(p[7:] for p in c['parts'])]+=1; fr[(t,fro[0] if fro else '-')]+=1
        for q in d['blocks']:
            if (q['x'],q['z'])==(c['x'],c['z']) and 'WallPub' in q['n']: skins[(q['s'] or '')[-22:]]+=1
print('climb',sorted(n.items(),key=str)); print('front',fr.most_common(12)); print('cols',par.most_common(12)); print('skins',skins.most_common(8))
def cross(S,ax,val,up,i0,i1):
    for i in range(i0,i1):
        a,b=S[i][ax]/32,S[i+1][ax]/32
        if (a-val)*up<0<=(b-val)*up:
            u=(val-a)/(b-a); return i,u
for f,d in maps(replays_only=True):
    for b,c,(fx,fz),s in halves(d):
        S=d['s']; ax=1 if fx else 3; up=-(fx or fz); foot=(c['x'],c['z'])
        # forward = away from the direction the parts face; entry edge: 1 cell before the pipe; exit edge: the half's road end
        near=(c['x'] if fx else c['z'])+(0 if up>0 else 1)  # pipe's near edge
        e0=near-up; 
        i=0
        while i<len(S)-1:
            p=S[i]
            if (math.floor(p[1]/32),math.floor(p[3]/32))==foot and c['y']-1<=p[2]/8<c['top']+1:
                a=cross(S,ax,e0,up,max(0,i-15),i+1); 
                # exit: later crosses near edge forwards, low at the half's road
                z=None
                for j in range(i,min(i+45,len(S)-1)):
                    u=cross(S,ax,near,up,j,j+1)
                    if u and abs(S[j][2]/8-b['y'])<1.6: z=u; break
                if a and z:
                    (i0,u0),(i1,u1)=a,z; L=lambda i,u,k:S[i][k]+(S[i+1][k]-S[i][k])*u
                    v=lambda i,u: sp(S[i])*(1-u)+sp(S[i+1])*u
                    P=[[L(i0,u0,k) for k in(1,2,3)]]+[S[k][1:4] for k in range(i0+1,i1+1)]+[[L(i1,u1,k) for k in(1,2,3)]]
                    D=sum(math.dist(p,q) for p,q in zip(P,P[1:])); T=L(i1,u1,0)-L(i0,u0,0)
                    lo=min(P,key=lambda q:q[ax-1]*up)[ax-1]/32; hi=max(P,key=lambda q:q[ax-1]*up)[ax-1]/32
                    vi,vo=v(i0,u0),v(i1,u1); m=[sp(S[k]) for k in range(i0,i1+1)]
                    even=2*D/((vi+vo)/3.6)
                    print(f[5:9],cl(d['name']),f"t{L(i0,u0,0):.1f} in{vi:.0f} low{min(m):.0f} out{vo:.0f} keep{vo/vi:.2f} path{D:.0f} T{T:.2f} even{D/((vi+vo)/7.2):.2f} lev{(P[-1][1]-P[0][1])/8:+.2f} fwd{(hi-near)*up:.2f} back{(near-lo)*up:.2f} topY{max(q[1] for q in P)/8-b['y']:.1f}")
                    i=i1+1; continue
            i+=1
# The other way (issue #26, decision 210): in at the half's road end, up it, over the top and down the column, out over the floor in front of it.
print('-- road loop onto a pipe'); hit=collections.Counter(); R=[]
for f,d in maps(replays_only=True):
    if d['file'].rsplit('/',1)[-1] in seen: continue
    seen.add(d['file'].rsplit('/',1)[-1]); done=set()
    cell=collections.defaultdict(list)
    for b in d['blocks']:
        for q in b['c']: cell[tuple(q)].append(b)
    for b,c,(fx,fz),s in halves(d):
        S=d['s']; ax=1 if fx else 3; up=-(fx or fz); foot=(c['x'],c['z'])
        near=(c['x'] if fx else c['z'])+(0 if up>0 else 1); e0=near-up; side=0 if fz else 2
        t='road' if c['parts'][0]=='StadiumPlatformLoopStart' else 'plat' if c['parts'][0]=='StadiumCircuitLoopStart' else '?'
        r=c['y']-b['y']; climb=r if t=='road' else r+1 if t=='plat' else None
        for i in range(len(S)-1):
            p=S[i]
            if not((math.floor(p[1]/32),math.floor(p[3]/32))==foot and c['y']-1<=p[2]/8<c['top']+1) or round(p[0]) in done: continue
            a=None
            for j in range(i,max(i-45,0),-1):
                u=cross(S,ax,near,-up,j,j+1)
                if u and abs(S[j][2]/8-b['y'])<1.6: a=u; break
            z=cross(S,ax,e0,-up,i,min(i+25,len(S)-1))
            if not(a and z): continue
            (i0,u0),(i1,u1)=a,z; L=lambda i,u,k:S[i][k]+(S[i+1][k]-S[i][k])*u
            v=lambda i,u: sp(S[i])*(1-u)+sp(S[i+1])*u
            P=[[L(i0,u0,k) for k in(1,2,3)]]+[S[k][1:4] for k in range(i0+1,i1+1)]+[[L(i1,u1,k) for k in(1,2,3)]]
            D=sum(math.dist(p,q) for p,q in zip(P,P[1:])); T=L(i1,u1,0)-L(i0,u0,0)
            vi,vo=v(i0,u0),v(i1,u1); pos=[q[ax-1]/32 for q in P]
            lat=[abs(q[side]/32-P[0][side]/32) for q in P]; top=max(range(len(P)),key=lambda k:P[k][1])
            done|={round(p[0])+k for k in range(-3,4)}; hit[(t,climb)]+=1
            fr=[q['n'][7:] for q in cell[(c['x']+fx,c['y'],c['z']+fz)]]; R.append((t,climb,vi,vo/vi,D,T/(D/((vi+vo)/7.2))))
            sk=[(q['s'] or '-')[-14:] for q in d['blocks'] if (q['x'],q['z'])==(c['x'],c['z']) and 'WallPub' in q['n']]
            print(f[5:9],cl(d['name']),t,climb,b['n'][11:],f"t{L(i0,u0,0):.1f} in{vi:.0f} low{min(sp(q) for q in S[i0:i1+1]):.0f} out{vo:.0f} keep{vo/vi:.2f} path{D:.0f} T{T:.2f} x{R[-1][5]:.2f} fwd{max((near-q)*up for q in pos):.2f} pipe{max((q-near)*up for q in pos):.2f} lat@top{lat[top]:.2f} end{lat[-1]:.2f}",*fr[:1],*sk)
            break
print('ridden climbs',sorted(hit.items()))
med=lambda L: sorted(L)[len(L)//2] if L else None
for t in('road','plat'):
    for k in sorted({r[1] for r in R if r[0]==t}):
        Q=[r for r in R if r[:2]==(t,k)]; print(t,k,len(Q),*[f"{med([r[m] for r in Q]):.2f}" for m in range(2,6)])
print('all: min in',min(r[2] for r in R),'med',*[f"{med([r[m] for r in R]):.2f}" for m in range(2,6)])
# A pipe row into a road loop (issue #68, decision 226). Frame of a half: a = cells before its edge (its cells -2..0), l = lanes from the lane under its open top, + away from its road end.
print('-- pipe row into a road loop'); seen=set()
def rows(d):
    cols=[c for c in columns(d) if c['parts'][-1].endswith('LoopEnd') or 'LoopStart' in c['parts'][0]]
    for b in d['blocks']:
        if b['n'] not in('StadiumLoopLeft','StadiumLoopRight'): continue
        xs=[c[0] for c in b['c']]; zs=[c[2] for c in b['c']]; cx=(min(xs)+max(xs)+1)/2; cz=(min(zs)+max(zs)+1)/2
        fx,fz=F[b['d']]; s=-1 if b['n'].endswith('Left') else 1
        at=lambda x,z:(-(x-cx)*fx-(z-cz)*fz-1, s*((z-cz)*fx-(x-cx)*fz)-1)
        row={round(at(c['x']+.5,c['z']+.5)[0]-.5):c for c in cols if abs(at(c['x']+.5,c['z']+.5)[1]-1)<.1 and at(F[c['d']][0]+cx,F[c['d']][1]+cz)[1]<-1.5}
        if any(k in row and row[k]['top']==b['y']+11 for k in(0,1)): yield b,row,at
for f,d in maps():
    for b,row,at in rows(d):
        t=''.join(kind(row[k]) if k in row and row[k]['top'] in(b['y']+11,b['y']+7) else '.' for k in range(12))
        print(f[5:9],cl(d['name']),b['n'][11:],'from the half back (T loop end, S pipe + loop end, P pipe):',t)
for f,d in maps(replays_only=True):
    for b,row,at in rows(d):
        S=d['s']; A=[at(p[1]/32,p[3]/32)+(p[2]/8-b['y'],) for p in S]
        top=next((i for i,q in enumerate(A) if q[2]>9 and -2<q[0]<3 and -2.5<q[1]<2.2),None)
        if top is None or 'Start' not in ''.join(c['parts'][0] for c in row.values()): continue
        i0=max(i for i in range(max(0,top-40),top) if A[i][0]>=8); i1=next((i for i in range(top,min(top+30,len(A)-1)) if A[i+1][0]>0 and A[i][2]<2),None)
        if i1 is None: continue
        for i in(i0,i0+2): # (two samples on: about a cell later, past a turbo beside the row)
            P=S[i:i1+2]; D=sum(math.dist(p[1:4],q[1:4]) for p,q in zip(P,P[1:])); T=P[-1][0]-P[0][0]; vi,vo=sp(P[0]),sp(P[-1])
            print(f[5:9],cl(d['name']),f"from a{A[i][0]:.2f}: in{vi:.0f} out{vo:.0f} keep{vo/vi:.3f} path{D:.0f} T{T:.2f} x{T/(D/((vi+vo)/7.2)):.2f} out to l{max(q[1] for q in A[i:top]):+.2f} back to l{A[i1][1]:+.2f}")
