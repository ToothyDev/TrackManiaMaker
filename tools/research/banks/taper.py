# Issue #81: how the rows of a real bank step in towards the top, and the border pieces closing each step. Args: <dump json dir>
import sys,json,glob,collections
from multiprocessing import Pool
sys.path.insert(0,'/home/user/TrackManiaMaker/tools/research/banks'); from banks import fields
from cells import one as passes
def one(f):
    d=json.load(open(f)); at=collections.defaultdict(list); out=[]
    for b in d['blocks']:
        for x,y,z in b['c'] or [[b['x'],b['y'],b['z']]]: at[x,z].append((b['n'],b['y'],b['d'],y))
    whole={(r[2],r[3],r[4]) for r in passes(f) if r[1]} if d['kind']=='replay' else set()
    for b in fields(d):
        if b['L']<6: continue
        ux,uz=b['u']; rows=b['rows']; C=b['cells']
        def look(u,a):
            U=u+b['u0']; x,z=U*ux+a*uz,U*uz-a*ux; ry=b['y'] if u==0 else b['y']+2*u-1
            l=[(n.replace('StadiumCircuit',''),y-ry,dr==b['d']) for n,y,dr,cy in at[x,z] if -4<=y-ry<=4 and ('Circuit' in n or 'Platform' in n)]
            s=[p for p in l if 'BorderSlope' in p[0]] or l
            return ' '.join(sorted({f"{n.replace('BorderSlope','').replace('Right','~').replace('Left','~')}{y:+d}{'' if same else '*'}" for n,y,same in s})) or '-'
        ends=[]
        for sg in(1,-1):
            e=[max((a*sg for r,a in C if r==u),default=None) for u in range(rows)]
            if None in e: ends=None;break
            P=[]
            for u in range(rows-1):
                k=e[u]-e[u+1]
                if k>=1: P.append((u,k,look(u+1,(e[u+1]+1)*sg),[look(u+1,(e[u+1]+j)*sg) for j in range(2,k+1)],look(u+1,(e[u]+1)*sg)))
            ends.append(([e[u]-e[u+1] for u in range(rows-1)],P,look(rows,e[-1]*sg),look(rows,(e[-1]+1)*sg)))
        if ends: out.append((d['name'],(rows,b['L'],len(C)) in whole,rows,b['L'],len(C),ends,b['u0'],b['y'],min(a for _,a in C)))
    return out
if __name__=='__main__':
    with Pool() as p: R=[r for x in p.map(one,sorted(glob.glob(sys.argv[1]+'/*.json')),chunksize=4) for r in x]
    seen={}
    for r in R:
        k=(r[0],*r[2:5],*r[6:])
        if k not in seen or r[1]: seen[k]=r
    B=list(seen.values()); W=[r for r in B if r[1]]
    c=lambda l,n=12: collections.Counter(l).most_common(n)
    print('banks 6+ long',len(B),'whole turns',len(W))
    for n,G in(('all',B),('whole turns',W)):
        for lo in(0,1): print(n,'cells a row is shorter than the','start row' if lo==0 else 'straight','below it, per end:',c([s for r in G for e in r[5] for i,s in enumerate(e[0]) if min(i,1)==lo],16))
    P=[(min(p[0],1),p) for r in B for e in r[5] for p in e[1]]
    for lo in(0,1):
        G=[p for k,p in P if k==lo]; print('\nlower row a','slope start' if lo==0 else 'straight',len(G))
        for nm,f in(('step 1',lambda k:k==1),('step 2+',lambda k:k>1)):
            H=[p for p in G if f(p[1])]; print(nm,len(H)); print('  inner',c([p[2] for p in H])); print('  wall',c([w for p in H for w in p[3]],6)); print('  outer',c([p[4] for p in H]))
            print('  pairs',c([(p[2],p[4]) for p in H if 'Border' not in p[2] and p[2]!='-'],8))
    for r in W: print(r[2:5],[e[0] for e in r[5]])
    # which pairs close a step, in how many maps, and what the wall between them is
    M=collections.defaultdict(set);N=collections.Counter()
    for r in B:
        for e in r[5]:
            for u,k,i,w,o in e[1]:
                if 'Top' not in i: continue
                key=('1' if k==1 else '2+',i,'wall' if w and all('StraightTop' in x for x in w) else 'no wall' if w else '',o if 'Top' in o else 'other' if o!='-' else '-'); N[key]+=1; M[key].add(r[0])
    print('\nstep, inner, wall, outer: steps (maps)')
    for k,n in N.most_common(16): print(' ',*k,n,f'({len(M[k])})')
