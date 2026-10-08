import json,glob,math,sys
sys.path.insert(0,sys.argv[2]); from landings import rot,landings
pairs=[]
for f in sorted(glob.glob(sys.argv[1]+'/*.json')):
    d=json.load(open(f))
    if d['kind']!='replay' or not d['s'] or len(d['s'][0])<20: continue
    S=[s for s in d['s'] if d['race'] is None or s[0]<=d['race']+0.05]
    for a,k in landings(S):
        s=S[k]; v=math.sqrt(sum(c*c for c in s[4:7]))
        if v*3.6<200 or k+4>=len(S) or S[k+3][18]!=15: continue
        u=rot(s[10:14],(0,1,0))
        if u[1]<0.7: continue
        into=-(s[4]*u[0]+s[5]*u[1]+s[6]*u[2])
        # path angle just before touchdown vs road grade 0.3 s later (car on 4 wheels)
        p=S[k-1]; ph=math.hypot(p[4],p[6]); path=math.atan2(p[5],ph)
        r=S[k+3]; road=math.atan2(r[5],math.hypot(r[4],r[6]))
        pred=v*math.sin(road-path)
        pairs.append((pred,into))
q=lambda L,p: sorted(L)[min(len(L)-1,int(len(L)*p))]
print(len(pairs))
for lo,hi in [(-99,0),(0,5),(5,10),(10,20),(20,99)]:
    L=[b for a,b in pairs if lo<=a<hi]
    if L: print(f'path-vs-road impact {lo}-{hi} m/s: n={len(L)} real hit along the car med {q(L,.5):.1f} p75 {q(L,.75):.1f}')
