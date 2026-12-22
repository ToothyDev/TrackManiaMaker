# How real fullspeed maps open (decision 206): road before the platform, start height, first turn, first pieces.
# usage: openings.py JSONDIR   (the dump of tools/research/dump/ over the replays, one JSON per replay)
import json, glob, math, collections, re, sys
def surface(n):
    if 'Platform' in n or 'Circuit' in n: return 'P'
    if 'Dirt' in n: return 'D'
    return 'R' if 'Road' in n else None
def quantiles(x): x = sorted(x); return [x[int(len(x) * p)] for p in (.1, .25, .5, .75, .9)]
best = {}  # each map's fastest replay
for f in sorted(glob.glob(sys.argv[1] + '/*.json')):
    d = json.load(open(f))
    if d['kind'] == 'replay' and d['race'] and (d['uid'] not in best or best[d['uid']]['race'] > d['race']): best[d['uid']] = d
maps = full = 0
heights, road, turns, first = [], [], [], collections.Counter()
for d in best.values():
    S = [s for s in d['s'] if 0 <= s[0] <= d['race']]
    if len(S) < 20: continue
    maps += 1
    cell = {tuple(c): b['n'] for b in d['blocks'] if surface(b['n']) for c in b['c']}
    seq, on, dist, prev = [], collections.Counter(), 0, None  # seq: (metres, block) under the car
    for s in S:
        x, y, z = math.floor(s[1] / 32), math.floor(s[2] / 8), math.floor(s[3] / 32)
        if prev: dist += math.dist(s[1:4], prev[1:4])
        prev = s
        if n := cell.get((x, y, z)) or cell.get((x, y - 1, z)):
            on[surface(n)] += 1
            if not seq or seq[-1][1] != n: seq.append((dist, n))
    if dist / d['race'] * 3.6 < 280 or on['P'] < .4 * sum(on.values()): continue
    full += 1
    heights += [b['y'] for b in d['blocks'] if 'StartLine' in b['n'] or 'StartFinish' in b['n']][:1]
    road.append(next(m for m, n in seq if surface(n) == 'P'))
    v = [(s[0], math.atan2(s[4], s[6])) for s in S if math.hypot(s[4], s[6]) > 5]
    turns += [t for t, a in v if abs((a - v[0][1] + math.pi) % (2 * math.pi) - math.pi) > math.radians(30)][:1]
    first[next((n for _, n in seq if 'StartLine' not in n), '-')] += 1
print(maps, 'maps,', full, 'fullspeed; 10/25/50/75/90 %:')
print('start level', quantiles(heights)); print('road before the platform (m)', [round(q) for q in quantiles(road)], 'under 40 m: %.2f' % (sum(m < 40 for m in road) / full))
print('first 30 degree turn (s)', [round(q, 1) for q in quantiles(turns)]); print('first piece', first.most_common(6))
