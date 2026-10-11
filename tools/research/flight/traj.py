# Whole flights (decision 191): model vs replay height and distance, landing distance error by airtime, descent angle.
# usage: python3 -I traj.py <dump folder>
import json,glob,math,sys,statistics as st
D=sys.argv[1]
q=lambda L,p: sorted(L)[min(len(L)-1,int(len(L)*p))]
F=[]
for f in sorted(glob.glob(D+'/*.json')):
    d=json.load(open(f))
    if d['kind']!='replay' or not d['s'] or len(d['s'][0])<20: continue
    S=[s for s in d['s'] if d['race'] is None or s[0]<=d['race']+0.05]
    i=0;n=len(S)
    while i<n:
        if S[i][18]!=0: i+=1; continue
        j=i
        while j+1<n and S[j+1][18]==0: j+=1
        a,b=i+1,j-1   # interior: start one sample after takeoff, end one before touchdown
        if b-a>=8 and all(S[k][7]>0.5 and S[k][8]<0.5 for k in range(a,b+1)):
            s0=S[a]; vh=math.hypot(s0[4],s0[6])
            if vh*3.6>=200:
                pts=[(S[k][0]-s0[0], math.hypot(S[k][1]-s0[1],S[k][3]-s0[3]), S[k][2]-s0[2]) for k in range(a,b+1)]
                F.append(dict(vh=vh,vy=s0[5],pts=pts,name=d['name'][:20]))
        i=j+1
print('flights >=200 km/h, >=0.8 s clean air, full gas:',len(F),' airtime med',round(q([x['pts'][-1][0] for x in F],.5),2),'p90',round(q([x['pts'][-1][0] for x in F],.9),2))
def pred(x,t,g,ch,cv):
    vh,vy=x['vh'],x['vy']
    s = vh*t if ch==0 else vh*(1-math.exp(-ch*t))/ch
    if cv==0: z=vy*t-g*t*t/2
    else:
        vt=g/cv; z=(vy+vt)*(1-math.exp(-cv*t))/cv - vt*t
    return s,z
for g,ch,cv in [(24,0,0),(25,0,0),(24,.03,0),(25,.03,0),(24,.03,.03),(25,.03,.03),(25.5,.03,.03),(26,.03,.03),(25,.03,.015),(25.5,.03,.015)]:
    es=[];ez=[]
    for x in F:
        t,s,z=x['pts'][-1]; ps,pz=pred(x,t,g,ch,cv)
        es.append((ps-s)/s*100); ez.append(pz-z)
    print(f'g {g:4} ch {ch} cv {cv:5}: dist err % med {q(es,.5):6.2f} p10 {q(es,.1):6.2f} p90 {q(es,.9):6.2f} | height err m med {q(ez,.5):6.2f} p10 {q(ez,.1):6.2f} p90 {q(ez,.9):6.2f} |mean abs| {st.mean(map(abs,ez)):5.2f}')
# per-flight gravity, quadratic fit with linear vertical drag 0.03 removed
gs=[]
for x in F:
    P=x['pts']
    if P[-1][0]<1.2: continue
    # fit z = vy t - g t^2/2 with vy known -> least squares in g, after drag correction cv=0.03 approx
    num=sum((x['vy']*t - z)*t*t/2 for t,s,z in P); den=sum((t*t/2)**2 for t,s,z in P)
    gs.append(num/den)
print('per-flight g (no drag) n',len(gs),'med',round(q(gs,.5),2),'p25',round(q(gs,.25),2),'p75',round(q(gs,.75),2))
def land(x,zend,g,c):
    # step until descending through zend
    t=0;dt=0.002
    while t<20:
        t+=dt; s,z=pred(x,t,g,c,c)
        vz=(pred(x,t+1e-4,g,c,c)[1]-z)/1e-4
        if vz<0 and z<=zend: return s
    return None
print('landing distance error (%), model vs replay, by airtime:')
for lo,hi in [(0.8,1.2),(1.2,1.8),(1.8,2.5),(2.5,9)]:
    L=[x for x in F if lo<=x['pts'][-1][0]<hi and x['pts'][-1][2] < max(p[2] for p in x['pts'])-1]
    out=[]
    for g,c in [(24,0),(25,.03),(25.5,.03)]:
        e=[]
        for x in L:
            t,s,z=x['pts'][-1]; ps=land(x,z,g,c)
            if ps: e.append((ps-s)/s*100)
        out.append(f'g{g} c{c}: med {q(e,.5):5.1f} p10 {q(e,.1):5.1f} p90 {q(e,.9):5.1f}')
    print(f' {lo}-{hi}s n={len(L):3}  ', ' | '.join(out))
# Descent angle near touchdown (last clean-air interval), model vs replay
def vel(x,t,g,c):
    vh,vy=x['vh'],x['vy']
    if c==0: return vh, vy-g*t
    return vh*math.exp(-c*t), (vy+g/c)*math.exp(-c*t)-g/c
# real angle at the last clean-air sample: from the last two positions
for g,c in [(24,0),(25,.03)]:
    err=[];real=[]
    for x in F:
        P=x['pts']
        if len(P)<3: continue
        t1,s1,z1=P[-1]; t0,s0,z0=P[-2]
        ra=math.degrees(math.atan2(-(z1-z0),(s1-s0)))
        if ra<1: continue
        vh,vz=vel(x,(t0+t1)/2,g,c); ma=math.degrees(math.atan2(-vz,vh))
        err.append(ma-ra); real.append(ra)
    print(f'g {g} drag {c}: n {len(err)} real descent angle med {q(real,.5):.1f}; model - real med {q(err,.5):+.2f} p10 {q(err,.1):+.2f} p90 {q(err,.9):+.2f} deg')
