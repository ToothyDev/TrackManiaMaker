# Acceleration, braking and grip on dirt against asphalt, by the material under the wheels; needs join.py first (decision 223)
import numpy as np, collections
z=np.load('samples.npz'); m=z['m']; n=z['n']; lab=np.load('lab.npy'); t=m[:,1]
allw=(m[:,7]==15)
S={k:allw&(lab==k).all(1) for k in('Dirt','Asphalt')}
turbo=np.char.startswith(lab,'Turbo').any(1)
new=np.r_[True,(m[1:,0]!=m[:-1,0])|(np.diff(t)>.25)]
full=abs(m[:,4])>=.95; hold=np.zeros(len(m)); st=np.full(len(m),99.); on={k:np.zeros(len(m)) for k in S}
for i in range(1,len(m)):
    dt=t[i]-t[i-1]
    st[i]=0 if turbo[i] else (99 if new[i] else st[i-1]+dt)
    if new[i]: continue
    if full[i] and full[i-1] and m[i,4]*m[i-1,4]>0: hold[i]=hold[i-1]+dt
    for k in S:
        if S[k][i] and S[k][i-1]: on[k][i]=on[k][i-1]+dt
nxt=lambda q:np.r_[q[1:],False]
ok={k:S[k]&nxt(S[k])&(on[k]>=.25)&(st>3)&(m[:,12]<.25) for k in S}
v=m[:,2]; g=m[:,17]/np.maximum(v/3.6,1); acc=m[:,10]+30*g   # slope pull taken out
L=abs(m[:,3]); gas=m[:,5]>0; br=m[:,6]>0; mild=(m[:,9]>.95); flat=(m[:,9]>.995)&(abs(m[:,17])<1); sl=m[:,8]>0
pc=lambda x,p:' '.join(f'{q:.1f}' for q in np.percentile(x,p)) if len(x)>4 else '-'
def tab(title,q,val,ps,step=50,hi=600):
    print('==',title,ps)
    for lo in range(0,hi,step):
        o=[]
        for k in S:
            w=q&ok[k]&(v>=lo)&(v<lo+step)
            o.append(f"{k} n{w.sum()}/{len(set(m[w,0]))}r [{pc(val[w],ps)}] sl{100*sl[w].mean() if w.any() else 0:.0f}%")
        print(f'{lo:3d}',' | '.join(o))
if __name__=='__main__':
    straight=(abs(m[:,4])<.05)&(L<3)
    tab('accel flat, straight',flat&gas&~br&straight,acc,[25,50,75])
    tab('accel incl. slopes, no slide, straight',mild&gas&~br&straight&~sl,acc,[25,50,75])
    tab('brake, steer any, L<10',mild&br&(L<10),acc,[25,50,75])
    tab('coast straight',mild&~gas&~br&(L<5),acc,[25,50,75])
    tab('grip full steer (decision 78 way), flat, p50 75 90',flat&~br&full,L,[50,75,90])
    tab('grip held .35, gas, flat',flat&gas&~br&full&(hold>=.35),L,[25,50,75,90])
    tab('same, mild slopes',mild&gas&~br&full&(hold>=.35),L,[25,50,75,90])
    tab('speed change in it',mild&gas&~br&full&(hold>=.35),acc,[25,50,75])
    tab('grip, full steer, not sliding',mild&~br&full&~sl,L,[50,75,90])
    tab('all lateral use, any steer',mild,L,[90,95,99])
