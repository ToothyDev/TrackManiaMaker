import json,glob,collections,sys
D=['North','East','South','West']
LOC={3:[(0,0),(1,0),(2,0),(2,1),(2,2)],2:[(0,0),(1,0),(1,1)]}
def rot(p,k):
    x,z=p
    for _ in range(k): x,z=-z,x
    return (x,z)
R=int(sys.argv[1])
grid=collections.Counter(); floor=collections.Counter(); n=0; seen=set(); frames=[]
for f in sorted(glob.glob('json/*.json')):
    d=json.load(open(f)); key=(d['name'],len(d['blocks']))
    if key in seen: continue
    seen.add(key)
    cell={}
    for b in d['blocks']:
        for c in b['c']: cell[tuple(c)]=b
    for b in d['blocks']:
        if not b['n'].startswith('StadiumPlatformGTCurve%dWall'%R): continue
        y0=min(c[1] for c in b['c'])
        if any(cell.get((c[0],y0-1,c[2]),{}).get('n','').startswith('StadiumPlatformGTCurve') for c in b['c'] if c[1]==y0): continue
        k=D.index(b['d']); L=LOC[R]; Rr=[rot(p,k) for p in L]; mx=min(p[0] for p in Rr); mz=min(p[1] for p in Rr)
        tow=lambda p:(rot(p,k)[0]-mx+b['x'], rot(p,k)[1]-mz+b['z'])
        if sorted(tow(p) for p in L)!=sorted({(c[0],c[2]) for c in b['c']}): print('bad'); continue
        py=y0-5; loc={}
        for lx in range(-12,14):
            for lz in range(-12,14):
                wx,wz=tow((lx,lz)); o=cell.get((wx,py,wz))
                if o and o['y']==py: loc[(lx,lz)]=(o['n'].replace('Stadium',''),D[(D.index(o['d'])-k)%4])
        P=[p for p,v in loc.items() if v[0]=='CircuitLoopStart']
        if not any(abs(p[0])<=R+1 and abs(p[1])<=R+1 for p in P): continue
        n+=1
        for p in P: grid[p]+=1
        for p,v in loc.items():
            if v[0] in('CircuitBase','CircuitBorder','CircuitBorderOut','CircuitBorderIn') or v[0].startswith('Circuit') and v[0]!='CircuitLoopStart': floor[p]+=1
        frames.append((f,d['name'],b['n'],py,[(tuple(tow(p)),v) for p,v in loc.items()],b['x'],b['y'],b['z'],b['d']))
print('corners',n)
print('pipes (corner cells *)')
for lz in range(8,-9,-1): print('%3d '%lz+' '.join(('%3d'%grid[(lx,lz)] if grid[(lx,lz)] else ('  *' if (lx,lz) in LOC[R] else '  .')) for lx in range(-8,9)))
print('other circuit pieces at pipe level')
for lz in range(8,-9,-1): print('%3d '%lz+' '.join(('%3d'%floor[(lx,lz)] if floor[(lx,lz)] else ('  *' if (lx,lz) in LOC[R] else '  .')) for lx in range(-8,9)))
import pickle; pickle.dump(frames,open('frames%d.pkl'%R,'wb'))
