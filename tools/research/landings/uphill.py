# Landings on uphill road against landings on level road, not over a gap (issue 100): speed lost and how the car is thrown off again.
# python3 -I uphill.py <dump dir> <this folder> [min km/h]
import sys,glob,collections
from multiprocessing import Pool
sys.path.insert(0,sys.argv[2]); from angle import one,q
def row(lab,L):
    if not L: return
    g=lambda f: 100*sum(map(f,L))/len(L); m=lambda k,p=.5: q([r[k] for r in L],p)
    print(f"  {lab:12} n={len(L):3} maps {len({r['name'] for r in L}):2} kmh {m('kmh'):3.0f} into {m('into'):4.1f} | kept.5s {m('k05'):.2f} p25 {m('k05',.25):.2f} kept1s {m('k1'):.2f} cos {m('cos'):.2f} | <.9 {g(lambda r:r['k05']<.9 or r['respawn']):3.0f}%"
          f" | off road m/s {m('out'):4.1f} p75 {m('out',.75):4.1f} | thrown 40m+ {g(lambda r:r['hop']>40):3.0f}% hop {m('hop'):3.0f} p75 {m('hop',.75):3.0f} rise p75 {m('rise',.75):3.0f}")
if __name__=="__main__":
    with Pool(4) as p: R=[r for x in p.map(one,sorted(glob.glob(sys.argv[1]+'/*.json')),8) for r in x]
    R=[r for r in R if not r['gap'] and not r['no4'] and r['plain'] and not r['brake'] and r['slip']<8]
    for lab,L in (('uphill > 8 deg',[r for r in R if r['up']>8]),('uphill > 20 deg',[r for r in R if r['up']>20]),('level or down',[r for r in R if r['up']<=8])):
        print(lab,len(L),collections.Counter(r['on'] for r in L).most_common(5))
        for lo,hi in ((-90,5),(5,10),(10,15),(15,20),(20,25),(25,30),(30,90)): row(f'{lo}-{hi} deg',[r for r in L if lo<=r['ang']<hi])
        for lo,hi in ((-99,5),(5,10),(10,15),(15,20),(20,99)): row(f'{lo}-{hi} m/s',[r for r in L if lo<=r['into']<hi])
    print('uphill, 10 deg+ and 10 m/s+:')
    for r in sorted((r for r in R if r['up']>8 and r['ang']>10 and r['into']>10),key=lambda r:-r['into'])[:40]:
        print(f"  {r['name'][:16]:16} {r['on'][:30]:30} up {r['up']:3.0f} ang {r['ang']:3.0f} into {r['into']:4.1f} kmh {r['kmh']:3.0f} k.5 {r['k05']:.2f} k1 {r['k1']:.2f} out {r['out']:4.1f} hop {r['hop']:3.0f} rise {r['rise']:3.0f} no4 {r['no4']}")
