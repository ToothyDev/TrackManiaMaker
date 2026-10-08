import json,glob,math,sys,re,collections
sys.path.insert(0,sys.argv[2]); from landings import rot,landings
D=sys.argv[1]
def kind(n):
    if n is None: return None
    if 'Tilt' in n: return 'tilt'
    if re.search('GTCurve|Corner|Curve|Diag|Loop|Wall|Turn|Dirt|Hill|Bump|Border|Pillar',n): return 'other'
    if re.search('Slope|Ramp',n): return 'slope'
    return 'flat'
def cellof(s): return (math.floor(s[1]/32),math.floor(s[2]/8),math.floor(s[3]/32))
rows=[]
for f in sorted(glob.glob(D+'/*.json')):
    d=json.load(open(f))
    if d['kind']!='replay' or not d['s'] or len(d['s'][0])<20: continue
    cells={}
    for b in d['blocks']:
        for c in b['c']: cells[tuple(c)]=b['n']
    def blk(s):
        c=cellof(s); return cells.get(c) or cells.get((c[0],c[1]-1,c[2]))
    S=[s for s in d['s'] if d['race'] is None or s[0]<=d['race']+0.05]
    for a,k in landings(S):
        t0=a-1; s=S[k]
        v=math.sqrt(sum(c*c for c in s[4:7]))
        if v*3.6<200 or k+31>=len(S): continue
        # only plain road (flat/slope) for 1.5 s after touchdown, and no driver brake
        after=[kind(blk(S[t])) for t in range(k,k+30)]
        if any(x not in ('flat','slope') for x in after): continue
        u=rot(s[10:14],(0,1,0)); fw=rot(s[10:14],(0,0,1)); vv=s[4:7]
        into=-(vv[0]*u[0]+vv[1]*u[1]+vv[2]*u[2])
        slip=abs(math.degrees(math.atan2(fw[0]*vv[2]-fw[2]*vv[0], fw[0]*vv[0]+fw[2]*vv[2])))
        # settled: 2 samples with 4 wheels down, none sliding, spin < 1 rad/s and slip < 2 deg
        def ok(t):
            q=S[t]; f2=rot(q[10:14],(0,0,1)); v2=q[4:7]
            sl=abs(math.degrees(math.atan2(f2[0]*v2[2]-f2[2]*v2[0], f2[0]*v2[0]+f2[2]*v2[2])))
            return q[18]==15 and q[19]==0 and math.sqrt(q[14]**2+q[15]**2+q[16]**2)<1 and sl<3
        m=k
        while m<k+29 and not (ok(m) and ok(m+1)): m+=1
        dist=sum(math.hypot(S[t][1]-S[t-1][1],S[t][3]-S[t-1][3]) for t in range(k+1,m+1))
        tk=kind(blk(S[t0])) or 'air'
        rows.append(dict(air=s[0]-S[t0][0],into=into,slip=slip,dist=dist,secs=S[m][0]-s[0],kmh=v*3.6,tk=tk,lost=(v-math.sqrt(sum(c*c for c in S[m][4:7])))*3.6))
print(len(rows),'landings on plain road (plain for 1.5 s after)')
q=lambda L,p: sorted(L)[min(len(L)-1,int(len(L)*p))]
def show(lab,L):
    if len(L)>=5: print(f'{lab:22} n={len(L):4} settle s med {q([r["secs"] for r in L],.5):.2f} p90 {q([r["secs"] for r in L],.9):.2f} | m med {q([r["dist"] for r in L],.5):4.0f} p90 {q([r["dist"] for r in L],.9):4.0f} | lost med {q([r["lost"] for r in L],.5):3.0f}')
for lo,hi in [(0,1),(1,2),(2,4),(4,8),(8,15),(15,30),(30,99)]: show(f'slip {lo}-{hi} deg',[r for r in rows if lo<=r['slip']<hi])
for lo,hi in [(-99,3),(3,8),(8,15),(15,30),(30,99)]: show(f'into floor {lo}-{hi} m/s',[r for r in rows if lo<=r['into']<hi])
for lo,hi in [(0.3,0.5),(0.5,0.8),(0.8,1.2),(1.2,2),(2,9)]: show(f'airtime {lo}-{hi} s',[r for r in rows if lo<=r['air']<hi])
for t in ('flat','slope','tilt','other','air'): show('takeoff '+t,[r for r in rows if r['tk']==t])
json.dump(rows,open(sys.argv[2]+'/settle_rows.json','w'))
