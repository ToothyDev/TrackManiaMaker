# How steeply cars meet the road after a flight that is NOT over a gap (crests, launches), and what it costs (issue 42).
# angle: the path at touchdown against the road's plane (the car's floor once 4 wheels are down, within 0.5 s).
import json,glob,math,sys,re,collections
from multiprocessing import Pool
sys.path.insert(0,sys.argv[2]); from landings import rot,landings
KMH=float(sys.argv[3]) if len(sys.argv)>3 else 100
G=25
def norm(v): return math.sqrt(sum(c*c for c in v))
def slipof(q):
    f=rot(q[10:14],(0,0,1)); v=q[4:7]
    return abs(math.degrees(math.atan2(f[0]*v[2]-f[2]*v[0],f[0]*v[0]+f[2]*v[2])))
def one(path):
    d=json.load(open(path)); rows=[]
    if d['kind']!='replay' or not d['s'] or len(d['s'][0])<20: return rows
    col=collections.defaultdict(list); cells={}
    for b in d['blocks']:
        for x,y,z in b['c']: col[x,z].append(y); cells[x,y,z]=b['n']
    S=[s for s in d['s'] if d['race'] is None or s[0]<=d['race']+0.05]
    def cell(s): return math.floor(s[1]/32),math.floor(s[2]/8),math.floor(s[3]/32)
    def blk(s):
        c=cell(s); return cells.get(c) or cells.get((c[0],c[1]-1,c[2])) or '-'
    for a,k in landings(S):
        if a<1 or k+11>=len(S): continue
        e=S[k-1]; dt=S[k][0]-e[0]
        v=(e[4],e[5]-G*dt/2,e[6]); sp=norm(v)
        if sp*3.6<KMH: continue
        t4=next((t for t in range(k,k+6) if S[t][18]==15),None)
        ref=S[t4] if t4 is not None else S[k]
        u=rot(ref[10:14],(0,1,0))
        if u[1]<0.6: continue                       # walls, pipes, on its roof
        into=-sum(x*y for x,y in zip(v,u)); ang=math.degrees(math.asin(max(-1,min(1,into/sp))))
        gap=any(not any(y<=cell(S[t])[1] for y in col.get((cell(S[t])[0],cell(S[t])[2]),[])) for t in range(a,k))
        jump=any(norm([S[t+1][i]-S[t][i] for i in (1,2,3)])>60 or (norm(S[t+1][4:7])<1 and norm(S[t][4:7])>15) for t in range(k-1,k+10))
        after=[blk(S[t]) for t in range(k,k+11)]
        vh=math.hypot(v[0],v[2]) or 1; up=math.degrees(math.atan2(-(u[0]*v[0]+u[2]*v[2])/vh,u[1]))   # the road's slope the way the car goes, + = uphill
        out=max(sum(x*y for x,y in zip(S[t][4:7],u)) for t in range(k+1,k+6))                         # fastest away from that road within .5 s
        a2=next((t for t in range(k+1,min(k+16,len(S)-3)) if S[t][18]==S[t+1][18]==S[t+2][18]==0),None)  # thrown again within 1.5 s
        b2=a2 and next((t for t in range(a2,len(S)) if S[t][18]),len(S)-1)
        hop=math.hypot(S[b2][1]-S[a2][1],S[b2][3]-S[a2][3]) if a2 else 0
        rise=max(S[t][2] for t in range(a2,b2+1))-S[a2][2] if a2 else 0
        plain=not any(re.search('Curve|Corner|Loop|Wall|Turn|Diag|Pipe|Tilt|Turbo|Boost',n) for n in after)
        rows.append(dict(into=into,up=up,out=out,hop=hop,rise=rise,f=path.split('/')[-1],name=d['name'][:24],t=S[k][0],kmh=sp*3.6,ang=ang,gap=gap,plain=plain,respawn=jump,no4=t4 is None,
            brake=any(S[t][8]>0 for t in range(k,k+6)),slip=slipof(S[k]),
            k05=norm(S[k+5][4:7])/sp,k1=norm(S[k+10][4:7])/sp,cos=math.cos(math.radians(ang)),
            slip05=slipof(S[k+5]),air=sum(S[t][18]==0 for t in range(k+1,k+11)),spin=max(norm(S[t][14:17]) for t in range(k+1,k+11)),
            slide=sum(S[t][19]>0 for t in range(k,k+11)),off=S[a-1] and blk(S[a-1]),on=after[0]))
    return rows
q=lambda L,p: sorted(L)[min(len(L)-1,int(len(L)*p))]
BINS=[(-90,5),(5,10),(10,15),(15,20),(20,25),(25,30),(30,40),(40,90)]
def table(lab,R):
    print(f'{lab}: n={len(R)}'); 
    for lo,hi in BINS:
        L=[r for r in R if lo<=r['ang']<hi]
        if not L: continue
        g=lambda f: 100*sum(map(f,L))/len(L)
        print(f"  {lo:3}-{hi:2} n={len(L):4} kmh {q([r['kmh'] for r in L],.5):3.0f} | kept.5s med {q([r['k05'] for r in L],.5):.2f} p25 {q([r['k05'] for r in L],.25):.2f} cos {q([r['cos'] for r in L],.5):.2f} | kept1s {q([r['k1'] for r in L],.5):.2f}"
          f" | <.9cos {g(lambda r:r['k05']<.9*r['cos']):3.0f}% <.75cos {g(lambda r:r['k05']<.75*r['cos']):3.0f}% | bounce.2s+ {g(lambda r:r['air']>=2):3.0f}% slip>10 {g(lambda r:r['slip05']>10):3.0f}% spin>3 {g(lambda r:r['spin']>3):3.0f}% reset {g(lambda r:r['respawn']):3.0f}%")
if __name__=="__main__":
    with Pool(4) as p: R=[r for x in p.map(one,sorted(glob.glob(sys.argv[1]+'/*.json')),8) for r in x]
    C=[r for r in R if not r['gap']]
    print(f"{len(R)} landings >= {KMH:.0f} km/h, {len(C)} not over a gap; never 4 wheels down in .5 s: {sum(r['no4'] for r in C)}; angle p50/p75/p90/p95/p99",*[f"{q([r['ang'] for r in C],p):.1f}" for p in (.5,.75,.9,.95,.99)])
    table('not over a gap',C)
    P=[r for r in C if r['plain'] and not r['brake'] and r['slip']<8]
    table('  plain road after, no brake, straight (<8 deg slip)',P)
    for lo,hi in ((100,200),(200,300),(300,1000)): table(f'  same, {lo}-{hi} km/h',[r for r in P if lo<=r['kmh']<hi])
    print('runs with a landing over 20/25/30:',*[len({r['f'] for r in C if r['ang']>a}) for a in (20,25,30)],'maps',*[len({r['name'] for r in C if r['ang']>a}) for a in (20,25,30)])
    print('steepest by takeoff:',collections.Counter(r['off'] for r in C if r['ang']>20).most_common(8))
    # Decision 124's method: the angle of clean landings (>= 90 % of the speed kept half a second later, no respawn).
    for lab,L in (('clean',[r for r in C if r['k05']>=.9 and not r['respawn']]),('rough',[r for r in C if r['k05']<.9 or r['respawn']])):
        for lo,hi in ((100,1000),(100,250),(250,1000)):
            a=[r['ang'] for r in L if lo<=r['kmh']<hi]; print(lab,f'{lo}-{hi} km/h n={len(a)} p50/p75/p90/p95/p99',*[f'{q(a,p):.1f}' for p in (.5,.75,.9,.95,.99)])
