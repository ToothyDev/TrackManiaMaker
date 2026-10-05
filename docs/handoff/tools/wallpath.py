# The car's path round radius-3 corner walls with circuit quarter pipes on both sides (decision 149): per replay run
# (eps.json from ride.py), its samples from 1.5 s before to 1.5 s after, in the corner's frame (cells; the curve about
# (0, 3), radius 3), written to wallpath.json for wallpath-stats.py. Run in the dump directory.
import json,glob,collections,math,statistics as st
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
runs=[]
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
        corners.append((k,mx,mz,b['x'],b['z'],py,{w(p) for p in LOC},b['n']))
    S=d['s']
    for e in EP[d['name']]:
        seg=[s for s in S if e['t0']-1e-3<=s[0]<=e['t0']+e['dur']+0.06]
        for (k,mx,mz,bx,bz,py,cw,nm) in corners:
            if not any((math.floor(s[1]/32),math.floor(s[3]/32)) in cw and s[2]>(py+4)*8 for s in seg): continue
            def loc(s):
                u,v=s[1]/32-bx+mx-0.5, s[3]/32-bz+mz-0.5
                du,dv=s[4],s[6]
                for _ in range((4-k)%4): u,v=-v,u; du,dv=-dv,du
                return [u+0.5,v+0.5,(s[2]-(py+1)*8),du,dv,s[5],s[0]]
            W=[loc(s) for s in S if e['t0']-1.5<=s[0]<=e['t0']+e['dur']+1.5]
            # orient: entry along x=2 row moving -v
            h0=math.degrees(math.atan2(W[0][3],W[0][4]))%360
            if 45<=h0<157.5 and not (h0>112.5):  # ~90: entering along z=0 row moving +u
                W=[[3-p[1],3-p[0],p[2],-p[4],-p[3],p[5],p[6]] for p in W]
            elif 112.5<=h0<157.5:
                # 135: decide by position: which row closer at start
                p=W[0]
                if p[1]<p[0]-0: W=[[3-p[1],3-p[0],p[2],-p[4],-p[3],p[5],p[6]] for p in W]
            runs.append(dict(map=d['name'],wall=nm,vin=e['vin'],vout=e['vout'],P=W))
            break
json.dump(runs,open('wallpath.json','w'))
print(len(runs))
