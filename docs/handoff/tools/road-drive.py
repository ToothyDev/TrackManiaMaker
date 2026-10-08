import json,glob,collections,math,statistics as st
D=['North','East','South','West']
LOC={3:[(0,0),(1,0),(2,0),(2,1),(2,2)],2:[(0,0),(1,0),(1,1)]}
RB={3:(2,3),2:(1,2)}
def rot(p,k):
    x,z=p
    for _ in range(k): x,z=-z,x
    return (x,z)
E=json.load(open('eps.json'))
EP=collections.defaultdict(list)
for e in E:
    if e['climb']>=8: EP[e['file']].append(e)
rows=[]
for f in sorted(glob.glob('json/*.json')):
    d=json.load(open(f))
    if d['kind']!='replay' or d['name'] not in EP: continue
    cell={}
    for b in d['blocks']:
        for c in b['c']: cell[tuple(c)]=b
    corners=[]
    for b in d['blocks']:
        if not b['n'].startswith('StadiumPlatformGTCurve'): continue
        R=int(b['n'][22]) if b['n'][22].isdigit() else 0
        if R not in LOC: continue
        y0=min(c[1] for c in b['c'])
        if any(cell.get((c[0],y0-1,c[2]),{}).get('n','').startswith('StadiumPlatformGTCurve') for c in b['c'] if c[1]==y0): continue
        k=D.index(b['d']); Rr=[rot(p,k) for p in LOC[R]]; mx=min(p[0] for p in Rr); mz=min(p[1] for p in Rr)
        py=y0-4
        def w(p,k=k,mx=mx,mz=mz,b=b): r=rot(p,k); return (r[0]-mx+b['x'], r[1]-mz+b['z'])
        a=cell.get((w((-1,0))[0],py,w((-1,0))[1])); bb=cell.get((w(RB[R])[0],py,w(RB[R])[1]))
        if not((a and a['n']=='StadiumPlatformLoopStart') or (bb and bb['n']=='StadiumPlatformLoopStart')): continue
        # ramp in front of either row within 10 cells?
        ramp=any(cell.get((w(p)[0],py,w(p)[1]),{}).get('n','').startswith('StadiumPlatformToRoad2') for p in [(-x,1) for x in range(1,12)]+[(R-1,z) for z in range(R,13)])
        corners.append((R,py,{w(p) for p in LOC[R]},ramp))
    S=d['s']
    for e in EP[d['name']]:
        seg=[s for s in S if e['t0']-1e-3<=s[0]<=e['t0']+e['dur']+0.06]
        for (R,py,cw,ramp) in corners:
            if not any((math.floor(s[1]/32),math.floor(s[3]/32)) in cw and s[2]>(py+4)*8-4 for s in seg): continue
            tot=0; W=[s for s in S if e['t0']-1<=s[0]<=e['t0']+e['dur']+1]
            for p,q in zip(W,W[1:]):
                if math.hypot(p[4],p[6])<3: continue
                dy=math.atan2(q[4],q[6])-math.atan2(p[4],p[6]); tot+=(dy+math.pi)%(2*math.pi)-math.pi
            sp=lambda s: math.sqrt(s[4]**2+s[5]**2+s[6]**2)*3.6
            rows.append(dict(map=d['name'],R=R,ramp=ramp,vin=e['vin'],vout=e['vout'],vmin=e['vmin'],turn=abs(math.degrees(tot)),peak=max(s[2] for s in seg)-py*8,dur=e['dur']))
            break
json.dump(rows,open('pdrive.json','w'))
def q(v): v=sorted(v); return (v[len(v)//10],v[len(v)//2],v[(9*len(v))//10]) if v else None
for R in (3,2):
  for rp in (True,False):
    X=[r for r in rows if r['R']==R and r['ramp']==rp and 60<=r['turn']<=130]
    if not X: continue
    print('R',R,'ramp',rp,'n',len(X),'maps',len({r['map'] for r in X}))
    print('  vin',q([r['vin'] for r in X]),'min vin',sorted(r['vin'] for r in X)[:4])
    print('  out/in',q([round(r['vout']/r['vin'],2) for r in X]),' peak m',q([round(r['peak']) for r in X]),' dur',q([r['dur'] for r in X]))
