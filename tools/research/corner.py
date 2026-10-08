import json,glob,collections
D=['North','East','South','West']
LOC=[(0,0),(1,0),(2,0),(2,1),(2,2)]
def rot(p,k):
    x,z=p
    for _ in range(k): x,z=-z,x
    return (x,z)
res=collections.Counter(); n=0; seen=set(); floor=collections.Counter()
for f in sorted(glob.glob('json/*.json')):
    d=json.load(open(f))
    if d['name'] in seen: continue
    seen.add(d['name'])
    cell={}
    for b in d['blocks']:
        for c in b['c']: cell[tuple(c)]=b
    for b in d['blocks']:
        if not b['n'].startswith('StadiumPlatformGTCurve3Wall'): continue
        y0=min(c[1] for c in b['c'])
        if any(cell.get((c[0],y0-1,c[2]),{}).get('n','').startswith('StadiumPlatformGTCurve3Wall') for c in b['c'] if c[1]==y0): continue
        k=D.index(b['d']); R=[rot(p,k) for p in LOC]; mx=min(p[0] for p in R); mz=min(p[1] for p in R)
        tow=lambda p:(rot(p,k)[0]-mx+b['x'], rot(p,k)[1]-mz+b['z'])
        # sanity
        if sorted(tow(p) for p in LOC)!=sorted({(c[0],c[2]) for c in b['c']}): print('bad'); continue
        py=y0-5; fy=py  # circuit pipe base = floor y
        found=[]
        for lx in range(-3,6):
            for lz in range(-3,6):
                wx,wz=tow((lx,lz)); o=cell.get((wx,py,wz))
                if o and o['n']=='StadiumCircuitLoopStart' and o['y']==py:
                    rel=(D.index(o['d'])-k)%4
                    found.append((lx,lz,D[rel]))
        if not found: continue
        n+=1
        for t in found: res[t]+=1
        # floor cells (CircuitBase at py) in local frame
        for lx in range(-3,6):
            for lz in range(-3,6):
                wx,wz=tow((lx,lz)); o=cell.get((wx,py,wz))
                if o and o['n']=='StadiumCircuitBase': floor[(lx,lz)]+=1
print('corners',n)
for k,v in res.most_common(20): print(v,k)
print('floor')
for lz in range(5,-4,-1):
    print(' z=%2d '%lz+' '.join('%4d'%floor[(lx,lz)] for lx in range(-3,6)))
