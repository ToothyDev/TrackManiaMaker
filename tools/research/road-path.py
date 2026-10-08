import json,glob,collections,math
D=['North','East','South','West']
LOC=[(0,0),(1,0),(2,0),(2,1),(2,2)]
def rot(p,k):
    x,z=p
    for _ in range(k): x,z=-z,x
    return (x,z)
E=json.load(open('eps.json')); EP=collections.defaultdict(list)
for e in E:
    if e['climb']>=8: EP[e['file']].append(e)
for f in sorted(glob.glob('json/*.json')):
    d=json.load(open(f))
    if d['kind']!='replay' or d['name'] not in EP: continue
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
        isP=lambda p: (o:=cell.get((w(p)[0],py,w(p)[1]))) and o['n']=='StadiumPlatformLoopStart' and o['y']==py
        a=isP((-1,0)); bb=isP((2,3))
        if not (a or bb): continue
        cw={w(p) for p in LOC}
        def loc(s):
            u,v=s[1]/32-b['x']+mx-0.5, s[3]/32-b['z']+mz-0.5
            for _ in range((4-k)%4): u,v=-v,u
            return (u+0.5,v+0.5)
        for e in EP[d['name']]:
            seg=[s for s in d['s'] if e['t0']-1e-3<=s[0]<=e['t0']+e['dur']+0.06]
            if not any((math.floor(s[1]/32),math.floor(s[3]/32)) in cw and s[2]>(py+3)*8 for s in seg): continue
            print('##',d['name'][:30],'rows',a,bb,'vin',e['vin'],'vout',e['vout'],'dur',e['dur'])
            W=[s for s in d['s'] if e['t0']-2.5<=s[0]<=e['t0']+e['dur']+2.5]
            for s in W[::5]:
                u,v=loc(s); sp=math.sqrt(s[4]**2+s[5]**2+s[6]**2)*3.6
                print('   t%6.2f u%6.2f v%6.2f h%5.1f v%4.0f'%(s[0],u,v,s[2]-py*8,sp))
            break
