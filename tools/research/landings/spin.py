import json,glob,math,sys
sys.path.insert(0,sys.argv[2]); from landings import rot,landings
D=sys.argv[1]
rows=[]
for f in sorted(glob.glob(D+'/*.json')):
    d=json.load(open(f))
    if d['kind']!='replay' or not d['s'] or len(d['s'][0])<20: continue
    S=[s for s in d['s'] if d['race'] is None or s[0]<=d['race']+0.05]
    for a,k in landings(S):
        t0=a-1
        if t0<3 or math.sqrt(sum(c*c for c in S[k][4:7]))*3.6<200: continue
        yaw_air=sum(S[t][15] for t in range(a,k))/(k-a)
        yaw_g=S[t0][15]   # car's yaw rate on the ground, last sample before takeoff
        # path turning rate before takeoff (heading change of velocity, rad/s)
        h=lambda s: math.atan2(s[4],s[6])
        dh=((h(S[t0])-h(S[t0-1])+math.pi)%(2*math.pi)-math.pi)/(S[t0][0]-S[t0-1][0])
        rows.append((yaw_g,dh,yaw_air,S[t0][9]))
import statistics as st
def corr(x,y):
    mx,my=st.mean(x),st.mean(y); sx=math.sqrt(sum((a-mx)**2 for a in x)); sy=math.sqrt(sum((b-my)**2 for b in y))
    return sum((a-mx)*(b-my) for a,b in zip(x,y))/(sx*sy)
print(len(rows))
print('corr(ground yaw rate, air yaw rate)',round(corr([r[0] for r in rows],[r[2] for r in rows]),2))
print('corr(path turn rate, air yaw rate)',round(corr([r[1] for r in rows],[r[2] for r in rows]),2))
# slope of air yaw vs path turn rate
x=[r[1] for r in rows]; y=[r[2] for r in rows]
b=sum(a*c for a,c in zip(x,y))/sum(a*a for a in x); print('air yaw ≈',round(b,2),'× path turn rate')
res=[abs(c-b*a) for a,c in zip(x,y)]; print('residual med',round(st.median(res),3),'p90',round(sorted(res)[int(.9*len(res))],3))
