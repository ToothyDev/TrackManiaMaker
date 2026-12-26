# The weights of the types race, speed, obstacle, amplified and chaos (decision 233): each block's own weight (its use in the user's
# maps) times a factor for its family, the factors tuned until generated.py shows the shares mix.py measures in Nadeo's tracks.
# The first three have subtypes (decision 235), tuned the same way to the averages of `mix.py … tracks`; of a subtype only what
# differs from its type is written. Puts the types into data/track-types/Stadium.json. Usage: weights.py <repository>
import collections, json, re, sys
R = sys.argv[1] + '/data/'
cat = json.load(open(R + 'catalog/Stadium.json'))
prefabs = [p['id'] for p in json.load(open(R + 'prefabs/Stadium.json'))['prefabs']]
PLATFORM = ['platform-bank-left', 'platform-bank-right', 'platform-surface']

def family(i):
    if i.startswith('dirt'): return 'dirtlink' if 'to-road' in i or 'border' in i else 'dirt'
    if i.startswith(('circuit-ramp', 'road-ramp')): return 'ramp'
    if i.startswith('road-bump'): return 'bump'
    if i.startswith(('circuit', 'platform')) or i == 'checkpoint-ring': return None  # laid with the areas, or by `rings`
    if 'turbo' in i: return 'roulette' if 'roulette' in i else 'turbo'
    if 'checkpoint' in i: return 'cp'
    if 'free-wheel' in i: return 'wheel'
    if 'hole' in i or 'stretch' in i: return 'hole'
    if i.startswith('tilt'): return 'tilt'
    for part, f in (('slope', 'slope'), ('diag', 'diag'), ('corner', 'corner'), ('gt2', 'gt2'), ('gt3', 'gt3'), ('curve', 'gt45')):
        if part in i: return f
    return 'straight' if i == 'road-straight' else None

blocks = [(b['id'], b['weight'], family(b['id'])) for b in cat['blocks'] if b['role'] not in ('start', 'finish')
          and len(b['connectors']) >= 2 and b.get('weight') and family(b['id']) and 'dirt-high-bridge' not in b['id']]
own = {'road-wallride': 34, 'road-wallride-r2': 16, 'road-wallride-uturn': 3, 'road-lane-swap-loop': 7, 'road-lane-swap-loop-from-platform': 7,
       'road-lane-swap-loop-to-platform': 7, 'road-gap-loop': 2, 'road-gap-loop-to-platform': 6, 'road-gap-loop-from-platform': 2, 'loop': 14,
       'pipe-into-loop': 2, 'pipe-into-loop-from-platform': 2, 'loop-onto-pipe': 3, 'loop-onto-pipe-to-platform': 5,
       'pipe-row-into-loop': 3, 'pipe-row-into-loop-from-platform': 3}
BANKED = ('road-checkpoint-left', 'road-checkpoint-right', 'road-turbo-left', 'road-turbo-right', 'road-turbo-roulette-left', 'road-turbo-roulette-right')

NO_PLATFORM = {}  # a subtype's areas: none, and no ramps, loops or wallrides that begin or end on one
DIRT = ['StadiumRoadDirtClip', 'StadiumRoadDirtHighClip', 'StadiumRoadDirtHillTiltClipLeft', 'StadiumRoadDirtHillTiltClipRight']

def area(floor, slope, turbo, cp, bank, pipe, loop, gap, link):
    return {'platform-area': floor, 'circuit-slope-start': slope, 'circuit-slope-straight': slope, 'circuit-slope-end': slope,
            'circuit-turbo': turbo, 'circuit-turbo-left': turbo // 6, 'circuit-turbo-right': turbo // 6,
            'platform-checkpoint': cp, 'platform-checkpoint-left': cp // 3, 'platform-checkpoint-right': cp // 3,
            'circuit-border-slope-straight-top': bank, 'circuit-quarter-pipe': pipe, 'platform-loop-end': loop, 'platform-quarter-pipe': gap,
            'platform-to-road': link}

def weigh(factors, stunts, banked, areas, without=()):
    w = {i: c * factors[f] for i, c, f in blocks if factors.get(f)}
    w.update({i: banked for i in BANKED if i in w})
    w.update(areas)
    w.update({p: k * stunts for p, k in own.items() if areas or 'platform' not in p})
    return {i: v for i, v in w.items() if v and not any(x in i for x in (*without, *(() if areas else ('circuit-ramp',))))}

def rounded(v):
    step = next(s for limit, s in ((20, 1), (100, 5), (500, 10), (1000, 50), (10**9, 100)) if v < limit)
    return max(1, round(v / step) * step)

def changes(sub, whole):
    """A subtype's weights as what differs from its type's; a part only the type has gets 0."""
    sub, whole = ({i: rounded(v) for i, v in w.items()} for w in (sub, whole))
    return {i: sub.get(i, 0) for i in sorted(sub.keys() | whole.keys()) if sub.get(i, 0) != whole.get(i, 0)}

def stay(count, surface=PLATFORM): return {'connectorTypes': surface, 'count': count, 'stay': True}

