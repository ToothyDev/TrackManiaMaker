# Material under each wheel per row of samples.npz (curve-grip/cache.py) -> lab.npy; needs materials/ run first: json/ -> matj/ (decision 223)
import json,glob,os,collections,numpy as np
z=np.load('samples.npz'); m=z['m']; n=z['n']
fs=sorted(glob.glob('json/*.json')); lab=[]
cache={}
for r in m:
    i=int(r[0])
    if i not in cache: cache[i]={round(x[0],3):x[1:] for x in json.load(open('matj/'+os.path.basename(fs[i])))}
    lab.append(cache[i].get(round(r[1],3),['?']*4))
lab=np.array(lab); np.save('lab.npy',lab)
same=(lab==lab[:,:1]).all(1)
print('materials (all 4 wheels same, all on ground):')
g=same&(m[:,7]==15)
for k,c in collections.Counter(lab[g,0]).most_common(20):
    q=g&(lab[:,0]==k); print(k,c,len(set(m[q,0])),'slide%%%.0f'%(100*(m[q,8]>0).mean()),[(str(a),b) for a,b in collections.Counter(n[q]).most_common(4)])
