# platform-to-road launch grade refitted with gravity 25 and air drag (decision 189).
# usage: python3 -I p2r.py <dump folder>
import json,glob,math,sys
D=sys.argv[1]
q=lambda L,p: sorted(L)[min(len(L)-1,int(len(L)*p))]
def length(v,grade,g,c):
    # flight from height 0 back to 0, speed v (m/s) along grade; linear drag c on the vector
    vh=v/math.sqrt(1+grade*grade); vy=vh*grade; t=0; dt=0.001
    while True:
        t+=dt
        if c==0: s=vh*t; z=vy*t-g*t*t/2
        else: s=vh*(1-math.exp(-c*t))/c; z=(vy+g/c)*(1-math.exp(-c*t))/c-g/c*t
        if z<=0: return s
def solve(v,L,g,c):
    lo,hi=0.0,0.5
    for _ in range(40):
        m=(lo+hi)/2
        if length(v,m,g,c)<L: lo=m
        else: hi=m
    return m
rows=[]
for f in sorted(glob.glob(D+'/*.json')):
    d=json.load(open(f))
    if d['kind']!='replay' or not d['s'] or len(d['s'][0])<20: continue
    cells={}
    for b in d['blocks']:
        if b['n']=='StadiumPlatformToRoadMain':
            for c in b['c']: cells[tuple(c)]=b
    if not cells: continue
    S=[s for s in d['s'] if d['race'] is None or s[0]<=d['race']+0.05]
    i=1
    while i<len(S):
        if S[i][18]==0 and S[i-1][18]!=0:
            j=i
            while j+1<len(S) and S[j+1][18]==0: j+=1
            a=S[i-1]
            # takeoff cell: the last grounded sample or a bit before it
            hit=any((math.floor(p[1]/32),math.floor(p[2]/8)+dy,math.floor(p[3]/32)) in cells for p in (a,S[max(0,i-2)]) for dy in (0,-1))
            if hit and j-i>=2 and j+1<len(S):
                b=S[j+1]; v=math.sqrt(a[4]**2+a[5]**2+a[6]**2)
                L=math.hypot(b[1]-a[1],b[3]-a[3]); dz=b[2]-a[2]
                if abs(dz)<1.5 and v*3.6>=250:
                    rows.append((v,L,a))
            i=j+1
        i+=1
print('platform-to-road flights >=250 km/h landing within 1.5 m of takeoff height:',len(rows))
for g,c in [(24,0),(25,0.03)]:
    gr=[solve(v,L,g,c) for v,L,a in rows]
    print(f' g {g} drag {c}: launch grade med {q(gr,.5):.4f} quartiles {q(gr,.25):.4f}-{q(gr,.75):.4f}')
print(' examples (kmh, L):',[(round(v*3.6),round(L)) for v,L,a in rows[:8]])
r=[solve(v,L,25,.03)/solve(v,L,24,0) for v,L,a in rows]
print(' per-flight ratio new/old med',round(q(r,.5),4),'quartiles',round(q(r,.25),4),round(q(r,.75),4))
