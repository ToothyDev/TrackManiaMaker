# Issue #83: banked turns of less than 180 degrees in real passes: how far they turn, and where the bank lies in the turn. Args: <dump json dir>
# angles against the bank's own direction (along its rows): in < 0 = heading up the bank, out > 0 = heading down off it; e.g. in -90 out 0 = the bank lies along the exit
import sys,json,glob,math,os,collections
from multiprocessing import Pool
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__))); from banks import fields
from shape import tight
def one(f):
    d=json.load(open(f))
    if d['kind']!='replay': return []
    S=[s for s in d['s'] if len(s)>=20 and (d['race'] is None or s[0]<=d['race']+.05)]; n=len(S)
    if n<20: return []
    H=[math.atan2(s[4],s[6]) for s in S]
    for i in range(1,n): H[i]-=2*math.pi*round((H[i]-H[i-1])/(2*math.pi))
    R=[0]*n
    for i in range(3,n-3): R[i]=(H[i+3]-H[i-3])/max(.01,S[i+3][0]-S[i-3][0])
    V=[math.hypot(s[4],s[6])*3.6 for s in S]; out=[]
    for bi,b in enumerate(fields(d)):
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
            if U<1 or V[k]<250 or len(c)<4: continue
            m=max(c,key=lambda i:abs(R[i])); sg=1 if R[m]>0 else -1
            if abs(R[m])<.15: out.append(dict(name=d['name'],kind='straight')); continue
            i=j=m
            while i>0 and R[i]*sg>.1: i-=1
            while j<n-1 and R[j]*sg>.1: j+=1
            i,j=max(i,3),min(j,n-4)
            # along the bank with uphill on the outside: heading 0; into the bank negative
            up=math.atan2(ux,uz); along=up+sg*math.pi/2; w=lambda x:(x+math.pi)%(2*math.pi)-math.pi
            mid=w((H[k]-along)*sg); hin=math.degrees(mid+(H[i]-H[k])*sg); hout=math.degrees(mid+(H[j]-H[k])*sg)
            path=sum(math.hypot(S[q+1][1]-S[q][1],S[q+1][3]-S[q][3]) for q in range(i,j))/32; turn=(H[j]-H[i])*sg
            A=[loc(S[q])[1] for q in c]; us=[loc(S[q])[0] for q in c]
            e=c[0];g=c[-1]
            out.append(dict(name=d['name'],f=os.path.basename(f),bank=bi,kind='turn',outside=abs(math.degrees(mid))<90,rows=b['rows'],L=b['L'],n=len(b['cells']),turn=math.degrees(turn),hin=hin,hout=hout,U=U,v=V[k],vi=V[i],vo=V[j],
              r=path/max(.1,turn)/tight(sum(V[i:j+1])/(j-i+1)),rad=path/max(.1,turn),brake=sum(s[8]>0 for s in S[i:j+1])/(j-i+1),lift=sum(s[7]<=0 for s in S[i:j+1])/(j-i+1),on=abs(A[-1]-A[0]),ue=us[0],ug=us[-1],
              hon=math.degrees(mid+(H[e]-H[k])*sg),hoff=math.degrees(mid+(H[g]-H[k])*sg),marks=collections.Counter(t for t in b['cells'].values() if t in 'TC')))
    return out
q=lambda l:[round(sorted(l)[int(len(l)*f)],2) for f in(.1,.25,.5,.75,.9)] if l else []
if __name__=='__main__':
    with Pool() as p: P=[r for x in p.map(one,sorted(glob.glob(sys.argv[1]+'/*.json')),chunksize=4) for r in x]
    print('passes',len(P),'nearly straight',sum(r['kind']=='straight' for r in P)); T=[r for r in P if r['kind']=='turn']; print('turning, bank not on the outside',sum(not r['outside'] for r in T)); T=[r for r in T if r['outside']]
    print('turn (30 degree bins)',sorted(collections.Counter(int(r['turn']//30*30) for r in T).items()),'maps',len({r['name'] for r in T}))
    for lo,hi in((20,60),(60,120),(120,155),(155,400)):
        G=[r for r in T if lo<=r['turn']<hi]; print(f'\n{lo}-{hi} deg: {len(G)} passes, {len({r["name"] for r in G})} maps, brake {sum(r["brake"]>.03 for r in G)}, lift {sum(r["lift"]>.1 for r in G)}, with turbo/checkpoint {sum(bool(r["marks"]) for r in G)}')
        for k in('hin','hout','hon','hoff','U','rows','L','n','rad','r','v','on','ue','ug'): print('  ',k,q([r[k] for r in G]))
        print('   in,out to 45 deg',collections.Counter((round(r['hin']/45)*45,round(r['hout']/45)*45) for r in G).most_common(9))
