from loops import *
R=json.load(open('rides2.json'))
want=collections.defaultdict(list)
for r in R:
    if r['typ']=='flat' and r['lat']==1: want[r['map']].append(r)
grids=collections.Counter(); seen=set(); n=0
def ch(names):
    if not names: return '.'
    for n in names:
        if 'Loop' in n: return 'Q'
    for n in names:
        if 'Border' in n or 'WallBorder' in n: return 'b'
    for n in names:
        if n.startswith('Circuit') or n.startswith('Platform') or n.startswith('Road'): return 'F'
    return 'x'
cellcount=collections.defaultdict(collections.Counter)
for f,d in maps(replays_only=True):
    if d['name'] not in want or d['name'] in seen: continue
    seen.add(d['name'])
    cols,st=structures(d); _,S,RR=rides(d)
    occ=collections.defaultdict(list)
    for b in d['blocks']:
        for c in b['c']: occ[tuple(c)].append(b['n'].replace('Stadium',''))
    for r in want[d['name']][:1]:
        rr=[x for x in RR if abs(S[x['i0']][0]-r['t'])<0.05][0]
        s=[s for s in st if s['front'] in rr['cols'] and s['back'] in rr['cols'] and abs(s['lat'])==1][0]
        fi,bi=rr['cols'].index(s['front']),rr['cols'].index(s['back'])
        e,x=(s['front'],s['back']) if fi<bi else (s['back'],s['front'])
        E=cols[e]; X=cols[x]; fx,fz=F[E['d']]
        lat=(X['x']-E['x'])*fz-(X['z']-E['z'])*fx
        se=E['y']-(1 if E['parts'][0]=='StadiumPlatformLoopStart' else 0)
        sx=X['y']-(1 if X['parts'][0]=='StadiumPlatformLoopStart' else 0)
        rows=[]
        for fw in range(-4,3):
            row=''
            for l in (-1,0,1,2):
                L=l*lat
                wx=E['x']-fx*fw+fz*L; wz=E['z']-fz*fw-fx*L
                lev = se if (fw<0 and l==0) or (fw<-1) else sx if fw>=0 and l==1 or fw>0 else se
                # check floor at entry level for rows before, exit level after; show both if differ
                c1=ch(occ.get((wx,se,wz),[])); c2=ch(occ.get((wx,sx,wz),[]))
                c=c1 if fw<0 else c2
                if fw==-1 and l==1: c=ch(occ.get((wx,X['y'],wz),[]))
                if fw==0 and l==0: c=ch(occ.get((wx,E['y'],wz),[]))
                cellcount[(fw,l)][c]+=1
                row+=c
            rows.append(row)
        grids['\n'.join(rows)]+=1; n+=1
print('loops',n)
for fw in range(2,-5,-1):
    print('fwd',fw,'  '.join(f"lat{l}:"+','.join(f'{k}{v}' for k,v in cellcount[(fw,l)].most_common(3)) for l in (-1,0,1,2)))
