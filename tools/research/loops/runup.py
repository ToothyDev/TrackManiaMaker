# What the car drove in the 700 m before each ride pipeintoloop.py found (decision 229): python3 runup.py <its output>
import sys,re
from common import *
cl=lambda s: re.sub(r'\$([0-9a-fA-F]{3}|.)','',s).strip()[:20]
for l in open(sys.argv[1]):
    m=re.match(r'(r\d+) (.*?) t([\d.]+) in(\d+)',l)
    if not m: continue
    # several replay files share rNNN prefix (f[5:9]); match by name + speed
    for f,d in maps(replays_only=True):
        if f[5:9]!=m[1] or not cl(d['name'])[:8]==m[2][:8]: continue
        S=d['s']; i=min(range(len(S)),key=lambda k:abs(S[k][0]-float(m[3])))
        if abs(S[i][0]-float(m[3]))>.2 or abs(sp(S[i])-float(m[4]))>12: continue
        cell={}
        for b in d['blocks']:
            for q in b['c']: cell.setdefault(tuple(q),b['n'].replace('Stadium',''))
        out=[];D=0;j=i;last=None
        while j>0 and D<700:
            p=S[j]; c=(math.floor(p[1]/32),math.floor(p[2]/8),math.floor(p[3]/32))
            n=cell.get(c) or cell.get((c[0],c[1]-1,c[2])) or '~air'
            if n!=last: out.append(f"{n}@{D:.0f}m/{sp(p):.0f}"); last=n
            D+=math.dist(S[j][1:4],S[j-1][1:4]); j-=1
        print(f"## {m[1]} {m[2][:24]} in{m[4]}  start?{j==0} D{D:.0f}  v@100..600:",end=' ')
        D=0;j=i;nx=100
        while j>0 and nx<=600:
            D+=math.dist(S[j][1:4],S[j-1][1:4]); j-=1
            if D>=nx: print(f"{sp(S[j]):.0f}",end=' '); nx+=100
        print('\n   ',' < '.join(out)[:620]); break
