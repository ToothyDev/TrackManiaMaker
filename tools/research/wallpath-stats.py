# Stats of the car's path round radius-3 corner walls (decision 149): reads wallpath.json from wallpath.py.
# Part 1: height and distance off the wall's face by s (cells along the face, 0 where the curve starts).
import json,math,statistics as st,collections
R=json.load(open('wallpath.json'))
def phi(p): return math.degrees(math.atan2(3-p[1],p[0]))
def mirror(P): return [[3-p[1],3-p[0],p[2],-p[4],-p[3],p[5],p[6]] for p in P]
bins=collections.defaultdict(list); good=[]
for r in R:
    P=r['P']
    # recompute raw orientation: undo previous mirroring by testing both
    if phi(P[0])>45: P=mirror(P)
    a,b=P[0],P[-1]
    if not(phi(a)<0 and phi(b)>90): continue  # must go from side A round to side B
    good.append(r)
    for p in P:
        f=phi(p); rr=math.hypot(p[0],p[1]-3)
        if p[1]>=3 and f<=0: s=-(p[1]-3); off=3-p[0]
        elif p[0]<=0: s=3*math.pi/2+(-p[0]); off=p[1]
        else: s=3*math.radians(f); off=3-rr
        bins[round(s*2)/2].append((p[2],off,math.hypot(p[3],p[4]),p[5]))
print(len(good),'runs')
print(' s(cells) n  height p10/med/p90   off-wall med (p10,p90)  vy med')
for k in sorted(bins):
    if k<-14 or k>20: continue
    v=bins[k]
    if len(v)<15: continue
    h=sorted(x[0] for x in v); o=sorted(x[1] for x in v); vy=sorted(x[3] for x in v)
    q=lambda L,f:L[int(f*(len(L)-1))]
    print(f'{k:6.1f} {len(v):4d}  {q(h,.1):6.1f} {q(h,.5):6.1f} {q(h,.9):6.1f}   {q(o,.5):5.2f} ({q(o,.1):5.2f},{q(o,.9):5.2f})  {q(vy,.5):6.1f}')

# Part 2: path length from s = -9 to 10 cells after the curve, against the model's line.
def sof(p):
    f=phi(p)
    if p[1]>=3 and f<=0: return -(p[1]-3)
    if p[0]<=0: return 3*math.pi/2+(-p[0])
    return 3*math.radians(f)
H=[];V=[];T=[]
for r in R:
    P=r['P']
    if phi(P[0])>45: P=mirror(P)
    if not(phi(P[0])<0 and phi(P[-1])>90): continue
    seg=[p for p in P if -9<=sof(p)<=4.712+10]
    if len(seg)<5 or sof(seg[0])>-8.5 or sof(seg[-1])<4.712+9.5: continue
    h=sum(math.dist(a[:2],b[:2]) for a,b in zip(seg,seg[1:]))
    v=sum(math.sqrt(math.dist(a[:2],b[:2])**2+((a[2]-b[2])/32)**2) for a,b in zip(seg,seg[1:]))
    H.append(h);V.append(v);T.append(seg[-1][6]-seg[0][6])
print(len(H),'runs  horizontal median %.2f cells, 3D %.2f, ratio %.3f, time %.2f s'%(st.median(H),st.median(V),st.median(v/h for v,h in zip(V,H)),st.median(T)))
# template for L=1.5
def sm(t): return 0 if t<=0 else 1 if t>=1 else t*t*t*(t*(6*t-15)+10)
end=3*math.pi/2
def off(s):
    g=sm((-1.5-s)/7) if s<-1.5 else sm((s-end-1.8)/7) if s>end+1.8 else 0
    return 0.04+1.46*g
def pos(s):
    o=off(s)
    if s<=0: return (3-o, 3-s)
    if s>=end: return (-(s-end), o)
    a=s/3; r=3-o; return (r*math.cos(math.pi/2-a)*1, 3-r*math.sin(math.pi/2-a)) if False else (r*math.sin(a+0)*0+ r*math.cos(a), 3- r*math.sin(a))
ss=[-9+i*0.01 for i in range(int((end+19)/0.01))]
pts=[pos(s) for s in ss]
print('template horizontal %.2f cells'%sum(math.dist(a,b) for a,b in zip(pts,pts[1:])), pts[0],pts[-1])
