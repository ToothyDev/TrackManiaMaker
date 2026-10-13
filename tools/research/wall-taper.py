exec(open(__import__('os').path.join(__import__('os').path.dirname(__file__),'corner-floor.py')).read().split("print('corners with both rows'")[0])
H={'PlatformWall1':1,'PlatformWall2':2,'PlatformWall4':4,'PlatformWallPub2':2,'PlatformLoopEnd':4}
def stack(cell,wx,wz,py):
    t=0; names=[]
    while True:
        o=cell.get((wx,py+5+t,wz))
        if not o: break
        n=o['n'].replace('Stadium','')
        if n not in H or o['y']!=py+5+t: break
        names.append(n); t+=H[n]
    return t,names
prof=collections.Counter(); lens=collections.Counter(); byd=collections.defaultdict(collections.Counter)
ex=[]
for (f,d,cell,b,k,tow,py,y0) in corners:
    for dirv,start in [((-1,0),(-1,0)),((0,1),(2,3))]:
        hs=[]; p=start
        while True:
            wx,wz=tow(p); o=cell.get((wx,py,wz))
            if not(o and o['n']=='StadiumCircuitLoopStart' and o['y']==py): break
            hs.append(stack(cell,wx,wz,py)[0])
            p=(p[0]+dirv[0],p[1]+dirv[1])
            if len(hs)>40: break
        lens[len(hs)]+=1
        for i,h in enumerate(hs): byd[min(i,12)][h]+=1
        ex.append(tuple(hs))
print('row lengths',sorted(lens.items()))
for i in sorted(byd): print('dist',i,sorted(byd[i].items()))
c=collections.Counter(ex)
for k,v in c.most_common(40): print(v,k)
