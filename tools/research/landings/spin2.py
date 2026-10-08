import json,glob,math,sys,re,collections
sys.path.insert(0,sys.argv[2]); from landings import rot,landings
D=sys.argv[1]
def kind(n):
    if n is None: return 'none'
    if 'Tilt' in n and 'Transition' in n: return 'tilt-transition'
    if 'Tilt' in n: return 'tilt'
    if re.search('GTCurve|Corner|Curve',n): return 'curve'
    if 'Diag' in n: return 'diag'
    if re.search('Loop|Wall',n): return 'stunt'
    if re.search('Slope|Ramp|Bump|Hill',n): return 'slope'
    return 'flat'
by=collections.defaultdict(list)
for f in sorted(glob.glob(D+'/*.json')):
    d=json.load(open(f))
    if d['kind']!='replay' or not d['s'] or len(d['s'][0])<20: continue
    cells={}
    for b in d['blocks']:
        for c in b['c']: cells[tuple(c)]=b['n']
    def blk(s):
        c=(math.floor(s[1]/32),math.floor(s[2]/8),math.floor(s[3]/32))
        for dy in (0,-1,-2): 
            if (c[0],c[1]+dy,c[2]) in cells: return cells[(c[0],c[1]+dy,c[2])]
    S=[s for s in d['s'] if d['race'] is None or s[0]<=d['race']+0.05]
    for a,k in landings(S):
        t0=a-1
        if t0<1 or math.sqrt(sum(c*c for c in S[k][4:7]))*3.6<200: continue
        yaw=abs(sum(S[t][15] for t in range(a,k))/(k-a))
        k0=kind(blk(S[t0])); k1=kind(blk(S[a]))  # under the car at takeoff, and just after
        key=k0 if k0==k1 else (k1 if k1 in ('tilt-transition','tilt','curve') else k0)
        by[key].append((yaw,S[k][0]-S[t0][0],d['name'][:20],S[t0][0]))
q=lambda L,p: sorted(L)[min(len(L)-1,int(len(L)*p))]
for kd,L in sorted(by.items(),key=lambda x:-len(x[1])):
    Y=[x[0] for x in L]; print(f'{kd:16} n={len(L):4} yaw rate med {q(Y,.5):.2f} p75 {q(Y,.75):.2f} p90 {q(Y,.9):.2f}')
print([x for x in by['tilt-transition'] if 'Random' in x[2]], [ (k,[x for x in L if 'Random' in x[2]]) for k,L in by.items() if any('Random' in x[2] for x in L)])
