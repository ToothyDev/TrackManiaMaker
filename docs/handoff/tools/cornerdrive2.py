import json,glob,collections,math
D=['North','East','South','West']
LOC=[(0,0),(1,0),(2,0),(2,1),(2,2)]
def rot(p,k):
    x,z=p
    for _ in range(k): x,z=-z,x
    return (x,z)
E=json.load(open('eps.json'))
EP=collections.defaultdict(list)
for e in E:
    if e['climb']>=12: EP[e['file']].append(e)
rows=[]
for f in sorted(glob.glob('json/*.json')):
    d=json.load(open(f))
    if d['kind']!='replay' or d['name'] not in EP: continue
    cell={}
    for b in d['blocks']:
        for c in b['c']: cell[tuple(c)]=b
    corners=[]
    for b in d['blocks']:
        if not b['n'].startswith('StadiumPlatformGTCurve3Wall'): continue
        y0=min(c[1] for c in b['c'])
        if any(cell.get((c[0],y0-1,c[2]),{}).get('n','').startswith('StadiumPlatformGTCurve3Wall') for c in b['c'] if c[1]==y0): continue
        k=D.index(b['d']); R=[rot(p,k) for p in LOC]; mx=min(p[0] for p in R); mz=min(p[1] for p in R)
        py=y0-5
        def w(p,k=k,mx=mx,mz=mz,b=b): r=rot(p,k); return (r[0]-mx+b['x'], r[1]-mz+b['z'])
        a=cell.get((w((-1,0))[0],py,w((-1,0))[1])); bb=cell.get((w((2,3))[0],py,w((2,3))[1]))
        if not(a and a['n']=='StadiumCircuitLoopStart' and bb and bb['n']=='StadiumCircuitLoopStart'): continue
        cw={w(p) for p in LOC}
        corners.append((k,mx,mz,b['x'],b['z'],py,cw,b['n'][-1]))
    S=d['s']
    for e in EP[d['name']]:
        seg=[s for s in S if e['t0']-1e-3<=s[0]<=e['t0']+e['dur']+0.06]
        for (k,mx,mz,bx,bz,py,cw,h) in corners:
            if not any((math.floor(s[1]/32),math.floor(s[3]/32)) in cw and s[2]>(py+4)*8 for s in seg): continue
            def loc(s):
                u,v=s[1]/32-bx+mx-0.5, s[3]/32-bz+mz-0.5
                for _ in range((4-k)%4): u,v=-v,u
                return (round(u+0.5,1),round(v+0.5,1))
            def head(s):
                u,v=s[4],s[6]
                for _ in range((4-k)%4): u,v=-v,u
                return math.degrees(math.atan2(u,v))%360
            pre=min(S,key=lambda s:abs(s[0]-(e['t0']-1))); post=min(S,key=lambda s:abs(s[0]-(e['t0']+e['dur']+1)))
            floor_y=(py+1)*8
            tot=0; W=[s for s in S if e['t0']-1<=s[0]<=e['t0']+e['dur']+1]
            for p,q in zip(W,W[1:]):
                if math.hypot(p[4],p[6])<3: continue
                dy=math.atan2(q[4],q[6])-math.atan2(p[4],p[6]); tot+=(dy+math.pi)%(2*math.pi)-math.pi
            rows.append(dict(map=d['name'],h=h,vin=e['vin'],vout=e['vout'],turn=math.degrees(tot),pin=loc(pre),pout=loc(post),hin=head(pre),hout=head(post),peak=max(s[2] for s in seg)-floor_y,dur=e['dur']))
            break
json.dump(rows,open('cornerdrive2.json','w'))
print(len(rows))
c=collections.Counter((round(r['hin']/45)*45%360, round(r['hout']/45)*45%360) for r in rows)
for kk,v in c.most_common(10): print(v,'in',kk[0],'out',kk[1])
