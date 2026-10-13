exec(open(__import__('os').path.join(__import__('os').path.dirname(__file__),'corner-floor.py')).read().split("print('corners with both rows'")[0])
def s(o):
    if not o: return '.'
    n=o['n'].replace('Stadium','')
    if n in('CircuitBase','PlatformRoad') or 'Turbo' in n or 'Checkpoint' in n: return '#'
    if n.startswith('CircuitBorder'): return 'b'
    if n=='CircuitLoopStart': return 'P'
    return 'o'
pat=collections.Counter()
for (f,d,cell,b,k,tow,py,y0) in corners:
    rows=[]
    for lz in range(4,0,-1):
        rows.append(''.join(s(cell.get((*[tow((lx,lz))[0]],py,tow((lx,lz))[1]))) if False else s(cell.get((tow((lx,lz))[0],py,tow((lx,lz))[1]))) for lx in range(-3,2)))
    pat[' / '.join(rows)]+=1
print('rows z=4..1, x=-3..1 (corner square starts x=0..2,z=0..2; wall along z=0 and x=2)')
for p,v in pat.most_common(30): print(v,'  ',p)
