# Blocks around a pipe loop in the entry pipe's frame: a forward (travel), l lateral (toward the exit pipe), y from the entry pipe's base.
import sys; sys.path.insert(0,'/home/user/TrackManiaMaker/docs/handoff/tools/loops')
from loops import *
typ,lat=sys.argv[1],int(sys.argv[2]); B=set(sys.argv[3].split(',')); A=set(sys.argv[4].split(',')); lim=int(sys.argv[5])
R=json.load(open('surf.json'))
want=collections.defaultdict(list)
for r in R:
    if r['typ']==typ and r['lat']==lat and r['b'] in B and r['a'] in A: want[r['map']].append(r)
n=0
for f,d in maps(replays_only=True):
    if d['name'] not in want or n>=lim: continue
    cols,st=structures(d); _,S,RR=rides(d)
    r=want.pop(d['name'])[0]
    rr=[x for x in RR if abs(S[x['i0']][0]-r['t'])<0.05][0]
    s=[s for s in st if s['front'] in rr['cols'] and s['back'] in rr['cols'] and abs(s['lat'])==lat][0]
    fi,bi=rr['cols'].index(s['front']),rr['cols'].index(s['back'])
    e,x=(s['front'],s['back']) if fi<bi else (s['back'],s['front'])
    E=cols[e]; X=cols[x]; fx,fz=F[E['d']]
    lv=(X['x']-E['x'])*fz-(X['z']-E['z'])*fx; sg=1 if lv>=0 else -1
    base=E['y']
    print('==',d['name'][:40],'| entry',[p[7:] for p in E['parts']],E['d'],'y',E['y'],'| exit',[p[7:] for p in X['parts']],X['d'],'y',X['y']-base,'| v',r['v0'],r['v1'],'surf',r['b'],r['a'])
    rows=[]
    for b in d['blocks']:
        for c in b['c']:
            dx,dz=c[0]-E['x'],c[2]-E['z']; a=-(dx*fx+dz*fz); l=sg*(dx*fz-dz*fx); y=c[1]-base
            if -4<=a<=3 and -1<=l<=lat+1 and -3<=y<=6: rows.append((a,l,y,b['n'][7:],b['d'],b['v']))
    for t in sorted(set(rows)): print('   a%+d l%+d y%+d %s %s v%s'%t)
    n+=1
