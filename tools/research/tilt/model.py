# The model's crest flight on a tilt transition against the real passes, out of the bank and into it (issue 78).
# usage: python3 -I model.py <dump folder>
import glob,json,math,sys
from concurrent.futures import ProcessPoolExecutor
sys.path.insert(0,__file__.rsplit('/',1)[0])
from takeoff import ends,q,CENTRE
G,K,RISE,BUMP=25,.03,8-4.55,.5   # gravity, air drag, road end above the middle of the bank (m), bumpHeight
def road(x,L,up):
    u=min(1,max(0,x/L)); z=RISE*(3*u*u-2*u**3); return z if up else RISE-z
def model(v,L,up,far=400):
    # (metres in the air, highest above the road, landing past the block's far end); v m/s, as SpeedSimulation.Fly
    x=0
    while x<L:
        u=x/L; c=RISE*(6-12*u)/L**2*(1 if up else -1); s=RISE*6*u*(1-u)/L*(1 if up else -1)
        if c<0 and v*v*-c>G/math.sqrt(1+s*s):
            vh=v/math.sqrt(1+s*s); top=0; d=0; z0=road(x,L,up)
            while d<far:
                d+=1; t=-math.log(1-K*d/vh)/K; z=z0+(vh*s+G/K)*d/vh-G/K*t
                if z<=road(x+d,L,up): break
                top=max(top,z-road(x+d,L,up))
            if top>BUMP: return d,top,x+d-L
        x+=1
    return 0,0,0
def passes(f):
    d=json.load(open(f)); out=[]
    if d['kind']!='replay' or not d['s'] or len(d['s'][0])<20: return out
    S=[s for s in d['s'] if d['race'] is None or s[0]<=d['race']]
    at={tuple(c):b['n'] for b in d['blocks'] for c in b['c']}
    for b in d['blocks']:
        if 'TiltTransition' not in b['n'] or 'Diag' in b['n'] or 'Curve' in b['n'] or len(E:=ends(b))!=2: continue
        L=32 if 'Transition1' in b['n'] else 64
        def cross(end,s,n):
            (cx,cy,cz),(dx,dz)=end; ax,edge,g=(1,(cx+(dx>0))*32,dx) if dx else (3,(cz+(dz>0))*32,dz); lo=(cz if dx else cx)*32; o=3 if dx else 1
            return (0<s[o]-lo<32 and -1<s[2]-cy*8<9), (s[ax]-edge)*g, (n[ax]-edge)*g
        for up,(inn,outt) in ((1,(E[0],E[1])),(0,(E[1],E[0]))):
            for i in range(1,len(S)-2):
                ok,p,n=cross(inn,S[i],S[i+1])
                if not ok or not p>0>=n: continue
                v=math.dist((0,0,0),S[i][4:7])
                if v<40: break
                j=next((j for j in range(i,min(i+40,len(S)-2)) if (c:=cross(outt,S[j],S[j+1]))[0] and c[1]<=0<c[2]),None)
                if j is None or S[i][18]==0 and S[i-1][18]==0: break   # left the block, or came in flying
                (cx,cy,cz),(dx,dz)=outt; ty=E[1][0][1]
                k=[k for k in range(i,min(len(S)-1,j+3)) if S[k][18]==0]
                air=top=to=0
                if k:
                    a=k[0]; e=a
                    while e<len(S)-1 and S[e][18]==0: e+=1
                    air=math.dist(S[a-1][1:4],S[e][1:4]); c=cross(outt,S[e],S[e]); to=c[1]
                    top=max([S[m][2]-CENTRE-ty*8 for m in range(a,e)]) if up else 0
                nx=at.get((cx+dx,cy,cz+dz),'')
                out.append((up,L,v*3.6,air,top,to,min(s[7] for s in S[i:j+1])>.5 and max(s[8] for s in S[i:j+1])<.5,b['n'][25:],f[-9:-5],nx[7:]))
                break
    return out
if __name__=='__main__':
    with ProcessPoolExecutor() as p: R=[r for l in p.map(passes,sorted(glob.glob(sys.argv[1]+'/*.json')),chunksize=8) for r in l if r[6]]
    print(len(R),'full-throttle passes that came in on the ground')
    for up in (1,0):
        for L in (64,32):
            for lo,hi in ((144,200),(200,250),(250,300),(300,350),(350,400),(400,450),(450,700)):
                A=[r for r in R if r[0]==up and r[1]==L and lo<=r[2]<hi]
                if not A: continue
                m=[model(r[2]/3.6,L,up) for r in A]
                g=lambda X,p: f'{q(X,p):5.1f}'
                print('out of bank' if up else 'into bank  ',L,f'{lo}-{hi} n {len(A):3} off the ground {sum(r[3]>0 for r in A):3} | metres in air med {g([r[3] for r in A],.5)} p90 {g([r[3] for r in A],.9)} model {g([x[0] for x in m],.5)}',
                  f"| past the block med {g([r[5] for r in A],.5)} p90 {g([r[5] for r in A],.9)} model {g([x[2] for x in m],.5)} | top med {g([r[4] for r in A],.5)} p90 {g([r[4] for r in A],.9)} model {g([x[1] for x in m],.5)}")
