# Street bump passes per 1000 cells driven, by driving style (decision 219). Usage: rate.py <folder of the JSON dump, tools/research/dump>
import json,glob,sys,math,collections,statistics as st
B={'StadiumBump1','StadiumBump1Slope','StadiumBump1Tilt'}
tot=collections.defaultdict(lambda:[0,0,0,0,collections.Counter()]);seen={}
for f in sorted(glob.glob(sys.argv[1]+'/*.json')):
    d=json.load(open(f))
    cells={}
    for b in d['blocks']:
        for c in b['c']: cells.setdefault((c[0],c[2]),[]).append((c[1],b['n']))
    nb=sum(b['n'] in B for b in d['blocks'])
    seen[d['uid']]=nb
    if d['kind']!='replay' or len(d['s'])<20: continue
    v=[];path=[];dirt=0;n=0;passes=[];last=None
    for s in d['s']:
        if d['race'] and s[0]>d['race']+.05: continue
        v.append(3.6*math.hypot(*s[4:7]))
        c=(math.floor(s[1]/32),math.floor(s[2]/8),math.floor(s[3]/32))
        if last!=(c[0],c[2]): path.append(c); last=(c[0],c[2])
        under=[x for x in cells.get((c[0],c[2]),[]) if c[1]-1<=x[0]<=c[1]]
        n+=1; dirt+=any('Dirt' in x[1] for x in under)
        for x in under:
            if x[1] in B:
                k=(c[0],c[2],x[1])
                if not passes or passes[-1]!=k: passes.append(k)
    if not v: continue
    t='dirt' if dirt/n>=.3 else 'fast' if st.median(v)>=250 else 'tech'
    T=tot[t]; T[0]+=1; T[1]+=len(path); T[2]+=len(passes); T[3]+=bool(passes); T[4].update(k[2] for k in passes)
for t,T in tot.items(): print(t,'runs',T[0],'cells',T[1],'passes',T[2],'runs with',T[3],'per1000 %.2f'%(1000*T[2]/T[1]),dict(T[4]))
print('maps',len(seen),'with bump',sum(x>0 for x in seen.values()),'bumps',sum(seen.values()))
