import json,glob,collections,sys
D=['North','East','South','West']
LOC=[(0,0),(1,0),(2,0),(2,1),(2,2)]
def rot(p,k):
    x,z=p
    for _ in range(k): x,z=-z,x
    return (x,z)
seen=set(); corners=[]
for f in sorted(glob.glob('json/*.json')):
    d=json.load(open(f))
    if d['name'] in seen: continue
    seen.add(d['name'])
    cell={}
    for b in d['blocks']:
        for c in b['c']: cell.setdefault(tuple(c),b)
    for b in d['blocks']:
        if not b['n'].startswith('StadiumPlatformGTCurve3Wall'): continue
        y0=min(c[1] for c in b['c'])
        if any(cell.get((c[0],y0-1,c[2]),{}).get('n','').startswith('StadiumPlatformGTCurve3Wall') for c in b['c'] if c[1]==y0): continue
        k=D.index(b['d']); R=[rot(p,k) for p in LOC]; mx=min(p[0] for p in R); mz=min(p[1] for p in R)
        tow=lambda p,k=k,mx=mx,mz=mz,b=b:(rot(p,k)[0]-mx+b['x'], rot(p,k)[1]-mz+b['z'])
        py=y0-5
        rows=[]
        for (lx,lz) in [(-1,0),(2,3)]:
            wx,wz=tow((lx,lz)); o=cell.get((wx,py,wz))
            rows.append(bool(o and o['n']=='StadiumCircuitLoopStart'))
        if not all(rows): continue
        corners.append((f,d,cell,b,k,tow,py,y0))
print('corners with both rows',len(corners))
def cat(o,py):
    if not o: return None
    return o['n'].replace('Stadium','')
W=range(-6,6)
# what is at floor level, one below, and whether anything in the column below
for dy,label in [(0,'at floor y'),(-1,'one below')]:
    print('==',label)
    grid=collections.defaultdict(collections.Counter)
    for (f,d,cell,b,k,tow,py,y0) in corners:
        for lx in W:
            for lz in W:
                wx,wz=tow((lx,lz)); o=cell.get((wx,py+dy,wz))
                grid[(lx,lz)][cat(o,py) or '.']+=1
    for lz in range(5,-7,-1):
        print('z=%3d '%lz+' '.join('%-5s'%('%d'%(100*(len(corners)-grid[(lx,lz)]['.'])//len(corners))) for lx in W))
    for p in [(-3,1),(-3,2),(-3,3),(0,1),(1,1),(0,3),(-2,-1),(3,4),(1,4),(1,3),(-1,3)]:
        print(p,grid[p].most_common(6))
