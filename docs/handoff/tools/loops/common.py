import json,glob,collections,math
J='json/'  # the dump of docs/handoff/tools/dump/ (one JSON per map or replay)
DV={'North':(0,1),'East':(-1,0),'South':(0,-1),'West':(1,0)}  # provisional
def maps(replays_only=False, unique=True):
    seen=set()
    for f in sorted(glob.glob(J+'*.json')):
        d=json.load(open(f))
        if replays_only and d['kind']!='replay': continue
        if unique and not replays_only:
            if d['name'] in seen: continue
            seen.add(d['name'])
        yield f,d
SH={'StadiumCircuitLoopStart':5,'StadiumPlatformLoopStart':4,'StadiumPlatformLoopEnd':4,'StadiumPlatformWall1':1,'StadiumPlatformWall2':2,'StadiumPlatformWallPub2':2,'StadiumPlatformWall4':4}
def columns(d):
    # stacks of stunt pieces in one column with the same direction, contiguous
    by=collections.defaultdict(list)
    for b in d['blocks']:
        if b['n'] in SH: by[(b['x'],b['z'])].append(b)
    cols=[]
    for (x,z),L in by.items():
        L.sort(key=lambda b:b['y'])
        cur=None
        for b in L:
            if cur and cur['d']==b['d'] and cur['top']==b['y']:
                cur['parts'].append(b['n']); cur['top']=b['y']+SH[b['n']]
            else:
                cur={'x':x,'z':z,'y':b['y'],'d':b['d'],'parts':[b['n']],'top':b['y']+SH[b['n']]}; cols.append(cur)
    return cols
F={'North':(0,1),'East':(-1,0),'South':(0,-1),'West':(1,0)}  # floor side of a pipe (measured)
def colcells(cols):
    m={}
    for i,c in enumerate(cols):
        y=c['y']
        for p in c['parts']:
            for k in range(SH[p]): m[(c['x'],y+k,c['z'])]=(i,p)
            y+=SH[p]
    return m
def kind(c):
    p=c['parts']; pipe=p[0] in ('StadiumCircuitLoopStart','StadiumPlatformLoopStart')
    le='StadiumPlatformLoopEnd' in p
    return ('S' if pipe and le else 'P' if pipe else 'T' if le else 'W')
def rides(d, gap=0.6):
    cols=columns(d); m=colcells(cols)
    S=[s for s in d['s'] if d['race'] is None or s[0]<=d['race']+0.05]
    out=[]; cur=None
    for i,s in enumerate(S):
        c=(math.floor(s[1]/32),math.floor(s[2]/8),math.floor(s[3]/32))
        hit=m.get(c) or m.get((c[0],c[1]-1,c[2]))
        if hit:
            if cur and s[0]-S[cur['i1']][0]<=gap: cur['i1']=i
            else:
                cur={'i0':i,'i1':i,'cols':[]}; out.append(cur)
            if not cur['cols'] or cur['cols'][-1]!=hit[0]: cur['cols'].append(hit[0])
    return cols,S,out
sp=lambda s: math.sqrt(s[4]**2+s[5]**2+s[6]**2)*3.6
