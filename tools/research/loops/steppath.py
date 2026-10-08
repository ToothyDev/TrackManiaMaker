from loops import *
R=json.load(open('rides2.json'))
want=collections.defaultdict(list)
for r in R:
    if r['typ']=='flat' and r['lat']==1: want[r['map']].append(r)
out=[]
for f,d in maps(replays_only=True):
    if d['name'] not in want: continue
    cols,st=structures(d); _,S,RR=rides(d)
    for r in want[d['name']]:
        rr=[x for x in RR if abs(S[x['i0']][0]-r['t'])<0.05][0]
        s=[s for s in st if s['front'] in rr['cols'] and s['back'] in rr['cols'] and abs(s['lat'])==1][0]
        fi,bi=rr['cols'].index(s['front']),rr['cols'].index(s['back'])
        e,x=(s['front'],s['back']) if fi<bi else (s['back'],s['front'])
        E=cols[e]; X=cols[x]
        ef=(E['x']+F[E['d']][0],E['z']+F[E['d']][1]); xf=(X['x']+F[X['d']][0],X['z']+F[X['d']][1])
        cell=lambda s:(math.floor(s[1]/32),math.floor(s[3]/32))
        i=rr['i0']
        while i>0 and cell(S[i-1]) in (ef,(E['x'],E['z'])): i-=1
        j=rr['i1']
        while j+1<len(S) and cell(S[j+1]) in (xf,(X['x'],X['z'])): j+=1
        if cell(S[i])!=ef or j==rr['i1']: continue
        seg=S[i:j+2]
        L=sum(math.dist(p[1:4],q[1:4]) for p,q in zip(seg,seg[1:]))
        out.append(dict(L=L,t=seg[-1][0]-seg[0][0],v0=sp(seg[0])))
v=sorted(o['L'] for o in out); t=sorted(o['t'] for o in out)
print(len(out),'path m p10/med/p90',round(v[len(v)//10]),round(v[len(v)//2]),round(v[9*len(v)//10]),' time',round(t[len(t)//10],2),round(t[len(t)//2],2),round(t[9*len(t)//10],2))
