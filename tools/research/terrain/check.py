# Decision 220: checks the tile table of terrain.py against real maps.
# Usage: python3 check.py <folder of map JSONs>, dumped with tools/research/dump/ (each block also needs sv = SubVariant, cl = IsClip).
import collections,glob,json,sys
import terrain as T
def maps():
    seen=set()
    for f in sorted(glob.glob(sys.argv[1]+'/*.json')):
        d=json.load(open(f))
        if d['uid'] not in seen: seen.add(d['uid']); yield d
C=collections.Counter; r=C(); badm=C()
O=T.O
def chk(d,lab):
    H={};mult=set()
    B=[b for b in d['blocks'] if b['n'] in('StadiumDirt','StadiumDirtBorder','StadiumDirtHill') and b['v']!=63]
    for b in B:
        k=(b['x'],b['z']); 
        if k in H: mult.add(k)
        H[k]=max(H.get(k,-9),b['y'])
    if len(mult)>.05*len(H): return
    if any(y&1 for y in H.values()): return
    for b in B:
        x,z=b['x'],b['z']
        if (x,z) in mult: continue
        m=T.blob(lambda i:H.get((x+O[i][0],z+O[i][1]),-2)>=b['y'])
        w=('StadiumDirt',0,'North') if m=='1'*8 else ('StadiumDirtBorder' if b['y']==0 else 'StadiumDirtHill',*T.TILE[m])
        g=(b['n'],b['v'],b['d'])
        sym=w[1] in(11,13) or w[0]=='StadiumDirt'
        r[lab,g==w or (sym and g[:2]==w[:2])]+=1
        if not(g==w or (sym and g[:2]==w[:2])): badm[m,w[1:],g]+=1
for d in maps(): chk(d,'tile as predicted')
print(r); print(badm.most_common(5))
