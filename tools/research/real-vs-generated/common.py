# The user's drives and generated tracks in one form (decision 235), for compare.py and fit.py. Folders beside the scripts' working
# directory: json/ = the user's maps and replays (tools/research/dump), app/ = a build of the command line (for its data/).
import collections, glob, json, math, re

plain = lambda s: re.sub(r'\$([0-9a-fA-F]{3}|[a-zA-Z$])', '', s).replace('\ufeff', '').strip()
speed = lambda s: math.dist((0, 0, 0), s[4:7]) * 3.6
# The user's own road maps with many turns at lower speeds: picked by hand from all with 60 % road and under 300 km/h on average.
TECH = ['TILL DAWN - a tech story', 'UNSTOPPABLE - a tech story', "TrackMaster's 014", 'Salmon Velvet !?', 'Around The Roads', 'Rocky Vs Drago  oo',
        'Banana Streets )', 'Noizy Clouds', 'TT5', 'To-Fast']

def pipe(n): return n in ('StadiumCircuitLoopStart', 'StadiumPlatformLoopStart', 'StadiumPlatformLoopEnd') or n.startswith('StadiumPlatform') and 'Wall' in n and n != 'StadiumPlatformWallBorder'
def surface(n):
    if pipe(n): return 'pipe/wall'
    for part, k in (('Ring', 'ring'), ('Ramp', 'ramp'), ('Tube', 'tube'), ('Dirt', 'dirt'), ('PlatformToRoad', 'platform-road link')):
        if part in n: return k
    if n in ('StadiumLoopLeft', 'StadiumLoopRight'): return 'road loop'
    if 'Circuit' in n or 'Platform' in n: return 'platform slope' if 'Slope' in n else 'platform flat'
    if 'Tilt' in n: return 'road banked'
    if 'Slope' in n or 'Up' in n or 'Down' in n: return 'road slope'
    return 'road flat' if 'RoadMain' in n else 'other'

def ride(d):
    """The samples of a drive up to the finish, each with the index of the block it is in or on (None = air) and its surface."""
    cell = {tuple(c): i for i, b in enumerate(d['blocks']) for c in b['c']}
    out = []
    for s in d['s']:
        if s[0] > d['race'] + .05: break
        x, y, z = math.floor(s[1] / 32), math.floor(s[2] / 8), math.floor(s[3] / 32)
        i = cell.get((x, y, z), cell.get((x, y - 1, z)))
        out.append((s, i, 'air' if i is None else surface(d['blocks'][i]['n'])))
    return out

def runs(d, slower_than=1e9):
    """The blocks a drive goes over, one after another."""
    last = None
    for s, i, _ in ride(d):
        if i is not None and i != last:
            last = i
            if speed(s) < slower_than: yield d['blocks'][i]

def real():
    """The user's drives by set: fullspeed (at least 350 km/h on average, 40 % platform), tech (TECH), all; Nadeo's campaign and our own test maps left out."""
    sets, seen = {'fullspeed': [], 'tech': [], 'all': []}, set()
    for f in sorted(glob.glob('json/*.json')):
        d = json.load(open(f))
        if d['kind'] != 'replay' or not d['race'] or d['uid'] in seen: continue
        seen.add(d['uid']); name = plain(d['name'])
        if re.fullmatch(r'[A-E]\d\d-\w+', name) or name.startswith(('TMMaker', 'Random', 'GT curves')) or len(d['s']) < 100: continue
        d['ride'] = ride(d); n = len(d['ride']) or 1
        platform = sum(i is not None and ('Platform' in d['blocks'][i]['n'] or 'Circuit' in d['blocks'][i]['n']) for _, i, _ in d['ride']) / n
        dirt = sum(k == 'dirt' for _, _, k in d['ride']) / n
        if sum(speed(s) for s, _, _ in d['ride']) / n >= 350 and platform >= .4 and dirt < .2 and 25 < d['race'] < 120: sets['fullspeed'].append(d)
        if name in TECH: sets['tech'].append(d)
        sets['all'].append(d)
    return sets

def generated(folder):
    for f in sorted(glob.glob(folder + '/*.json')):
        d = json.load(open(f)); d['ride'] = ride(d); yield d
