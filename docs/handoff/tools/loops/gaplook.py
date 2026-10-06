# All blocks in the gap column's lane (a -3..3, l -1..1) for named maps; y from the front pipe base.
import sys; sys.path.insert(0,'/home/user/TrackManiaMaker/docs/handoff/tools/loops')
from loops import *
typ=sys.argv[1]; names=sys.argv[2].split('|')
R=json.load(open('surf.json'))
want=collections.defaultdict(list)
for r in R:
    if r['typ']==typ and r['lat']==0 and any(n in r['map'] for n in names): want[r['map']].append(r)
seen=set()
for f,d in maps(replays_only=True):
    if d['name'] not in want or d['name'] in seen: continue
    seen.add(d['name'])
    cols,st=structures(d); _,S,RR=rides(d)
    for r in want[d['name']][:1]:
        rr=[x for x in RR if abs(S[x['i0']][0]-r['t'])<0.05][0]
        s=[s for s in st if s['front'] in rr['cols'] and s['back'] in rr['cols'] and s['lat']==0][0]
        low=s['front'] if s['gap']>0 else s['back']
        E=cols[low]; fx,fz=F[E['d']]
        P=max([c for c in cols if c['x']==E['x'] and c['z']==E['z'] and c['top']<=E['y'] and kind(c)=='P'],key=lambda c:c['top']); base=P['y']
        print('==',d['name'][:30],'v',r['v0'],r['v1'],'pipe dir',E['d'])
        rows=set()
        for b in d['blocks']:
            for c in b['c']:
                dx,dz=c[0]-E['x'],c[2]-E['z']; a=-(dx*fx+dz*fz); l=(dx*fz-dz*fx); y=c[1]-base
                if -3<=a<=3 and abs(l)<=int(sys.argv[3]) and -2<=y<=14: rows.add((a,l,y,b['n'][7:],b['d'],b['v'],b['y']-base))
        cur=None
        for t in sorted(rows):
            k=t[:2]
            if k!=cur: print('  a%+d l%+d:'%k); cur=k
            print('      y%+d %s %s v%s (block y%+d)'%t[2:])
