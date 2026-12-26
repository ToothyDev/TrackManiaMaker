# What the user's drives on Nadeo's TMNF campaign tracks (A01-E05) are driven on, by track type (decision 232): share of the distance
# on the ground per kind of block, in how many tracks a kind has over 3 %, jumps over a gap off a road or platform end per 1000 cells.
# Usage: mix.py <folder of the JSON dump, tools/research/dump>
import collections, glob, json, math, re, statistics as st, sys

def kind(n):
    for part, k in (('Dirt', 'dirt'), ('Hole', 'hole'), ('Turbo', 'turbo'), ('Checkpoint', 'checkpoint'), ('WallBorder', 'platform'),
                    ('Loop', 'wall/pipe'), ('Wall', 'wall/pipe'), ('Ramp', 'ramp'), ('Bump', 'ramp')):
        if part in n: return k
    if 'Circuit' in n or 'Platform' in n: return 'platform slope' if 'Slope' in n else 'platform'
    if 'Tilt' in n: return 'banked road'
    if 'Slope' in n: return 'road slope'
    return 'road' if 'RoadMain' in n or 'Stretch' in n else 'other'

share, tracks, runs, speed = (collections.defaultdict(f) for f in (collections.Counter, collections.Counter, int, list))
jumps = collections.defaultdict(lambda: [0, 0, 0, 0])  # cells, plain, off a ramp, through a ring
for f in sorted(glob.glob(sys.argv[1] + '/*.json')):
    d = json.load(open(f))
    m = re.fullmatch(r'[A-E]\d\d-(\w+)', d['name'])
    if not m or d['kind'] != 'replay' or d['name'].startswith('D15'): continue  # D15: eight minutes of laps on dirt
    block, column = {}, collections.defaultdict(list)
    for b in sorted(d['blocks'], key=lambda b: -len(b['c'])):
        for x, y, z in b['c']:
            block[x, y, z] = b['n']
            if 'Grass' not in b['n']: column[x, z].append((y, b['n']))
    under = lambda s: (lambda x, y, z: block.get((x, y, z)) or block.get((x, y - 1, z)))(math.floor(s[1] / 32), math.floor(s[2] / 8), math.floor(s[3] / 32))
    samples = [s for s in d['s'] if s[0] <= d['race']]
    on, metres = collections.Counter(), 0
    for a, b in zip(samples, samples[1:]):
        step = math.dist(a[1:4], b[1:4]); metres += step
        if b[18]: on[kind(n) if (n := under(b)) else 'other'] += step
    total = sum(on.values())
    t = 'Dirt (Race)' if on['dirt'] > total / 2 else m[1]
    runs[t] += 1; share[t].update(on); speed[t].append(3.6 * metres / d['race'])
    tracks[t].update(k for k, v in on.items() if v > .03 * total)
    cells = [(math.floor(s[1] / 32), math.floor(s[3] / 32)) for s in samples]
    J = jumps[t]; J[0] += sum(a != b for a, b in zip(cells, cells[1:])) + 1
    falls = lambda i: i + 1 < len(samples) and samples[i][18] == 0 and samples[i + 1][5] - samples[i][5] <= -15 * max(1e-3, samples[i + 1][0] - samples[i][0])
    i = 0
    while i < len(samples):
        j = i
        while falls(j): j += 1
        if j - i >= 2:
            n = under(samples[max(0, i - 1)]) or ''
            if any(all(y * 8 > s[2] for y, _ in column[c]) for s, c in zip(samples[i:j], cells[i:j])) and kind(n) not in ('wall/pipe', 'dirt'):
                J[2 if 'Ramp' in n else 1] += 1
                J[3] += any('Ring' in n for c in cells[i:j] for _, n in column[c])
        i = j + 1
for t in sorted(runs):
    total = sum(share[t].values()); cells, plain, ramp, ring = jumps[t]
    print(f'{t}: {runs[t]} tracks, average speed {st.median(speed[t]):.0f} km/h ({min(speed[t]):.0f}-{max(speed[t]):.0f}), gap jumps per 1000 cells: plain {1000 * plain / cells:.1f}, ramp {1000 * ramp / cells:.1f}, through a ring {ring} of {plain + ramp}')
    print('  ' + ', '.join(f'{k} {100 * v / total:.1f} % ({tracks[t][k]})' for k, v in share[t].most_common()))
