# Which dirt blocks are really dirt, how much single replays sway the grip, and speeds through real dirt curves (decision 223)
from measure import *
print('== material on dirt-named blocks (wheels on ground, share dirt)')
G=(m[:,7]>0)
for nm in sorted(set(n)):
    if 'Dirt' not in nm: continue
    q=(n==nm)&allw
    if q.sum()<5: continue
    c=collections.Counter(lab[q].ravel()); tot=sum(c.values())
    print(nm.replace('Stadium',''),q.sum(),len(set(m[q,0])),{k:round(x/tot,2) for k,x in c.most_common(3)})
print('== grip p90 per band, bootstrap over replays (5-95%), full steer, no brake, flat')
rng=np.random.default_rng(1)
for lo,hi in((50,100),(100,150),(150,200),(200,250),(250,300),(300,350),(350,400),(400,600)):
    for name,q in(('full steer',ok['Dirt']&flat&~br&full),('any steer ',ok['Dirt']&mild)):
        w=q&(v>=lo)&(v<hi); ids=sorted(set(m[w,0])); by=[L[w&(m[:,0]==i)] for i in ids]
        if w.sum()<10: print(lo,name,w.sum(),'thin'); continue
        b=[np.percentile(np.concatenate([by[j] for j in rng.integers(0,len(by),len(by))]),90) for _ in range(400)]
        # equal weight per replay: median of per-replay p90
        print(lo,name,w.sum(),len(ids),'p90 %.1f [%.1f-%.1f]'%(np.percentile(L[w],90),*np.percentile(b,[5,95])),'median of replays p90 %.1f'%np.median([np.percentile(x,90) for x in by if len(x)>2] or [0]), 'road %.1f'%np.percentile(L[ok['Asphalt']&(flat&~br&full if name[0]=='f' else mild)&(v>=lo)&(v<hi)],90))
print('== real dirt curves: wheels on dirt, turned 50-110 deg: slowest speed, grip needed v2/R')
new=np.r_[True,(m[1:,0]!=m[:-1,0])|(np.diff(t)>.25)|(n[1:]!=n[:-1])]
a=np.flatnonzero(new); e=np.r_[a[1:],len(m)]; R=collections.defaultdict(list)
for x,y in zip(a,e):
    if y-x<3 or 'Dirt' not in n[x]: continue
    r=m[x:y]; turn=abs((r[:,16]*.1).sum())
    if not np.radians(50)<turn<np.radians(110) or (lab[x:y]=='Dirt').mean()<.6 or 'Tilt' in n[x]: continue
    R[n[x]].append((r[:,2].min(),r[0,2],r[-1,2],(r[:,2]/3.6*.1).sum()/turn,(r[:,6]>0).any(),r[0,0]))
for k,x in sorted(R.items()):
    x=np.array(x); print(k,len(x),'runs',len(set(x[:,5])),'replays; min',np.percentile(x[:,0],[50,75,90]).round(),'in',np.median(x[:,1]).round(),'out',np.median(x[:,2]).round(),'R',np.median(x[:,3]).round(),'braked %.0f%%'%(100*x[:,4].mean()))
