import json,glob,collections
D=['North','East','South','West']
seen=set(); rel=collections.Counter(); gaps=collections.Counter(); between=collections.Counter(); ex={}
for f in sorted(glob.glob('json/*.json')):
    d=json.load(open(f))
    if d['name'] in seen: continue
    seen.add(d['name'])
    cell={}
    for b in d['blocks']:
        for c in b['c']: cell.setdefault(tuple(c),b)
    cs=[]
    for b in d['blocks']:
        if not b['n'].startswith('StadiumPlatformGTCurve3Wall'): continue
        y0=min(c[1] for c in b['c'])
        if any(cell.get((c[0],y0-1,c[2]),{}).get('n','').startswith('StadiumPlatformGTCurve3Wall') for c in b['c'] if c[1]==y0): continue
        xs=[c[0] for c in b['c']]; zs=[c[2] for c in b['c']]
        cs.append((b,y0,min(xs),min(zs)))
    for i,(a,ya,ax,az) in enumerate(cs):
        for (b,yb,bx,bz) in cs[i+1:]:
            if ya!=yb: continue
            dx,dz=bx-ax,bz-az
            if abs(dx)>14 or abs(dz)>14: continue
            r=(D.index(b['d'])-D.index(a['d']))%4
            # two corners forming a U: squares aligned on one axis, offset along the other
            if dx==0 or dz==0:
                gap=abs(dx)+abs(dz)-3
                if r in (1,3):
                    gaps[gap]+=1
                    # what's between them on the shared outer row: cells between squares
                    ex.setdefault(gap,d['name'])
print('U pairs by gap (cells between the 3x3 squares):',sorted(gaps.items()))
print(ex)
