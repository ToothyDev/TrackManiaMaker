import json,glob,collections,sys
D=['North','East','South','West']
LOC={'3':[(0,0),(1,0),(2,0),(2,1),(2,2)],'2':[(0,0),(1,0),(1,1)]}
def rot(p,k):
    x,z=p
    for _ in range(k): x,z=-z,x
    return (x,z)
R=int(sys.argv[1]) if len(sys.argv)>1 else 3
pipes=collections.Counter(); ramps=collections.Counter(); road=collections.Counter(); n=0; seen=set(); both=0; frames=[]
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
        k=D.index(b['d']); L=LOC[str(R)]; Rr=[rot(p,k) for p in L]; mx=min(p[0] for p in Rr); mz=min(p[1] for p in Rr)
        tow=lambda p:(rot(p,k)[0]-mx+b['x'], rot(p,k)[1]-mz+b['z'])
        if sorted(tow(p) for p in L)!=sorted({(c[0],c[2]) for c in b['c']}): print('bad'); continue
        py=y0-4; loc={}
        for lx in range(-12,14):
            for lz in range(-12,14):
                wx,wz=tow((lx,lz)); o=cell.get((wx,py,wz))
                if o and o['y']==py: loc[(lx,lz)]=(o['n'].replace('Stadium',''),D[(D.index(o['d'])-k)%4])
        P=[(p,v[1]) for p,v in loc.items() if v[0]=='PlatformLoopStart']
        if not any(abs(p[0])<=4 and abs(p[1])<=4 for p,_ in P): continue
        n+=1
        for p,dd in P: pipes[(p,dd)]+=1
        for p,v in loc.items():
            if v[0].startswith('PlatformToRoad2'): ramps[(p,v[0][15:] or '2',v[1])]+=1
            if v[0].startswith('RoadMain'): road[p]+=1
        frames.append((f,d['name'],loc))
print('corners',n)
grid=collections.Counter()
for (p,dd),v in pipes.items(): grid[p]+=v
print('pipe cells (x right->, z up), corner wall cells marked by *')
for lz in range(10,-11,-1):
    print('%3d '%lz+' '.join(('%3d'%grid[(lx,lz)] if grid[(lx,lz)] else ('  *' if (lx,lz) in LOC[str(R)] else '  .')) for lx in range(-10,11)))
print('pipe facings near corner'); [print(v,k) for k,v in pipes.most_common(16)]
print('ramps'); [print(v,k) for k,v in ramps.most_common(20)]
print('road');
for lz in range(10,-11,-1): print('%3d '%lz+' '.join('%3d'%road[(lx,lz)] if road[(lx,lz)] else '  .' for lx in range(-10,11)))
import pickle; pickle.dump(frames,open('an/frames%d.pkl'%R,'wb'))
