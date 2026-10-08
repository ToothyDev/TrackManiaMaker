# Pipe loops (task 10.7, decision 156): the pairs of loop-end columns that face each other one cell apart.
# A column is a stack of stunt parts in one cell (pipe, walls, loop end); "S" pipe + loop end, "T" a lone loop end,
# "P" a bare pipe. Run from the folder holding json/.
from common import *
LE='StadiumPlatformLoopEnd'
OPP={'North':'South','South':'North','East':'West','West':'East'}
def le_y(c):
    y=c['y']
    for p in c['parts']:
        if p==LE: return y
        y+=SH[p]
def structures(d):
    cols=columns(d)
    at=collections.defaultdict(list)
    for i,c in enumerate(cols): at[(c['x'],c['z'])].append(i)
    def below(i):  # pipe column under a lone T in the same x,z, same direction
        c=cols[i]; best=None
        for j in at[(c['x'],c['z'])]:
            o=cols[j]
            if j!=i and o['d']==c['d'] and o['top']<=c['y'] and kind(o) in 'P' and (best is None or o['top']>cols[best]['top']): best=j
        return best
    out=[]
    for i,f in enumerate(cols):
        k=kind(f)
        if k not in 'ST': continue
        if k=='T':
            p=below(i)
            if p is None: continue
            gap=f['y']-cols[p]['top']; base=cols[p]['y']
        else: gap=0; base=f['y']
        if k=='S' and f['parts'][1]!=LE: continue
        fy=le_y(f); fx,fz=F[f['d']]
        for l in (-3,-2,-1,0,1,2,3):
            lx,lz=fz*l,-fx*l  # lateral
            for j in at[(f['x']+fx+lx,f['z']+fz+lz)]:
                b=cols[j]
                if b['d']!=OPP[f['d']] or kind(b) not in 'ST': continue
                if abs(le_y(b)-fy)>2: continue
                if kind(b)=='T':
                    q=below(j)
                    if q is None: continue
                    bgap=b['y']-cols[q]['top']; bbase=cols[q]['y']
                else: bgap=0; bbase=b['y']
                # beside-tops: lone LE beside front at same height, same dir, toward b
                side=[]
                s=1 if l>0 else -1
                for m in range(1,abs(l)+1) if l else []:
                    for jj in at[(f['x']+fz*m*s,f['z']-fx*m*s)]:
                        o=cols[jj]
                        if o['d']==f['d'] and kind(o)=='T' and abs(le_y(o)-fy)<=1: side.append(m)
                out.append(dict(front=i,back=j,lat=l,gap=gap,bgap=bgap,dy=bbase-base,dle=le_y(b)-fy,side=side,fk=k,bk=kind(b),
                                fparts=len(f['parts']),bparts=len(b['parts'])))
    return cols,out
if __name__=='__main__':
    C=collections.Counter(); M=collections.defaultdict(set)
    for f,d in maps():
        cols,out=structures(d)
        for s in out:
            key=('gap' if s['gap']>0 else 'flat', abs(s['lat']), s['dy'] if s['gap']>0 else s['dy'], 'side' if s['side'] else '')
            C[key]+=1; M[key].add(d['name'])
    for k,v in sorted(C.items(),key=lambda kv:-kv[1])[:40]: print(v,len(M[k]),k)
