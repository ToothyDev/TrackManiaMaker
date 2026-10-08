exec(open(__import__('os').path.join(__import__('os').path.dirname(__file__),'corner-floor.py')).read().split("print('corners with both rows'")[0])
def column(cell,wx,wz,lo,hi):
    out=[];last=None
    for y in range(lo,hi):
        o=cell.get((wx,y,wz))
        if o is not last and o is not None: out.append((o['n'].replace('StadiumPlatform','').replace('Stadium',''),y-lo))
        last=o
    return out
cs=collections.Counter(); pair=collections.Counter(); rowc=collections.Counter(); match=collections.Counter()
for (f,d,cell,b,k,tow,py,y0) in corners:
    wx,wz=tow((2,0))
    cst=tuple(column(cell,wx,wz,py+5,py+40))
    cs[cst]+=1
    rows=[]
    for p in [(-1,0),(2,3)]:
        wx,wz=tow(p)
        rows.append(tuple(column(cell,wx,wz,py+5,py+40)))
    for r in rows: rowc[r]+=1
    ctop=max([y for n,y in cst] or [0]); 
    pair[(cst,rows[0],rows[1])]+=1
print('corner stacks');[print(v,k) for k,v in cs.most_common(15)]
print('row stacks next to corner');[print(v,k) for k,v in rowc.most_common(15)]
print('triples');[print(v,k) for k,v in pair.most_common(25)]
H={'Wall1':1,'Wall2':2,'Wall4':4,'WallPub2':2,'GTCurve3Wall1':1,'GTCurve3Wall2':2,'GTCurve3Wall4':4}
def tot(st):
    t=0
    for n,y in st:
        if n in H and y==t: t+=H[n]
        else: break
    return t
th=collections.Counter(); eq=collections.Counter()
for (cst,a,b),v in pair.items():
    th[tot(cst)]+=v; eq[(tot(cst),tot(a),tot(b))]+=v
print('corner heights',sorted(th.items()))
print('corner,rowA,rowB',eq.most_common(20))
