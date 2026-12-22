# One row per replay sample of the dump (tools/research/dump, run beside its json/ folder), cached to samples.npz for the other scripts here (decision 210)
import json,glob,math,numpy as np
from multiprocessing import Pool
def one(a):
    i,f=a; d=json.load(open(f))
    if d['kind']!='replay': return None
    S=[s for s in d['s'] if len(s)>=20 and (d['race'] is None or s[0]<=d['race']+.05)]
    if len(S)<5: return None
    s=np.array(S,float); c={}
    for b in d['blocks']:
        for u in b['c']: c.setdefault(tuple(u),b['n'])
    k=s[1:-1]; dt=(s[2:,0]-s[:-2,0]); h=np.unwrap(np.arctan2(s[:,4],s[:,6]))
    rate=(h[2:]-h[:-2])/dt; v=np.sqrt((k[:,4:7]**2).sum(1)); vh=np.hypot(k[:,4],k[:,6])
    acc=(np.sqrt((s[2:,4:7]**2).sum(1))-np.sqrt((s[:-2,4:7]**2).sum(1)))/dt
    upy=1-2*(k[:,10]**2+k[:,12]**2)
    names=[]
    for r in k:
        x,y,z=math.floor(r[1]/32),math.floor((r[2]+.5)/8),math.floor(r[3]/32)
        names.append(c.get((x,y,z)) or c.get((x,y-1,z)) or '')
    m=np.column_stack([np.full(len(k),i),k[:,0],v*3.6,vh*rate,k[:,9],k[:,7],k[:,8],k[:,18],k[:,19],upy,acc,k[:,17],dt,k[:,1:4],rate,k[:,5]])
    return m,names,d['name']
if __name__=='__main__':
    fs=sorted(glob.glob('json/*.json'))
    with Pool() as p: R=[r for r in p.map(one,enumerate(fs),chunksize=4) if r]
    np.savez('samples.npz',m=np.concatenate([r[0] for r in R]),n=np.array(sum([r[1] for r in R],[])))
    print(len(R),sum(len(r[0]) for r in R))
