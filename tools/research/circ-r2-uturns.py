import json,glob,collections,sys
R=int(sys.argv[1]); W=2*R
seen=set(); pats=[]; 
def sym(o,py):
    if not o: return '_'
    n=o['n']
    if n=='StadiumCircuitLoopStart' and o['y']==py: return 'P'
    if n=='StadiumCircuitBase': return '.'
    if 'CircuitBorder' in n: return 'b'
    if 'Turbo' in n: return 't'
    if 'Checkpoint' in n or 'Start' in n or 'Finish' in n: return 'k'
    return '?'
for f in sorted(glob.glob('json/*.json')):
    d=json.load(open(f)); key=(d['name'],len(d['blocks']))
    if key in seen: continue
    seen.add(key)
    cell={}
    for b in d['blocks']:
        for c in b['c']: cell.setdefault(tuple(c),b)
    cs=[]
    for b in d['blocks']:
        if not b['n'].startswith('StadiumPlatformGTCurve%dWall'%R): continue
        y0=min(c[1] for c in b['c'])
        if any(cell.get((c[0],y0-1,c[2]),{}).get('n','').startswith('StadiumPlatformGTCurve') for c in b['c'] if c[1]==y0): continue
        cs.append((y0,frozenset((c[0],c[2]) for c in b['c'] if c[1]==y0)))
    for i,(ya,fa) in enumerate(cs):
        for (yb,fb) in cs[i+1:]:
            if ya!=yb: continue
            fp=fa|fb; py=ya-5
            xs=sorted({x for x,z in fp}); zs=sorted({z for x,z in fp})
            for axis in (0,1):
                A,B=(xs,zs) if axis==0 else (zs,xs)
                if not(len(A)==W and A[-1]-A[0]==W-1 and len(B)==R and B[-1]-B[0]==R-1): continue
                full=[bb for bb in B if all(((a,bb) if axis==0 else (bb,a)) in fp for a in A)]
                if len(full)!=1: continue
                end=full[0]; back=-1 if end==B[-1] else 1
                C=lambda a,k: cell.get(((A[0]+a,py,end+back*k) if axis==0 else (end+back*k,py,A[0]+a)))
                # rows k=R.. R+7 (past the corners), columns -2..W+1
                rows=[''.join(sym(C(a,k),py) for a in range(-2,W+2)) for k in range(R,R+8)]
                if not any(r[2]=='P' or r[W+1]=='P' for r in rows[:3]): continue
                pats.append((d['name'][:30],rows))
print(len(pats),'pairs on circuit pipes, maps',len({p[0] for p in pats}))
for name,rows in pats:
    print(name); print('   '+'|'.join(rows))
c=collections.Counter(r[0][3:W+1] for n,r in [(p[0],p[1]) for p in pats]); print('first row inside:',c.most_common())
c=collections.Counter(tuple(r[k][2:W+2] for k in range(4)) for n,r in pats); print(c.most_common(10))
