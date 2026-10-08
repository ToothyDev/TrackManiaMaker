from loops import *
import sys
res=[]
for f,d in maps(replays_only=True):
    cols,st=structures(d)
    # pipe columns under T, to know the full set of columns of each side
    _,S,R=rides(d)
    for r in R:
        touched=r['cols']
        best=None
        for s in st:
            if s['front'] in touched and s['back'] in touched:
                if best is None or abs(s['lat'])<abs(best['lat']): best=s
        if not best: continue
        s=best
        fi=touched.index(s['front']); bi=touched.index(s['back'])
        seg=S[r['i0']:r['i1']+1]
        a=S[max(0,r['i0']-5)]; b=S[min(len(S)-1,r['i1']+5)]
        # car levels: before entry and after exit, from samples ~0.5 s outside the ride
        if s['gap']>0 or s['bgap']>0:
            # orient: low side = column with gap (T over P)
            low_first = (fi<bi) if s['gap']>0 else (bi<fi)
            typ='up' if low_first else 'down'
            g=s['gap'] if s['gap']>0 else s['bgap']; dy=abs(s['dy'])
        else:
            typ='flat'; g=0; dy=s['dy'] if fi<bi else -s['dy']
        res.append(dict(map=d['name'],t=round(seg[0][0],1),typ=typ,lat=abs(s['lat']),gap=g,dy=dy,side=len(s['side'])>0,
          ya=round(a[2]/8,1),yb=round(b[2]/8,1),peak=round(max(x[2] for x in seg)/8,1),v0=round(sp(a)),v1=round(sp(b)),
          dur=round(seg[-1][0]-seg[0][0],2),fparts=[p[13:] for p in cols[s['front']]['parts']],bparts=[p[13:] for p in cols[s['back']]['parts']],first='front' if fi<bi else 'back',seq=''.join(kind(cols[i]) for i in touched)))
json.dump(res,open('rides2.json','w'))
C=collections.Counter((r['typ'],r['lat']) for r in res)
for k,v in sorted(C.items()): print(k,v,len({r['map'] for r in res if (r['typ'],r['lat'])==k}))
