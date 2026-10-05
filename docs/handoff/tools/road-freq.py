import json,glob,collections
D=['North','East','South','West']
seen=set(); maps=0; withroad=0; corners=collections.Counter(); per=[]; pairs=collections.Counter(); exs=collections.defaultdict(list)
for f in sorted(glob.glob('json/*.json')):
    d=json.load(open(f)); key=(d['name'],len(d['blocks']))
    if key in seen: continue
    seen.add(key); maps+=1
    cell={}
    for b in d['blocks']:
        for c in b['c']: cell.setdefault(tuple(c),b)
    cs=[]
    for b in d['blocks']:
        n=b['n']
        if not n.startswith('StadiumPlatformGTCurve') or not n[22].isdigit(): continue
        y0=min(c[1] for c in b['c'])
        if any(cell.get((c[0],y0-1,c[2]),{}).get('n','').startswith('StadiumPlatformGTCurve') for c in b['c'] if c[1]==y0): continue
        py=y0-4
        xs=[c[0] for c in b['c']]; zs=[c[2] for c in b['c']]
        box=[(x,z) for x in range(min(xs)-1,max(xs)+2) for z in range(min(zs)-1,max(zs)+2)]
        pipe=any((o:=cell.get((x,py,z))) and o['n']=='StadiumPlatformLoopStart' and o['y']==py for x,z in box)
        if not pipe: continue
        big=[(x,z) for x in range(min(xs)-12,max(xs)+13) for z in range(min(zs)-12,max(zs)+13)]
        road=any((o:=cell.get((x,py,z))) and o['n'].startswith('StadiumPlatformToRoad2') for x,z in big)
        if not road: continue
        R=int(n[22]); cs.append((b,y0,min(xs),min(zs),R))
    per.append(len(cs))
    if cs: withroad+=1
    for c in cs: corners[c[4]]+=1
    for i,(a,ya,ax,az,ra) in enumerate(cs):
        for (b,yb,bx,bz,rb) in cs[i+1:]:
            if ya!=yb or ra!=rb: continue
            dx,dz=bx-ax,bz-az
            if (dx==0 or dz==0) and abs(dx)+abs(dz)<=14 and (D.index(b['d'])-D.index(a['d']))%4 in (1,3):
                gap=abs(dx)+abs(dz)-ra
                pairs[(ra,gap)]+=1; exs[(ra,gap)].append(d['name'][:30])
print('maps',maps,'with a road wallride corner',withroad,'corners by radius',dict(corners))
print('corners per map (maps with any):',collections.Counter(p for p in per if p).most_common())
print('U pairs (radius, cells between):',sorted(pairs.items()))
for k,v in sorted(exs.items()): print(k,v[:5])
