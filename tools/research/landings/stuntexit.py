import json,glob,math,sys,re
sys.path.insert(0,sys.argv[2]); from landings import rot,landings
D=sys.argv[1]
rows=[]
for f in sorted(glob.glob(D+'/*.json')):
    d=json.load(open(f))
    if d['kind']!='replay' or not d['s'] or len(d['s'][0])<20: continue
    cells={}
    for b in d['blocks']:
        for c in b['c']: cells[tuple(c)]=b['n']
    def blk(s):
        c=(math.floor(s[1]/32),math.floor(s[2]/8),math.floor(s[3]/32))
        for dy in (0,-1):
            if (c[0],c[1]+dy,c[2]) in cells: return cells[(c[0],c[1]+dy,c[2])]
    S=[s for s in d['s'] if d['race'] is None or s[0]<=d['race']+0.05]
    for a,k in landings(S):
        t0=a-1; s=S[k]
        n0=blk(S[t0]) or ''
        if not re.search('Loop|Wall',n0) or 'Border' in n0: continue
        v=math.sqrt(sum(c*c for c in s[4:7]))
        if v*3.6<200: continue
        u=rot(s[10:14],(0,1,0)); fw=rot(s[10:14],(0,0,1)); vv=s[4:7]
        if u[1]<0.8: continue   # landing on the floor (car upright), not back onto a pipe wall
        into=-(vv[0]*u[0]+vv[1]*u[1]+vv[2]*u[2])
        slip=abs(math.degrees(math.atan2(fw[0]*vv[2]-fw[2]*vv[0], fw[0]*vv[0]+fw[2]*vv[2])))
        drop=S[t0][2]-s[2]
        rows.append(dict(slip=slip,into=into,drop=drop,air=s[0]-S[t0][0],name=d['name'][:22],t=s[0]))
q=lambda L,p: sorted(L)[min(len(L)-1,int(len(L)*p))]
for lab,L in [('all upright landings off a pipe',rows),('dropping 20 m+ (gap-loop-like exits)',[r for r in rows if r['drop']>20]),('dropping < 20 m',[r for r in rows if r['drop']<=20])]:
    print(f"{lab}: n={len(L)} slip med {q([r['slip'] for r in L],.5):.1f} p75 {q([r['slip'] for r in L],.75):.1f} | into med {q([r['into'] for r in L],.5):.1f} p75 {q([r['into'] for r in L],.75):.1f} m/s | air med {q([r['air'] for r in L],.5):.2f}")
print([ (r['name'],r['t'],round(r['slip'],1),round(r['into'],1),round(r['drop'])) for r in rows if 'Pipe loop' in r['name']])
