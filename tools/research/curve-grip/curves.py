import numpy as np, collections
z=np.load('samples.npz'); m=z['m']; n=z['n']
new=np.r_[True,(m[1:,0]!=m[:-1,0])|(np.diff(m[:,1])>.25)|(n[1:]!=n[:-1])]
st=np.flatnonzero(new); en=np.r_[st[1:],len(m)]
R=collections.defaultdict(list)
for a,b in zip(st,en):
    name=str(n[a])
    if b-a<3 or 'Curve' not in name or not name.startswith('StadiumRoad'): continue
    r=m[a:b]; turn=abs((r[:,16]*.1).sum()); v=r[:,2]
    if turn<np.radians(50) or turn>np.radians(110): continue
    # clean: no brake, wheels mostly down, no hit (hard slowing); all gas
    clean=(r[:,6]==0).all() and (r[:,7]==15).mean()>.8 and (r[:,10]>-15).all()
    gas=(r[:,5]>0).all(); path=(v/3.6*.1).sum()
    R[name].append((v.min(),v.mean(),v[0],v[-1],clean,gas,path/turn,(r[:,8]>0).mean(),abs(r[:,3]).max(),r[0,0]))
print('block runs | clean n(replays): MIN speed p50 p75 p90 max | clean+fullgas n: p50 p75 p90 max | eff radius p50 of fastest quarter | slide share of it')
for k,v in sorted(R.items()):
    a=np.array(v,float)
    if len(a)<8: continue
    c=a[a[:,4]>0]; g=c[c[:,5]>0]
    pc=lambda x:[int(round(q)) for q in np.percentile(x[:,0],[50,75,90,100])] if len(x) else '-'
    if len(c)<5: print(k,len(a),'few clean',len(c)); continue
    f=c[c[:,0]>=np.percentile(c[:,0],75)]
    print(k.replace('Stadium',''),len(a),'|',f"{len(c)}({len(set(c[:,9]))})",pc(c),'|',len(g),pc(g),'| R',int(np.median(f[:,6])),f"{100*f[:,7].mean():.0f}%")
