# Decision 220: solves the terrain heights under a block list (rules in the decision). Prototype; run from this folder.
import json
R=json.load(open('/home/user/TrackManiaMaker/data/raw/tmnf-blocks.json'))['blocks']
U={b['name']:b['groundUnits'] for b in R}; A={b['name']:b['airUnits'] for b in R}
O=[(0,1),(1,1),(1,0),(1,-1),(0,-1),(-1,-1),(-1,0),(-1,1)]
DN=['North','East','South','West']
BASE={'11111110':(0,'East'),'11111010':(1,'East'),'11101110':(2,'East'),'11101010':(3,'East'),'10101010':(4,'North'),'11111000':(5,'East'),'11101000':(6,'East'),
 '10111000':(7,'East'),'10101000':(8,'East'),'00111000':(9,'North'),'00101000':(10,'North'),'10001000':(11,'East'),'00100000':(12,'North'),'00000000':(13,'North')}
TILE={}
for m,(v,d) in BASE.items():
    for k in range(4): # a right turn maps (x,z)->(-z,x), i.e. mask index -2
        mm=m[2*k:]+m[:2*k]; TILE.setdefault(mm,(v,DN[(DN.index(d)+k)%4]))
def blob(f):
    m=[f(i) for i in range(8)]
    for i in (1,3,5,7):
        if not(m[i-1] and m[(i+1)%8]): m[i]=False
    return ''.join('1' if a else '0' for a in m)
# which flank each hill/border cell needs, block facing North: mask of neighbours at least as high
Nn,So,We='00111110','11100011','11111000' # low side North, South, West... (West = +x low is 10001111)
We='10001111'; Ea='11111000'
FL={'StadiumRoadDirtHillSlope':{(0,0):So},'StadiumRoadDirtHillSlope2':{(0,0):So},'StadiumRoadDirtHillSlopeGT2':{(0,1):Nn,(1,1):Nn},'StadiumRoadDirtHillSlopeGT2Bis':{(0,1):Nn,(1,1):Nn},
 'StadiumRoadDirtHillTiltStraight':{(0,0):Nn},'StadiumRoadDirtHillTiltCornerLeft':{(0,0):Nn},'StadiumRoadDirtHillTiltCornerRight':{(0,0):Nn},
 'StadiumRoadDirtHillTiltToRoadLeft':{(0,0):Nn,(1,0):Nn},'StadiumRoadDirtHillTiltToRoadRight':{(0,0):Nn,(1,0):Nn},
 'StadiumRoadDirtHillTiltCornerIn':{(0,0):'10111111',(0,1):We,(1,0):Nn},'StadiumRoadDirtHillTiltCornerOut':{(1,0):'00111000'},
 'StadiumRoadDirtHillWave':{(0,0):So,(0,1):Nn},'StadiumRoadDirtToRoadGrass':{(0,0):Nn}}
def rot(m,k): return m[2*k:]+m[:2*k]
def units(b):
    g=U[b['n']] if b['y']==1 or b.get('g') else (A[b['n']] or U[b['n']]); k=DN.index(b['d']); r=[]
    for u in g or U[b['n']]:
        x,z=u['x'],u['z']
        for _ in range(k): x,z=-z,x
        r.append((x,z,u))
    mx=min(q[0] for q in r); mz=min(q[1] for q in r)
    return [(x-mx+b['x'],b['y']+u['y'],z-mz+b['z'],u) for x,z,u in r]
def solve(blocks,patch=lambda b:False,keepgrass=False,size=32):
    need={}; flat=[]; free=[]; cells={}; why=[]
    for i,b in enumerate(blocks):
        if b['n'] not in U: continue
        k=DN.index(b['d']); low={}
        for x,y,z,u in units(b):
            if not u.get('underground'): 
                if (x,z) not in low or y<low[x,z][0]: low[x,z]=(y,u)
            cells.setdefault((x,z),[]).append((y,u.get('underground') and 'Dirt' in u['surface'],b['n'],b))
        for (x,z),(y,u) in low.items():
            s=u['surface']; h=y-1
            if s in('DirtHill','DirtBorder') and b['n'] in FL: need[x,z]=(h,rot(FL[b['n']][u['x'],u['z']],k),b['n'])
            elif s=='Dirt' or (patch(b) and s=='Grass'): need[x,z]=(h,'11111111',b['n'])
            elif b['y']==1: free.append((x,z,b['n']))
    lb={}
    def lift(c,h): 
        if lb.get(c,-2)<h: lb[c]=h
    for (x,z),(h,m,n) in need.items():
        lift((x,z),h)
        for i,(a,c) in enumerate(O):
            if m[i]=='1': lift((x+a,z+c),h)
    while True:
        H={}
        for (x,z),h in lb.items():
            r=(h+2)//2
            for a in range(-r+1,r):
                for c in range(-r+1,r):
                    v=h-2*max(abs(a),abs(c))
                    if H.get((x+a,z+c),-2)<v: H[x+a,z+c]=v
        ch=False
        for x,z,n in free:
            if H.get((x,z),-2)==0 and not all(H.get((x+a,z+c),-2)>=0 for a,c in O):
                for a,c in O: lift((x+a,z+c),0)
                ch=True
        if not ch: break
    mask=lambda x,z:blob(lambda i:H.get((x+O[i][0],z+O[i][1]),-2)>=H[x,z])
    for (x,z) in H:
        if not(0<=x<size and 0<=z<size): why.append(('map edge',)); break
    for (x,z),(h,m,n) in need.items():
        if H[x,z]!=h: why.append(('height',n))
        elif mask(x,z)!=m: why.append(('shape',n))
    out=[]
    for (x,z),h in sorted(H.items(),key=lambda t:(t[0][1],t[0][0])):
        m=mask(x,z)
        if m=='1'*8: v,d,n=0,'North','StadiumDirt'
        else: v,d=TILE[m]; n='StadiumDirtBorder' if h==0 else 'StadiumDirtHill'
        top=h+(1 if h>0 and m!='1'*8 else 0)
        for y,ug,bn,b in cells.get((x,z),()):
            if y<=top and not ug and not(bn in FL and y>=h+1): why.append(('overlap',bn)); 
        out.append(dict(n=n,x=x,y=h,z=z,d=d,v=v,sv=0,g=True,cl=False))
    return out,why,H
