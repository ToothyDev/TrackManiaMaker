exec(open(__import__('os').path.join(__import__('os').path.dirname(__file__),'corner-floor.py')).read().split("print('corners with both rows'")[0])
import random
ab=collections.Counter()
SYM={'CircuitBase':'#','CircuitLoopStart':'P','CircuitBorderStraight':'|','PlatformRoad':'r'}
def sym(o):
    if not o: return '.'
    n=o['n'].replace('Stadium','')
    if n in SYM: return SYM[n]
    if n.startswith('CircuitBorder'): return 'b'
    if 'Turbo' in n: return 't'
    if n.startswith('Circuit'): return 'c'
    return 'o'
for i,(f,d,cell,b,k,tow,py,y0) in enumerate(corners[:int(sys.argv[1])]):
    print(d['name'][:40], b['n'], 'y',py)
    for lz in range(8,-3,-1):
        row=''
        for lx in range(-8,5):
            wx,wz=tow((lx,lz))
            s=sym(cell.get((wx,py,wz)))
            if (lx,lz) in LOC: s=s if s!='.' else 'C'
            row+=s
        print('  ',row)
