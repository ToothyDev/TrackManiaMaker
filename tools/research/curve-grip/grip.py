import numpy as np, collections
z=np.load('samples.npz'); m=z['m']; n=z['n']
T=m[:,1]; full=abs(m[:,4])>=.95
new=np.r_[True,(m[1:,0]!=m[:-1,0])|(np.diff(T)>.25)]
hold=np.zeros(len(m)); sinceslide=np.zeros(len(m))
for i in range(1,len(m)):
    if not new[i] and full[i] and full[i-1] and m[i,4]*m[i-1,4]>0: hold[i]=hold[i-1]+T[i]-T[i-1]
flat=(m[:,7]==15)&(m[:,9]>.995)&(abs(m[:,17])<2)&(m[:,12]<.25)&(m[:,6]==0)&(m[:,5]>0)
pc=lambda x,p: [int(round(v)) for v in np.percentile(x,p)] if len(x)>5 else '-'
print('full steer, by time held: n, lat p50/p90, slide%')
for lo in range(300,800,50):
    o=[]
    for a,b in ((0,.15),(.15,.35),(.35,.65),(.65,1.2),(1.2,9)):
        q=flat&full&(m[:,2]>=lo)&(m[:,2]<lo+50)&(hold>=a)&(hold<b)
        o.append(f"{q.sum():4d} {pc(abs(m[q,3]),[50,90])} {100*(m[q,8]>0).mean() if q.any() else 0:3.0f}%")
    print(lo,' | '.join(o))
print('sustained >=.35s, 25 km/h bins: n runs p25 p50 p75 p90 slide% sidespeed(m/s) slide p50, radius p50')
for lo in range(400,800,25):
    q=flat&full&(m[:,2]>=lo)&(m[:,2]<lo+25)&(hold>=.35)
    if q.sum()<10: continue
    a=abs(m[q,3]); v=m[q,2]/3.6
    print(lo,q.sum(),len(set(m[q,0])),pc(a,[25,50,75,90]),f"{100*(m[q,8]>0).mean():.0f}%",pc(abs(m[q,11]),[50,90]),'R',pc(v*v/a,[10,50]))
print('partial steer, >=500: slide% by |steer|')
for lo in (400,500,600):
    for a,b in ((0,.05),(.05,.5),(.5,.95),(.95,2)):
        q=flat&(m[:,2]>=lo)&(m[:,2]<lo+100)&(abs(m[:,4])>=a)&(abs(m[:,4])<b)
        if q.sum()>9: print(lo,a,q.sum(),pc(abs(m[q,3]),[50,90]),f"{100*(m[q,8]>0).mean():.0f}%")
print('slopes: 4 wheels, tilted (|vy| grade .15-.4), full steer; up vs down')
g=m[:,17]/np.maximum(m[:,2]/3.6,1); sl=(m[:,7]==15)&(m[:,9]>.9)&(m[:,9]<.985)&(m[:,6]==0)&full
for lo in range(200,700,100):
    for nme,c in (('up',g>.12),('across',abs(g)<=.12),('down',g<-.12)):
        q=sl&c&(m[:,2]>=lo)&(m[:,2]<lo+100)
        if q.sum()>9: print(lo,nme,q.sum(),len(set(m[q,0])),pc(abs(m[q,3]),[50,90]),f"slide {100*(m[q,8]>0).mean():.0f}%")
