import json,glob,collections
D=['North','East','South','West']
LOC=[(0,0),(1,0),(2,0),(2,1),(2,2)]
H={'StadiumPlatformWall1':1,'StadiumPlatformWall2':2,'StadiumPlatformWall4':4,'StadiumPlatformWallPub2':2,'StadiumPlatformGTCurve3Wall1':1,'StadiumPlatformGTCurve3Wall2':2,'StadiumPlatformGTCurve3Wall4':4}
def rot(p,k):
    x,z=p
    for _ in range(k): x,z=-z,x
    return (x,z)
seen=set(); prof=collections.Counter(); ch=collections.Counter(); rowlen=collections.Counter(); ramp_at=collections.Counter(); n=0; under=collections.Counter(); loopend=0
for f in sorted(glob.glob('json/*.json')):
    d=json.load(open(f)); key=(d['name'],len(d['blocks']))
    if key in seen: continue
    seen.add(key)
    cell={}
    for b in d['blocks']:
        for c in b['c']: cell[tuple(c)]=b
    for b in d['blocks']:
        if not b['n'].startswith('StadiumPlatformGTCurve3Wall'): continue
        y0=min(c[1] for c in b['c'])
        if any(cell.get((c[0],y0-1,c[2]),{}).get('n','').startswith('StadiumPlatformGTCurve') for c in b['c'] if c[1]==y0): continue
        k=D.index(b['d']); Rr=[rot(p,k) for p in LOC]; mx=min(p[0] for p in Rr); mz=min(p[1] for p in Rr)
        def w(p): r=rot(p,k); return (r[0]-mx+b['x'], r[1]-mz+b['z'])
        py=y0-4
        def at(p,y): q=w(p); return cell.get((q[0],y,q[2] if False else q[1]))
        a=at((-1,0),py); bb=at((2,3),py)
        if not(a and a['n']=='StadiumPlatformLoopStart' and a['y']==py and bb and bb['n']=='StadiumPlatformLoopStart' and bb['y']==py): continue
        n+=1
        # corner stack
        h=0;y=y0
        while True:
            o=at((0,0),y)
            if o and o['y']==y and o['n'] in H: h+=H[o['n']]; y+=H[o['n']]
            else: break
        ch[h]+=1
        for e in ((0,0),(2,2)):
            o=at(e,py); under[o['n'][7:] if o and o['y']==py else None]+=1
        for cells,rampcells in (([(-j,0) for j in range(1,16)],[(-j,1) for j in range(1,16)]),([(2,2+j) for j in range(1,16)],[(1,2+j) for j in range(1,16)])):
            hs=[]
            for p in cells:
                o=at(p,py)
                if not(o and o['n']=='StadiumPlatformLoopStart' and o['y']==py): break
                s=0;y=py+4
                while True:
                    q=at(p,y)
                    if q and q['y']==y and q['n'] in H: s+=H[q['n']]; y+=H[q['n']]
                    else:
                        if q and q['y']==y and q['n']=='StadiumPlatformLoopEnd': loopend+=1
                        break
                hs.append(s)
            rowlen[len(hs)]+=1
            prof[(h,tuple(hs))]+=1
            ri=[j for j,p in enumerate(rampcells[:len(hs)+2]) if (o:=at(p,py)) and o['n'].startswith('StadiumPlatformToRoad2')]
            ramp_at[(len(hs), tuple(ri))]+=1
print('corners with both rows',n); print('corner height',sorted(ch.items())); print('under curve ends',under.most_common(5)); print('row len',sorted(rowlen.items())); print('loopend on row pipes',loopend)
print('profiles (corner h, wall heights from corner outwards)'); [print(v,k) for k,v in prof.most_common(25)]
print('ramp cell indices (row len, idx from corner)'); [print(v,k) for k,v in ramp_at.most_common(20)]
