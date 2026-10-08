import json,glob,collections,math
def stunt(n): return (n.startswith('StadiumPlatform') and any(k in n for k in ('LoopStart','LoopEnd','Wall')) and 'Border' not in n) or n=='StadiumCircuitLoopStart'
eps=[]
for f in sorted(glob.glob('json/*.json')):
    d=json.load(open(f))
    if d['kind']!='replay': continue
    cell={}
    for b in d['blocks']:
        for c in b['c']: cell[tuple(c)]=b['n']
    S=[s for s in d['s'] if d['race'] is None or s[0]<=d['race']+0.05]
    cur=None
    for s in S:
        c=(math.floor(s[1]/32),math.floor(s[2]/8),math.floor(s[3]/32))
        n=cell.get(c)
        if n and stunt(n):
            if cur and s[0]-cur['t1']<=0.5: cur['t1']=s[0]; cur['blocks'][n]+=1
            else:
                if cur: eps.append(cur)
                cur={'file':d['name'],'t0':s[0],'t1':s[0],'blocks':collections.Counter({n:1})}
    if cur: eps.append(cur)
    for e in eps:
        if 'S' not in e: e['S']=S
json.dump([{k:v for k,v in e.items() if k!='S'} for e in eps],open('eps_raw.json','w'))
# metrics
def at(S,t): return min(S,key=lambda s:abs(s[0]-t))
def yaw(s): return math.atan2(s[4],s[6])
out=[]
for e in eps:
    S=e['S']; seg=[s for s in S if e['t0']-0.001<=s[0]<=e['t1']+0.001]
    if e['t1']-e['t0']<0.5: continue
    a=seg[0]; b=seg[-1]
    sp=lambda s: math.sqrt(s[4]**2+s[5]**2+s[6]**2)*3.6
    # heading change: integrate yaw of horizontal velocity
    tot=0
    for p,q in zip(seg,seg[1:]):
        if math.hypot(p[4],p[6])<3 or math.hypot(q[4],q[6])<3: continue
        dy=yaw(q)-yaw(p); dy=(dy+math.pi)%(2*math.pi)-math.pi; tot+=dy
    pre=at(S,e['t0']-1.0)
    out.append(dict(file=e['file'],t0=e['t0'],dur=round(e['t1']-e['t0'],1),vin=round(sp(a)),vpre=round(sp(pre)),vmin=round(min(sp(s) for s in seg)),vout=round(sp(b)),
        climb=round(max(s[2] for s in seg)-a[2],1),drop=round(max(s[2] for s in seg)-b[2],1),turn=round(math.degrees(tot)),blocks=dict(e['blocks'])))
json.dump(out,open('eps.json','w'))
print(len(eps),len(out))
