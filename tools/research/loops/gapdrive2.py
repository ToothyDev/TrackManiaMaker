# Gap loops driven up or down (task 10.7c): gapdrive.py, for "down" from entering the front column to the floor past the loop
# (the cell two past the front column on its floor side). Usage: python3 gapdrive2.py up|down
# Gap loops: how the replays drive them over the step's two cells (the entry cell under the back column, a-1, and the front
# column, a0) until the car reaches the landing cell a1: path length, time, entry speed (entering a-1), speed kept
# (entering a1 / entering a-1), and 1 s after landing. Run from the folder holding json/ and rides2.json.
from loops import *
import sys
typ=sys.argv[1]; lat=0; down=typ=='down'
R=json.load(open('rides2.json'))
want=collections.defaultdict(list)
for r in R:
    if r['typ']==typ and r['lat']==lat: want[r['map']].append(r)
out=[]
for f,d in maps(replays_only=True):
    if d['name'] not in want: continue
    cols,st=structures(d); _,S,RR=rides(d)
    for r in want[d['name']]:
        rr=[x for x in RR if abs(S[x['i0']][0]-r['t'])<0.05][0]
        ss=[s for s in st if s['front'] in rr['cols'] and s['back'] in rr['cols'] and abs(s['lat'])==lat]
        s=ss[0]; low=s['front'] if s['gap']>0 else s['back']
        E=cols[low]; fx,fz=F[E['d']]
        P=max([c for c in cols if c['x']==E['x'] and c['z']==E['z'] and c['top']<=E['y'] and kind(c)=='P'],key=lambda c:c['top'])
        X=cols[s['back'] if low==s['front'] else s['front']]
        tmpl=P['parts'][0]=='StadiumCircuitLoopStart' and X['parts'][0]=='StadiumPlatformLoopStart'
        cA=(E['x']+fx,E['z']+fz); c0=(E['x'],E['z']); c1=(E['x']-fx,E['z']-fz)
        if down: cA,c1=c0,(E['x']+2*fx,E['z']+2*fz)
        cell=lambda s:(math.floor(s[1]/32),math.floor(s[3]/32))
        i=rr['i0']
        while i>0 and cell(S[i])!=cA and S[rr['i0']][0]-S[i][0]<1.5: i-=1
        if cell(S[i])!=cA: continue
        while i>0 and cell(S[i-1])==cA: i-=1
        j=rr['i0']
        while j+1<len(S) and cell(S[j])!=c1 and S[j][0]-S[i][0]<6: j+=1
        if cell(S[j])!=c1: continue
        seg=S[i:j+1]
        L=sum(math.dist(p[1:4],q[1:4]) for p,q in zip(seg,seg[1:]))
        after=[x for x in S if seg[-1][0]<x[0]<=seg[-1][0]+1.0]
        out.append(dict(map=d['name'],tmpl=tmpl,L=L,t=seg[-1][0]-seg[0][0],v0=sp(seg[0]),v1=sp(seg[-1]),va=sp(after[-1]) if after else None,
                        dy=(seg[-1][2]-seg[0][2])/8,peak=(max(x[2] for x in seg)-seg[0][2])))
def q(v,ps=(0,10,50,90)):
    v=sorted(v); return [round(v[min(len(v)-1,int(p/100*len(v)))],2) for p in ps]
for name,o in (('all',out),('C-front p-back',[x for x in out if x['tmpl']])):
    print(name,'rides',len(o),'maps',len({x['map'] for x in o}))
    print(' entry km/h min/p10/med/p90',q([x['v0'] for x in o]),' slowest',sorted(round(x['v0']) for x in o)[:6])
    print(' kept at landing p10/med/p90',q([x['v1']/x['v0'] for x in o],(10,50,90)),' 1 s on',q([x['va']/x['v0'] for x in o if x['va']],(10,50,90)))
    print(' path m',q([x['L'] for x in o],(10,50,90)),' time s',q([x['t'] for x in o],(10,50,90)),' rise lv',q([x['dy'] for x in o],(10,50,90)),' peak m',q([x['peak'] for x in o],(10,50,90)))
print('drop',collections.Counter(round(-x['dy']) for x in out)); print(sorted((round(x['v0']),x['map'][:25],round(x['v1'])) for x in out)[:5])