types = {
    'race': dict(
        description="Like the Race tracks of Nadeo's TMNF campaign: road with platform, with banked turns, over hills or with dirt stretches.",
        minSpeed=90, maxTransitions=stay(2), startHeight=[0, 2, 4, 6, 8], gaps=6.3, rings=10, crossings=8,
        weights=weigh(dict(straight=9, corner=4.5, gt2=7, gt3=17, gt45=17, diag=7, slope=7, tilt=4, turbo=7, cp=14, hole=5.5, wheel=1.5, ramp=8, roulette=1.5),
                      4, 20, area(6000, 3600, 800, 1800, 1000, 1400, 400, 60, 10000))),
    'speed': dict(
        description="Like the Speed tracks of Nadeo's TMNF campaign: fast platform and road in turn, big curves, turbos and jumps, with hills, stunts or dirt stretches; no tight corners, no banked road.",
        minSpeed=180, minShare={'connectorTypes': PLATFORM, 'percent': 25}, maxTransitions=stay(6), startHeight=[2, 4, 6, 8, 10, 13],
        gaps=9.3, rings=10, crossings=8,
        weights=weigh(dict(straight=20, gt3=25, gt45=35, diag=15, slope=20, turbo=15, cp=35, ramp=8, roulette=1.5),
                      4, 0, area(6000, 2600, 1500, 1800, 1200, 400, 200, 100, 1400))),
    'obstacle': dict(
        description="Like the Obstacle tracks of Nadeo's TMNF campaign: road full of obstacles (pillars and holes in the road, narrow pieces, ramps over gaps, slopes), or loops and wallrides joined by road, or platform; no dirt.",
        minSpeed=90, maxTransitions=stay(2), startHeight=[2, 4, 6, 8], gaps=16.7, rings=10,
        weights=weigh(dict(straight=14, corner=3, gt2=8, gt3=20, gt45=15, diag=22, slope=12, tilt=.5, turbo=45, cp=30, hole=75, ramp=250, bump=55, roulette=2),
                      38, 5, area(6000, 1800, 600, 800, 600, 1500, 900, 300, 300), without=('hole-tilt', 'pillar-tilt', 'tilt-stretch', 'bump-slope', 'bump-tilt'))),
}

# amplified: the rarer in real maps the heavier (dirt less, it is only a surface), special blocks twice that, stunts most of all
rare = {i: (400 if f.startswith('dirt') else 1500) / c * (2 if f in ('hole', 'wheel', 'ramp', 'bump', 'roulette') else 1) for i, c, f in blocks}
rare.update({p: 2500 for p in prefabs} | area(1500, 700, 700, 700, 700, 1500, 1500, 1500, 700))
wild = dict(gaps=20, rings=50, crossings=50, bridges=50)
types['amplified'] = dict(
    description='Blocks that are rare on real tracks appear all the time: holes, bumps, ramps, roulettes, loops, wallrides, rings; the rarer, the more.',
    maxTransitions=stay(6), startHeight=[0, 2, 4, 6, 8], **wild, weights=rare)

# chaos: every family equally heavy, shared equally by its parts; the links between surfaces more, so it changes surface often
members = collections.defaultdict(list)
for i, c, f in blocks:
    members['road' if f in ('straight', 'corner', 'gt2', 'gt3', 'gt45', 'diag') else 'turbo' if f == 'roulette' else 'ramp' if f == 'bump' else 'hole' if f == 'wheel' else f].append(i)
even = {i: 3000 / len(ids) for ids in members.values() for i in ids} | {p: 6000 / len(prefabs) for p in prefabs}
even.update(area(5000, 1500, 1500, 900, 1000, 1500, 1500, 500, 4000))
even.update({'circuit-ramp-big': 200, 'circuit-ramp-small-1x05': 200, 'circuit-ramp-small-1x1': 200})
even.update({'dirt-to-road': 1500, 'dirt-high-to-road': 1000, 'dirt-terrain-border': 500})
types['chaos'] = dict(description='Everything can come at any point, on every surface.',
                      maxTransitions=stay(8), startHeight=[0, 2, 4, 6, 8, 10, 13], **wild, weights=even)

