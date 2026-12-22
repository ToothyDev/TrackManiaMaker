import numpy as np
z=np.load('samples.npz'); m=z['m']
T=m[:,1]; full=abs(m[:,4])>=.95
new=np.r_[True,(m[1:,0]!=m[:-1,0])|(np.diff(T)>.25)]
hold=np.zeros(len(m)); since=np.full(len(m),9.); kind=np.array(['']*len(m),dtype='<U6')
g=m[:,17]/np.maximum(m[:,2]/3.6,1); fl=m[:,9]>.995; sl=(m[:,9]<.985)&(m[:,9]>.9)
for i in range(1,len(m)):
    if new[i]: continue
    if full[i] and full[i-1] and m[i,4]*m[i-1,4]>0: hold[i]=hold[i-1]+T[i]-T[i-1]
    since[i]=since[i-1]+T[i]-T[i-1]; kind[i]=kind[i-1]
    if fl[max(i-3,0):i].any() and sl[i] and not (kind[i] in('up','down','across') and since[i]<.4):
        since[i]=0; kind[i]='up' if g[i]>.05 else 'down' if g[i]<-.05 else 'across'
ok=(m[:,7]==15)&(m[:,6]==0)&(m[:,5]>0)&(hold>=.35)
pc=lambda x:[int(round(v)) for v in np.percentile(x,[25,50,75,90])]
def row(l,q):
    if q.sum()>9: print(l,q.sum(),len(set(m[q,0])),'lat',pc(abs(m[q,3])),f"slide {(m[q,8]>0).mean():.0%} side>5m/s {(abs(m[q,11])>5).mean():.0%}")
for lo in range(200,700,100):
    b=ok&(m[:,2]>=lo)&(m[:,2]<lo+100)
    row(f'{lo} flat      ',b&fl&(since>1))
    row(f'{lo} on slope  ',b&sl&(since>.5))
    for k in('up','down','across'): row(f'{lo} entry {k:6}',b&(since<=.5)&(kind==k))
