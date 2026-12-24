# Issue #33: banked turns in the user's maps (size) and replays (how far up the bank the car goes, how tight it turns). Args: <dump json dir> <out.json>
import sys,json,glob,math,collections
from multiprocessing import Pool
DV={'North':(0,1),'East':(-1,0),'South':(0,-1),'West':(1,0)}  # uphill of a slope block
ST={'StadiumCircuitSlopeStraight':'S','StadiumCircuitTurboLeft':'T','StadiumCircuitTurboRight':'T','StadiumPlatformCheckpointLeft':'C','StadiumPlatformCheckpointRight':'C'}
def fields(d):
    # one bank = joined slope cells of one plane, facing one way (the ends of a bank often lack its lower rows)
    G=collections.defaultdict(dict); ends=set()
    for b in d['blocks']:
        n=b['n']; dr=b['d']
        if n in('StadiumCircuitTurboLeft','StadiumPlatformCheckpointLeft','StadiumCircuitTurboRight','StadiumPlatformCheckpointRight'): dirs=DV
        elif n in('StadiumCircuitSlopeStart','StadiumCircuitSlopeStraight','StadiumCircuitSlopeEnd'): dirs=[dr]
        else: continue
        for e in dirs:
            ux,uz=DV[e]; u=b['x']*ux+b['z']*uz; a=b['x']*uz-b['z']*ux
            if n=='StadiumCircuitSlopeStart': G[e,b['y']-2*u-1][u,a]='s'
            elif n=='StadiumCircuitSlopeEnd': ends.add((e,b['y']-2*u,u,a))
            else: G[e,b['y']-2*u].setdefault((u,a),ST[n])
    out=[]
    for (e,key),C in G.items():
        left=set(C)
        while left:
            st=[left.pop()]; comp=set(st)
            while st:
                u,a=st.pop()
                for q in((u+1,a),(u-1,a),(u,a+1),(u,a-1)):
                    if q in left: left.remove(q); comp.add(q); st.append(q)
            low={u for u,a in comp if C[u,a]=='s'}
            if len(low)!=1 or not any(C[c]=='S' for c in comp): continue
            u0=low.pop(); tops=[max(u for u,b in comp if b==a) for a in {a for _,a in comp}]
            al=sorted({a for _,a in comp})
            if sum((e,key,max(u for u,b in comp if b==a)+1,a) in ends for a in al)>.3*len(al): continue
            out.append(dict(d=e,y=key+2*u0+1,u0=u0,cells={(u-u0,a):C[u,a] for u,a in comp},u=DV[e],rows=max(tops)-u0+1,L=al[-1]-al[0]+1))
    return out
def one(f):
    d=json.load(open(f)); F=fields(d); sizes=[];marks=[];P=[]
    for b in F:
        sizes.append((b['rows'],b['L'],len(b['cells'])))
        for (u,a),k in b['cells'].items():
            if k in 'TC': marks.append((k,u,b['rows']))
    if d['kind']=='replay':
        S=[s for s in d['s'] if len(s)>=20 and (d['race'] is None or s[0]<=d['race']+.05)]
        n=len(S); H=[math.atan2(s[4],s[6]) for s in S]
        for i in range(1,n):
            while H[i]-H[i-1]>math.pi: H[i]-=2*math.pi
            while H[i]-H[i-1]<-math.pi: H[i]+=2*math.pi
        R=[0]*n
        for i in range(2,n-2): R[i]=(H[i+2]-H[i-2])/max(.01,S[i+2][0]-S[i-2][0])
        V=[math.hypot(s[4],s[6]) for s in S]
        for bi,b in enumerate(F):
            ux,uz=b['u'];rows,L=b['rows'],b['L'];cur=[]
            def loc(s):
                x,z=s[1]/32-.5,s[3]/32-.5
                return x*ux+z*uz+.5-b['u0'],x*uz-z*ux+.5
            def flush():
                if len(cur)<3: return
                k=max(cur,key=lambda i:loc(S[i])[0]);sg=1 if R[k]>0 else -1
                if abs(R[k])<.05: sg=1 if H[cur[-1]]>H[cur[0]] else -1
                i,j=k,k
                while i>0 and R[i]*sg>.12: i-=1
                while j<n-1 and R[j]*sg>.12: j+=1
                sp=S[j][0]-S[i][0]; turn=abs(H[j]-H[i])
                path=sum(math.hypot(S[q+1][1]-S[q][1],S[q+1][3]-S[q][3]) for q in range(i,j))
                us=[loc(S[q])[0] for q in cur]
                # the outside of the turn is uphill: the turn's centre lies downhill
                cx,cz=(math.cos(H[k])*sg,-math.sin(H[k])*sg)
                P.append(dict(f=f[-9:],name=d['name'][:24],rows=rows,L=L,deep=max(us),kmh=V[k]*3.6,vmin=min(V[q] for q in range(i,j+1))*3.6,vin=V[i]*3.6,turn=math.degrees(turn),
                    on=math.degrees(abs(H[cur[-1]]-H[cur[0]])),out=(cx*ux+cz*uz)<0,R=path/turn if turn>.1 else 9999,Rk=V[k]/max(.01,abs(R[k])),
                    len=(loc(S[cur[-1]])[1]-loc(S[cur[0]])[1]),ua=us[0],ub=us[-1],apos=loc(S[k])[1],
                    marks=[(k,c[0]) for c,k in b['cells'].items() if k in 'TC'],
                    hit=sorted({(b['cells'][c],c[0]) for q in cur for c in [tuple(map(math.floor,loc(S[q])))] if b['cells'].get(c,'S') in 'TC'}),above=rows-max(us),
                    slide=max(bin(int(S[q][19])).count('1') for q in cur)))
            for i,s in enumerate(S):
                u,a=loc(s);h=s[2]-b['y']*8; surf=8+max(0,u-.7)*20 if u<1 else 16*u
                if (math.floor(u),math.floor(a)) in b['cells'] and s[18] and abs(h-surf)<12: cur.append(i)
                elif cur and s[0]-S[cur[-1]][0]>.4: flush();cur=[]
            flush()
    return d['name'],sizes,marks,P
if __name__=='__main__':
    with Pool() as p: R=p.map(one,sorted(glob.glob(sys.argv[1]+'/*.json')),chunksize=4)
    seen=set();sizes=[];marks=[]
    for n,s,m,_ in R:
        if n in seen: continue
        seen.add(n);sizes+=s;marks+=m
    json.dump(dict(sizes=sizes,marks=marks,passes=[p for r in R for p in r[3]]),open(sys.argv[2],'w'))
    big=[s for s in sizes if s[1]>=3]
    print('banks >=3 long',len(big),'rows',sorted(collections.Counter(r for r,*_ in big).items()),'length',sorted(collections.Counter(min(l,20) for _,l,_ in big).items()))
    print('marks (kind,row)',sorted(collections.Counter((k,r) for k,r,rows in marks if rows>=3).items()),'rows by kind',sorted(collections.Counter((k,rows) for k,r,rows in marks).items()))
