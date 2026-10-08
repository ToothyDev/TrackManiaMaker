import json,math
QF=lambda n: n in('StadiumCircuitLoopStart','StadiumPlatformLoopStart','StadiumPlatformLoopEnd') or (n.startswith('StadiumPlatform') and 'Wall' in n and n!='StadiumPlatformWallBorder')
def chunk(e,run=10):
    """Only the blocks the car is in or on (its cell or the one below) from `run` samples before to after the ride,
    plus the rest of each stunt column it rides (the pipe under a wall, the walls on a pipe)."""
    d=json.load(open(e['file']))
    S=[s for s in d['s'] if d['race'] is None or s[0]<=d['race']+0.05]
    a=max(0,e['i0']-run); b=min(len(S)-1,e['i1']+run)
    path=set()
    for s in S[a:b+1]:
        c=(math.floor(s[1]/32),math.floor(s[2]/8),math.floor(s[3]/32)); path|={c,(c[0],c[1]-1,c[2])}
    B=d['blocks']
    idx={i for i,bk in enumerate(B) if any(tuple(c) in path for c in bk['c'])}
    cols={(c[0],c[2]) for i in idx if QF(B[i]['n']) for c in B[i]['c']}
    idx|={i for i,bk in enumerate(B) if QF(bk['n']) and any((c[0],c[2]) in cols for c in bk['c'])}
    idx=sorted(idx); bl=[B[i] for i in idx]
    cx=[c[0] for bk in bl for c in bk['c']]; cz=[c[2] for bk in bl for c in bk['c']]
    return d,bl,(min(cx),max(cx),min(cz),max(cz)),idx
