# Trace the car through each gap-loop ride of a type: (time, a, lateral, level) in the gap column's frame (gapsig.py).
from loops import *
import sys
typ=sys.argv[1]; lat=int(sys.argv[2]); lim=int(sys.argv[3]) if len(sys.argv)>3 else 3
R=json.load(open('rides2.json'))
want=collections.defaultdict(list)
for r in R:
    if r['typ']==typ and r['lat']==lat: want[r['map']].append(r)
n=0
for f,d in maps(replays_only=True):
    if d['name'] not in want or n>=lim: continue
    cols,st=structures(d); _,S,RR=rides(d)
    for r in want[d['name']]:
        rr=[x for x in RR if abs(S[x['i0']][0]-r['t'])<0.05][0]
        s=[s for s in st if s['front'] in rr['cols'] and s['back'] in rr['cols'] and abs(s['lat'])==lat][0]
        low=s['front'] if s['gap']>0 else s['back']
        E=cols[low]; fx,fz=F[E['d']]
        P=max([c for c in cols if c['x']==E['x'] and c['z']==E['z'] and c['top']<=E['y'] and kind(c)=='P'],key=lambda c:c['top']); base=P['y']
        print('==',d['name'][:30],'pipe',P['parts'],'dir',P['d'],'| E',E['parts'],E['d'], 'other',cols[s['back'] if low==s['front'] else s['front']]['parts'])
        for b in d['blocks']:
            dx,dz=b['x']-E['x'],b['z']-E['z']; a=-(dx*fx+dz*fz); l=(dx*fz-dz*fx)
            if -2<=a<=2 and abs(l)<=1 and any(-1<=c[1]-base<=14 for c in b['c']): print('   blk a',a,'l',l,'y',b['y']-base,b['n'][7:],b['d'],'v',b['v'])
        t0=S[rr['i0']][0]
        for x in S:
            if t0-1.0<=x[0]<=S[rr['i1']][0]+1.0 and int(x[0]*20)%2==0:
                cx,cz=x[1]/32-E['x']-0.5,x[3]/32-E['z']-0.5
                a=-(cx*fx+cz*fz); l=cx*fz-cz*fx
                print(f"   t{x[0]-t0:+.2f} a{a:+.2f} l{l:+.2f} lv{x[2]/8-base:+.2f} v{sp(x):.0f}")
        n+=1
