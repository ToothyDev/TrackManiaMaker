import json,glob,collections
D=['North','East','South','West']
SY={'StadiumPlatformLoopStart':'P','StadiumPlatformToRoad2':'2','StadiumPlatformToRoad2Mirror':'m'}
seen=set(); shown=0
for f in sorted(glob.glob('json/*.json')):
    d=json.load(open(f)); key=(d['name'],len(d['blocks']))
    if key in seen: continue
    seen.add(key)
    cell={}
    for b in d['blocks']:
        for c in b['c']: cell.setdefault(tuple(c),b)
    cs=[]
    for b in d['blocks']:
        n=b['n']
        if not n.startswith('StadiumPlatformGTCurve') or not n[22].isdigit(): continue
        y0=min(c[1] for c in b['c'])
        if any(cell.get((c[0],y0-1,c[2]),{}).get('n','').startswith('StadiumPlatformGTCurve') for c in b['c'] if c[1]==y0): continue
        py=y0-4; xs=[c[0] for c in b['c']]; zs=[c[2] for c in b['c']]
        box=[(x,z) for x in range(min(xs)-1,max(xs)+2) for z in range(min(zs)-1,max(zs)+2)]
        if not any((o:=cell.get((x,py,z))) and o['n']=='StadiumPlatformLoopStart' and o['y']==py for x,z in box): continue
        big=[(x,z) for x in range(min(xs)-12,max(xs)+13) for z in range(min(zs)-12,max(zs)+13)]
        if not any((o:=cell.get((x,py,z))) and o['n'].startswith('StadiumPlatformToRoad2') for x,z in big): continue
        cs.append((b,y0,min(xs),min(zs),int(n[22])))
    for i,(a,ya,ax,az,ra) in enumerate(cs):
        for (b,yb,bx,bz,rb) in cs[i+1:]:
            if ya!=yb or ra!=rb: continue
            dx,dz=bx-ax,bz-az
            if (dx==0 or dz==0) and abs(dx)+abs(dz)<=ra+2 and (D.index(b['d'])-D.index(a['d']))%4 in (1,3):
                py=ya-4; cx,cz=(ax+bx)//2,(az+bz)//2
                print('##',d['name'][:40],'radius',ra,'gap',abs(dx)+abs(dz)-ra, 'at',ax,az,bx,bz)
                for z in range(cz+12,cz-13,-1):
                    row=''
                    for x in range(cx+10,cx-11,-1):
                        o=cell.get((x,py,z)); s='.'
                        if o: s=SY.get(o['n'], 'r' if 'Road' in o['n'] else ('#' if 'Border' in o['n'] or 'Circuit' in o['n'] or 'PlatformBase' in o['n'] else '?'))
                        if any((t:=cell.get((x,y,z))) and 'GTCurve' in t['n'] for y in range(py+1,py+12)): s='C'
                        row+=s
                    print('%4d '%z+row)
