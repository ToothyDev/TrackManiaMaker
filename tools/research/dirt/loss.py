# What a car at full throttle loses of its acceleration while cornering on dirt, by the share of the table's grip it uses;
# all replays, needs join.py first (decision 223)
from measure import *
G=lambda v:np.interp(v,[0,125,175,225,275,325,375],[40,41,46,49,60,66,68])
A=lambda v:np.interp(v,[0,97,103,197,203,397,403],[14.3,14.3,9.7,9.7,6.2,6.2,4.9])
base=ok['Dirt']&gas&~br&(m[:,9]>.9)&(v>=60)&(v<400); share=L/G(v); loss=A(v)-acc
for a in np.arange(0,1.3,.1):
    w=base&(share>=a)&(share<a+.1)
    if w.sum()>4: print(f'{a:.1f} n{w.sum()} replays {len(set(m[w,0]))} loss p25/50/75',pc(loss[w],[25,50,75]),f'sliding {100*sl[w].mean():.0f}%')
