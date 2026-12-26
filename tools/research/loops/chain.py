# How many loops follow right after one another in the replays (tops under 2.6 s apart; decision 236, issue #112): python3 chain.py, in the folder with json/
from common import *
import multiprocessing as mp
def one(f):
    d=json.load(open(f))
    L=[b for b in d['blocks'] if b['n'] in('StadiumLoopLeft','StadiumLoopRight')]
    S=d.get('s',[])
    # inversions (over the top) times while in/over a road loop cell or a pipe column
    cols,S,R=rides(d)
    road={tuple(q) for b in L for q in b['c']}
    inv=[]; prev=False
    for i,s in enumerate(S):
        if len(s)<14: continue
        u=1-2*(s[10]**2+s[12]**2)<-.5
        c=(math.floor(s[1]/32),math.floor(s[2]/8),math.floor(s[3]/32))
        near=c in road or (c[0],c[1]-1,c[2]) in road
        near2=any(r['i0']-3<=i<=r['i1']+3 for r in R)
        if u and not prev and (near or near2): inv.append((s[0],'road' if near else 'pipe',sp(s)))
        prev=u
    # loops in a row: the car's tops less than 2.6 s apart
    ch=collections.Counter(); n=1; gaps=[]
    for a,b in zip(inv,inv[1:]+[(1e9,'',0)]):
        g=b[0]-a[0]; gaps.append((round(g,1),a[1],b[1]))
        if g<2.6: n+=1
        else: ch[n]+=1; n=1
    return d['name'][:25],len(L),ch,gaps
if __name__=='__main__':
    A=mp.Pool().map(one,sorted(glob.glob('json/*.json'))); T=collections.Counter()
    for a in A: T+=a[2]
    print('loops in a row (tops <2.6 s apart):',sorted(T.items()))
    G=[g for a in A for g in a[3]]
    print('road->road gap s',sorted(g[0] for g in G if g[1]==g[2]=='road')[:15]); print('other',sorted(g[0] for g in G if not g[1]==g[2]=='road')[:60])
    print([ (a[0],dict(a[2])) for a in A if max(a[2],default=0)>1][:12])
