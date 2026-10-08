import json,glob,math,sys,re
sys.path.insert(0,sys.argv[2]); from landings import rot,landings
D=sys.argv[1]
def feat(n):
    if n is None or any(k in n for k in ('Border','Pillar','Fabric','Hole','Stretch')): return None
    if re.search(r'Loop|PlatformWall\d|PlatformWallPub|GTCurve\dWall',n): return 'stunt'
    if re.search(r'GTCurve|Corner|YShapedCurve|Transition2Curve',n): return 'curve'
    if 'Diag' in n: return 'diag'
def kind(n):
    if n is None: return 'none'
    if 'Tilt' in n and 'Transition' in n: return 'tt'
    if 'Tilt' in n: return 'tilt'
    if re.search('GTCurve|Corner|Curve',n): return 'curve'
    if 'Diag' in n: return 'diag'
    if re.search('Loop|Wall',n): return 'stunt'
    return 'road'
SPIN={'road':0.11,'curve':0.15,'diag':0.19,'tt':0.33,'tilt':0.86,'stunt':0.11,'none':0.11}
rows=[]
for f in sorted(glob.glob(D+'/*.json')):
    d=json.load(open(f))
    if d['kind']!='replay' or not d['s'] or len(d['s'][0])<20: continue
    cells={}
    for b in d['blocks']:
        for c in b['c']: cells[tuple(c)]=b['n']
    def blk(s):
        c=(math.floor(s[1]/32),math.floor(s[2]/8),math.floor(s[3]/32))
        for dy in (0,-1):
            if (c[0],c[1]+dy,c[2]) in cells: return cells[(c[0],c[1]+dy,c[2])]
    S=[s for s in d['s'] if d['race'] is None or s[0]<=d['race']+0.05]
    for a,k in landings(S):
        t0=a-1; s=S[k]
        v=math.sqrt(sum(c*c for c in s[4:7]))
        if v*3.6<200 or any(feat(blk(S[t])) for t in range(a,k+1)): continue
        u=rot(s[10:14],(0,1,0)); fw=rot(s[10:14],(0,0,1)); vv=s[4:7]
        if u[1]<0.7: continue
        into=max(0,-(vv[0]*u[0]+vv[1]*u[1]+vv[2]*u[2]))
        slip=abs(math.degrees(math.atan2(fw[0]*vv[2]-fw[2]*vv[0], fw[0]*vv[0]+fw[2]*vv[2])))
        air=s[0]-S[t0][0]
        tk=kind(blk(S[t0])); tk2=kind(blk(S[a]))
        spin=max(SPIN[tk],SPIN[tk2]) if 'tilt' in (tk,tk2) or 'tt' in (tk,tk2) else SPIN[tk]
        dist=0;hit=None
        for t in range(k+1,min(len(S),k+30)):
            dist+=math.hypot(S[t][1]-S[t-1][1],S[t][3]-S[t-1][3])
            hit=feat(blk(S[t]))
            if hit: break
        if not hit: continue
        # outcome: speed lost from touchdown to 1 s after reaching the feature, vs the feature
        # outcome: speed 1 s after reaching the feature over speed at touchdown, and wheels sliding there
        e=min(len(S)-1,t+10)
        keep=math.sqrt(sum(c*c for c in S[e][4:7]))/v
        slide=sum(1 for x in range(t,e+1) if S[x][19])/(e-t+1)
        rows.append(dict(keep=keep,slide=slide,gap=dist,slip=slip,into=into,pred_slip=math.degrees(spin*air),air=air,hit=hit,name=d['name'][:22],t=s[0]))
print(len(rows),'real landings followed by a curve/diag/stunt within 3 s')
q=lambda L,p: sorted(L)[min(len(L)-1,int(len(L)*p))]
for lab,room in [('actual: 8+7*slip+2*into',lambda r:8+7*r['slip']+2*r['into']),('actual: 8+7*slip',lambda r:8+7*r['slip']),
                 ('model p75 spin: 8+7*pred',lambda r:8+7*r['pred_slip']),('model p75 spin, half: 8+3.5*pred',lambda r:8+3.5*r['pred_slip'])]:
    bad=[r for r in rows if r['gap']<room(r)]
    print(f'{lab:36} real layouts inside the room: {len(bad)}/{len(rows)} = {len(bad)/len(rows):.0%}')
print('gap med',round(q([r['gap'] for r in rows],.5)),'actual slip med',round(q([r['slip'] for r in rows],.5),1),'p75',round(q([r['slip'] for r in rows],.75),1),'airtime med',round(q([r['air'] for r in rows],.5),2))

for h in ('curve','diag','stunt'):
    for lab,f in [('unsettled (gap < 8+7*slip+2*into)',lambda r:r['gap']<8+7*r['slip']+2*r['into']),('settled',lambda r:r['gap']>=8+7*r['slip']+2*r['into'])]:
        L=[r for r in rows if r['hit']==h and f(r)]
        if L: print(f"{h:6} {lab:36} n={len(L):3} speed kept 1 s into it med {q([r['keep'] for r in L],.5):.2f} p25 {q([r['keep'] for r in L],.25):.2f} | sliding share med {q([r['slide'] for r in L],.5):.2f}")
