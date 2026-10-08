import json,glob,collections
WD=[(0,1),(-1,0),(0,-1),(1,0)]  # N E S W world vectors
DV={'North':(0,1),'East':(-1,0),'South':(0,-1),'West':(1,0)}
seen=set(); t=collections.Counter(); chk=collections.Counter()
for f in sorted(glob.glob('json/*.json')):
    d=json.load(open(f)); key=(d['name'],len(d['blocks']))
    if key in seen: continue
    seen.add(key)
    cell={}
    for b in d['blocks']:
        for c in b['c']: cell[tuple(c)]=b
    for b in d['blocks']:
        if b['n']=='StadiumRoadMain' and len(b['k'])==1: chk[(b['d'],b['k'][0])]+=1
        if not b['n'].startswith('StadiumPlatformToRoad2'): continue
        roads=[(tuple(c),i) for c,k in zip(b['c'],b['k']) for i,s in enumerate(k.split(',')) if s]
        if len(roads)!=1: t['clips!=1']+=1; continue
        (rc,ri)=roads[0]; r=WD[ri]; drive=(-r[0],-r[1])
        side=None
        for c in b['c']:
            for v in WD:
                o=cell.get((c[0]+v[0],c[1],c[2]+v[1]))
                if o and o['n']=='StadiumPlatformLoopStart' and o['y']==c[1] and DV[o['d']]==(-v[0],-v[1]):
                    # pipe faces the ramp cell; is pipe on left of drive? left of (dx,dz) in world: North=(0,1), West=(1,0) is left of North
                    left=(-drive[1]*-1, drive[0]) # placeholder
                    cr=drive[0]*v[1]-drive[1]*v[0]
                    side='L' if cr<0 else 'R'   # sign checked below
        t[(b['n'][21:] or 'ToRoad2', side)]+=1
print(t.most_common()); print(chk.most_common(6))
