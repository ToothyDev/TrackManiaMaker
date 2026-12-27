# How often the brake is pressed on a ride over a loop, and the share of its speed the car keeps; the same on walled turns and turnarounds (decisions 235 and 237, issue #112): python3 brake.py, in the folder with json/
from common import *
import multiprocessing as mp
def one(f):
    d=json.load(open(f))
    if d['kind']!='replay': return [],0,0,None
    cols,S,R=rides(d); out=[]
    road={tuple(q) for b in d['blocks'] if b['n'] in('StadiumLoopLeft','StadiumLoopRight') for q in b['c']}
    runs=[]; cur=None
    for i,s in enumerate(S):
        c=(math.floor(s[1]/32),math.floor(s[2]/8),math.floor(s[3]/32))
        if c in road or (c[0],c[1]-1,c[2]) in road:
            if cur and s[0]-S[cur[1]][0]<=.6: cur[1]=i
            else: cur=[i,i]; runs.append(cur)
    runs=[('road loop',a,b) for a,b in runs]+[('pipe loop',r['i0'],r['i1']) for r in R if any(kind(cols[c])=='S' for c in r['cols'])]
    # walled turns (a curved wall touched) and turnarounds or walls ridden without one: on the wall = the car tilted more than 60 deg
    curved={tuple(q) for b in d['blocks'] if 'PlatformGTCurve' in b['n'] and 'Wall' in b['n'] for q in b['c']}
    cell=lambda s:(math.floor(s[1]/32),math.floor(s[2]/8),math.floor(s[3]/32))
    for r in R:
        if any(kind(cols[c])=='S' for c in r['cols']): continue
        # (rides() knows no curved walls, so a turn's ride is the stretch of tilted samples round it)
        a,b=r['i0'],r['i1']
        while b+1<len(S) and cell(S[b+1]) in curved: b+=1
        while a>0 and cell(S[a-1]) in curved: a-=1
        runs.append(('turn' if any(cell(s) in curved for s in S[a:b+1]) else 'no turn',a,b))
    seen=set()
    for k,a,b in runs:
        if k in('turn','no turn'):
            on=[i for i in range(a,b+1) if len(S[i])>13 and 1-2*(S[i][10]**2+S[i][12]**2)<.5]
            if len(on)<4 or any(i in seen for i in on): continue
            seen.update(range(a,b+1))
            a,b=on[0],on[-1]; turn=0
            for p,q in zip(S[a:b],S[a+1:b+1]):
                if min(math.hypot(p[4],p[6]),math.hypot(q[4],q[6]))>3: turn+=(math.atan2(q[4],q[6])-math.atan2(p[4],p[6])+math.pi)%(2*math.pi)-math.pi
            if k=='turn' and abs(turn)<math.radians(60): continue
            if k=='no turn' and math.cos(math.atan2(S[b][4],S[b][6])-math.atan2(S[a][4],S[a][6]))>-.5: continue
            k='walled turn' if k=='turn' else 'turnaround'
        W=S[a:b+1]
        # upside down at some point (car's up vector points down) = really over the top; attitude quaternion x,y,z,w
        up=[1-2*(s[10]**2+s[12]**2) if len(s)>13 else 1 for s in W]
        if len(W)<4 or (k in('road loop','pipe loop') and min(up)>-.5): continue
        t=[i for i,u in enumerate(up) if u<0.5]  # on the wall or roof (more than 60 deg off level)
        br=[s[8]>0 for s in W]; steep=[s[8]>0 for i,s in enumerate(W) if up[i]<.5]
        T=min(len(S)-1,b+20)
        after=next((n for n,s in enumerate(S[b+1:]) if s[8]>0),None)
        out.append((k,sum(br),sum(steep),len(steep),sp(S[a]),sp(W[-1]),S[b+1+after][0]-S[b][0] if after is not None else 99,d['name'][:20],W[0][0]))
    return out,sum(s[8]>0 for s in S),len(S),(S[1][0]-S[0][0] if len(S)>1 else None)
if __name__=='__main__':
    A=mp.Pool().map(one,sorted(glob.glob('json/*.json')))
    print('brake pressed overall %.1f%% of samples; step'%(100*sum(a[1] for a in A)/sum(a[2] for a in A)),A[0][3], 'brake values',collections.Counter(s[8] for f in sorted(glob.glob('json/*.json'))[:40] for s in json.load(open(f)).get('s',[])).most_common(4))
    for k in('road loop','pipe loop','walled turn','turnaround'):
        L=[e for a in A for e in a[0] if e[0]==k]; r=sorted(e[5]/e[4] for e in L); q=lambda p:r[int(len(r)*p)]
        print(k,len(L),'rides,',len({e[7] for e in L}),'maps; any brake',sum(e[1]>0 for e in L),'; brake while steep/upside down',sum(e[2]>0 for e in L),'; for >=30% of it',sum(e[2]>=.3*e[3]>0 for e in L),'; brake within 1 s after',sum(e[6]<=1 for e in L))
        print('   exit/entry speed min %.2f p5 %.2f p25 %.2f p50 %.2f p90 %.2f; lost over half: %d; kept under 0.7: %d'%(r[0],q(.05),q(.25),q(.5),q(.9),sum(x<.5 for x in r),sum(x<.7 for x in r)))
        for e in sorted((e for e in L if e[2]>0),key=lambda e:e[5]/e[4])[:14]: print('    ',e[7],'t%.1f'%e[8],'%d>%d'%(e[4],e[5]),'brake samples steep %d/%d'%(e[2],e[3]))
