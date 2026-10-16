# Replays: where the car crosses a walled slope end row (top row) going downhill sideways; row cells behind the crossing
import sys,collections,math
sys.path.insert(0,'/home/user/TrackManiaMaker/tools/research/loops')
import common; common.J=sys.argv[1]
from common import maps,DV,sp
def isfloor(n): return n.startswith('StadiumCircuit') and 'Slope' not in n and 'Pillar' not in n
behind=collections.Counter(); ahead=collections.Counter(); floorbehind=collections.Counter(); alone=collections.Counter(); wraps=[]; ex=[]; closer=collections.Counter(); n=0; ang=[]
for f,d in maps(replays_only=True):
    C=collections.defaultdict(list)
    for b in d['blocks']: C[(b['x'],b['y'],b['z'])].append(b['n'])
    ends=[b for b in d['blocks'] if b['n']=='StadiumCircuitSlopeEnd']
    rowof={}
    for b in ends:
        if (b['x'],b['y'],b['z']) in rowof: continue
        ux,uz=DV[b['d']]; ax,az=uz,ux
        same={(e['x'],e['z']) for e in ends if e['d']==b['d'] and e['y']==b['y']}
        x,z=b['x'],b['z']
        while (x-ax,z-az) in same: x,z=x-ax,z-az
        cells=[]
        while (x,z) in same: cells.append((x,z)); x,z=x+ax,z+az
        y=b['y']
        walled=any(m.startswith('StadiumCircuitBorderSlope') for (cx,cz) in cells for i in range(-2,3) for j in range(-2,3) for yy in range(y-2,y+3) for m in C[(cx+i,yy,cz+j)])
        r=dict(cells=cells,y=y,u=(ux,uz),a=(ax,az),walled=walled,hit=False)
        for cx,cz in cells: rowof[(cx,y,cz)]=r
    S=d['s']; S=[s for s in S if d['race'] is None or s[0]<=d['race']+0.05]
    for i in range(1,len(S)):
        s=S[i]; c=(math.floor(s[1]/32),math.floor(s[2]/8),math.floor(s[3]/32))
        r=None
        for dy in (0,1,-1):
            r=rowof.get((c[0],c[1]+dy,c[2]))
            if r: break
        if not r or r['hit'] or not r['walled'] or len(r['cells'])<2: continue
        # came from the uphill side, ~0.3 s earlier
        j=max(0,i-6); p=S[j]; pc=(math.floor(p[1]/32),math.floor(p[3]/32))
        ux,uz=r['u']; ax,az=r['a']
        if (pc[0]-c[0])*ux+(pc[1]-c[2])*uz<1: continue
        va=s[4]*ax+s[6]*az; vu=s[4]*ux+s[6]*uz
        if vu>=0: continue
        r['hit']=True; n+=1
        cells=r['cells']; k=cells.index((c[0],c[2]))
        b_,a_=(k,len(cells)-1-k) if va>0 else (len(cells)-1-k,k)
        behind[min(b_,10)]+=1; ahead[min(a_,10)]+=1
        ang.append(round(math.degrees(math.atan2(-vu,abs(va)))))
        # floor at the upper level beside the row, behind its end along the travel direction
        e=cells[0] if va>0 else cells[-1]; sg=-1 if va>0 else 1; kk=0; x,z=e[0]+sg*ax,e[1]+sg*az
        while any(isfloor(m) for m in C[(x+ux,r['y']+1,z+uz)]) and kk<30: kk+=1; x,z=x+sg*ax,z+sg*az
        floorbehind[min(kk,10)]+=1
        # top row cells behind the crossing with no slope row right below (downhill neighbour)
        lone=0; cs=cells[:k][::-1] if va>0 else cells[k+1:]
        for cx,cz in cs:
            if any('Slope' in m and 'Border' not in m for yy in range(r['y']-3,r['y']+1) for m in C[(cx-ux,yy,cz-uz)]): continue
            lone+=1
        alone[(min(len(cs),5),min(lone,5))]+=1
        if kk>0: wraps.append((f,e[0],r['y'],e[1],ux,uz,ax*(-sg),az*(-sg)))
        px,pz=e[0]+sg*ax,e[1]+sg*az; closer[(kk>0,'+'.join(sorted(set(m[14:] for yy in (r['y'],r['y']+1) for m in C[(px,yy,pz)]))) or '-')]+=1
        if len(ex)<15: ex.append((d['name'][-18:],len(cells),b_,a_,kk,round(sp(s)),ang[-1]))
print('crossings',n)
print('row cells behind the crossing cell:',sorted(behind.items()))
print('row cells ahead of it:',sorted(ahead.items()))
print('floor past the row end behind the car:',sorted(floorbehind.items()))
print('crossing angle off the row (deg), sorted:',sorted(ang))
import json; json.dump(wraps,open('wraps.json','w'))
print('(cells behind, of them with no slope row below):',sorted(alone.items()))
print('row end behind the car (floor runs on?, piece):',closer.most_common())
