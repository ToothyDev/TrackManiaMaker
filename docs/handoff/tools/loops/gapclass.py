# Gap loops: classify each structure: front pipe, filler under/over the road hole, road level, hole height, loop end level, landing.
import re,sys
exec(open(sys.path[0]+'/gapsig.py').read().split("print('levels")[0].replace("out[sig]+=1","rows.append((g,top,d['name'][:22],vs[sig] if False else None))").replace("seen=set(); out","rows=[]; seen=set(); out"))
C=collections.Counter(); EX={}
for g,top,name,_ in rows:
    col=lambda a:''.join(g.get((a,y),'.') for y in range(0,top))
    f=col(0); b=col(-1); l=col(1)
    m=re.match(r'^([Cp]+)([wb?]*)(r?)(\.*)([wb?]*)(E+)$',f)
    if not m: C[('odd',f,b)]+=1; continue
    pipe,low,road,hole,high,E=m.groups()
    rl=len(pipe)+len(low)  # road level
    br=b.find('r'); 
    land=[y for y in range(0,top) if g.get((1,y))=='B']
    key=(pipe[0],len(pipe), 'w' if 'w' in low else ('b' if low else '-'), len(low), road or '-', len(hole), 'w' if 'w' in high else ('b' if high else '-'), len(high), 'Eat',len(f)-len(E), 'backroad',br, 'land',land[-1] if land else None)
    C[key]+=1; EX[key]=name
for k,v in C.most_common(30): print(v,k,EX.get(k,''))
