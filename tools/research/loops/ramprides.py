# Issue #25, decision 208. Replay rides through a turnaround (decision 169) whose lane back has a takeoff ramp within 8 cells: the ramp's place, the ring, flight.
import collections,math,re
from common import *
cl=lambda s: re.sub(r'\$([0-9a-fA-F]{3}|.)','',s).replace('\ufeff','').strip()[:18]
def catches(d):
    cols=columns(d); at=collections.defaultdict(list)
    for c in cols: at[c['x'],c['z']].append(c)
    for c in cols:
        if not(c['parts'][0].endswith('LoopStart') and c['parts'][-1].endswith('LoopEnd')): continue
        fx,fz=F[c['d']]                       # lane back runs this way from the catch
        for s in(1,-1):
            sx,sz=-fz*s,fx*s                  # side of the entry row
            back={'North':'South','South':'North','East':'West','West':'East'}
            n=0
            for k in range(0,10):             # row: columns one to the side, facing the lane
                r=[q for w in(1,2) for q in at[c['x']+fx*(k+1)+sx*w,c['z']+fz*(k+1)+sz*w] if F[q['d']]==(-sx,-sz) and abs(q['top']-c['top'])<=2]
                if r: n+=1
                elif k>2: break
            if n>=4: yield c,(fx,fz),(sx,sz),n
seen=collections.defaultdict(list); allr=set()
for f,d in maps(replays_only=True):
    cell=collections.defaultdict(list)
    for b in d['blocks']:
        for c in b['c']: cell[tuple(c)].append(b)
    S=[s for s in d['s'] if d['race'] is None or s[0]<=d['race']+.05]
    done=set(); COL=columns(d)
    for c,(fx,fz),(sx,sz),n in catches(d):
        ax,al=(1,4) if fx else (3,6); t=fx or fz
        lo=((c['x'] if fx else c['z']))+.5
        for i,s in enumerate(S):
            if (math.floor(s[1]/32),math.floor(s[3]/32))!=(c['x'],c['z']) or not c['y']<=s[2]/8<=c['top']+1: continue
            if any(abs(i-q)<30 for q in done): continue
            pre=S[max(0,i-18)]; j=i
            while j<len(S)-1 and (S[j][ax]/32-lo)*t<9 and j<i+40: j+=1
            # in: heading at the catch; over the row high up; out: heading back
            if pre[al]*t>=-20 or S[j][al]*t<=20: continue
            if max(q[2] for q in S[max(0,i-12):i+5])/8<c['y']+5: continue
            done.add(i); allr.add((d['name'],c['x'],c['z']))
            for k in range(i,j):
                p=S[k]; g=(math.floor(p[1]/32),math.floor(p[3]/32)); y=math.floor(p[2]/8)
                L=[b for yy in(y,y-1,y-2) for b in cell[g[0],yy,g[1]] if 'Ramp' in b['n'] and F[b['d']]==(-fx,-fz)]
                if L and p[al]*t>0:
                    b=L[0]; at=((b['x']-c['x'])*fx+(b['z']-c['z'])*fz)
                    # leave the ramp's lip, flight until wheels touch again
                    q=k
                    while q<len(S)-1 and ((S[q][ax]/32)-(b['x'] if fx else b['z'])-(1 if t>0 else 0))*t<0: q+=1
                    e=q
                    while e<len(S)-1 and not S[e][18]: e+=1
                    ring=None
                    for m in range(q-3,min(q+15,len(S))):
                        for yy in range(int(S[m][2]//8)-3,int(S[m][2]//8)+1):
                            for r in cell[math.floor(S[m][1]/32),yy,math.floor(S[m][3]/32)]:
                                if r['n'].endswith('RingV'): ring=((r['x']-b['x'])*fx+(r['z']-b['z'])*fz,r['y']-b['y'],round(S[m][2]-8*r['y'],1))
                    apex=max(w[2] for w in S[k:e+1])-8*(b['y']+1)
                    fl=[ [z['n'][7:].replace('Circuit','C') for z in cell[b['x']+fx*u,b['y'],b['z']+fz*u]][:1] or ['-'] for u in range(1,7)]
                    W=1
                    for dirn in(1,-1):
                        m=1
                        while any(q['x']==c['x']+sx*m*dirn and q['z']==c['z']+sz*m*dirn and q['d']==c['d'] and q['parts'][0].endswith('LoopStart') for q in COL): m+=1; W+=1
                    inrow=[m for m in(1,2) if any((q['x'],q['z'])==(c['x']+3*fx+sx*m,c['z']+3*fz+sz*m) and F[q['d']]==(-sx,-sz) for q in COL)]
                    rc=(b['x'],b['z']); near=[]
                    for u in range(-6,7):
                        for w in(-1,0,1):
                            for yy in range(b['y']-2,b['y']+3):
                                for z in cell[b['x']+fx*u+sx*w,yy,b['z']+fz*u+sz*w]:
                                    if 'Checkpoint' in z['n'] or z['n'].endswith('CP') or 'WallPub' in z['n'] and w: near.append((u,w,z['y']-b['y'],z['n'][7:].replace('Platform','P')))
                    same=[z['n'][7:] for yy in range(b['y']-1,b['y']+3) for z in cell[b['x'],yy,b['z']] if z is not b]
                    print('near',cl(d['name']).ljust(18),b['n'][14:],'at',at,'catch',W,'rowlane',inrow[:1],'same',sorted(set(same)),'near',sorted(set(near))[:5])
                    row=(cl(d['name']),b['n'][14:] if 'Circuit' in b['n'] else b['n'][7:],at,b['y']-c['y'],round(sp(S[i-15])),round(sp(S[q])),round(sp(S[min(e,len(S)-1)])),round(S[e][0]-S[q][0],2),round(math.dist((S[q][1],S[q][3]),(S[e][1],S[e][3]))/32,1),round(apex,1),round((S[e][2]-S[q][2])/8,1),ring,n,' '.join(w[0] for w in fl))
                    seen[row[0]].append(row); break
R=[r for v in seen.values() for r in v]
print('turnaround rides',len(allr),'with ramp',len(R),'maps',len(seen))
print('map ramp at dy vin vlip vland airT airCells apex dLev ring row floor')
for r in sorted(R,key=lambda r:(r[1],r[2])): print(*r)
