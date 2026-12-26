# The same shares as mix.py, of generated tracks (simulated run), to tune a type's weights by (decision 233).
# Usage: generated.py <built trackmaniamaker.dll> <type, or type/subtype> <seeds> <seconds> <empty folder for the tracks>
import collections, json, os, statistics as st, subprocess, sys, time
from concurrent.futures import ThreadPoolExecutor
app, kind_of_track, seeds, seconds, out = sys.argv[1], sys.argv[2], int(sys.argv[3]), sys.argv[4], sys.argv[5]
names = {b['id']: b['gameName'] for b in json.load(open(os.path.dirname(app) + '/data/catalog/Stadium.json'))['blocks']}

def kind(block):
    n = names[block]
    for part, k in (('Dirt', 'dirt'), ('Hole', 'hole'), ('Turbo', 'turbo'), ('Checkpoint', 'checkpoint'), ('Ramp', 'ramp'), ('Bump', 'ramp')):
        if part in n: return k
    if 'Circuit' in n or 'Platform' in n: return 'platform slope' if 'Slope' in n else 'platform'
    return 'banked road' if 'Tilt' in n else 'road slope' if 'Slope' in n else 'road'

def step_kind(s):
    if any(k in s for k in ('wall', 'pipe', 'loop', 'turnaround')): return 'wall/pipe'
    return 'platform slope' if 'slope' in s or 'bank' in s else 'turbo' if 'turbo' in str(s.get('floor')) else 'platform'

def track(seed):
    f = f"{out}/{kind_of_track.replace('/', '-')}-{seed}.json"; start = time.time()
    r = subprocess.run(['dotnet', app, 'generate', '--environment', 'Stadium', '--seed', str(seed), '--time', seconds, '--type', kind_of_track, '-o', f], capture_output=True, text=True)
    took = time.time() - start
    if r.returncode: return None
    return json.load(open(f))['pieces'], json.loads(subprocess.run(['dotnet', app, 'simulate', f], capture_output=True, text=True).stdout), took

share, tracks, speed, took, platform, hazards, dirt, hops = collections.Counter(), collections.Counter(), [], [], [], [], [], 0
with ThreadPoolExecutor(4) as pool:
    for t in filter(None, pool.map(track, range(seeds))):
        pieces, run, seconds_taken = t
        on = collections.Counter()
        for p in run['pieces']:
            q = pieces[p['pieceIndex']]
            for s in q.get('path') or [None]:
                on[step_kind(s) if s else 'wall/pipe' if q.get('prefab') else kind(q['block'])] += p['metres'] / len(q.get('path') or [None])
        total = sum(on.values())
        platform.append(100 * (on['platform'] + on['platform slope']) / total)
        dirt.append(100 * on['dirt'] / total)
        hazards.append(1000 * sum(any(k in q.get('block', '') for k in ('hole', 'ramp', 'stretch')) for q in pieces) / run['metres'])
        share.update({k: v / total for k, v in on.items()}); tracks.update(k for k, v in on.items() if v > .03 * total)
        speed.append(3.6 * run['metres'] / run['estimatedSeconds']); took.append(seconds_taken)
        hops += sum(a.get('block') == b.get('block') == 'platform-to-road' for a, b in zip(pieces, pieces[1:]))
print(f'{kind_of_track}: {len(speed)} of {seeds} found, {st.median(took):.1f} s each (at most {max(took):.1f}), average speed {st.median(speed):.0f} km/h ({min(speed):.0f}-{max(speed):.0f}), onto the platform and straight off {hops}')
print('  ' + ', '.join(f'{k} {100 * v / sum(share.values()):.1f} % ({tracks[k]})' for k, v in share.most_common()))
print(f'  platform and its slopes: median {st.median(platform):.0f} %, each track {sorted(round(x) for x in platform)}; hazards per km: median {st.median(hazards):.1f}, {sorted(round(x, 1) for x in hazards)}' + (f'; dirt {sorted(round(x) for x in dirt)}' if any(dirt) else ''))
