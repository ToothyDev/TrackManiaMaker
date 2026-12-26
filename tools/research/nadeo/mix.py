# What the user's drives on Nadeo's TMNF campaign tracks (A01-E05) are driven on, by track type (decision 233): share of the distance
# on the ground per kind of block without dirt and scenery (the average over the tracks, each counting the same; in how many tracks a kind
# has over 3 %), hazards per km (holes, ramps, narrow road), jumps over a gap off a road or platform end per 1000 cells.
# Usage: mix.py <folder of the JSON dump, tools/research/dump> [tracks]; with `tracks` one line per track instead: its families of parts
# in % of the distance on the ground, dirt included, and its subtype by them; then each subtype's average mix (decision 236)
import collections, glob, json, math, re, statistics as st, sys

def kind(n):
    for part, k in (('Dirt', 'dirt'), ('Hole', 'hole'), ('Turbo', 'turbo'), ('Checkpoint', 'checkpoint'), ('WallBorder', 'platform'),
                    ('Loop', 'wall/pipe'), ('Wall', 'wall/pipe'), ('Ramp', 'ramp'), ('Bump', 'ramp')):
        if part in n: return k
    if 'Circuit' in n or 'Platform' in n: return 'platform slope' if 'Slope' in n else 'platform'
    if 'Tilt' in n: return 'banked road'
    if 'Slope' in n: return 'road slope'
    return 'road' if 'RoadMain' in n or 'Stretch' in n else 'other'

def subtype(t, on):
    if on['dirt'] > 10: return 'dirt'
    if t == 'Speed': return 'stunts' if on['stunts'] > 10 else 'no-stunts'
    if t == 'Obstacle': return 'stunts' if on['stunts'] > 10 else 'hazards' if on['hazards'] > 10 else 'platform'
    return 'platform' if on['platform'] > 10 else 'banked' if on['banked'] > 9 else 'hills'

rows = []
share, tracks, runs, speed = (collections.defaultdict(f) for f in (collections.Counter, collections.Counter, int, list))
platform, hazards = (collections.defaultdict(list) for _ in range(2))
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
    on, metres, hazard, last = collections.Counter(), 0, 0, None
    for a, b in zip(samples, samples[1:]):
        step = math.dist(a[1:4], b[1:4]); metres += step
        if b[18]:
            n = under(b) or ''
            on[kind(n) if n else 'other'] += step
            cell = (math.floor(b[1] / 32), math.floor(b[3] / 32), n)
            hazard += cell != last and any(k in n for k in ('Hole', 'Ramp', 'Stretch'))
            last = cell
    total = sum(on.values())
    t = 'Dirt (Race)' if on['dirt'] > total / 2 else m[1]
    if 'tracks' in sys.argv:
        family = {'platform': on['platform'] + on['platform slope'], 'stunts': on['wall/pipe'], 'banked': on['banked road'], 'hazards': on['hole'] + on['ramp'],
                  'hills': on['road slope'], 'dirt': on['dirt']}
        ground = total - on['other']
        rows.append((t, d['name'][:3], {k: 100 * v / total for k, v in family.items()}, 3.6 * metres / d['race'], 1000 * hazard / metres, {k: 100 * v / ground for k, v in on.items() if k != 'other'}))
    del on['dirt'], on['other']
    total = sum(on.values()) or 1
    platform[t].append(100 * (on['platform'] + on['platform slope']) / total); hazards[t].append(1000 * hazard / metres)
    runs[t] += 1; share[t].update({k: v / total for k, v in on.items()}); speed[t].append(3.6 * metres / d['race'])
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
groups = collections.defaultdict(list)
for t, name, on, kmh, per_km, kinds in sorted(rows, key=lambda r: (r[0], -r[2]['platform'], r[1])):
    if t in ('Race', 'Speed', 'Obstacle'): groups[t, subtype(t, on)].append((kinds, kmh, per_km))
    print(f'{t:12} {name} ' + ' '.join(f'{k} {v:3.0f}' for k, v in on.items()) + f'  {kmh:3.0f} km/h, hazards per km {per_km:.1f}')
for (t, sub), g in sorted(groups.items()):
    mean = collections.Counter()
    for kinds, _, _ in g: mean.update({k: v / len(g) for k, v in kinds.items()})
    print(f'{t}/{sub}: {len(g)} tracks, {st.median(x[1] for x in g):.0f} km/h, hazards per km {st.median(x[2] for x in g):.1f}: ' + ', '.join(f'{k} {v:.0f}' for k, v in mean.most_common() if v >= .5))
if rows: sys.exit()
for t in sorted(runs):
    total = sum(share[t].values()); cells, plain, ramp, ring = jumps[t]
    print(f'{t}: {runs[t]} tracks, average speed {st.median(speed[t]):.0f} km/h ({min(speed[t]):.0f}-{max(speed[t]):.0f}), gap jumps per 1000 cells: plain {1000 * plain / cells:.1f}, ramp {1000 * ramp / cells:.1f}, through a ring {ring} of {plain + ramp}')
    print('  ' + ', '.join(f'{k} {100 * v / total:.1f} % ({tracks[t][k]})' for k, v in share[t].most_common()))
    print(f'  platform and its slopes: median {st.median(platform[t]):.0f} %, each track {sorted(round(x) for x in platform[t])}; hazards per km: median {st.median(hazards[t]):.1f}, {sorted(round(x, 1) for x in hazards[t])}')
