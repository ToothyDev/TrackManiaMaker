from loops import *
import sys
typ=sys.argv[1]; lat=int(sys.argv[2])
R=json.load(open('rides2.json'))
want=collections.defaultdict(list)
for r in R:
    if r['typ']==typ and r['lat']==lat and (typ=='flat' or r['dy']>=4): want[r['map']].append(r)
out=[]
for f,d in maps(replays_only=True):
    if d['name'] not in want: continue
    cols,st=structures(d); _,S,RR=rides(d); m=colcells(cols)
    for r in want[d['name']]:
        rr=[x for x in RR if abs(S[x['i0']][0]-r['t'])<0.05][0]
        seg=S[rr['i0']:rr['i1']+1]
        v_in=sp(S[rr['i0']]); v_out=sp(S[rr['i1']])
        vmin=min(sp(s) for s in seg)
        # plan path length and 3D length
        L3=sum(math.dist(p[1:4],q[1:4]) for p,q in zip(seg,seg[1:]))
        Lp=sum(math.hypot(p[1]-q[1],p[3]-q[3]) for p,q in zip(seg,seg[1:]))
        # min speed over the 2 s after (did the car lose it / crash?)
        after=[s for s in S if seg[-1][0]<s[0]<=seg[-1][0]+1.0]
        out.append(dict(map=d['name'],vin=v_in,vout=v_out,vmin=vmin,kept=v_out/v_in,t=seg[-1][0]-seg[0][0],L3=L3,Lp=Lp,
                        vafter=sp(after[-1]) if after else None, peak=(max(s[2] for s in seg)-seg[0][2])))
def q(v,ps=(0,10,50,90)):
    v=sorted(v); return [round(v[min(len(v)-1,int(p/100*len(v)))],2) for p in ps]
print(typ,lat,'rides',len(out),'maps',len({o['map'] for o in out}))
print(' entry km/h min/p10/med/p90',q([o['vin'] for o in out]))
print(' slowest entries',sorted(round(o['vin']) for o in out)[:8])
print(' kept p10/med/p90',q([o['kept'] for o in out],(10,50,90)))
print(' min in loop km/h',q([o['vmin'] for o in out]))
print(' time s',q([o['t'] for o in out],(10,50,90)),' path m',q([o['L3'] for o in out],(10,50,90)),' plan m',q([o['Lp'] for o in out],(10,50,90)),' peak m',q([o['peak'] for o in out],(10,50,90)))
json.dump(out,open(f'drive-{typ}{lat}.json','w'))
