from loops import *
R=json.load(open('rides2.json'))
want=collections.defaultdict(list)
for r in R:
    if r['typ'] in('up','down') and r['dy']>=4: want[r['map']].append(r)
res=[]
seen=set()
for f,d in maps(replays_only=True):
    if d['name'] not in want: continue
    cols,st=structures(d); _,S,RR=rides(d)
    occ=collections.defaultdict(list)
    for b in d['blocks']:
        for c in b['c']: occ[tuple(c)].append(b['n'].replace('Stadium',''))
    for r in want[d['name']]:
        rr=[x for x in RR if abs(S[x['i0']][0]-r['t'])<0.05][0]
        ss=[s for s in st if s['front'] in rr['cols'] and s['back'] in rr['cols'] and abs(s['lat'])==r['lat']]
        s=ss[0]; low=s['front'] if s['gap']>0 else s['back']; high=s['back'] if low==s['front'] else s['front']
        L=cols[low]; H=cols[high]; fx,fz=F[L['d']]
        pipe=[c for c in cols if c['x']==L['x'] and c['z']==L['z'] and c['top']<=L['y'] and kind(c)=='P']
        P=max(pipe,key=lambda c:c['top']); base=P['y']
        def W(fw,l,y): # world cell at fwd fw, lat l (same sign frame as tmpl, lat sign ignored: lane 0)
            return (L['x']-fx*fw, y, L['z']-fz*fw)
        # high floor beyond the low column: lane of the high column's exit = lane of high column
        hx,hz=H['x'],H['z']
        hb=H['y'] if kind(H)!='T' else None
        if hb is None:
            hp=[c for c in cols if c['x']==hx and c['z']==hz and c['top']<=H['y'] and kind(c)=='P']; hb=max(hp,key=lambda c:c['top'])['y']
        land=None
        for fw in range(1,8):
            x,z=hx-fx*(fw+1),hz-fz*(fw+1)
            for y in range(hb-4,hb+2):
                ns=[n for n in occ.get((x,y,z),[]) if not n.startswith('PlatformWall') and 'Loop' not in n and 'Pillar' not in n]
                if ns: land=(fw,y-hb,ns[0][:18]); break
            if land: break
        # low exit floor (down) / entry floor (up): lane of low column, before it
        lowfloor=None
        for fw in range(1,4):
            x,z=L['x']+fx*fw,L['z']+fz*fw
            ns=occ.get((x,base,z),[])
            if ns: lowfloor=(fw,ns[0][:18]); break
        key=(d['name'],L['x'],L['z'],r['typ'])
        if key in seen: continue
        seen.add(key)
        res.append(dict(map=d['name'],typ=r['typ'],lat=r['lat'],gap=L['y']-P['top'],dy=hb-base,lowparts=[p[13:] for p in P['parts']]+['|']+[p[13:] for p in L['parts']],
                        highparts=[p[13:] for p in H['parts']],land=land,lowfloor=lowfloor,v0=r['v0'],v1=r['v1'],ya=r['ya'],yb=r['yb']))
json.dump(res,open('gap.json','w'))
for t in ('up','down'):
    rs=[r for r in res if r['typ']==t]
    print(t,len(rs),'maps',len({r['map'] for r in rs}),'lat',collections.Counter(r['lat'] for r in rs))
    print('  gap',sorted(collections.Counter(r['gap'] for r in rs).items()),' dy',sorted(collections.Counter(r['dy'] for r in rs).items()))
    print('  land',collections.Counter((r['land'][0],r['land'][1]) if r['land'] else None for r in rs).most_common(8))
    print('  landblk',collections.Counter(r['land'][2] if r['land'] else None for r in rs).most_common(6))
    print('  lowfloor',collections.Counter(r['lowfloor'] for r in rs).most_common(5))
    print('  high',collections.Counter(tuple(r['highparts']) for r in rs).most_common(5))
