# Gap loops' arrow signs (task L2): the StadiumPlatformWallPub2 skins on each lane-0 gap loop's low column (the one with the
# hole: T over a pipe) and high column, per structure (unique maps) and per ride (replays, up = low column driven first).
# Needs the dump with skins (field s). Run from the folder holding json/ with PYTHONPATH=tools/research/loops.
from loops import *
def sk(s):
    if s is None: return 'none'
    b=s.replace('\\','/').split('/')[-1]; l=b.lower()
    if b.startswith('Sign') and b.endswith('.bik'): return b[:-4]
    if 'up' in l: return 'dl-up'
    if 'down' in l: return 'dl-down'
    return 'advert'
def side(d,cols,i,top):
    c=cols[i]; return [ (b['y'],sk(b.get('s'))) for b in d['blocks'] if b['n']=='StadiumPlatformWallPub2' and b['x']==c['x'] and b['z']==c['z'] and b['y']<top]
def gaps(d):
    cols,st=structures(d); out=[]
    for s in st:
        if not (s['gap']>0 or s['bgap']>0) or s['lat']!=0: continue
        lo,hi=(s['front'],s['back']) if s['gap']>0 else (s['back'],s['front'])
        out.append((s,lo,hi,side(d,cols,lo,cols[lo]['top']),side(d,cols,hi,cols[hi]['top'])))
    return cols,st,out
lab=lambda L: '+'.join(sorted({x for _,x in L})) or 'no-pub-wall'
# 1) structures in unique maps
C=collections.Counter(); M=collections.defaultdict(set); seen=set()
for f,d in maps():
    _,_,G=gaps(d)
    for s,lo,hi,L,H in G:
        C[('low',lab(L),'high',lab(H))]+=1; M[('low',lab(L),'high',lab(H))].add(d['name'])
print('gap loops (lat 0) in unique maps/replays:',sum(C.values()))
for k,v in C.most_common(20): print(' ',v,'loops',len(M[k]),'maps',k)
# 2) rides: direction vs low-side sign
R=collections.Counter(); RM=collections.defaultdict(set)
for f,d in maps(replays_only=True):
    cols,st,G=gaps(d); _,S,RR=rides(d)
    for r in RR:
        for s,lo,hi,L,H in G:
            if lo in r['cols'] and hi in r['cols']:
                typ='up' if r['cols'].index(lo)<r['cols'].index(hi) else 'down'
                k=(typ,'low',lab(L),'high',lab(H)); R[k]+=1; RM[k].add(d['name']); break
print('rides (all replays, not deduped):',sum(R.values()))
for k,v in sorted(R.items(),key=lambda x:(x[0][0],-x[1])): print(' ',v,'rides',len(RM[k]),'maps',k)
