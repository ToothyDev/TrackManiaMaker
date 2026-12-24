# Issue #33: shape and speed of real passes over banked turns. Args: <dump json dir>
# d = how far the car goes out past where it is 45/60/90 degrees off the bank's own direction, w = half the width between those two points (a half circle: 90 degrees d/w = 1)
import sys,json,glob,math,os,bisect
from multiprocessing import Pool
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__))); from banks import fields
K=[(0,50),(110,55)]
def grip(table,v):
    for (a,x),(b,y) in zip(table,table[1:]):
        if a<=v<=b: return x+(y-x)*(v-a)/(b-a)
    return table[-1][1]
T=[(p['speed'],p['value']) for p in json.load(open('/home/user/TrackManiaMaker/data/physics/Stadium.json'))['cornerGrip']['points']]
def one(f):
    d=json.load(open(f))
    if d['kind']!='replay': return []
    S=[s for s in d['s'] if len(s)>=20 and (d['race'] is None or s[0]<=d['race']+.05)]
    if len(S)<20: return []
    H=[math.atan2(s[4],s[6]) for s in S]
    for i in range(1,len(H)):
        H[i]-=2*math.pi*round((H[i]-H[i-1])/(2*math.pi))
    V=[math.hypot(s[4],s[6])*3.6 for s in S]; out=[]
    for b in fields(d):
        if b['L']<3: continue
        ux,uz=b['u']; loc=lambda s:((s[1]/32-.5)*ux+(s[3]/32-.5)*uz+.5-b['u0'],(s[1]/32-.5)*uz-(s[3]/32-.5)*ux+.5)
        runs=[];cur=[]
        for i,s in enumerate(S):
            u,a=loc(s); surf=16*u if u>=1 else 8+max(0,u-.7)*20
            if (math.floor(u),math.floor(a)) in b['cells'] and s[18] and abs(s[2]-8*b['y']-surf)<12:
                if cur and s[0]-S[cur[-1]][0]>.6: runs.append(cur);cur=[]
                cur.append(i)
        if cur: runs.append(cur)
        for c in runs:
            k=max(c,key=lambda i:loc(S[i])[0]); U=loc(S[k])[0]
            if k in(c[0],c[-1]) or U<1 or V[k]<250: continue   # peaks on the bank itself
            sg=1 if H[min(k+4,len(H)-1)]>H[max(k-4,0)] else -1
            r=dict(name=d['name'],rows=b['rows'],U=U,v=V[k],marks={(q[0]) for q,t in b['cells'].items() if t in 'TC'})
            for deg in(45,60,90):
                i=j=k
                while i>0 and (H[k]-H[i])*sg<math.radians(deg) and k-i<60: i-=1
                while j<len(H)-1 and (H[j]-H[k])*sg<math.radians(deg) and j-k<60: j+=1
                if (H[k]-H[i])*sg<math.radians(deg) or (H[j]-H[k])*sg<math.radians(deg): break
                (ui,ai),(uj,aj)=loc(S[i]),loc(S[j]); path=sum(math.hypot(S[q+1][1]-S[q][1],S[q+1][3]-S[q][3]) for q in range(i,j))/32
                ph=math.radians(deg); g=[S[q] for q in range(i,j+1)]
                r[deg]=dict(d=U-(ui+uj)/2,w=abs(ai-aj)/2,R=path/(H[j]-H[i])/sg,vi=V[i],vm=sum(V[i:j+1])/(j-i+1),vmin=min(V[i:j+1]),vo=V[j],brake=sum(s[8]>0 for s in g)/len(g),lift=sum(s[7]<=0 for s in g)/len(g))
            if 45 in r: out.append(r)
    return out
def tight(kmh,m=.9): v=kmh/3.6/m; return v*v/grip(T,kmh/m)/32
q=lambda l:[round(sorted(l)[int(len(l)*f)],2) for f in(.1,.25,.5,.75,.9)] if l else []
if __name__=='__main__':
    with Pool() as p: P=[r for x in p.map(one,sorted(glob.glob(sys.argv[1]+'/*.json')),chunksize=4) for r in x]
    print(len(P),'passes; gas',)
    for deg in(45,60,90):
        ph=math.radians(deg); G=[r for r in P if deg in r]; c=[r for r in G if r[deg]['brake']==0 and r[deg]['lift']<.1]
        print(deg,'n',len(G),'maps',len({r['name'] for r in G}),'no brake/lift',len(c))
        for n,L in(('all',G),('clean',c)):
            print('  ',n,'d/w over circle',q([r[deg]['d']/r[deg]['w']/((1-math.cos(ph))/math.sin(ph)) for r in L]),'R/tight(mean v)',q([r[deg]['R']/tight(r[deg]['vm']) for r in L]),'R/tight(v in)',q([r[deg]['R']/tight(r[deg]['vi']) for r in L]),'vout-vin',q([r[deg]['vo']-r[deg]['vi'] for r in L]),'d cells',q([r[deg]['d'] for r in L]),'R',q([r[deg]['R'] for r in L]))
    for rows in(2,3,4,5): print('rows',rows,'peak',q([r['U'] for r in P if r['rows']==rows]),sum(r['rows']==rows for r in P))
    print('peak minus lowest mark row middle',q([r['U']-min(r['marks'])-.5 for r in P if r['marks']]),sum(bool(r['marks']) for r in P))