# The subtypes: how often each is picked (Nadeo's number of such tracks), what it changes, its weights.
subtypes = {
    'race': dict(
        platform=dict(odds=9, description='Road and platform in turn, now and then a loop or wallride.', minShare={'connectorTypes': PLATFORM, 'percent': 25}, maxTransitions=stay(6),
                      weights=weigh(dict(straight=9, corner=4.5, gt2=7, gt3=17, gt45=17, diag=7, slope=4, tilt=1, turbo=7, cp=14, hole=3, wheel=1.5, ramp=8, roulette=1.5),
                                    4, 10, area(6000, 3600, 800, 1800, 1000, 1400, 400, 60, 6000))),
        banked=dict(odds=6, description='Road with many banked turns, and hills; no platform.',
                    weights=weigh(dict(straight=7, corner=3, gt2=5, gt3=12, gt45=12, diag=5, slope=6, tilt=10, turbo=7, cp=14, hole=3.5, wheel=1.5, ramp=8, roulette=1.5),
                                  2.5, 60, NO_PLATFORM)),
        hills=dict(odds=3, description='Plain road, flat and over hills; no platform, no banked turns.',
                   weights=weigh(dict(straight=16, corner=7, gt2=12, gt3=30, gt45=30, diag=12, slope=12, turbo=7, cp=16, hole=4, wheel=1, ramp=6, roulette=1.5),
                                 2, 0, NO_PLATFORM)),
        dirt=dict(odds=8, description='Road with dirt stretches.', minShare={'connectorTypes': DIRT, 'percent': 20}, maxTransitions=[stay(8, DIRT), stay(2)], startRoad=[0, 200, 400],
                  weights=weigh(dict(straight=9, corner=4.5, gt2=7, gt3=17, gt45=17, diag=7, slope=7, tilt=2, turbo=7, cp=14, hole=5.5, wheel=1.5, ramp=8, roulette=1.5, dirt=6, dirtlink=60),
                                1, 10, area(6000, 3600, 800, 1800, 1000, 0, 0, 0, 1000)))),
    'speed': {
        'no-stunts': dict(odds=3, description='Fast platform and road in turn, with hills; no loops or wallrides.',
                          weights=weigh(dict(straight=20, gt3=25, gt45=35, diag=15, slope=22, turbo=15, cp=35, ramp=8, roulette=1.5),
                                        0, 0, area(6000, 2600, 1500, 1800, 0, 0, 0, 0, 1400))),
        'stunts': dict(odds=2, description='Fast platform and road in turn, with loops, wallrides and pipes.',
                       weights=weigh(dict(straight=20, gt3=25, gt45=35, diag=15, slope=12, turbo=15, cp=35, ramp=8, roulette=1.5),
                                     12, 0, area(6000, 2600, 1500, 1800, 1200, 900, 500, 250, 1400))),
        'dirt': dict(odds=3, description='Fast platform, road and dirt in turn.', minShare=[{'connectorTypes': PLATFORM, 'percent': 15}, {'connectorTypes': DIRT, 'percent': 10}],
                     maxTransitions=[stay(6), stay(8, DIRT)], startHeight=[1, 2, 3],
                     weights=weigh(dict(straight=20, gt3=25, gt45=35, diag=15, slope=8, turbo=25, cp=35, ramp=8, roulette=1.5, dirt=40, dirtlink=50),
                                   0, 0, area(6000, 2600, 1500, 1800, 1200, 100, 50, 30, 9000)))},
    'obstacle': dict(
        stunts=dict(odds=4, description='Loops, wallrides and pipes joined by road and a little platform.',
                    weights=weigh(dict(straight=30, corner=5, gt2=15, gt3=40, gt45=35, diag=22, slope=2, turbo=45, cp=30, hole=4, roulette=2),
                                  60, 0, area(6000, 600, 600, 800, 600, 2500, 1500, 500, 600))),
        hazards=dict(odds=2, description='Road full of pillars, holes, narrow pieces and ramps, with hills; no loops, no platform.',
                     weights=weigh(dict(straight=14, corner=3, gt2=8, gt3=20, gt45=15, diag=22, slope=17, tilt=1.5, turbo=10, cp=30, hole=75, ramp=250, bump=75, roulette=2),
                                   0, 5, NO_PLATFORM, without=('hole-tilt', 'pillar-tilt', 'tilt-stretch', 'bump-slope', 'bump-tilt'))),
        platform=dict(odds=2, description='Mostly platform, flat and sloped, with jumps; few obstacles.', minShare={'connectorTypes': PLATFORM, 'percent': 35}, maxTransitions=stay(8),
                      weights=weigh(dict(straight=14, corner=3, gt2=8, gt3=20, gt45=15, diag=22, slope=20, turbo=45, cp=30, hole=8, ramp=30, roulette=2),
                                    0, 0, area(6000, 5000, 900, 1200, 0, 0, 0, 0, 2000)))),
}
for name, kinds in subtypes.items():
    for k in kinds.values(): k['weights'] = changes(k['weights'], types[name]['weights'])
    types[name]['subtypes'] = kinds

for t in types.values():
    t['weights'] = {i: rounded(v) for i, v in sorted(t['weights'].items())}

# As the file is written: lists of numbers on one line.
path = R + 'track-types/Stadium.json'
data = json.load(open(path)); data['types'].update(types)
data['types'] = {i: {**{f: v for f, v in t.items() if f not in ('weights', 'subtypes')}, 'weights': t['weights'], **({'subtypes': t['subtypes']} if 'subtypes' in t else {})}
                 for i, t in sorted(data['types'].items())}
text = re.sub(r'\[[\s\d,.]+\]', lambda m: '[' + ', '.join(m[0][1:-1].replace(',', ' ').split()) + ']', json.dumps(data, indent=2, ensure_ascii=False))
open(path, 'w').write(text + '\n')
