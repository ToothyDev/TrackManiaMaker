import json,glob,math,sys,statistics as st
D=sys.argv[1]
def rot(q,v):
    x,y,z,w=q; vx,vy,vz=v
    cx,cy,cz=y*vz-z*vy, z*vx-x*vz, x*vy-y*vx
    dx,dy,dz=y*cz-z*cy, z*cx-x*cz, x*cy-y*cx
    return (vx+2*(w*cx+dx), vy+2*(w*cy+dy), vz+2*(w*cz+dz))
def landings(S):
    out=[];i=0;n=len(S)
    while i<n:
        if len(S[i])>18 and S[i][18]==0:
            j=i
            while j+1<n and S[j+1][18]==0: j+=1
            if j-i+1>=3 and j+1<n: out.append((i,j+1))  # 0.3 s+ with no wheel down; touchdown sample j+1
            i=j+1
        else: i+=1
    return out
def info(S,i0,k):
    s=S[k]; q=s[10:14]; v=(s[4],s[5],s[6]); sp=math.sqrt(sum(c*c for c in v))
    f=rot(q,(0,0,1)); u=rot(q,(0,1,0))
    vh=math.hypot(v[0],v[2]); fh=math.hypot(f[0],f[2])
    slip=abs(math.degrees(math.atan2(f[0]*v[2]-f[2]*v[0], f[0]*v[0]+f[2]*v[2]))) if vh>1 and fh>0.1 else 0
    into=-(v[0]*u[0]+v[1]*u[1]+v[2]*u[2])  # speed into the car's floor (m/s)
    spin=math.sqrt(s[14]**2+s[15]**2+s[16]**2)
    # settle: 2 samples in a row with 4 wheels down, none sliding, slip < 3 deg
    m=k; settled=None
    while m+1<len(S) and m<k+40:
        ok=lambda t: S[t][18]==15 and S[t][19]==0
        if ok(m) and ok(m+1): settled=m; break
        m+=1
    dist=sum(math.hypot(S[t][1]-S[t-1][1],S[t][3]-S[t-1][3]) for t in range(k+1,(settled or m)+1))
    v2=math.sqrt(sum(c*c for c in S[settled or m][4:7]))
    return dict(kmh=sp*3.6,slip=slip,into=into,spin=spin,air=S[k][0]-S[i0][0],settle=(S[settled][0]-s[0]) if settled else None,dist=dist,lost=(sp-v2)*3.6)
if __name__=="__main__":
    rows=[]
    for f in sorted(glob.glob(D+'/*.json')):
        d=json.load(open(f))
        if d['kind']!='replay' or not d['s'] or len(d['s'][0])<20: continue
        S=[s for s in d['s'] if d['race'] is None or s[0]<=d['race']+0.05]
        for a,k in landings(S):
            r=info(S,a,k)
            if r['kmh']<200: continue
            r['f']=f.split('/')[-1]; r['name']=d['name'][:24]; r['t']=S[k][0]; rows.append(r)
    print(len(rows),'landings >=200 km/h after 0.3 s+ with no wheel down;',sum(r['settle'] is None for r in rows),'not settled within 4 s')
    R=[r for r in rows if r['settle'] is not None]
    q=lambda L,p: sorted(L)[min(len(L)-1,int(len(L)*p))]
    for key in ('slip','into','spin','settle','dist','lost'):
        L=[r[key] for r in R]; print(f'{key:6} p10 {q(L,.1):7.2f} med {q(L,.5):7.2f} p90 {q(L,.9):7.2f} p99 {q(L,.99):7.2f}')
    print('settle distance (m) by slip at touchdown:')
    for lo,hi in [(0,2),(2,5),(5,10),(10,20),(20,180)]:
        L=[r for r in R if lo<=r['slip']<hi]
        if L: print(f'  slip {lo:3}-{hi:3} deg n={len(L):4} settle med {q([r["settle"] for r in L],.5):.2f}s p90 {q([r["settle"] for r in L],.9):.2f}s  dist med {q([r["dist"] for r in L],.5):5.0f} p90 {q([r["dist"] for r in L],.9):5.0f}  lost med {q([r["lost"] for r in L],.5):4.0f}')
    print('by speed into the floor (m/s):')
    for lo,hi in [(-99,2),(2,5),(5,10),(10,20),(20,99)]:
        L=[r for r in R if lo<=r['into']<hi]
        if L: print(f'  into {lo:3}-{hi:3} n={len(L):4} settle med {q([r["settle"] for r in L],.5):.2f}s p90 {q([r["settle"] for r in L],.9):.2f}s  dist med {q([r["dist"] for r in L],.5):5.0f} p90 {q([r["dist"] for r in L],.9):5.0f}  lost med {q([r["lost"] for r in L],.5):4.0f}')
    for r in rows:
        if r['f'].startswith('new'): print({k:(round(v,2) if isinstance(v,float) else v) for k,v in r.items()})
