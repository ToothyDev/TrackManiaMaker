# Fits the copper price of a map (issue 47, decision 199): price = base + sum of a price per block name.
# Input: the dump of tools/research/dump/ (maps and replays carry `cost` and `uid`).
# Usage: python3 -I fit.py <dump-dir> [<out.json>]   (needs numpy, scipy)
# Prints the cross-validated error per regularisation strength, then fits on all maps with the best one.
import json, glob, sys, collections, numpy as np
from scipy.optimize import lsq_linear

FREE = {'StadiumDirt', 'StadiumGrass', 'StadiumWater'}  # terrain, price 0 in the game files
groups = collections.defaultdict(list)
for f in sorted(glob.glob(sys.argv[1] + '/*.json')):
    d = json.load(open(f))
    if d.get('cost') is not None: groups[d['uid'] or d['file']].append(d)
maps = []
for uid, L in sorted(groups.items()):
    cost = float(np.median([d['cost'] for d in L]))  # copies of one map can differ by a few coppers
    if cost % 100 == 0: continue  # round prices: likely set by hand with a tool
    maps.append((cost, collections.Counter(b['n'] for b in L[0]['blocks'] if b['n'] not in FREE)))
names = sorted({n for _, c in maps for n in c}); ix = {n: i for i, n in enumerate(names)}
N, K = len(maps), len(names)
X = np.zeros((N, K + 1)); X[:, K] = 1; y = np.array([c for c, _ in maps])
for i, (_, c) in enumerate(maps):
    for n, k in c.items(): X[i, ix[n]] = k
print(f'maps {N}, block names {K}')

def fit(rows, lam, prior):
    # least squares on relative error, ridge pulling every block price toward `prior`, all prices >= 0
    W = X[rows] / y[rows, None]
    R = np.sqrt(lam) * np.eye(K + 1); R[K, K] = 0
    A = np.r_[W, R]; b = np.r_[np.ones(rows.sum()), np.r_[np.full(K, prior), 0] * np.sqrt(lam)]
    return lsq_linear(A, b, bounds=(0, np.inf)).x

fold = np.random.default_rng(0).integers(0, 5, N)
best = None
for lam in [1e-5, 3e-5, 1e-4, 3e-4, 1e-3]:
    p = np.zeros(N)
    for k in range(5):
        p[fold == k] = X[fold == k] @ fit(fold != k, lam, 2.5)
    e = np.abs(p - y) / y
    print(f'lam {lam:g}: relative error on unseen maps median {np.median(e):.3f} p75 {np.percentile(e, 75):.3f} p90 {np.percentile(e, 90):.3f}')
    if best is None or np.median(e) < best[0]: best = (np.median(e), lam)
c = fit(np.ones(N, bool), best[1], 2.5)
blocks = {n: round(float(c[ix[n]]), 2) for n in names} | {n: 0 for n in FREE}
blocks = dict(sorted(blocks.items()))
default = round(float(np.median(c[:K])), 2)
e = np.abs(X @ np.r_[[blocks[n] for n in names], round(float(c[K]), 1)] - y) / y
print(f'chosen lam {best[1]:g}; base {c[K]:.1f}, default {default}; in-sample median {np.median(e):.3f} max {e.max():.2f}')
if len(sys.argv) > 2:
    json.dump({'note': 'An ESTIMATE of the copper price, not the game formula (unknown): base + sum of block prices, fitted to real maps by tools/research/coppers/fit.py (decision 199).',
               'base': round(float(c[K]), 1), 'default': default, 'blocks': blocks}, open(sys.argv[2], 'w'), indent=1)
