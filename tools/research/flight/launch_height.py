# How far real flights off a platform-to-road (and platform/road ramp lips) stray from the model's height (decision 212).
# usage: python3 -I launch_height.py <dump folder> [more dump folders]
import json,glob,math,sys
q=lambda L,p: sorted(L)[min(len(L)-1,int(len(L)*p))]
G,K,CENTRE=25,.03,1.36   # gravity, air drag, the car's centre above the road
def height(v,grade,s):
    vh=v/math.sqrt(1+grade*grade); t=-math.log(1-K*s/vh)/K
    return (vh*grade+G/K)*s/vh-G/K*t
# block: (height of the model's takeoff above the cell floor, grade); lips from data/physics/Stadium.json
KINDS={'StadiumPlatformToRoadMain':(8,.06),'StadiumRamp':(7.48,.447),'StadiumRampLow':(3.73,.226),'StadiumCircuitRampBig':(8.97,.091)}
rows={k:[] for k in KINDS}
for f in sorted(x for D in sys.argv[1:] for x in glob.glob(D+'/*.json')):
    d=json.load(open(f))
    if d['kind']!='replay' or not d['s'] or len(d['s'][0])<20: continue
    cells={(c[0],c[2]):(b['n'],min(u[1] for u in b['c'])*8,b['d']) for b in d['blocks'] if b['n'] in KINDS for c in b['c']}
    if not cells: continue
    S=[s for s in d['s'] if d['race'] is None or s[0]<=d['race']]
    for i in range(1,len(S)-1):
        c=(int(S[i][1]//32),int(S[i][3]//32)); n=(int(S[i+1][1]//32),int(S[i+1][3]//32))
        if c not in cells or n==c or n in cells or S[i+1][18]!=0: continue
        if abs(n[0]-c[0])+abs(n[1]-c[1])!=1: continue
        name,floor,_=cells[c]; h0,grade=KINDS[name]
        if not -1.5<S[i][2]-CENTRE-floor-h0+(0 if name=='StadiumPlatformToRoadMain' else 2)<4: continue
        ax=1 if n[0]!=c[0] else 3; edge=max(c[0],n[0])*32 if ax==1 else max(c[1],n[1])*32
        a,b=S[i],S[i+1]; w=(edge-a[ax])/((b[ax]-a[ax]) or 1); sg=1 if b[ax]>a[ax] else -1
        v=math.dist((0,0,0),a[4:7])
        if v*3.6<250 or abs(a[2]+(b[2]-a[2])*w-CENTRE-floor-h0)>2.5: continue
        fl=[]
        for s in S[i+1:]:
            if s[18]!=0 or s[7]<.5 or s[8]>.5: break
            x=math.hypot(s[1]-(edge if ax==1 else a[1]+(b[1]-a[1])*w), s[3]-(edge if ax==3 else a[3]+(b[3]-a[3])*w))
            if K*x/v>=.9: break
            fl.append((x, s[2]-CENTRE-floor-h0-height(v,grade,x), v*3.6))
        if len(fl)>=3: rows[name].append(fl)
for name,L in rows.items():
    print(name,len(L),'flights')
    for lo,hi in ((0,32),(32,64),(64,96),(96,128),(128,160),(160,192),(192,256)):
        E=[st[len(st)//2] for f in L if (st:=sorted(e for x,e,_ in f if lo<=x<hi))]
        if len(E)>=4: print(f'  {lo:3}-{hi:3} m: {len(E):3} flights, real minus model height (m): p10 {q(E,.1):5.1f} med {q(E,.5):5.1f} p90 {q(E,.9):5.1f}')
