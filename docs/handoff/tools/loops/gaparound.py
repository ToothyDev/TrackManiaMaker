# Gap loops: what lies around the structure (lateral -1..1, a -4..4) at the entry level 0 and at the exit floor level r-1.
from loops import *
import sys
typ=sys.argv[1]; lat=0
R=json.load(open('rides2.json'))
want={(r['map'],r['t']) for r in R if r['typ']==typ and r['lat']==lat}
def ch(names):
    if not names: return '.'
    for n in names:
        if 'Loop' in n or n.startswith('PlatformWall') and 'Border' not in n: return 'Q'
    for n in names:
        if 'WallBorder' in n: return 'w'
    for n in names:
        if 'Border' in n: return 'b'
    for n in names:
        if n.startswith('Circuit') or n.startswith('Platform') or n.startswith('Road'): return 'F'
    return 'x'
cc={k:collections.defaultdict(collections.Counter) for k in ('entry','exit')}
seen=set(); n=0
for f,d in maps(replays_only=True):
    if d['name'] in seen: continue
    rs=[t for (m,t) in want if m==d['name']]
    if not rs: continue
    seen.add(d['name'])
    cols,st=structures(d); _,S,RR=rides(d)
    occ=collections.defaultdict(list)
    for b in d['blocks']:
        for c in b['c']: occ[tuple(c)].append(b['n'].replace('Stadium',''))
    done=set()
    for t in rs:
        rr=[x for x in RR if abs(S[x['i0']][0]-t)<0.05][0]
        ss=[s for s in st if s['front'] in rr['cols'] and s['back'] in rr['cols'] and abs(s['lat'])==lat]
        s=ss[0]; low=s['front'] if s['gap']>0 else s['back']
        E=cols[low]; fx,fz=F[E['d']]
        P=max([c for c in cols if c['x']==E['x'] and c['z']==E['z'] and c['top']<=E['y'] and kind(c)=='P'],key=lambda c:c['top']); base=P['y']
        if P['parts'][0]!='StadiumCircuitLoopStart' or (E['x'],E['z']) in done: continue
        done.add((E['x'],E['z']))
        X=cols[s['back'] if low==s['front'] else s['front']]
        if X['parts'][0]!='StadiumPlatformLoopStart': continue
        r=X['y']-base; n+=1
        for a in range(-4,5):
            for l in (-1,0,1):
                wx=E['x']-fx*a+fz*l; wz=E['z']-fz*a-fx*l
                cc['entry'][(a,l)][ch(occ.get((wx,base,wz),[]))]+=1
                cc['exit'][(a,l)][ch(occ.get((wx,base+r-1,wz),[]))]+=1
print('structures',n,' (a>0 past the front pipe, l lateral)')
for k in ('entry','exit'):
    print(k)
    for a in range(4,-5,-1):
        print(' a',a,'  '.join(f"l{l}:"+','.join(f'{c}{v}' for c,v in cc[k][(a,l)].most_common(3)).ljust(16) for l in (-1,0,1)))
