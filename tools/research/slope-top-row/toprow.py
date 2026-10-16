# Issue #32: walled slope end (top) rows with floor beside them: floor past each row end, what closes it. Args: <dump dir> [min row length]
import sys,collections
sys.path.insert(0,'/home/user/TrackManiaMaker/tools/research/loops')
import common; common.J=sys.argv[1]
from common import maps,DV
MINL=int(sys.argv[2]) if len(sys.argv)>2 else 1
SL=('StadiumCircuitSlope','StadiumCircuitBorderSlope')
def isfloor(n): return n.startswith('StadiumCircuit') and 'Slope' not in n and n!='StadiumCircuitPillar'
over=collections.Counter(); endpiece=collections.Counter(); floorend=collections.Counter()
rows=0; walled=0; ex=[]; lens=collections.Counter(); pair=collections.Counter()
for f,d in maps():
    C=collections.defaultdict(list)
    for b in d['blocks']: C[(b['x'],b['y'],b['z'])].append(b['n'])
    at=lambda x,y,z:C.get((x,y,z),[])
    ends=[b for b in d['blocks'] if b['n']=='StadiumCircuitSlopeEnd']
    seen=set()
    for b in ends:
        if id(b) in seen: continue
        ux,uz=DV[b['d']]; ax,az=uz,ux  # along-row axis
        same={(e['x'],e['z']) for e in ends if e['d']==b['d'] and e['y']==b['y']}
        # walk to one end
        x,z=b['x'],b['z']
        while (x-ax,z-az) in same: x,z=x-ax,z-az
        cells=[]
        while (x,z) in same: cells.append((x,z)); x,z=x+ax,z+az
        for e in ends:
            if e['d']==b['d'] and e['y']==b['y'] and (e['x'],e['z']) in cells: seen.add(id(e))
        rows+=1; y=b['y']
        # walled: a slope border within 2 cells
        ok=any(n.startswith('StadiumCircuitBorderSlope') for (cx,cz) in cells for i in range(-2,3) for j in range(-2,3) for yy in range(y-2,y+3) for n in at(cx+i,yy,cz+j))
        if not ok: continue
        beside=sum(any(isfloor(n) for n in at(cx+ux,y+1,cz+uz)) for cx,cz in cells)
        if beside<len(cells) or len(cells)<MINL: continue   # floor beside the whole row
        walled+=1; lens[len(cells)]+=1; ks=[]
        for s,(ex0,ez0) in ((-1,cells[0]),(1,cells[-1])):
            k=0; x,z=ex0+s*ax,ez0+s*az
            while any(isfloor(n) for n in at(x+ux,y+1,z+uz)): k+=1; x,z=x+s*ax,z+s*az
            ks.append(k)
            over[min(k,12)]+=1
            px,pz=ex0+s*ax,ez0+s*az
            here=sorted(set(n[14:] for yy in (y,y+1) for n in at(px,yy,pz))) or ['-']
            endpiece[(k>0,'+'.join(here)[:60])]+=1
            if k>0: floorend[sorted(set(n[14:] for n in at(x+ux-s*ax,y+1,z+uz-s*az)))[0] if at(x+ux-s*ax,y+1,z+uz-s*az) else '-']+=1
            if k>=2 and len(ex)<40: ex.append((f,b['x'],y,b['z'],b['d'],len(cells),s,k))
        pair[tuple(sorted(min(k,9) for k in ks))]+=1
print('rows',rows,'walled with floor beside whole row',walled)
print('row length',sorted(lens.items()))
print('floor past each row end (cells, 12=12+):',sorted(over.items()))
print('both ends (min,max):',pair.most_common(12))
print('piece at the row end cell (y, y+1), floor ends there=False / runs on=True:')
for k,v in endpiece.most_common(16): print(' ',k,v)
print('last floor cell where it runs on:',floorend.most_common(8))
import json; json.dump(ex,open('ex.json','w'))
