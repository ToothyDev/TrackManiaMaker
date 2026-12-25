# Writes demo.json, the block list of demos/dirt-terrain; then `dotnet run --project write -- demo.json demo.Challenge.Gbx`.
import json; import terrain as T
cat={b['id']:b for b in json.load(open('/home/user/TrackManiaMaker/data/catalog/Stadium.json'))['blocks']}
DN=T.DN; SD={'North':(0,1),'East':(-1,0),'South':(0,-1),'West':(1,0)}
def placed(b,x,y,z,k):
    def tr(a,c):
        for _ in range(k): a,c=-c,a
        return a,c
    cs=[tr(c['x'],c['z']) for c in b['cells']]; mx=min(c[0] for c in cs); mz=min(c[1] for c in cs)
    cells=[(tr(c['x'],c['z'])[0]-mx+x,c['y']+y,tr(c['x'],c['z'])[1]-mz+z) for c in b['cells']]
    con=[((tr(c['x'],c['z'])[0]-mx+x,c['y']+y,tr(c['x'],c['z'])[1]-mz+z),DN[(DN.index(c['side'])+k)%4],c['type']) for c in b['connectors']]
    return cells,con
occ={}; blocks=[]; cur=None
def put(id,entry=None,grass=False,start=None):
    """entry = index of the connector driven in through"""
    global cur
    b=cat[id]
    if start: x,y,z,k=start; cells,con=placed(b,x,y,z,k); ex=0; ent=None
    else:
        cell,side,typ=cur; opp=DN[(DN.index(side)+2)%4]; t=(cell[0]+SD[side][0],cell[1],cell[2]+SD[side][1])
        for k in range(4):
            cells,con=placed(b,0,0,0,k)
            if con[entry][1]==opp: break
        assert con[entry][2]==typ,(id,con[entry][2],typ)
        dx,dy,dz=(t[i]-con[entry][0][i] for i in range(3)); x,y,z=dx,dy,dz
        cells,con=placed(b,x,y,z,k); ex=1-entry
    for c in cells:
        assert c not in occ,(id,c,occ[c]); occ[c]=id
    blocks.append(dict(n=b['gameName'],x=x,y=y,z=z,d=DN[k],v=b.get('variant',0),sv=0,g=True,cl=False,id=id,grass=grass))
    if len(con)>1 or start: cur=con[ex] if len(con)>1 else con[0]
    print(id,(x,y,z),DN[k],'->',cur)
C1=[{'x':0,'y':0,'z':0,'side':s,'type':'StadiumRoadDirtClip'} for s in('South','North')]
cat['trg']={'gameName':'StadiumRoadDirtToRoadGrass','cells':[{'x':0,'y':0,'z':0}],'connectors':C1}
_put=put
def ci(id,side): return [c['side'] for c in cat[id]['connectors']].index(side)
F='dirt-fence-straight'
put('road-start',start=(26,1,3,0))
put('dirt-to-road',0); put('trg',1)
for q in (F,'dirt-wave2',F,'dirt-wave1',F,'dirt-hill-wave',F): put(q,0)
def pick(id,want,**k):
    """the entry that leaves towards `want`"""
    import copy
    global cur,blocks
    for e in (0,1):
        s=(cur,len(blocks),dict(occ))
        put(id,e,**k)
        if cur[1]==want: return
        cur=s[0]; del blocks[s[1]:]; occ.clear(); occ.update(s[2])
    assert 0,id
pick('dirt-fence-corner','East')
put(F,0); put('dirt-hill-slope2',0); put('dirt-straight',0); put(F,0); put('dirt-hill-slope2',1); put(F,0)
pick('dirt-fence-corner','South'); put(F,0)
def tilt(**k):
    global cur
    def flip(): 
        global cur
        cur=(cur[0],cur[1],{'StadiumRoadDirtHillTiltClipLeft':'StadiumRoadDirtHillTiltClipRight','StadiumRoadDirtHillTiltClipRight':'StadiumRoadDirtHillTiltClipLeft'}.get(cur[2],cur[2]))
    a='dirt-hill-tilt-to-dirt-right'; put(a,ci(a,'East'),**k); flip()
    a='dirt-hill-tilt-straight'
    for _ in range(2): put(a,ci(a,'East'),**k); flip()
    a='dirt-hill-tilt-to-dirt-left'; put(a,ci(a,'East'),**k)
tilt(); put(F,0); put('trg',0); put('dirt-to-road',1)
pick('road-corner','East'); put('road-straight',0)
g=dict(grass=True)
put('dirt-to-road',0); put('dirt-hill-slope2',0,**g); put('dirt-hill-slope2',1,**g); put(F,0,**g); tilt(**g); put('dirt-to-road',1); put('road-finish',0)
on=[b for b in blocks if not b['grass']]
o,why,H=T.solve(on,lambda b:'RoadDirt' in b['n'] and b['n'] not in('StadiumRoadDirtToRoad',))
print('terrain',len(o),'problems',set(why))
for z in range(18,0,-1): print('%2d '%z+''.join({None:' .',0:' 0',2:' 2',4:' 4'}[H.get((x,z))] for x in range(31,-1,-1)))
occc={(c[0],c[2]) for c,i in occ.items() if c[1]==1}
print([ (k) for k in H if k in {(b['x'],b['z']) for b in blocks if b['grass']}])
SV={('StadiumDirtBorder',5):6,('StadiumDirtBorder',9):2,('StadiumDirtBorder',11):2,('StadiumDirtHill',11):4}
for b in blocks+o: b['sv']=2 if b['n'] in('StadiumRoadDirt','StadiumRoadMain') else (b['x']*7+b['z']*13)%SV.get((b['n'],b['v']),1)
json.dump([{k:v for k,v in b.items() if k not in('id','grass')} for b in blocks+o],open('demo.json','w'))
