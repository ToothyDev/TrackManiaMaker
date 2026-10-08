import json,sys,math,re
clean=lambda s: re.sub(r'\$([0-9a-fA-F]{3}|[a-zA-Z$])','',s).replace('\ufeff','').strip()
sys.path.insert(0,'.')
from chunk import chunk
K=json.load(open('kinds.json'))
want=[('ring-in-wallride','ѕlıdє',36.4),('tube-between-pipes','Dragon',27.1),('pipe-then-ramp','яαм',45.7),
      ('ramp-then-pipe','Planet #7',15.1),('loop-then-pipe','Nitro_GO',17.3),('pipe-then-loop','Standort',40.7)]
items=[]
for k,name,t in want:
    e=[e for e in K[k] if name in clean(e['map']) and abs(e['t0']-t)<0.2][0]
    d,bl,bb,idx=chunk(e)
    items.append(dict(kind=k,map=clean(e['map']),file=d['file'],dump=e['file'],t1=e['t1'],t0=e['t0'],box=bb,vin=e['vin'],vout=e['vout'],turn=e['turn'],dy=e['dy'],names=e['names'],blocks=len(bl),idx=idx))
# first-fit packing in a 32x32 map, 1 empty cell between chunks
items.sort(key=lambda i:-(i['box'][1]-i['box'][0]+1)*(i['box'][3]-i['box'][2]+1))
occ=set()
for it in items:
    w=it['box'][1]-it['box'][0]+1; h=it['box'][3]-it['box'][2]+1
    spot=next((x,z) for z in range(33-h) for x in range(33-w) if not any((a,b) in occ for a in range(x-3,x+w+3) for b in range(z-3,z+h+3)))
    x,z=spot
    occ|={(a,b) for a in range(x,x+w) for b in range(z,z+h)}
    it['dx']=x-it['box'][0]; it['dz']=z-it['box'][2]; it['at']=(x,z,w,h)
    print(it['kind'],it['map'][:30],'at',it['at'],it['blocks'])
json.dump(items,open('plan.json','w'),ensure_ascii=False,indent=1)
