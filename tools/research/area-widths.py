"""Platform widths along full-speed runs in real maps against generated tracks (decision 213).

python3 area-widths.py <dump folder> [<folder of generated specs> ...]
The dump: tools/research/dump/ over the replays. Widths are floor cells across the driving direction, the median over
every 6 cells driven; "none" counts no border pieces (what an area's width means), "curves" the curved and diagonal ones, "all" every one.
"""
import sys
import json,glob,math,collections,statistics as st
FL=lambda n: n in('StadiumCircuitBase','StadiumPlatformRoad') or n.startswith(('StadiumCircuitTurbo','StadiumPlatformCheckpoint','StadiumPlatformTurbo')) and not n.endswith(('Left','Right','Up','Down'))
PL=lambda n: n.startswith(('StadiumCircuit','StadiumPlatform'))
ST=lambda n: any(k in n for k in('LoopStart','LoopEnd','PlatformWall','Curve3Wall','Curve2Wall','WallPub'))and 'Border' not in n
BORDER='none'
def isfl(n):
    if FL(n): return True
    if BORDER=='none' or not n.startswith('StadiumCircuitBorder') or 'Slope' in n: return False
    return BORDER=='all' or 'GTCurve' in n or 'Diag' in n
def real():
    best={}
    for f in sorted(glob.glob(sys.argv[1]+'/**/*.json',recursive=True)):
        d=json.load(open(f))
        k=d['uid']
        if k not in best or (d['race'] or 1e9)<best[k][0]: best[k]=((d['race'] or 1e9),f)
    names=collections.Counter()
    for _,f in sorted(best.values(),key=lambda t:t[1]):
        d=json.load(open(f)); cell={}
        for b in d['blocks']:
            for c in b['c']: cell[tuple(c)]=b['n']
        fl={c for c,n in cell.items() if isfl(n)}
        ss=[s for s in d['s'] if d['race'] is None or s[0]<=d['race']]
        on=0;tr=[];dist=0;p=None
        for s in ss:
            if p: dist+=math.dist(p[1:4],s[1:4])
            p=s
            c=(math.floor(s[1]/32),math.floor(s[2]/8),math.floor(s[3]/32))
            hit=next((q for q in(c,(c[0],c[1]-1,c[2])) if q in cell),None)
            n=cell.get(hit,'')
            on+=PL(n); names[n]+=1
            v=math.hypot(s[4],s[6]); w=None
            if hit in fl and v>20:
                if max(abs(s[4]),abs(s[6]))/v>.92:
                    ax=2 if abs(s[4])>abs(s[6]) else 0
                    w=1
                    for g in(1,-1):
                        q=list(hit)
                        while True:
                            q[ax]+=g
                            if tuple(q) not in fl: break
                            w+=1
                else: w=0 # floor, diagonal
            tr.append((dist/32,w,ST(n)))
        if ss and on/len(ss)>.5: yield tr
def gen(dirn):
    for f in sorted(glob.glob(dirn+'/*.json')):
        pos=0;tr=[]
        for p in json.load(open(f))['pieces']:
            if not p.get('area'): tr.append((pos,None,False));pos+=3;continue
            stunt=any('loop' in s or 'turnaround' in s or('wall' in s and 'pipe' not in s) for s in p['path'])
            for s in p['path']:
                L=s['straight'] if 'straight' in s else 1.5*(s.get('left') or s.get('right'))
                for k in range(int(L*2)):
                    tr.append((pos,None if stunt else p['width'],stunt)); pos+=.5
        yield tr
def report(name,trs,W=6):
    trs=list(trs); dw=collections.Counter(); within=[];across=[];spk=tri=0;pre=[]
    for tr in trs:
        # floor runs: windows of W cells of driven floor, median width
        wins=[];cur=[];run=0;last=None
        def flush():
            if len(cur)>=3: wins.append((cur[0][0],cur[-1][0],st.median_low([c[1] for c in cur]),run))
            cur.clear()
        for x,w,s in tr:
            if w is None:
                if last is not None and x-last>1: flush();run+=1;last=None
                continue
            last=x
            if w==0: continue
            dw[min(w,7)]+=1
            if cur and x-cur[0][0]>=W: flush()
            cur.append((x,w))
        flush()
        for a,b in zip(wins,wins[1:]):
            if b[0]-a[1]>20: continue
            (within if a[3]==b[3] else across).append(min(abs(a[2]-b[2]),4))
        for a,b,c in zip(wins,wins[1:],wins[2:]):
            if c[0]-a[1]>45: continue
            tri+=1; spk+= b[2]-max(a[2],c[2])>=2
        for i in range(1,len(tr)):
            if tr[i][2] and not tr[i-1][2]:
                l=[w for x,w,s in tr[:i] if w and tr[i][0]-x<4]
                if l: pre.append(st.median_low(l))
    pc=lambda c,ks,t: ' '.join(f'{k}:{100*c[k]/t:.0f}%' for k in ks)
    print(f'{name}: {len(trs)} tracks'); print('  width share ',pc(dw,range(1,8),sum(dw.values())))
    for n,l in(('change inside a stretch',within),('change across a break   ',across)):
        if l: print(f'  {n}',pc(collections.Counter(l),range(5),len(l)),'n',len(l))
    print(f'  spikes {spk}/{tri} = {100*spk/max(tri,1):.0f}%'); 
    if pre: print('  floor before stunt',pc(collections.Counter(min(p,7) for p in pre),range(1,8),len(pre)),'n',len(pre))
if __name__=='__main__':
    for b in('none','curves','all'):
        BORDER=b; report('real maps, borders counted: '+b,real())
    for folder in sys.argv[2:]: report(folder,gen(folder))
