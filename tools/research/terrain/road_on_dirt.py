# Stretches of road (not dirt road) driven at ground level on dirt terrain, inside a patch (decision 236). For replays: metres driven per stretch;
# for generated maps: its pieces in a row. A stretch ends on dirt road, off the terrain or off its ground (up a slope).
# Usage: road_on_dirt.py <folder of the JSON dump, tools/research/dump> [regex of the map names]; or, for generated tracks,
# road_on_dirt.py spec <built trackmaniamaker.dll> <built dump.dll> <type> <seeds> <seconds> <empty folder>
import collections, glob, json, math, os, re, statistics as st, subprocess, sys
TERRAIN = ('StadiumDirt', 'StadiumDirtHill', 'StadiumDirtBorder')
SCENERY = ('Pillar', 'Inflatable', 'Tube', 'ControlRoad', 'Fabric', 'Clip')

def ground(blocks):
    """Column -> level of the road on its dirt ground."""
    return {(x, z): y + 1 for b in blocks if b['n'] in TERRAIN[:2] for x, y, z in b['c'][:1]}

def cells(blocks):
    """Cell -> road block, the lowest layer of each block's column only."""
    at = {}
    for b in blocks:
        if b['n'] in TERRAIN or any(s in b['n'] for s in SCENERY): continue
        for x, y, z in b['c']: at.setdefault((x, y, z), b['n'])
    return at

def stretches(steps):
    """[(on, what, metres)] -> the runs of asphalt on dirt ground: [(what comes before, blocks, metres, what comes after)]."""
    runs, k = [], 0
    while k < len(steps):
        j = k
        while j < len(steps) and steps[j][0]: j += 1
        if j > k:
            runs.append((steps[k - 1][1] if k else 'start', [s[1] for s in steps[k:j]], sum(s[2] for s in steps[k:j]), steps[j][1] if j < len(steps) else 'finish'))
        k = max(j, k + 1)
    return runs

def show(name, runs):
    print(name, ' | '.join(f"{b[7:]}>{m:.0f} m {len(w)}: {' '.join(dict.fromkeys(x[7:] for x in w))}>{a[7:] if a != 'finish' else a}" for b, w, m, a in runs)[:400])

if __name__ == '__main__' and sys.argv[1] != 'spec':
    name_ok, all_m = re.compile(sys.argv[2] if len(sys.argv) > 2 else r'[A-E]\d\d-(\w+)$'), []
    seen = set()
    for f in sorted(glob.glob(sys.argv[1] + '/*.json')):
        d = json.load(open(f))
        if d['kind'] != 'replay' or not name_ok.match(d['name']) or d['uid'] in seen or not d['race']: continue
        seen.add(d['uid']); dirt = ground(d['blocks'])
        if not dirt: continue
        at, steps = cells(d['blocks']), []
        ss = [s for s in d['s'] if s[0] <= d['race']]
        for a, b in zip(ss, ss[1:]):
            c = (math.floor(b[1] / 32), math.floor(b[2] / 8), math.floor(b[3] / 32)); m = math.dist(a[1:4], b[1:4])
            n, y = next(((at[c[0], y, c[2]], y) for y in (c[1], c[1] - 1) if (c[0], y, c[2]) in at), (None, None))
            if n is None: continue
            on = dirt.get((c[0], c[2])) == y and 'Dirt' not in n
            if steps and steps[-1][:2] == [on, n]: steps[-1][2] += m
            else: steps.append([on, n, m])
        runs = [r for r in stretches(steps) if r[2] >= 8]
        all_m += [r[2] for r in runs]
        if len(sys.argv) < 3: show(d['name'], runs)
    print(f'{len(seen)} maps, {len(all_m)} stretches, metres: median {st.median(all_m):.0f}, sorted {sorted(round(m) for m in all_m)[-25:]}')

if __name__ == '__main__' and sys.argv[1] == 'spec':
    app, dump, kind, seeds, seconds, out = sys.argv[2:]
    names = {b['id']: b['gameName'] for b in json.load(open(os.path.dirname(app) + '/data/catalog/Stadium.json'))['blocks']}
    run = lambda *a: subprocess.run(['dotnet', *a], capture_output=True, text=True, cwd=out).stdout
    os.makedirs(out + '/maps', exist_ok=True); os.makedirs(out + '/json', exist_ok=True)
    tracks = []
    for seed in range(int(seeds)):
        spec = f'{out}/{seed:02}.json'
        if not run(app, 'generate', '--environment', 'Stadium', '--seed', str(seed), '--time', seconds, '--type', kind, '-o', spec): continue
        run(app, 'build', spec, '-o', f'{out}/maps/{seed:02}.Challenge.Gbx')
        tracks.append((seed, json.load(open(spec))['pieces'], json.loads(run(app, 'simulate', spec))['pieces']))
    run(dump, out + '/maps', out + '/json')
    all_m, with_dirt = [], 0
    for i, (seed, pieces, sim) in enumerate(tracks):
        blocks = json.load(open(f'{out}/json/{i:04}.json'))['blocks']; dirt = ground(blocks); with_dirt += bool(dirt)
        metres, steps = {p['pieceIndex']: p['metres'] for p in sim}, []
        for k, q in enumerate(pieces):
            n = names.get(q.get('block'), q.get('prefab') or q.get('area'))
            b = next((b for b in blocks if b['n'] == n and (b['x'], b['y'], b['z']) == (q['x'], q['y'], q['z'])), None)
            steps.append([b is not None and 'Dirt' not in n and any(dirt.get((x, z)) == y for x, y, z in b['c']), 'Stadium' + n.removeprefix('Stadium'), metres.get(k, 0)])
        runs = stretches(steps); all_m += [r[2] for r in runs]; show(str(seed), runs)
    print(f'{kind}: {len(tracks)} tracks, {with_dirt} with dirt ground, {len(all_m)} stretches, metres: median {st.median(all_m or [0]):.0f}, sorted {sorted(round(m) for m in all_m)}')
