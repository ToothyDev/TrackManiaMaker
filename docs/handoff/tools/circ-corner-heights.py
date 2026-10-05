import json,glob,collections
H={'1':1,'2':2,'4':4}
seen=set(); res={2:collections.Counter(),3:collections.Counter()}; maps={2:set(),3:set()}
for f in sorted(glob.glob('json/*.json')):
    d=json.load(open(f)); key=(d['name'],len(d['blocks']))
    if key in seen: continue
    seen.add(key)
    cell={}
    for b in d['blocks']:
        for c in b['c']: cell.setdefault(tuple(c),b)
    for b in d['blocks']:
        n=b['n']
        if not n.startswith('StadiumPlatformGTCurve') or 'Wall' not in n: continue
        R=int(n[22]); y0=min(c[1] for c in b['c'])
        if any(cell.get((c[0],y0-1,c[2]),{}).get('n','').startswith('StadiumPlatformGTCurve') for c in b['c'] if c[1]==y0): continue
        fp={(c[0],c[2]) for c in b['c'] if c[1]==y0}
        if not any(cell.get((x+dx,y0-5,z+dz),{}).get('n')=='StadiumCircuitLoopStart' for x,z in fp for dx in(-1,0,1) for dz in(-1,0,1)): continue
        x,z=next(iter(fp)); y=y0; h=0
        while True:
            o=cell.get((x,y,z))
            if not o or not o['n'].startswith('StadiumPlatformGTCurve%dWall'%R): break
            hh=H.get(o['n'][-1],0)
            if not hh: break
            h+=hh; y=min(c[1] for c in o['c'])+hh
        res[R][h]+=1; maps[R].add(d['name'])
for R in (2,3): print(R,sum(res[R].values()),'maps',len(maps[R]),sorted(res[R].items()))
