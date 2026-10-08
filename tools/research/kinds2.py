import json,glob,collections,math
def fam(n):
    if n=='StadiumPlatformWallBorder': return None
    if (n.startswith('StadiumPlatform') and any(k in n for k in ('LoopStart','LoopEnd','Wall'))) or n=='StadiumCircuitLoopStart': return 'Q'
    if n in('StadiumLoopLeft','StadiumLoopRight'): return 'L'
    if n.startswith('StadiumTubeRoad') or n in ('StadiumTube','StadiumInflatableTube'): return 'T'
    if 'Ramp' in n: return 'R'
    if 'Hole' in n or 'Bump' in n: return 'H'
    if 'Ring' in n: return 'K'
    return None
els=[]
for f in sorted(glob.glob('json/*.json')):
    d=json.load(open(f))
    if d['kind']!='replay': continue
    cell={}
    for b in d['blocks']:
        for c in b['c']: cell[tuple(c)]=b['n']
    S=[s for s in d['s'] if d['race'] is None or s[0]<=d['race']+0.05]
    tok=[]
    air=[False]*len(S)
    for i in range(1,len(S)-1):
        a1=(S[i][5]-S[i-1][5])/max(1e-3,S[i][0]-S[i-1][0]); a2=(S[i+1][5]-S[i][5])/max(1e-3,S[i+1][0]-S[i][0])
        if -28<a1<-20 and -28<a2<-20: air[i]=True
    for i,s in enumerate(S):
        c=(math.floor(s[1]/32),math.floor(s[2]/8),math.floor(s[3]/32))
        b=(c[0],c[1]-1,c[2]); b2=(c[0],c[1]-2,c[2])
        t=None
        for cc in (c,b):
            if cc in cell and fam(cell[cc]): t=fam(cell[cc]); break
        if air[i] and t!='K': t='A'
        elif not t:
            t='G' if (c in cell or b in cell) else ('A' if b2 not in cell else 'G')
        tok.append(t)
    # runs
    runs=[]
    for i,t in enumerate(tok):
        if runs and runs[-1][0]==t: runs[-1][2]=i
        else: runs.append([t,i,i])
    # element = between G runs of >=0.5s (5 samples)
    cur=[]
    def flush():
        if any(r[0] in 'QLTRHK' and r[2]-r[1]>=1 for r in cur):
            i0=cur[0][1]; i1=cur[-1][2]
            seg=S[i0:i1+1]
            pat=''.join(r[0] for r in cur if r[2]-r[1]>=1 or r[0] in 'QLTRHK')
            pat=''.join(ch for k,ch in enumerate(pat) if k==0 or pat[k-1]!=ch)
            tot=0
            for p,q in zip(seg,seg[1:]):
                if math.hypot(p[4],p[6])<3 or math.hypot(q[4],q[6])<3: continue
                dy=math.atan2(q[4],q[6])-math.atan2(p[4],p[6]); tot+=(dy+math.pi)%(2*math.pi)-math.pi
            sp=lambda s: math.sqrt(s[4]**2+s[5]**2+s[6]**2)*3.6
            pre=S[max(0,i0-1)]; post=S[min(len(S)-1,i1+1)]
            els.append(dict(map=d['name'],t0=seg[0][0],pat=pat,dur=seg[-1][0]-seg[0][0],turn=math.degrees(tot),dy=post[2]-pre[2],vin=sp(pre),vout=sp(post),climb=max(s[2] for s in seg)-pre[2]))
    for r in runs:
        if r[0]=='G' and r[2]-r[1]>=4:
            flush(); cur=[]
        else: cur.append(r)
    flush()
json.dump(els,open('els2.json','w'))
print(len(els))
