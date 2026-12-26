# What the user's fullspeed and tech maps have and generated tracks don't, and the other way round (decision 235).
# Usage: compare.py <fullspeed|tech> <folder of generated tracks as Program.cs writes them> [blocks]
# A generated car rides the walls at the height of the floor, so its walls count by their quarter pipe; only the wall turns differ (see 'steps').
import collections, json, statistics as st, sys
from common import *

def show(label, drives, names):
    time, blocks, maps = collections.Counter(), collections.Counter(), collections.Counter()
    rows, minutes = collections.defaultdict(list), 0
    for d in drives:
        r = d['ride']; t = r[-1][0][0] / 60; minutes += t
        for _, _, k in r: time[k] += 1 / len(r)
        v = [speed(s) for s, _, _ in r]
        rows['average km/h'].append(st.mean(v)); rows['p95 km/h'].append(sorted(v)[int(.95 * len(v))]); rows['s to 300 km/h'].append(next((s[0] for (s, _, _), x in zip(r, v) if x > 300), 99))
        for what in ('Turbo', 'Checkpoint'):  # those within 0.6 s count once
            at = [s[0] for s, i, _ in r if i is not None and what in d['blocks'][i]['n']]
            rows[what.lower() + 's per min'].append(sum(b - a > .6 for a, b in zip([-9] + at, at)) / t)
        floor = [s[2] / 8 for s, _, k in r if k.startswith(('platform', 'road')) and k != 'road loop']
        rows['floor height range (levels)'].append(max(floor) - min(floor))
        rows['levels up per min'].append(sum(max(0, b - a) for a, b in zip(floor, floor[1:])) / t); rows['levels down per min'].append(sum(max(0, a - b) for a, b in zip(floor, floor[1:])) / t)
        on = [n for n, (_, _, k) in enumerate(r) if k in ('pipe/wall', 'tube', 'ring', 'road loop')]
        rides, last = [], None
        for n in on:
            if last is not None and n - last <= 6: rides[-1][1] = n
            else: rides.append([n, n])
            last = n
        rows['stunt rides per min'].append(sum(b - a >= 2 for a, b in rides) / t)
        seen = [names(b) for b in runs(d)]; blocks.update(seen); maps.update(set(seen))
    n = len(rows['average km/h'])
    print(f'== {label}: {n} tracks')
    print('  time: ' + ', '.join(f'{k} {100 * v / n:.0f} %' for k, v in time.most_common(12)))
    for k, v in rows.items(): print(f'  {k:28}' + ' / '.join(f'{sorted(v)[int(p * (n - 1))]:.1f}' for p in (.1, .5, .9)))
    return {k: (v / minutes, 100 * maps[k] / n) for k, v in blocks.items()}

kind, folder = sys.argv[1:3]
ids = {}
for b in json.load(open('app/data/catalog/Stadium.json'))['blocks']: ids.setdefault((b['gameName'], b.get('variant', 0)), b['id'])
names = lambda b: ids.get((b['n'], b['v'])) or ids.get((b['n'], 0)) or b['n']
a, b = show('real ' + kind, real()[kind], names), show('generated', generated(folder), names)
if 'blocks' in sys.argv:
    none = (0, 0)
    for k in sorted(set(a) | set(b), key=lambda k: -abs(a.get(k, none)[0] - b.get(k, none)[0]))[:60]:
        print(f'  {k:34} real {a.get(k, none)[0]:5.2f}/min in {a.get(k, none)[1]:3.0f} % | generated {b.get(k, none)[0]:5.2f} in {b.get(k, none)[1]:3.0f} %')
