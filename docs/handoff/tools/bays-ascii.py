import json,glob,collections,sys
D=['North','East','South','West']
seen=set(); shown=0
SYM={'CircuitBase':'#','CircuitLoopStart':'P','CircuitBorderStraight':'|','PlatformRoad':'r'}
def sym(o,y):
    if not o: return '.'
    n=o['n'].replace('Stadium','')
    if n.startswith('PlatformGTCurve3Wall'): return 'C'
    if o['y']!=y and not n.startswith('Circuit'): return '.'
    if n in SYM: return SYM[n]
    if n.startswith('CircuitBorder'): return 'b'
    if 'Turbo' in n: return 't'
    if n.startswith('Circuit'): return 'c'
    return 'o'
for f in sorted(glob.glob('json/*.json')):
    d=json.load(open(f))
    if d['name'] in seen: continue
    seen.add(d['name'])
    col={}
    for b in d['blocks']:
        for c in b['c']: col.setdefault((c[0],c[2]),{})[c[1]]=b
    cs=[]
    for b in d['blocks']:
        if not b['n'].startswith('StadiumPlatformGTCurve3Wall'): continue
        cs.append((b,min(c[1] for c in b['c']),min(c[0] for c in b['c']),min(c[2] for c in b['c'])))
    for i,(a,ya,ax,az) in enumerate(cs):
        for (b,yb,bx,bz) in cs[i+1:]:
            if ya!=yb or (D.index(b['d'])-D.index(a['d']))%4 not in (1,3): continue
            dx,dz=bx-ax,bz-az
            if not ((dx==0 and abs(dz)==3) or (dz==0 and abs(dx)==3)): continue
            py=ya-5
            near=sum(1 for x in range(min(ax,bx)-2,max(ax,bx)+5) for z in range(min(az,bz)-2,max(az,bz)+5) if (col.get((x,z),{}).get(py) or {}).get('n')=='StadiumCircuitLoopStart')
            if near<2: continue
            if shown>=int(sys.argv[1]): sys.exit()
            shown+=1
            py=ya-5
            print(d['name'][:40],'corners at',(ax,az),(bx,bz),'y',py)
            x0,z0=min(ax,bx)-6,min(az,bz)-6
            for z in range(z0+16,z0-1,-1):
                row=''
                for x in range(x0,x0+16):
                    c=col.get((x,z),{})
                    if any(v['n'].startswith('StadiumPlatformGTCurve3Wall') and yy>=py for yy,v in c.items()): row+='C'; continue
                    row+=sym(c.get(py),py)
                print('  ',row)
