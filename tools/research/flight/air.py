# Air drag and gravity in flights (decision 189): per-sample horizontal deceleration and vertical acceleration in the air.
# usage: python3 -I air.py <dump folder>   (JSON from tools/research/dump)
import json,glob,math,sys,statistics as st
D=sys.argv[1]
q=lambda L,p: sorted(L)[min(len(L)-1,int(len(L)*p))]
rows=[]; nfl=0; dts=[]
for f in sorted(glob.glob(D+'/*.json')):
    d=json.load(open(f))
    if d['kind']!='replay' or not d['s'] or len(d['s'][0])<20: continue
    S=[s for s in d['s'] if d['race'] is None or s[0]<=d['race']+0.05]
    i=0;n=len(S)
    while i<n:
        if S[i][18]!=0: i+=1; continue
        j=i
        while j+1<n and S[j+1][18]==0: j+=1
        if j-i+1>=5:
            nfl+=1
            for k in range(i+1,j-1):  # interior pairs only
                a,b=S[k],S[k+1]; dt=b[0]-a[0]
                if dt<=0: continue
                dts.append(dt)
                vh0=math.hypot(a[4],a[6]); vh1=math.hypot(b[4],b[6])
                if vh0<20: continue
                # horizontal decel along the direction of travel
                ux,uz=a[4]/vh0,a[6]/vh0
                ah=((b[4]-a[4])*ux+(b[6]-a[6])*uz)/dt
                turn=abs((b[4]-a[4])*uz-(b[6]-a[6])*ux)/dt
                ay=(b[5]-a[5])/dt
                vm=(vh0+vh1)/2; vym=(a[5]+b[5])/2
                sp=math.sqrt(vm*vm+vym*vym)
                # position-derived check
                px=math.hypot(b[1]-a[1],b[3]-a[3])/dt
                rows.append(dict(vh=vm,vy=vym,sp=sp,ah=ah,ay=ay,turn=turn,gas=a[7],brake=a[8],px=px,f=f))
        i=j+1
print('flights',nfl,'pairs',len(rows),'dt med',q(dts,.5))
print('pos-vs-vel speed ratio med',q([r['px']/r['vh'] for r in rows],.5))
R=[r for r in rows if r['gas']>0.5 and r['brake']<0.5 and r['turn']<3]
print('full gas, no brake, straight:',len(R))
for lo in range(100,800,50):
    L=[r for r in R if lo<=r['vh']*3.6<lo+50]
    if len(L)<20: continue
    ah=q([-r['ah'] for r in L],.5); vm=st.median([r['vh'] for r in L])
    print(f'{lo:3}-{lo+50:3} km/h n={len(L):5} decel med {ah:5.2f} (p25 {q([-r["ah"] for r in L],.25):5.2f} p75 {q([-r["ah"] for r in L],.75):5.2f})  k=decel/v^2 {ah/vm/vm*1e4:5.2f}e-4  ay med {q([r["ay"] for r in L],.5):6.2f}')
print('linear coefficient decel/vh per speed band:', [round(q([-r['ah']/r['vh'] for r in R if lo<=r['vh']*3.6<lo+100],.5),4) for lo in range(100,800,100)])
print('vertical: ay by vy band (vy m/s, + = up)')
for lo in range(-40,40,5):
    L=[r for r in R if lo<=r['vy']<lo+5]
    if len(L)<30: continue
    print(f' vy {lo:4}..{lo+5:4} n={len(L):5} ay med {q([r["ay"] for r in L],.5):6.2f} p25 {q([r["ay"] for r in L],.25):6.2f} p75 {q([r["ay"] for r in L],.75):6.2f}')
# least squares ay = -g - c*vy on central 80 %
import statistics
L=[r for r in R if abs(r['ay']+25)<8]
mx=st.mean(r['vy'] for r in L); my=st.mean(r['ay'] for r in L)
c=sum((r['vy']-mx)*(r['ay']-my) for r in L)/sum((r['vy']-mx)**2 for r in L)
print('fit ay = a + b*vy (|ay+25|<8):', round(my-c*mx,3), round(c,4), 'n',len(L))
