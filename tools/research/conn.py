exec(open(__import__('os').path.join(__import__('os').path.dirname(__file__),'corner-floor.py')).read().split("print('corners with both rows'")[0])
import collections
print('corners',len(corners))
WIN=[(lx,lz) for lx in range(-12,7) for lz in range(-5,13)]
res=collections.Counter(); sepkind=collections.Counter()
def fill(start,occ,diag):
    seen={start}; st=[start]
    nb=[(1,0),(-1,0),(0,1),(0,-1)]+([(1,1),(1,-1),(-1,1),(-1,-1)] if diag else [])
    while st:
        p=st.pop()
        for dx,dz in nb:
            q=(p[0]+dx,p[1]+dz)
            if q in occ and q not in seen: seen.add(q); st.append(q)
    return seen
ex=[]
for (f,d,cell,b,k,tow,py,y0) in corners:
    occ={}
    for p in WIN:
        o=cell.get((*[tow(p)[0]],py,tow(p)[1]))
        if o: occ[p]=o['n'].replace('Stadium','')
    # entry lane cell beside the right row: (1,4) or (0,4); exit lane: (-3,1)/(-3,2)
    A=[p for p in [(1,4),(0,4),(1,5),(0,5)] if p in occ and 'LoopStart' not in occ[p]]
    B=[p for p in [(-3,1),(-3,2),(-4,1),(-4,2)] if p in occ and 'LoopStart' not in occ[p]]
    if not A or not B: res['no lanes']+=1; continue
    r4=fill(A[0],occ,False); r8=fill(A[0],occ,True)
    if B[0] in r4: res['4-connected']+=1; key='4'
    elif B[0] in r8: res['diag only']+=1; key='8'
    else: res['separate']+=1; key='s'
    ex.append((key,d['name'],b['n'],occ))
print(res)
SYM={'CircuitBase':'#','CircuitLoopStart':'P','CircuitBorderStraight':'|'}
def sym(n):
    if n is None: return '.'
    if n in SYM: return SYM[n]
    if n.startswith('CircuitBorder'): return 'b'
    if 'Turbo' in n: return 't'
    if n.startswith('Circuit'): return 'c'
    if 'Road' in n: return 'r'
    return 'o'
import sys
want=sys.argv[1] if len(sys.argv)>1 else '4'
for key,name,bn,occ in ex:
    if key!=want: continue
    print(name[:40],bn)
    for lz in range(8,-3,-1):
        print('   '+''.join('C' if (lx,lz) in LOC and (lx,lz) not in occ else sym(occ.get((lx,lz))) for lx in range(-8,5)))
