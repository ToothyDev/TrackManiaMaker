import json,glob,collections,sys
D=['North','East','South','West']
seen=set(); out=[]; stat=collections.Counter()
def sym(n):
    n=n.replace('Stadium','')
    if n.startswith('PlatformGTCurve3Wall'): return 'C'
    if n=='CircuitBase': return '#'
    if n=='CircuitLoopStart': return 'P'
    if n=='CircuitBorderStraight': return '|'
    if n.startswith('CircuitBorder'): return 'b'
    if 'Turbo' in n: return 't'
    if n.startswith('Circuit'): return 'c'
    if 'Road' in n: return 'r'
    if 'Wall' in n: return 'W'
    return 'o'
for f in sorted(glob.glob('json/*.json')):
    d=json.load(open(f))
    if d['name'] in seen: continue
    seen.add(d['name'])
    at={}
    for b in d['blocks']:
        for c in b['c']: at.setdefault(tuple(c),b)
    cs=[]
    for b in d['blocks']:
        if not b['n'].startswith('StadiumPlatformGTCurve3Wall'): continue
        y0=min(c[1] for c in b['c'])
        if any(at.get((c[0],y0-1,c[2]),{}).get('n','').startswith('StadiumPlatformGTCurve3Wall') for c in b['c'] if c[1]==y0): continue
        cs.append((b,y0,frozenset((c[0],c[2]) for c in b['c'] if c[1]==y0)))
    for i,(a,ya,A) in enumerate(cs):
        for (b,yb,B) in cs[i+1:]:
            if ya!=yb or (D.index(b['d'])-D.index(a['d']))%4 not in (1,3): continue
            U=A|B
            xs=[p[0] for p in U]; zs=[p[1] for p in U]
            w,h=max(xs)-min(xs)+1,max(zs)-min(zs)+1
            if sorted((w,h))!=[3,6] or len(U)!=10: continue
            # canonical frame: s across (0..5), t depth: t=0 the full row (far end), t grows towards lanes
            x0,z0=min(xs),min(zs)
            if w==6:
                rows={zz:sum(1 for p in U if p[1]==zz) for zz in range(z0,z0+3)}
                far=max(rows,key=rows.get); sgn=1 if far==z0 else -1
                C=lambda s,t:(x0+s,far+sgn*t)
            else:
                rows={xx:sum(1 for p in U if p[0]==xx) for xx in range(x0,x0+3)}
                far=max(rows,key=rows.get); sgn=1 if far==x0 else -1
                C=lambda s,t:(far+sgn*t,z0+s)
            py=ya-5
            def g(s,t):
                c=C(s,t)
                if c in U: return 'C'
                o=at.get((c[0],py,c[1]))
                return sym(o['n']) if o else '.'
            grid=[''.join(g(s,t) for s in range(-3,9)) for t in range(0,12)]
            # inside floor, 4 middle cols s=1..4, rows t=3..10
            ins=[[g(s,t) for s in range(1,5)] for t in range(3,11)]
            pipes=sum(1 for t in range(3,9) for s in (0,5) if g(s,t)=='P')
            if pipes<4: continue
            # middle divider? cols 2,3 at rows 3..8 empty?
            mid=''.join(g(s,t) for t in range(3,9) for s in (2,3))
            out.append((d['name'],grid,mid))
print(len(out))
for n,grid,mid in out[:int(sys.argv[1])]:
    print(n[:40]); [print('   '+r) for r in grid]
