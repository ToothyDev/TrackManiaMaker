import json,glob,collections
D=['North','East','South','West']
DV={'North':(0,1),'East':(-1,0),'South':(0,-1),'West':(1,0)}
def rel(o,b): return D[(D.index(o['d'])-D.index(b['d']))%4]
AB={'PlatformToRoad2':'2','PlatformToRoad2Mirror':'m','PlatformToRoad':'t','RoadMain':'r','PlatformLoopStart':'P','PlatformWallBorder':'#','PlatformRoad':'p','PlatformToRoadMain':'M'}
RA={'North':'^','East':'<','South':'v','West':'>'}
seen=set(); pats=collections.Counter(); rows_out=[]
for f in sorted(glob.glob('json/*.json')):
    d=json.load(open(f)); key=(d['name'],len(d['blocks']))
    if key in seen: continue
    seen.add(key)
    cell={}
    for b in d['blocks']:
        for c in b['c']: cell[tuple(c)]=b
    pipes={(b['x'],b['y'],b['z']):b for b in d['blocks'] if b['n']=='StadiumPlatformLoopStart'}
    done=set()
    for p,b in sorted(pipes.items()):
        if p in done: continue
        fx,fz=DV[b['d']]; ax,az=-fz,fx   # along-row axis = local West? (rot) ; local West=(1,0) for North
        # walk to start
        s=p
        while (s[0]-ax,s[1],s[2]-az) in pipes and pipes[(s[0]-ax,s[1],s[2]-az)]['d']==b['d']: s=(s[0]-ax,s[1],s[2]-az)
        row=[]; q=s
        while q in pipes and pipes[q]['d']==b['d']: row.append(q); done.add(q); q=(q[0]+ax,q[1],q[2]+az)
        def sym(c):
            o=None
            for dy in (0,-1): 
                o=cell.get((c[0],c[1]+dy,c[2]))
                if o: break
            if not o: return '.'
            a=AB.get(o['n'].replace('Stadium',''),'?')
            return (a+RA[rel(o,b)] if a in '2mtM' else a) if a!='?' else o['n'].replace('Stadium','')[:10]
        ext=[(s[0]-ax*k,s[1],s[2]-az*k) for k in (2,1)]+row+[(q[0]+ax*k,q[1],q[2]+az*k) for k in (0,1)]
        fr=' '.join(sym((c[0]+fx,c[1],c[2]+fz)) for c in ext)
        # curved wall at row ends at +4 (any cell within 1 of row ends)
        def curve(c):
            for dx in (-1,0,1):
              for dz in (-1,0,1):
                o=cell.get((c[0]+dx,c[1]+4,c[2]+dz))
                if o and 'GTCurve' in o['n']: return o['n'][-6:]
            return ''
        top=cell.get((row[0][0],row[0][1]+4,row[0][2]))
        rows_out.append(dict(map=d['name'],n=len(row),front=fr,c0=curve(row[0]),c1=curve(row[-1]),g=b['g'],top=top['n'][15:] if top and top['y']==row[0][1]+4 else ''))
json.dump(rows_out,open('an/rows.json','w'))
print(len(rows_out),'rows')
has2=[r for r in rows_out if any(t in r['front'] for t in ('2','m'))]
print('rows with ToRoad2 in front',len(has2),'maps',len({r['map'] for r in has2}))
print('row length',collections.Counter(r['n'] for r in has2).most_common())
print('with a curve at an end',sum(1 for r in has2 if r['c0'] or r['c1']))
for r in has2[:60]: print(r['n'],'|',r['front'],'|',r['c0'],r['c1'],r['top'])
