# Task 10.7e: every 2-wide (lane-swap) loop ride, whatever rides2.py called it (flat / up / down): the climb (car level on the
# exit lane's floor cell past the exit pipe minus on the entry lane's floor cell before the entry pipe), drive.py's entry speed
# and kept share (ride start / end), steppath.py's path (entry floor cell to exit floor cell).
import sys; sys.path.insert(0,'/home/user/TrackManiaMaker/docs/handoff/tools/loops')
from loops import *
R=json.load(open('rides2.json'))
want=collections.defaultdict(list)
for r in R:
    if r['lat']==1: want[r['map']].append(r)
out=[]; seen=set()
for f,d in maps(replays_only=True):
    if d['name'] not in want or d['name'] in seen: continue
    seen.add(d['name'])
    cols,st=structures(d); _,S,RR=rides(d)
    for r in want[d['name']]:
        rr=[x for x in RR if abs(S[x['i0']][0]-r['t'])<0.05][0]
        ss=[s for s in st if s['front'] in rr['cols'] and s['back'] in rr['cols'] and abs(s['lat'])==1]
        if not ss: continue
        s=ss[0]
        fi,bi=rr['cols'].index(s['front']),rr['cols'].index(s['back'])
        e,x=(s['front'],s['back']) if fi<bi else (s['back'],s['front'])
        E=cols[e]; X=cols[x]
        def pipecol(c):  # the pipe under a lone loop end (gap), else the column itself
            if kind(c)!='T': return c
            return max([o for o in cols if o['x']==c['x'] and o['z']==c['z'] and o['top']<=c['y'] and kind(o)=='P'],key=lambda o:o['top'])
        E,X=pipecol(E),pipecol(X)
        ef=(E['x']+F[E['d']][0],E['z']+F[E['d']][1]); xf=(X['x']+F[X['d']][0],X['z']+F[X['d']][1])
        cell=lambda s:(math.floor(s[1]/32),math.floor(s[3]/32))
        i=rr['i0']
        while i>0 and cell(S[i-1]) in (ef,(E['x'],E['z'])): i-=1
        j=rr['i1']
        while j+1<len(S) and cell(S[j+1]) in (xf,(X['x'],X['z'])): j+=1
        if cell(S[i])!=ef or j==rr['i1'] or cell(S[j])!=xf: continue
        seg=S[i:j+2]
        climb=round((S[j][2]-S[i][2])/8)
        L=sum(math.dist(p[1:4],q[1:4]) for p,q in zip(seg,seg[1:]))
        vin=sp(S[rr['i0']]); vout=sp(S[rr['i1']])
        out.append(dict(map=d['name'],typ=r['typ'],climb=climb,vin=vin,kept=vout/vin,L=L,t=seg[-1][0]-seg[0][0]))
json.dump(out,open('swapclimb.json','w'))
def q(v,ps=(10,50,90)):
    v=sorted(v); return [round(v[min(len(v)-1,int(p/100*len(v)))],2) for p in ps]
print('all',len(out),'maps',len({o['map'] for o in out}))
print('climbs',sorted(collections.Counter(o['climb'] for o in out).items()))
for name,sel in (('all',lambda c:True),('<=4',lambda c:c<=4),('>=3',lambda c:c>=3),('>=5',lambda c:c>=5),('<=-3',lambda c:c<=-3),('<=-5',lambda c:c<=-5)):
    o=[x for x in out if sel(x['climb'])]
    print(f"{name:5} n {len(o):3} maps {len({x['map'] for x in o}):3} slowest {sorted(round(x['vin']) for x in o)[:5]} kept {q([x['kept'] for x in o])} path {q([x['L'] for x in o])} t {q([x['t'] for x in o])}")
for o in sorted(out,key=lambda o:-o['climb'])[:14]: print(o['climb'],o['typ'],round(o['vin']),round(o['kept'],2),round(o['L']),o['map'][:24])
