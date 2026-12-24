# Issue #33: how much of its rows x length rectangle a real bank fills, all banks and those driven in and out over the foot (whole turns). Args: <dump json dir>
import sys,json,glob,math
from multiprocessing import Pool
sys.path.insert(0,'/home/user/TrackManiaMaker/tools/research/banks'); from banks import fields
def one(f):
    d=json.load(open(f)); out=[]
    S=[s for s in d.get('s',[]) if len(s)>=20 and (d['race'] is None or s[0]<=d['race']+.05)]
    for b in fields(d):
        if b['L']<3: continue
        C=b['cells']; rows=b['rows']; L=b['L']; ux,uz=b['u']; best=None; cur=[]; runs=[]
        for s in S:
            u=(s[1]/32-.5)*ux+(s[3]/32-.5)*uz+.5-b['u0']; a=(s[1]/32-.5)*uz-(s[3]/32-.5)*ux+.5
            surf=16*u if u>=1 else 8+max(0,u-.7)*20
            if (math.floor(u),math.floor(a)) in C and s[18] and abs(s[2]-8*b['y']-surf)<12:
                if cur and s[0]-cur[-1][0]>.6: runs.append(cur);cur=[]
                cur.append((s[0],u,a,math.atan2(s[4],s[6])))
        if cur: runs.append(cur)
        whole=False;used=0
        for r in runs:
            t=abs(sum((r[i+1][3]-r[i][3]+math.pi)%(2*math.pi)-math.pi for i in range(len(r)-1)))
            if r[0][1]<.6 and r[-1][1]<.6 and max(x[1] for x in r)>1:
                whole=True;used=max(used,len({(math.floor(x[1]),math.floor(x[2])) for x in r}))
        out.append((d['name'],whole,rows,L,len(C),used,[sum(1 for c in C if c[0]==k) for k in range(rows)]))
    return out
q=lambda l:[round(sorted(l)[int(len(l)*f)],2) for f in(.25,.5,.75)]
if __name__=='__main__':
    with Pool() as p: R=[r for x in p.map(one,sorted(glob.glob(sys.argv[1]+'/*.json')),chunksize=4) for r in x]
    seen={}
    for r in R:
        k=(r[0],r[2],r[3],r[4]); 
        if k not in seen or r[1]: seen[k]=r
    A=list(seen.values()); W=[r for r in A if r[1]]
    for n,G in(('all',A),('driven in and out over the foot',W)):
        print(n,len(G),'cells',q([r[4] for r in G]),'rows',q([r[2] for r in G]),'L',q([r[3] for r in G]),'fill',q([r[4]/r[2]/r[3] for r in G]))
    print('used',q([r[5] for r in W]),'used share',q([r[5]/r[4] for r in W]))
    for r in W[:20]: print(r[2:5],r[5],r[6])
