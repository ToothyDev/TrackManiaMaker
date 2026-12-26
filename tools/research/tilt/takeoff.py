# Takeoffs leaving tilt transitions through their flat road end (issue 78): one row per pass, medians by block and speed.
# usage: python3 -I takeoff.py <dump folder> [rows.json]
import json,glob,math,sys
from concurrent.futures import ProcessPoolExecutor
CENTRE=1.36   # the car's centre above the road
SIDE=[(0,1),(-1,0),(0,-1),(1,0)]   # world sides N, E, S, W
q=lambda L,p: sorted(L)[min(len(L)-1,int(len(L)*p))]
def ends(b):
    # the block's road ends: (cell, outward side), lowest cell first
    return sorted(((tuple(c),SIDE[i]) for c,k in zip(b['c'],b['k']) if k for i,x in enumerate(k.split(',')) if x),key=lambda e:e[0][1])
def rows(f):
    d=json.load(open(f)); out=[]
    if d['kind']!='replay' or not d['s'] or len(d['s'][0])<20: return out
    at={}
    for b in d['blocks']:
        for c in b['c']: at.setdefault(tuple(c),b)
    S=[s for s in d['s'] if d['race'] is None or s[0]<=d['race']]
    for b in d['blocks']:
        if 'RoadTiltTransition' not in b['n']: continue
        E=ends(b)
        if len(E)!=2: out.append(('bad',b['n'],len(E))); continue
        road,tilt=(E[0],E[1]) if 'Diag' in b['n'] else (E[1],E[0])
        (cx,cy,cz),(dx,dz)=road; H=cy*8+CENTRE
        edge=(cx+(dx>0))*32 if dx else (cz+(dz>0))*32; ax,sg=(1,dx) if dx else (3,dz)
        lo=(cz if dx else cx)*32; ox=3 if dx else 1
        for i in range(2,len(S)-3):
            a,n=S[i],S[i+1]
            if not (a[ax]-edge)*sg<=0<(n[ax]-edge)*sg: continue
            w=(edge-a[ax])/(n[ax]-a[ax]); h=a[2]+(n[2]-a[2])*w-H; across=a[ox]+(n[ox]-a[ox])*w-lo
            if not 0<across<32 or not -2<h<6: continue
            v=math.dist((0,0,0),a[4:7])
            if v<20 or any(math.dist(S[j][1:4],S[j+1][1:4])>v*(S[j+1][0]-S[j][0])*2+5 for j in range(i-1,i+2)): continue
            # came in through the bank: 0.15-1 s before it was lower (higher for the diagonals) inside the block or beyond its tilt end
            (tx,ty,tz),(ux,uz)=tilt; ta,te,tg=(1,(tx+(ux>0))*32,ux) if ux else (3,(tz+(uz>0))*32,uz)
            if not any((S[j][ta]-te)*tg<=0<(S[j-1][ta]-te)*tg for j in range(max(1,i-25),i+1)): continue
            # airborne stretch around the edge: from up to 0.25 s before it to 0.25 s after it
            T=S[i][0]; fl=[j for j in range(max(1,i-3),min(len(S)-1,i+4)) if S[j][18]==0 and abs(S[j][0]-T)<.3]
            r=dict(f=f[-9:-5],n=b['n'][25:],v=v*3.6,h=h,vy=max(S[j][5] for j in (i-1,i,i+1)),vye=a[5]+(n[5]-a[5])*w,gas=a[7],brake=max(s[8] for s in S[i-1:i+3]),across=across)
            nx=at.get((cx+dx,cy,cz+dz)); r['next']=nx['n'] if nx else None
            pos=lambda s: (s[ax]-edge)*sg
            if fl:
                j0=j1=fl[0]
                while j0>1 and S[j0-1][18]==0: j0-=1
                while j1<len(S)-1 and S[j1+1][18]==0: j1+=1
                r.update(air=S[j1+1][0]-S[j0-1][0] if j1+1<len(S) else 9,frm=pos(S[j0-1]),to=pos(S[min(j1+1,len(S)-1)]),top=max(s[2]-H for s in S[j0:j1+1]),n0=j1-j0+1,before=S[j0-1][18])
            else: r.update(air=0,frm=0,to=0,top=max(s[2]-H for s in S[i:i+4]),n0=0)
            r['path']=[(round(pos(s),1),round(s[2]-H,2),s[18],round(s[5],1)) for s in S[max(0,i-6):i+12]]
            out.append(r)
    return out
if __name__=='__main__':
    F=sorted(glob.glob(sys.argv[1]+'/*.json'))
    with ProcessPoolExecutor() as p: R=[r for L in p.map(rows,F,chunksize=8) for r in L]
    bad=[r for r in R if isinstance(r,tuple)]; R=[r for r in R if isinstance(r,dict)]
    if len(sys.argv)>2: json.dump(R,open(sys.argv[2],'w'))
    print(len(R),'passes in',len({r['f'] for r in R}),'replays; bad',len(bad),bad[:3])
    print('block                 km/h      n  flew  | of the flown: air s med p90 | lands m past edge med p90 | top m med p90 | climb/m at edge med')
    for n in sorted({r['n'] for r in R}):
        for lo,hi in ((72,150),(150,200),(200,250),(250,300),(300,350),(350,400),(400,500),(500,900)):
            L=[r for r in R if r['n']==n and lo<=r['v']<hi]; A=[r for r in L if r['n0']>=1]
            if not L: continue
            g=lambda k,p: q([r[k] for r in A],p)
            print(f'{n:12} {lo:3}-{hi:3} {len(L):4} {len(A):4}  |',(f"{g('air',.5):.2f} {g('air',.9):.2f} | {g('to',.5):5.1f} {g('to',.9):5.1f} | {g('top',.5):.2f} {g('top',.9):.2f}" if A else '-'),f"| {q([r['vye']/r['v']*3.6 for r in L],.5):.3f}")
