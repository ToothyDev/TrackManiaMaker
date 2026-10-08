import json,math,sys
def chunk(e,pad=1,run=10):
    d=json.load(open(e['file']))
    S=[s for s in d['s'] if d['race'] is None or s[0]<=d['race']+0.05]
    a=max(0,e['i0']-run); b=min(len(S)-1,e['i1']+run)
    xs=[math.floor(s[1]/32) for s in S[a:b+1]]; zs=[math.floor(s[3]/32) for s in S[a:b+1]]
    x0,x1,z0,z1=min(xs)-pad,max(xs)+pad,min(zs)-pad,max(zs)+pad
    bl=[bk for bk in d['blocks'] if any(x0<=c[0]<=x1 and z0<=c[2]<=z1 for c in bk['c'])]
    cx=[c[0] for bk in bl for c in bk['c']]; cz=[c[2] for bk in bl for c in bk['c']]
    idx=[i for i,bk in enumerate(d['blocks']) if any(x0<=c[0]<=x1 and z0<=c[2]<=z1 for c in bk['c'])]
    return d,bl,(min(cx),max(cx),min(cz),max(cz)),idx
