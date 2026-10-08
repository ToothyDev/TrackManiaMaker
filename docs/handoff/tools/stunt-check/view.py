import json,collections,sys
import matplotlib; matplotlib.use('Agg')
import matplotlib.pyplot as plt
from matplotlib.patches import Rectangle
P=json.load(open('plan.json'))
LBL={'ring-in-wallride':'1 ring checkpoint\nin a wallride','tube-between-pipes':'2 tube in a\nclimbing pipe loop','pipe-then-ramp':'3 pipe U-turn, then\na ramp + ring',
 'ramp-then-pipe':'4 ramp jump\ninto a pipe','loop-then-pipe':'5 road loop up\nonto a pipe','pipe-then-loop':'6 pipe down\ninto a road loop'}
fig,ax=plt.subplots(figsize=(9,9))
top={}
for it in P:
    d=json.load(open(it['dump']))
    for i in it['idx']:
        b=d['blocks'][i]
        for c in b['c']:
            k=(c[0]+it['dx'],c[2]+it['dz']); top[k]=max(top.get(k,0),c[1])
    S=[s for s in d['s']]
for (x,z),y in top.items():
    ax.add_patch(Rectangle((x,z),1,1,color=plt.cm.viridis(min(y,24)/24)))
for it in P:
    x,z,w,h=it['at']; ax.add_patch(Rectangle((x,z),w,h,fill=False,ec='red',lw=1.5))
    ax.text(x+w/2,z+h/2,LBL[it['kind']],ha='center',va='center',fontsize=9,color='white',weight='bold',bbox=dict(fc='black',alpha=.6,lw=0))
# car path
for it in P:
    d=json.load(open(it['dump'])); e=[s for s in d['s']]
    import math
    xs=[s[1]/32+it['dx'] for s in e if it['t0']-1<=s[0]<=it['t1']+1]; zs=[s[3]/32+it['dz'] for s in e if it['t0']-1<=s[0]<=it['t1']+1]
    ax.plot(xs,zs,color='orange',lw=1)
ax.set_xlim(32,0);ax.set_ylim(0,32);ax.set_aspect('equal');ax.set_xlabel('x (block)   ← West (+X)      East (−X) →');ax.set_ylabel('z (block)   North (+Z) ↑')
ax.set_title('stunt check, top view (North up, East right): colour = height, orange = the replay\'s car (from 1 s before)')
plt.savefig(sys.argv[1],dpi=90,bbox_inches='tight')
