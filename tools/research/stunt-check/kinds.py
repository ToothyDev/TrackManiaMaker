import json,collections,math,sys
E=json.load(open(sys.argv[1]))
Q=lambda n: n in('CircuitLoopStart','PlatformLoopStart','PlatformLoopEnd') or (n.startswith('Platform') and 'Wall' in n and n!='PlatformWallBorder')
def near(N,a,b,gap=2):
    return any(a(n) and any(b(N[j]) for j in range(i+1,min(len(N),i+1+gap))) for i,n in enumerate(N))
K={
 'ring-in-wallride': lambda N: any(n=='CheckpointRingV' and any(Q(x) for x in N[:i]) and any(Q(x) for x in N[i+1:]) for i,n in enumerate(N)),
 'tube-between-pipes': lambda N: any(n.startswith('Tube') and any(Q(x) for x in N[max(0,i-2):i]) and any(Q(x) for x in N[i+1:i+3]) for i,n in enumerate(N)),
 'pipe-then-ramp': lambda N: near(N,Q,lambda n:'Ramp' in n),
 'ramp-then-pipe': lambda N: near(N,lambda n:'Ramp' in n,Q),
 'loop-then-pipe': lambda N: near(N,lambda n:n.startswith('Loop'),Q,3),
 'pipe-then-loop': lambda N: near(N,Q,lambda n:n.startswith('Loop'),3),
}
out={}
for k,f in K.items():
    m=[e for e in E if f(e['names'])]
    out[k]=m
    print('%-20s %4d els %4d maps'%(k,len(m),len(set(e['map'] for e in m))))
json.dump(out,open(sys.argv[2],'w'))
