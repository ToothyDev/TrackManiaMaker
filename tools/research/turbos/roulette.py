"""How strong a turbo roulette boosts, by the race clock (decision 220).

Run in the folder with json/ (the dump of tools/research/dump/). Per 0.1 s step on a roulette with gas, no brake and at
least two wheels down: the acceleration, gravity along the slope apart, over the table's turbo acceleration at that speed.
Prints how well each period explains the strengths, the strength by phase of the 1 s cycle, and the lowest, mean and
highest mean over a boost of a given length."""
import collections, glob, json, math, statistics as st
TABLE = json.load(open('/home/user/TrackManiaMaker/data/physics/Stadium.json'))
CURVE = [(p['speed'], p['value']) for p in TABLE['turbo']['acceleration']['points']]
G = TABLE['slopeGravity']['value']
sp = lambda s: math.sqrt(s[4]**2 + s[5]**2 + s[6]**2)
wheels = lambda s: bin(int(s[18])).count('1')

def turbo(kmh):
    for (a, b), (c, d) in zip(CURVE, CURVE[1:]):
        if kmh <= c: return b + (d - b) * (kmh - a) / (c - a)
    return CURVE[-1][1]

def steps():
    seen = set()
    for f in sorted(glob.glob('json/*.json')):
        text = open(f).read()
        if 'Roulette' not in text: continue
        d = json.loads(text)
        if d['kind'] != 'replay': continue
        cells = {tuple(c): b['n'] for b in d['blocks'] if 'Turbo' in b['n'] for c in b['c']}
        def on(s):
            x, y, z = math.floor(s[1] / 32), math.floor(s[2] / 8), math.floor(s[3] / 32)
            return 'Roulette' in (cells.get((x, y, z)) or cells.get((x, y - 1, z)) or '')
        S = [s for s in d['s'] if d['race'] is None or s[0] <= d['race'] + .05]
        for a, b in zip(S, S[1:]):
            dt, v = b[0] - a[0], (sp(a) + sp(b)) / 2
            if dt <= 0 or not (on(a) and on(b)) or not a[7] or a[8] or min(wheels(a), wheels(b)) < 2: continue
            if (key := (round(a[0], 2), round(v, 3))) in seen: continue  # the same run saved twice
            seen.add(key)
            yield a[0] + dt / 2, ((sp(b) - sp(a)) / dt + G * (b[2] - a[2]) / dt / v) / turbo(v * 3.6), f

P = list(steps())
print(len(P), 'steps from', len({p[2] for p in P}), 'replays')
def spread(period):
    bins = collections.defaultdict(list)
    for t, x, _ in P: bins[int(t % period / period * 10)].append(x)
    return sum((x - st.mean(b))**2 for b in bins.values() for x in b) / max(1, sum(len(b) - 1 for b in bins.values()))
print('variance', round(st.pvariance([p[1] for p in P]), 3), 'left by period', sorted((round(spread(.3 + .005 * i), 3), round(.3 + .005 * i, 3)) for i in range(200))[:5])
N = 50
def at(phase):
    w = [(max(0, 1 - abs((t - phase + .5) % 1 - .5) / .1), x) for t, x, _ in P if x > .7]  # (below: not really boosted)
    return sum(a * x for a, x in w) / sum(a for a, _ in w)
cycle = [at(i / N) for i in range(N)]
print('strength by phase (0, 0.1, ...)', [round(x, 2) for x in cycle[::5]])
for seconds in (.5, .6, .75, 1):
    k = round(seconds * N)
    means = [sum(cycle[(i + j) % N] for j in range(k)) / k for i in range(N)]
    print(f'boost of {seconds} s: {min(means):.2f} - {st.mean(means):.2f} - {max(means):.2f}')
