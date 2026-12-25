#!/usr/bin/env python3
"""Builds data/catalog/Stadium.json (task 9.2-9.4, decision 87).

Inputs (all in the repository):
  data/raw/tmnf-blocks.json    the game's block data (extract-blocks): cells, clips, start/finish/checkpoint
  data/raw/stadium-survey.json how the user's maps and replays use each block (survey): variants,
                               measured road ends (height of the road surface, grade), directions driven
  data/catalog/Stadium.json    the current catalog: entries listed in KEEP stay exactly as they are
                               (hand-confirmed in earlier in-game tests), only their weight is (re)set

Everything else comes from the BLOCKS table below, which names the blocks to add and gives them our
ids. Cells and clip road ends are copied from the game data; slopes (incline) come from the grades
measured in replays; road ends without a clip (platform surfaces) only where cars were measured
crossing them at the platform surface height. Nothing is guessed: a value without data is marked
"unconfirmed". Run from the repository root:  python3 scripts/stadium-catalog.py
"""
import json
import sys

DUMP = 'data/raw/tmnf-blocks.json'
SURVEY = 'data/raw/stadium-survey.json'
CATALOG = 'data/catalog/Stadium.json'

SIDES = ['North', 'East', 'South', 'West']

# Our own connector type for road ends without a clip: the flat top of the platform blocks.
PLATFORM = 'platform-surface'
PLATFORM_HEIGHT = 6.68           # measured: surface above the floor of the block's cell (m)
PLATFORM_TOLERANCE = 0.8
MIN_SURFACE_CROSSINGS = 12       # a platform road end needs this many measured crossings on the ground

# Thin platform slopes whose low end lies in the top of the cell beneath the block (task 9.13, decision
# 129): the survey measured it 1.31 m below the block's lowest floor, i.e. at the platform height of
# the cell below, which the game gives no unit. Their surface ends may be on that cell.
BELOW = ['StadiumPlatformSlope2Straight', 'StadiumPlatformBiSlope2End']

# The thin platform set's own pieces are never generated (user, session 36, decision 130): they drive
# exactly like the thick (circuit) set, which already works, so they add nothing. Kept in the catalog
# (weight 0) for hand-written specs. Its checkpoints stay: the platform has no other checkpoint.
THIN = ['StadiumPlatformTurbo', 'StadiumPlatformTurboUp', 'StadiumPlatformTurboDown', 'StadiumPlatformTurboLeft',
        'StadiumPlatformTurboRight', 'StadiumPlatformBiSlope2Start', 'StadiumPlatformSlope2Straight', 'StadiumPlatformBiSlope2End']

# The banked roulettes (task 9.22, decision 134): not in the survey, so their driving direction is taken from
# the banked turbo with the same cells and clips (option `directionFrom`) and their weight is set by hand.
ROULETTE_BANKED = ('not in the user\'s maps; driving direction from the banked turbo of the same shape; weight 1: '
                   'flat roulettes are ~1/7 as likely as flat turbos (weights 5 and 34), which would round to 0 here '
                   '(decision 134)')

# Why a block the catalog has is never generated (task 9.14, decision 137): appended to its description,
# so every block says whether and why the generator leaves it out.
NOT_GENERATED = {
    'junction': 'Not generated: laid as plain road its other branches lead nowhere and confuse the driver (decision 127).',
    'thin': 'Not generated: drives exactly like the thick (circuit) set, which is generated (decision 130).',
}
JUNCTIONS = ['road-junction-t', 'road-crossing', 'road-y-curve2-left', 'road-y-curve2-right', 'road-y-diag2-left', 'road-y-diag2-right',
             'road-y-diag2-slope-up-left', 'road-y-diag2-slope-up-right', 'road-y-diag2-slope-down-left', 'road-y-diag2-slope-down-right',
             'dirt-junction-t', 'dirt-crossing', 'dirt-high-cross-high', 'dirt-high-cross-low', 'dirt-high-junction-t', 'dirt-high-crossing']

# The ground blocks (issue #37, decision 221). Tiles: which neighbours lie lower for a piece facing North -> its variant and
# how many sub-variants (looks) the user's maps show for border and hill; measured on 28,045 pieces, 99.5 % as this table says.
def tile(variant, *low, border=1, hill=1):
    t = {'low': list(low), 'variant': variant}
    if border > 1:
        t['borderLooks'] = border
    if hill > 1:
        t['hillLooks'] = hill
    return t


TERRAIN = {
    'flat': 'StadiumDirt', 'border': 'StadiumDirtBorder', 'hill': 'StadiumDirtHill', 'step': 2,
    'clip': 'StadiumDirtClip', 'clipConnectorTypes': ['StadiumRoadDirtClip', 'StadiumRoadMainClip'],
    'tiles': [
        tile(0, 'NorthWest'),
        tile(1, 'NorthEast', 'NorthWest'),
        tile(2, 'SouthEast', 'NorthWest'),
        tile(3, 'NorthEast', 'SouthEast', 'NorthWest'),
        tile(4, 'NorthEast', 'SouthEast', 'SouthWest', 'NorthWest'),
        tile(5, 'North', border=6),
        tile(6, 'North', 'SouthEast'),
        tile(7, 'North', 'SouthWest'),
        tile(8, 'North', 'SouthEast', 'SouthWest'),
        tile(9, 'North', 'East', border=2),
        tile(10, 'North', 'East', 'SouthWest'),
        tile(11, 'North', 'South', border=2, hill=4),
        tile(12, 'North', 'East', 'South'),
        tile(13, 'North', 'East', 'South', 'West'),
    ],
}
# The lower neighbours of each hill or border column a block stands on (x, z), block facing North, as in the user's maps
# (all placements that stand on terrain agree; dirt-hill-tilt-corner-out never does there: from its shape).
TERRAIN_LOW = {
    'StadiumRoadDirtHillSlope': {(0, 0): ['South']}, 'StadiumRoadDirtHillSlope2': {(0, 0): ['South']},
    'StadiumRoadDirtHillSlopeGT2': {(0, 1): ['North'], (1, 1): ['North']},
    'StadiumRoadDirtHillSlopeGT2Bis': {(0, 1): ['North'], (1, 1): ['North']},
    'StadiumRoadDirtHillTiltStraight': {(0, 0): ['North']},
    'StadiumRoadDirtHillTiltCornerLeft': {(0, 0): ['North']}, 'StadiumRoadDirtHillTiltCornerRight': {(0, 0): ['North']},
    'StadiumRoadDirtHillTiltToRoadLeft': {(0, 0): ['North'], (1, 0): ['North']},
    'StadiumRoadDirtHillTiltToRoadRight': {(0, 0): ['North'], (1, 0): ['North']},
    'StadiumRoadDirtHillTiltCornerIn': {(0, 0): ['NorthWest'], (0, 1): ['West'], (1, 0): ['North']},
    'StadiumRoadDirtHillTiltCornerOut': {(1, 0): ['North', 'East']},
    'StadiumRoadDirtHillWave': {(0, 0): ['South'], (0, 1): ['North']},
    'StadiumRoadDirtToRoadGrass': {(0, 0): ['North']},
}
# Dirt blocks that also stand on bare grass: the ones the user's maps often have there. The rest are on dirt nearly everywhere
# (fences 88 of 97, checkpoints 34 of 37, curves 29 of 30, waves), and the user saw dirt road clip into the grass (decision 221).
BARE_GROUND = ['StadiumRoadDirt', 'StadiumRoadDirtToRoad', 'StadiumRoadDirtHigh', 'StadiumRoadDirtHighFenceStraight',
               'StadiumRoadDirtHighFenceCorner', 'StadiumRoadDirtHighGTCurve3', 'StadiumRoadDirtHighToRoad']
SURFACES = {'Grass': 'flat', 'Dirt': 'flat', 'DirtBorder': 'border', 'DirtHill': 'hill'}


def terrain_of(game, units):
    """What a dirt block stands on: per column the terrain its lowest cell above ground names, one level below that cell."""
    if not game.startswith('StadiumRoadDirt'):
        return None
    lowest = {}
    for u in units:
        if not u.get('underground') and (u['x'], u['z']) not in lowest or not u.get('underground') and u['y'] < lowest[u['x'], u['z']]['y']:
            lowest[u['x'], u['z']] = u
    cells = []
    for (x, z), u in sorted(lowest.items()):
        surface = SURFACES[u['surface']]
        cell = {'x': x, 'y': u['y'] - 1, 'z': z, 'surface': surface}
        if surface != 'flat':
            cell['low'] = TERRAIN_LOW[game][x, z]
        cells.append(cell)
    return {'bareGround': True, 'cells': cells} if game in BARE_GROUND else {'cells': cells}


# Our own connector types for the side ends of a banked platform (a platform slope driven across,
# task 9.13, decision 99): the surface rises BANK_RISE levels across the cell. Looking out of the
# block through the end, the high side is on the left or on the right; a left end always meets a
# right one (like the banked road's clips). The end sits on the cell below the low edge.
BANK_LEFT, BANK_RIGHT = 'platform-bank-left', 'platform-bank-right'
BANK_RISE = 2
RIGHT_OF = {'North': 'East', 'East': 'South', 'South': 'West', 'West': 'North'}

# Our own connector types for a ramp's lip (task 9.5): the road end the car leaves a jump ramp by,
# into the air. Nothing is entered through a lip (flow "out"), so only a jump can follow it; where the
# lip is and how steep it throws the car is the physics table's (its `surfaces`), per ramp.
LIP_ROAD, LIP_ROAD_LOW = 'ramp-lip-road', 'ramp-lip-road-low'
LIP_PLATFORM_BIG, LIP_PLATFORM_SMALL, LIP_PLATFORM_SMALL_1X1 = 'ramp-lip-platform-big', 'ramp-lip-platform-small-1x05', 'ramp-lip-platform-small-1x1'
MIN_LIP_CROSSINGS = 12           # a lip needs this many measured cars leaving through it

# Our own connector type for a ring checkpoint hung in the air (task 9.17, decision 132): its two road
# ends are the ring's opening, on the cell the car flies through (the third of its four, 16 m above its
# floor: the user's replays pass it 7.6-22.5 m up, median 15.8). Only a ring has it, so nothing drives
# onto a ring: a jump flies through it (BlockCatalog.IntoAir). The opening's size is the physics table's.
HOOP = 'ring-hoop'

# The editor's cap on a road end that joins nothing (task L3, decision 189): this block in the empty cell beyond it.
# Types: the ones the user's grass-only maps show capped with it; plain and hill dirt road only ever on dirt ground.
OPEN_END_CLIP = {'block': 'StadiumGrassClip',
                 'connectorTypes': ['StadiumRoadMainClip', 'StadiumRoadTiltClipLeft', 'StadiumRoadTiltClipRight',
                                    'StadiumRoadDirtHighClip']}

# Clip types that join each other instead of themselves (survey: 1413 Left-Right joints, no Left-Left).
PAIRS = [['StadiumRoadTiltClipLeft', 'StadiumRoadTiltClipRight'],
         ['StadiumRoadDirtHillTiltClipLeft', 'StadiumRoadDirtHillTiltClipRight'],
         [BANK_LEFT, BANK_RIGHT]]

# Measured grade (rise per metre, driving out) from which a road end counts as sloped. Banked road
# ends pitch a little in corners without being slopes, so they need more; platform slope ends are
# measured less sharply (the platform slopes are steep and short).
SLOPE = {'default': 0.15, 'StadiumRoadTiltClipLeft': 0.2, 'StadiumRoadTiltClipRight': 0.2, PLATFORM: 0.1}
MIN_GRADE_SAMPLES = 3

# Hand-confirmed entries of the earlier phases, kept as they are.
KEEP = ['road-start', 'road-straight', 'road-checkpoint', 'road-finish', 'road-curve-gt2', 'road-corner',
        'road-curve-gt3', 'road-curve-gt4', 'road-curve-gt5', 'road-loop-left-half', 'road-loop-right-half',
        'road-slope-base', 'road-slope-base2', 'road-slope-straight', 'road-slope-long-start',
        'road-slope-long-end', 'road-slope-crest', 'road-slope-valley', 'platform-to-road2',
        'platform-to-road2-mirror', 'platform-quarter-pipe', 'platform-wall-curve2-h1', 'platform-wall-curve2-h2',
        'platform-wall-curve2-h4', 'platform-wall-h2', 'platform-wall-h4']

# The survey's grades at these road ends come from cars in the air: on the ground the user's replays show one smooth S from a flat
# end to a flat end (decision 221).
FLAT_ENDS = {'0,0,0 South': 'flat', '0,2,1 North': 'flat'}

# How many looks (sub-variants) a block standing on the ground has; the editor picks one at random (issue #46, decision 224).
# road-straight has 4 too; it is a kept entry, so its field is in the catalog itself.
GROUND_LOOKS = {('StadiumRoadDirtHigh', 3): 4}

# (game name, variant, our id, description, options)
# options: ends = the road ends to use, as "x,y,z Side" (default: every clip of the block, or for
#          smart road blocks the sides of the variant); surface = platform road ends to use
#          ("x,y,z Side" after normalising to the platform height); directional = a turbo: the end
#          cars drive in through is "in", the other "out"; weight = fixed generator weight
#          (0 = the generator never picks it, e.g. behaviour not modelled yet);
#          bank = banked platform road ends ("x,y,z Side", the cell below the low edge) and high = the
#          side of the block the bank rises to; passes = weight from the survey's passes between the
#          entry's end sides only (a block used in several ways); user = the user vouches for the
#          geometry (it is a regular block's, slanted, decision 99): ends need no minimum number of
#          crossings, a surface end may name its incline ("x,y,z Side up") for when the survey has no
#          grade, and entry = the checkpoint's intended entry when no car drove through;
#          skins = the block's named pictures (catalog `skins`, decision 164); sources = more catalog
#          sources, appended after the standard ones.
USER = 'the user: turbos and checkpoints up/down/left/right are the regular platform blocks, slanted (decision 99)'
SLOPE_BORDER = ('placement: in the user\'s maps it stands beside the matching platform slope piece, on its side looking uphill, '
                'at the same y and facing the same way (decision 101); decoration, no road ends')
SLOPE_STEP = ('placement: in the user\'s maps at the steps between slope rows of different lengths (decision 115): inner pieces at the '
              'shorter straight row\'s end at its y, the wall and the outer piece along the longer row\'s edge, all facing uphill; decoration, no road ends')
SLOPE_CURVE_IN = "placement: in the user's maps (decision 117) at a step between slope rows where one row is 2+ cells longer than two flush rows beside it, facing uphill; decoration, no road ends"
SLOPE_CURVE_OUT = "placement: in the user's maps (decision 117) at the top or bottom row's end where the next row is one cell longer, facing uphill; decoration, no road ends"
BANK_CORNER = ('placement: in the user\'s maps, beside the top wall\'s end of banks whose top row ends in the slope straight\'s side border, '
               'at the wall\'s y and facing the same way, 17 of 24 times (decision 114); decoration, no road ends')
STUNT = 'no road ends (decision 65): in the replays cars ride on it rather than through it, which the physics does not model yet (task 10.1)'
WALL = ('no road ends (decision 65): stands on a platform (the survey measures the cars beside it at the platform height of the '
        'cell below); cars ride on it only in wallrides (task 10.1)')
SMART = {1: 'North', 2: 'North East', 3: 'North South', 4: 'North East South', 5: 'North East South West'}
BLOCKS = [
    # --- plain road ---------------------------------------------------------------------------
    ('StadiumRoadMain', 1, 'road-dead-end', 'Road dead end (smart road, variant 1): one road end, North. Not generated on its own: '
     'the platform area\'s gap loops (task 10.7b, decision 157) lay two facing each other, one under the exit pipe and one through the gap.', {'weight': 0}),
    ('StadiumPlatformToRoad', 0, 'road-to-pipe', 'Road to the foot of a road-level quarter pipe: one cell, flat, its road end North, the pipe '
     'on its South side. Not generated on its own: road pipe loops (task 10.7d, decision 159) lay one in front of each pipe the car '
     'drives into or out of, facing as that pipe.', {'weight': 0}),
    ('StadiumRoadMain', 4, 'road-junction-t', 'T junction (smart road, variant 4): road ends North, East and South.', {'weight': 0}),
    ('StadiumRoadMain', 5, 'road-crossing', 'Crossing (smart road, variant 5): road ends on all 4 sides.', {'weight': 0}),
    ('StadiumRoadMainGTDiag2x2', 0, 'road-diag-2x2', 'Diagonal S-bend: shifts the road one cell sideways over 2 cells.', {}),
    ('StadiumRoadMainGTDiag2x2Mirror', 0, 'road-diag-2x2-mirror', 'Mirror image of road-diag-2x2.', {}),
    ('StadiumRoadMainGTDiag3x2', 0, 'road-diag-3x2', 'Diagonal S-bend: shifts the road one cell sideways over 3 cells.', {}),
    ('StadiumRoadMainGTDiag3x2Mirror', 0, 'road-diag-3x2-mirror', 'Mirror image of road-diag-3x2.', {}),
    ('StadiumRoadMainGTDiag4x3', 0, 'road-diag-4x3', 'Diagonal S-bend: shifts the road 2 cells sideways over 4 cells.', {}),
    ('StadiumRoadMainGTDiag4x3Mirror', 0, 'road-diag-4x3-mirror', 'Mirror image of road-diag-4x3.', {}),
    ('StadiumRoadMainGTDiag2x2Slope', 0, 'road-diag-2x2-slope', 'Climbing diagonal S-bend, 2 cells long, 2 levels up.', {}),
    ('StadiumRoadMainGTDiag2x2SlopeMirror', 0, 'road-diag-2x2-slope-mirror', 'Mirror image of road-diag-2x2-slope.', {}),
    ('StadiumRoadMainGTDiag3x2Slope', 0, 'road-diag-3x2-slope', 'Climbing diagonal S-bend, 3 cells long, 3 levels up.', {}),
    ('StadiumRoadMainGTDiag3x2SlopeMirror', 0, 'road-diag-3x2-slope-mirror', 'Mirror image of road-diag-3x2-slope.', {}),
    ('StadiumRoadMainGTDiag4x3Slope', 0, 'road-diag-4x3-slope', 'Climbing diagonal S-bend, 4 cells long, 4 levels up.', {}),
    ('StadiumRoadMainGTDiag4x3SlopeMirror', 0, 'road-diag-4x3-slope-mirror', 'Mirror image of road-diag-4x3-slope.', {}),
    ('StadiumRoadMainTurbo', 0, 'road-turbo', 'Turbo pad on straight road: a speed boost, driven one way only.', {'directional': True}),
    ('StadiumRoadMainTurboUp', 0, 'road-turbo-up', 'Turbo on a straight slope, driven uphill.', {'directional': True}),
    ('StadiumRoadMainTurboDown', 0, 'road-turbo-down', 'Turbo on a straight slope, driven downhill.', {'directional': True}),
    ('StadiumRoadMainTurboLeft', 0, 'road-turbo-left', 'Turbo on banked road.', {'directional': True}),
    ('StadiumRoadMainTurboRight', 0, 'road-turbo-right', 'Turbo on banked road (banked the other way).', {'directional': True}),
    ('StadiumRoadMainTurboRoulette', 0, 'road-turbo-roulette', 'Turbo roulette (a stronger boost) on straight road.', {'directional': True}),
    ('StadiumRoadMainTurboRouletteUp', 0, 'road-turbo-roulette-up', 'Turbo roulette on a straight slope, driven uphill.', {'directional': True}),
    ('StadiumRoadMainTurboRouletteDown', 0, 'road-turbo-roulette-down', 'Turbo roulette on a straight slope, driven downhill.', {'directional': True}),
    # Banked roulettes: in the game data but in none of the user's maps (task 9.22). Same cells and clips as
    # the banked turbos; the user: they work like the flat roulette, only banked. Driving direction from the
    # banked turbo of the same shape; weight 1, the least that is ever picked (decision 134).
    ('StadiumRoadMainTurboRouletteLeft', 0, 'road-turbo-roulette-left', 'Turbo roulette on banked road.',
     {'directional': True, 'directionFrom': 'StadiumRoadMainTurboLeft', 'weight': 1, 'note': ROULETTE_BANKED}),
    ('StadiumRoadMainTurboRouletteRight', 0, 'road-turbo-roulette-right', 'Turbo roulette on banked road (banked the other way).',
     {'directional': True, 'directionFrom': 'StadiumRoadMainTurboRight', 'weight': 1, 'note': ROULETTE_BANKED}),
    ('StadiumRoadMainCheckpointUp', 0, 'road-checkpoint-up', 'Checkpoint on a straight slope.', {}),
    ('StadiumRoadMainCheckpointDown', 0, 'road-checkpoint-down', 'Checkpoint on a straight slope (the other way).', {}),
    ('StadiumRoadMainCheckpointLeft', 0, 'road-checkpoint-left', 'Checkpoint on banked road.', {}),
    ('StadiumRoadMainCheckpointRight', 0, 'road-checkpoint-right', 'Checkpoint on banked road (banked the other way).', {}),
    ('StadiumRoadMainFW', 0, 'road-free-wheel', 'Free wheel: the engine is off after it until the next checkpoint (turbos still work).', {}),
    ('StadiumRoadMainYShapedCurve2', 0, 'road-y-curve2-left', 'Y junction of two GT curves, driven through its East branch.', {'weight': 0, 'ends': ['1,0,1 North', '0,0,0 East']}),
    ('StadiumRoadMainYShapedCurve2', 0, 'road-y-curve2-right', 'Y junction of two GT curves, driven through its West branch.', {'weight': 0, 'ends': ['1,0,1 North', '2,0,0 West']}),
    ('StadiumRoadMainYShapedDiag2', 0, 'road-y-diag2-left', 'Y junction of two diagonals, driven through one branch.', {'weight': 0, 'ends': ['1,0,1 North', '0,0,0 South']}),
    ('StadiumRoadMainYShapedDiag2', 0, 'road-y-diag2-right', 'Y junction of two diagonals, driven through the other branch.', {'weight': 0, 'ends': ['1,0,1 North', '2,0,0 South']}),
    ('StadiumRoadMainYShapedDiag2SlopeUp', 0, 'road-y-diag2-slope-up-left', 'Sloped Y junction of two diagonals, one branch.', {'weight': 0, 'ends': ['1,0,1 North', '0,2,0 South']}),
    ('StadiumRoadMainYShapedDiag2SlopeUp', 0, 'road-y-diag2-slope-up-right', 'Sloped Y junction of two diagonals, the other branch.', {'weight': 0, 'ends': ['1,0,1 North', '2,2,0 South']}),
    ('StadiumRoadMainYShapedDiag2SlopeDown', 0, 'road-y-diag2-slope-down-left', 'Sloped Y junction of two diagonals, one branch.', {'weight': 0, 'ends': ['1,2,1 North', '0,0,0 South']}),
    ('StadiumRoadMainYShapedDiag2SlopeDown', 0, 'road-y-diag2-slope-down-right', 'Sloped Y junction of two diagonals, the other branch.', {'weight': 0, 'ends': ['1,2,1 North', '2,0,0 South']}),
    ('StadiumRoadStretch', 0, 'road-stretch', 'Straight road with a stretched look.', {}),
    ('StadiumRoadStretchSlope', 0, 'road-stretch-slope', 'Straight slope with a stretched look.', {}),
    ('StadiumHole', 0, 'road-hole', 'Straight road with a hole in it.', {}),
    ('StadiumHolePillar', 0, 'road-hole-pillar', 'Straight road with a hole and a pillar.', {}),
    ('StadiumHolePillar2Front', 0, 'road-hole-pillar2-front', 'Straight road with a hole and 2 pillars across.', {}),
    ('StadiumHolePillar2Line', 0, 'road-hole-pillar2-line', 'Straight road with a hole and 2 pillars along it.', {}),
    ('StadiumHolePillar3', 0, 'road-hole-pillar3', 'Straight road with a hole and 3 pillars.', {}),
    ('StadiumHoleSlope', 0, 'road-hole-slope', 'Straight slope with a hole in it.', {}),
    ('StadiumHolePillarSlope', 0, 'road-hole-pillar-slope', 'Straight slope with a hole and a pillar.', {}),
    ('StadiumHoleTilt', 0, 'road-hole-tilt', 'Banked road with a hole in it.', {}),
    ('StadiumHolePillarTilt', 0, 'road-hole-pillar-tilt', 'Banked road with a hole and a pillar.', {}),
    ('StadiumBump1', 0, 'road-bump', 'Straight road with a bump: a smooth dip across the cell (its dip is in the physics table, decision 133).', {}),
    ('StadiumBump1Slope', 0, 'road-bump-slope', 'Slope straight with a bump: the same dip, sloped (decision 133).',
     {'inclines': {'0,0,0 South': 'down'},
      'user': 'the user (session 39): a slope straight with the flat bump\'s dip, both ends sloped ("mid climb"); the survey\'s flat low end was the dip bending the grade near it (decision 133)'}),
    ('StadiumBump1Tilt', 0, 'road-bump-tilt', 'Banked road with a bump: the same dip, banked (decision 133).', {}),
    ('StadiumRamp', 0, 'road-ramp', 'Jump ramp: road end at its foot (North), the car leaves over its lip (South) into the air (task 9.5).',
     {'lip': ['0,0,0 South ' + LIP_ROAD], 'passes': True}),
    ('StadiumCheckpointRingV', 0, 'checkpoint-ring', 'Ring checkpoint standing in the air, 4 high; a jump flies through its opening (the third cell) from South to North or back (task 9.17).',
     {'hoop': ['0,2,0 South', '0,2,0 North'], 'weight': 0,
      'note': "the user's replays: 218 passes in the air (7.6-22.5 m above the ring's floor, p5-p95), 154 on a road 2 levels up; the car crosses it along its direction (decision 132)"}),
    ('StadiumRampLow', 0, 'road-ramp-low', 'Low jump ramp: road end at its foot (North), the car leaves over its lip (South) into the air (task 9.5).',
     {'lip': ['0,0,0 South ' + LIP_ROAD_LOW], 'passes': True}),
    # --- banked (tilted) road -------------------------------------------------------------------
    ('StadiumRoadTiltStraight', 0, 'tilt-straight', 'Banked straight road.', {}),
    ('StadiumRoadTiltCorner', 0, 'tilt-corner', 'Banked tight corner, one cell.', {}),
    ('StadiumRoadTiltGTCurve2', 0, 'tilt-curve-gt2', 'Banked GT curve, 2 x 2.', {}),
    ('StadiumRoadTiltGTCurve3', 0, 'tilt-curve-gt3', 'Banked GT curve, 3 x 3.', {}),
    ('StadiumRoadTiltGTCurve4', 0, 'tilt-curve-gt4', 'Banked GT curve, 4 x 4.', {}),
    ('StadiumRoadTiltTransition1Left', 0, 'tilt-transition1-left', 'Road to banked road in one cell (bank to one side).', {}),
    ('StadiumRoadTiltTransition1Right', 0, 'tilt-transition1-right', 'Road to banked road in one cell (bank to the other side).', {}),
    ('StadiumRoadTiltTransition2Left', 0, 'tilt-transition2-left', 'Road to banked road over 2 cells.', {}),
    ('StadiumRoadTiltTransition2Right', 0, 'tilt-transition2-right', 'Road to banked road over 2 cells (other side).', {}),
    ('StadiumRoadTiltTransition2CurveLeft', 0, 'tilt-transition2-curve-left', 'Road to banked road in a curve.', {}),
    ('StadiumRoadTiltTransition2CurveRight', 0, 'tilt-transition2-curve-right', 'Road to banked road in a curve (other side).', {}),
    ('StadiumRoadTiltTransition2DiagLeft', 0, 'tilt-transition2-diag-left', 'Road to banked road in a diagonal.', {}),
    ('StadiumRoadTiltTransition2DiagRight', 0, 'tilt-transition2-diag-right', 'Road to banked road in a diagonal (other side).', {}),
    ('StadiumRoadTiltCornerUpLeft', 0, 'tilt-corner-up-left', 'Banked corner climbing to plain road one level up.', {}),
    ('StadiumRoadTiltCornerUpRight', 0, 'tilt-corner-up-right', 'Banked corner climbing to plain road one level up (other side).', {}),
    ('StadiumRoadTiltCornerDownLeft', 0, 'tilt-corner-down-left', 'Banked corner joining plain road at the same level.', {}),
    ('StadiumRoadTiltCornerDownRight', 0, 'tilt-corner-down-right', 'Banked corner joining plain road at the same level (other side).', {}),
    ('StadiumRoadTiltGTCurve2UpLeft', 0, 'tilt-curve-gt2-up-left', 'Banked GT curve climbing to plain road 2 levels up.', {}),
    ('StadiumRoadTiltGTCurve2UpRight', 0, 'tilt-curve-gt2-up-right', 'Banked GT curve climbing to plain road 2 levels up (other side).', {}),
    ('StadiumRoadTiltGTCurve2DownLeft', 0, 'tilt-curve-gt2-down-left', 'Banked GT curve joining plain road one level down.', {}),
    ('StadiumRoadTiltGTCurve2DownRight', 0, 'tilt-curve-gt2-down-right', 'Banked GT curve joining plain road one level down (other side).', {}),
    ('StadiumRoadMainGTDiag2x2Tilt', 0, 'tilt-diag-2x2', 'Banked diagonal S-bend over 2 cells.', {}),
    ('StadiumRoadMainGTDiag2x2TiltMirror', 0, 'tilt-diag-2x2-mirror', 'Mirror image of tilt-diag-2x2.', {}),
    ('StadiumRoadMainGTDiag3x2Tilt', 0, 'tilt-diag-3x2', 'Banked diagonal S-bend over 3 cells.', {}),
    ('StadiumRoadMainGTDiag3x2TiltMirror', 0, 'tilt-diag-3x2-mirror', 'Mirror image of tilt-diag-3x2.', {}),
    ('StadiumStretchTilt', 0, 'tilt-stretch', 'Banked straight road with a stretched look.', {}),
    # --- dirt road ------------------------------------------------------------------------------
    ('StadiumRoadDirt', 2, 'dirt-corner', 'Dirt road, tight corner (smart road, variant 2).', {}),
    ('StadiumRoadDirt', 3, 'dirt-straight', 'Dirt road, straight (smart road, variant 3).', {}),
    ('StadiumRoadDirt', 4, 'dirt-junction-t', 'Dirt road, T junction (variant 4).', {'weight': 0}),
    ('StadiumRoadDirt', 5, 'dirt-crossing', 'Dirt road, crossing (variant 5).', {'weight': 0}),
    ('StadiumRoadDirtCheckpoint', 0, 'dirt-checkpoint', 'Checkpoint on dirt road.', {}),
    ('StadiumRoadDirtDiagonaleLeft', 0, 'dirt-diag-left', 'Dirt road diagonal S-bend.', {}),
    ('StadiumRoadDirtDiagonaleRight', 0, 'dirt-diag-right', 'Dirt road diagonal S-bend (other way).', {}),
    ('StadiumRoadDirtFenceStraight', 0, 'dirt-fence-straight', 'Straight dirt road with fences.', {}),
    ('StadiumRoadDirtFenceCorner', 0, 'dirt-fence-corner', 'Dirt road corner with fences.', {}),
    ('StadiumRoadDirtGTCurve2', 0, 'dirt-curve-gt2', 'Dirt GT curve, 2 x 2.', {}),
    ('StadiumRoadDirtGTCurve3', 0, 'dirt-curve-gt3', 'Dirt GT curve, 3 x 3.', {}),
    ('StadiumRoadDirtHillSlope', 0, 'dirt-hill-slope', 'Dirt road up a hill, 2 levels.', {}),
    ('StadiumRoadDirtHillSlope2', 0, 'dirt-hill-slope2', 'Dirt road up a hill, 2 cells long.', {'inclines': FLAT_ENDS}),
    ('StadiumRoadDirtHillSlopeGT2', 0, 'dirt-hill-slope-gt2', 'Dirt GT curve up a hill.', {}),
    ('StadiumRoadDirtHillSlopeGT2Bis', 0, 'dirt-hill-slope-gt2-bis', 'Dirt GT curve up a hill (other version).', {}),
    ('StadiumRoadDirtHillWave', 0, 'dirt-hill-wave', 'Wavy dirt road over a hill: one hump ~13 m high across its 2 cells, over a 2-cell dirt hill ridge.', {}),
    ('StadiumRoadDirtWave_x1', 0, 'dirt-wave1', 'Wavy dirt road: one hump ~4.3 m high.', {}),
    ('StadiumRoadDirtWave_x2', 0, 'dirt-wave2', 'Wavy dirt road: two humps ~0.8 m high.', {}),
    ('StadiumRoadDirtTurbo', 0, 'dirt-turbo', 'Turbo on dirt road.', {'directional': True}),
    ('StadiumRoadDirtToRoad', 0, 'dirt-to-road', 'Dirt road to plain road.', {}),
    ('StadiumRoadDirtToRoadGrass', 0, 'dirt-terrain-border', 'Dirt road through the border of a dirt patch: the patch lies at its South end, the grass at its North end.', {}),
    ('StadiumRoadDirtToRoadDirtHigh', 0, 'dirt-to-dirt-high', 'Dirt road up to high dirt road.', {'inclines': FLAT_ENDS}),
    ('StadiumRoadDirtToRoadDirtHigh2', 0, 'dirt-to-dirt-high2', 'Dirt road up to high dirt road over 2 cells.', {}),
    ('StadiumRoadDirtToRoadDirtHighBridge', 0, 'dirt-high-bridge-high', 'High dirt road crossing over dirt road, driven on top.',
     {'ends': ['0,0,0 East', '0,0,0 West']}),
    ('StadiumRoadDirtToRoadDirtHighBridge', 0, 'dirt-high-bridge-low', 'High dirt road crossing over dirt road, driven underneath.',
     {'ends': ['0,0,0 North', '0,0,0 South']}),
    ('StadiumRoadDirtToRoadDirtHighCross', 0, 'dirt-high-cross-high', 'High dirt road crossing dirt road at one level, driven along the high road.',
     {'weight': 0, 'ends': ['0,0,0 East', '0,0,0 West']}),
    ('StadiumRoadDirtToRoadDirtHighCross', 0, 'dirt-high-cross-low', 'High dirt road crossing dirt road at one level, driven along the dirt road.',
     {'weight': 0, 'ends': ['0,0,0 North', '0,0,0 South']}),
    ('StadiumRoadDirtHillTiltStraight', 0, 'dirt-hill-tilt-straight', 'Dirt road along a hillside (banked).', {}),
    ('StadiumRoadDirtHillTiltCornerIn', 0, 'dirt-hill-tilt-corner-in', 'Banked dirt corner along a hillside (inside).', {}),
    ('StadiumRoadDirtHillTiltCornerOut', 0, 'dirt-hill-tilt-corner-out', 'Banked dirt corner along a hillside (outside).', {}),
    ('StadiumRoadDirtHillTiltCornerLeft', 0, 'dirt-hill-tilt-corner-left', 'Dirt road turning from a hillside onto flat dirt road.', {}),
    ('StadiumRoadDirtHillTiltCornerRight', 0, 'dirt-hill-tilt-corner-right', 'Dirt road turning from a hillside onto flat dirt road (other side).', {}),
    ('StadiumRoadDirtHillTiltToRoadLeft', 0, 'dirt-hill-tilt-to-dirt-left', 'Hillside dirt road to flat dirt road.', {}),
    ('StadiumRoadDirtHillTiltToRoadRight', 0, 'dirt-hill-tilt-to-dirt-right', 'Hillside dirt road to flat dirt road (other side).', {}),
    ('StadiumRoadDirtHigh', 2, 'dirt-high-corner', 'High dirt road, tight corner (smart road, variant 2).', {}),
    ('StadiumRoadDirtHigh', 3, 'dirt-high-straight', 'High dirt road, straight (variant 3).', {}),
    ('StadiumRoadDirtHigh', 4, 'dirt-high-junction-t', 'High dirt road, T junction (variant 4).', {'weight': 0}),
    ('StadiumRoadDirtHigh', 5, 'dirt-high-crossing', 'High dirt road, crossing (variant 5).', {'weight': 0}),
    ('StadiumRoadDirtHighCheckpoint', 0, 'dirt-high-checkpoint', 'Checkpoint on high dirt road.', {}),
    ('StadiumRoadDirtHighFenceStraight', 0, 'dirt-high-fence-straight', 'Straight high dirt road with fences.', {}),
    ('StadiumRoadDirtHighFenceCorner', 0, 'dirt-high-fence-corner', 'High dirt road corner with fences.', {}),
    ('StadiumRoadDirtHighGTCurve3', 0, 'dirt-high-curve-gt3', 'High dirt GT curve, 3 x 3.', {}),
    ('StadiumRoadDirtHighToRoad', 0, 'dirt-high-to-road', 'High dirt road to plain road.', {}),
    # --- platform: flat surfaces without clips (road ends measured in replays) -----------------
    ('StadiumCircuitBase', 0, 'circuit-base', 'Platform cell: drivable in every direction.',
     {'surface': ['0,0,0 North', '0,0,0 East', '0,0,0 South', '0,0,0 West']}),
    ('StadiumCircuitRampBig', 0, 'circuit-ramp-big', 'Big platform ramp: entered on the platform (North), the car leaves over its lip (South) into the air (task 9.5).',
     {'surface': ['0,0,0 North'], 'lip': ['0,0,0 South ' + LIP_PLATFORM_BIG], 'passes': True}),
    ('StadiumCircuitRampSmall1x05', 0, 'circuit-ramp-small-1x05', 'Small platform ramp (the game\'s 1x05): entered on the platform (North), the car leaves over its lip (South) into the air (task 9.5).',
     {'surface': ['0,0,0 North'], 'lip': ['0,0,0 South ' + LIP_PLATFORM_SMALL], 'passes': True}),
    ('StadiumCircuitRampSmall1x1', 0, 'circuit-ramp-small-1x1', 'Small platform ramp (the game\'s 1x1: its lip throws flatter than the 1x05): entered on the platform (North), the car leaves over its lip (South) into the air (task 9.5).',
     {'surface': ['0,0,0 North'], 'lip': ['0,0,0 South ' + LIP_PLATFORM_SMALL_1X1], 'passes': True}),
    ('StadiumCircuitTurbo', 0, 'circuit-turbo', 'Turbo pad on the platform, driven one way only.',
     {'surface': ['0,0,0 South', '0,0,0 North'], 'directional': True}),
    ('StadiumCircuitTurboUp', 0, 'circuit-turbo-up', 'Turbo on a platform slope, driven uphill (2 levels).',
     {'surface': ['0,0,0 South', '0,2,0 North'], 'directional': True}),
    ('StadiumCircuitTurboDown', 0, 'circuit-turbo-down', 'Turbo on a platform slope, driven downhill (2 levels).',
     {'surface': ['0,0,0 North down', '0,2,0 South up'], 'directional': True, 'user': USER}),
    ('StadiumPlatformTurboUp', 0, 'platform-turbo-up', 'Turbo on a platform slope (the thin platform set), driven uphill (2 levels).',
     {'surface': ['0,0,0 South', '0,2,0 North'], 'directional': True}),
    ('StadiumPlatformTurboDown', 0, 'platform-turbo-down', 'Turbo on a platform slope (the thin platform set), driven downhill (2 levels).',
     {'surface': ['0,0,0 North down', '0,2,0 South up'], 'directional': True, 'user': USER}),
    ('StadiumPlatformTurbo', 0, 'platform-turbo', 'Turbo pad on the platform (the thin platform set), one way only.',
     {'surface': ['0,0,0 South', '0,0,0 North'], 'directional': True}),
    ('StadiumPlatformCheckpoint', 0, 'platform-checkpoint', 'Checkpoint on the platform.',
     {'surface': ['0,0,0 South', '0,0,0 North']}),
    ('StadiumPlatformCheckpointUp', 0, 'platform-checkpoint-up', 'Checkpoint on a platform slope, driven uphill (2 levels).',
     {'surface': ['0,0,0 South down', '0,2,0 North up'], 'user': USER, 'entry': 0,
      'note': 'no car drove through it in the replays: the slope\'s way round is taken from platform-turbo-up'}),
    ('StadiumPlatformCheckpointDown', 0, 'platform-checkpoint-down', 'Checkpoint on a platform slope, driven downhill (2 levels).',
     {'surface': ['0,0,0 North down', '0,2,0 South up'], 'user': USER}),
    # --- banked platform: a platform slope driven across (decision 99) --------------------------
    ('StadiumCircuitSlopeStraight', 0, 'circuit-bank-straight', 'Platform slope driven across: banked platform, rising 2 levels to the North.',
     {'bank': ['0,0,0 East', '0,0,0 West'], 'high': 'North', 'passes': True}),
    ('StadiumCircuitSlopeStraight', 0, 'circuit-slope-turn-low-west', 'Platform slope entered at its foot (South), turning West onto the bank.',
     {'surface': ['0,0,0 South'], 'bank': ['0,0,0 West'], 'high': 'North', 'passes': True}),
    ('StadiumCircuitSlopeStraight', 0, 'circuit-slope-turn-low-east', 'Platform slope entered at its foot (South), turning East onto the bank.',
     {'surface': ['0,0,0 South'], 'bank': ['0,0,0 East'], 'high': 'North', 'passes': True}),
    ('StadiumCircuitSlopeStraight', 0, 'circuit-slope-turn-high-west', 'Platform slope entered at its top (North), turning West onto the bank.',
     {'surface': ['0,2,0 North'], 'bank': ['0,0,0 West'], 'high': 'North', 'passes': True}),
    ('StadiumCircuitSlopeStraight', 0, 'circuit-slope-turn-high-east', 'Platform slope entered at its top (North), turning East onto the bank.',
     {'surface': ['0,2,0 North'], 'bank': ['0,0,0 East'], 'high': 'North', 'passes': True}),
    ('StadiumCircuitTurboLeft', 0, 'circuit-turbo-left', 'Turbo on banked platform (rising to the right, seen driving through).',
     {'bank': ['0,0,0 South', '0,0,0 North'], 'high': 'East', 'directional': True, 'user': USER}),
    ('StadiumCircuitTurboRight', 0, 'circuit-turbo-right', 'Turbo on banked platform (rising to the left, seen driving through).',
     {'bank': ['0,0,0 South', '0,0,0 North'], 'high': 'West', 'directional': True, 'user': USER}),
    ('StadiumPlatformTurboLeft', 0, 'platform-turbo-left', 'Turbo on banked platform (the thin platform set; rising to the right).',
     {'bank': ['0,0,0 South', '0,0,0 North'], 'high': 'East', 'directional': True, 'user': USER}),
    ('StadiumPlatformTurboRight', 0, 'platform-turbo-right', 'Turbo on banked platform (the thin platform set; rising to the left).',
     {'bank': ['0,0,0 South', '0,0,0 North'], 'high': 'West', 'directional': True, 'user': USER}),
    ('StadiumPlatformCheckpointLeft', 0, 'platform-checkpoint-left', 'Checkpoint on banked platform (rising to the right, seen driving through).',
     {'bank': ['0,0,0 South', '0,0,0 North'], 'high': 'East', 'user': USER}),
    ('StadiumPlatformCheckpointRight', 0, 'platform-checkpoint-right', 'Checkpoint on banked platform (rising to the left, seen driving through).',
     {'bank': ['0,0,0 South', '0,0,0 North'], 'high': 'West', 'user': USER}),
    ('StadiumCircuitSlopeStart', 0, 'circuit-slope-start', 'Platform slope start: flat to climbing, one level.',
     {'surface': ['0,0,0 South', '0,1,0 North']}),
    ('StadiumCircuitSlopeStraight', 0, 'circuit-slope-straight', 'Platform slope: climbs 2 levels in one cell.',
     {'surface': ['0,0,0 South', '0,2,0 North']}),
    ('StadiumCircuitSlopeEnd', 0, 'circuit-slope-end', 'Platform slope end: climbing to flat, one level.',
     {'surface': ['0,0,0 South', '0,1,0 North']}),
    ('StadiumPlatformBiSlope2Start', 0, 'platform-slope-start', 'Platform slope start (thin platform set): flat to climbing.',
     {'surface': ['0,0,0 South', '0,1,0 North']}),
    ('StadiumPlatformSlope2Straight', 0, 'platform-slope-straight', 'Platform slope (thin platform set): climbs 2 levels in one cell, from the platform height of the cell beneath it (decision 129).',
     {'surface': ['0,-1,0 South', '0,1,0 North']}),
    ('StadiumPlatformBiSlope2End', 0, 'platform-slope-end', 'Platform slope end (thin platform set): climbing to flat, one level, from the platform height of the cell beneath it (decision 129).',
     {'surface': ['0,-1,0 South', '0,0,0 North']}),
    ('StadiumCircuitBorderStraight', 0, 'circuit-border-straight', 'Platform cell with a border wall on one side.',
     {'surface': ['0,0,0 North', '0,0,0 East', '0,0,0 West']}),
    ('StadiumCircuitBorderCornerIn', 0, 'circuit-border-corner-in', 'Platform cell with border walls on two sides (inner corner).',
     {'surface': ['0,0,0 North', '0,0,0 West']}),
    ('StadiumCircuitBorderDiagIn', 0, 'circuit-border-diag-in', 'Platform cell cut diagonally by a border wall.',
     {'surface': ['0,0,0 North', '0,0,0 West']}),
    ('StadiumCircuitBorderGTCurve2In', 0, 'circuit-border-curve-gt2', 'Platform area (2 x 2) with a curved border wall.',
     {'surface': ['0,0,1 North', '1,0,0 West', '1,0,1 North', '1,0,1 West']}),
    ('StadiumCircuitBorderGTCurve3In', 0, 'circuit-border-curve-gt3', 'Platform area (3 x 3) with a curved border wall.',
     {'surface': ['1,0,2 North', '2,0,2 North', '2,0,1 West', '2,0,2 West']}),
    ('StadiumCircuitBorderGTCurve4In', 0, 'circuit-border-curve-gt4', 'Platform area (4 x 4) with a curved border wall.',
     {'surface': ['1,0,3 North', '2,0,3 North', '3,0,2 North', '2,0,3 West', '3,0,1 West', '3,0,2 West']}),
    ('StadiumCircuitBorderCornerOut', 0, 'circuit-border-corner-out', 'Outer corner of a platform border: the border turns around a floor corner '
     'that touches this cell only diagonally (its North-East corner). Lines platform areas (task 8.6).',
     {'weight': 0, 'note': 'placement: in the user\'s maps its North and East neighbours are border pieces and the floor lies diagonally North-East (decision 95); too few crossings for road ends'}),
    # Smoother borders (task 8.10, decision 120), measured in the user's maps (358 Stadium maps, each
    # piece's neighbourhood in its own frame): DiagOut stands like CornerOut (floor diagonally beyond its
    # North-East corner, 1405 of 4432) and goes with DiagIn along 45-degree stair steps; the outer GT
    # curves wrap round a floor corner cut by a stair step (1, 3 or 1-2-1 cells). Decoration: no road ends.
    ('StadiumCircuitBorderDiagOut', 0, 'circuit-border-diag-out', 'Diagonal outer border piece: the back of a diagonal border wall, where the floor touches this cell only diagonally (its North-East corner) and a diagonal inner piece stands beside it. Lines platform areas (task 8.10).',
     {'weight': 0, 'note': 'placement: floor diagonally North-East (1405 of 4432 placements; like CornerOut); beside a CircuitBorderDiagIn it is used more often than CornerOut (decision 120)'}),
    ('StadiumCircuitBorderGTCurve2Out', 0, 'circuit-border-curve-gt2-out', 'Curved outer border piece (2 x 2 cells, 3 of them): rounds a floor corner cut by a one-cell stair step. Lines platform areas (task 8.10).',
     {'weight': 0, 'note': 'placement: the floor North-East of it, its corner cut by one step (decision 120)'}),
    ('StadiumCircuitBorderGTCurve3Out', 0, 'circuit-border-curve-gt3-out', 'Curved outer border piece (3 x 3 cells, 7 of them): rounds a floor corner cut by a three-cell diagonal stair. Lines platform areas (task 8.10).',
     {'weight': 0, 'note': 'placement: the floor North-East of it, its corner cut by a 3-cell diagonal stair (decision 120)'}),
    ('StadiumCircuitBorderGTCurve4Out', 0, 'circuit-border-curve-gt4-out', 'Curved outer border piece (4 x 4 cells, 9 of them): rounds a floor corner cut by stair steps of 1, 2 and 1 cells. Lines platform areas (task 8.10).',
     {'weight': 0, 'note': 'placement: the floor North-East of it, its corner cut by steps of 1, 2 and 1 cells (decision 120)'}),
    # Sloped borders (task 8.8, decision 101): the wall beside a platform slope, one per slope piece and
    # side. Measured in the user's maps (358 Stadium maps, 3 x 3 neighbourhoods): a Left piece stands on
    # the left of the slope looking uphill, a Right piece on its right, at the slope piece's own y and
    # facing the same way (StartLeft/Right beside CircuitSlopeStart 182/180 times, StraightLeft/Right
    # beside CircuitSlopeStraight 176/186, EndLeft/Right beside CircuitSlopeEnd 63/72; each one level
    # taller than its slope piece, like the flat border). Decoration: no road ends.
    ('StadiumCircuitBorderSlopeStartLeft', 0, 'circuit-border-slope-start-left', 'Border wall on the left of a platform slope start (looking uphill). Lines sloped platform areas (task 8.8).',
     {'weight': 0, 'note': SLOPE_BORDER}),
    ('StadiumCircuitBorderSlopeStartRight', 0, 'circuit-border-slope-start-right', 'Border wall on the right of a platform slope start (looking uphill). Lines sloped platform areas (task 8.8).',
     {'weight': 0, 'note': SLOPE_BORDER}),
    ('StadiumCircuitBorderSlopeStraightLeft', 0, 'circuit-border-slope-straight-left', 'Border wall on the left of a platform slope straight (looking uphill). Lines sloped platform areas (task 8.8).',
     {'weight': 0, 'note': SLOPE_BORDER}),
    ('StadiumCircuitBorderSlopeStraightRight', 0, 'circuit-border-slope-straight-right', 'Border wall on the right of a platform slope straight (looking uphill). Lines sloped platform areas (task 8.8).',
     {'weight': 0, 'note': SLOPE_BORDER}),
    ('StadiumCircuitBorderSlopeEndLeft', 0, 'circuit-border-slope-end-left', 'Border wall on the left of a platform slope end (looking uphill). Lines sloped platform areas (task 8.8).',
     {'weight': 0, 'note': SLOPE_BORDER}),
    ('StadiumCircuitBorderSlopeEndRight', 0, 'circuit-border-slope-end-right', 'Border wall on the right of a platform slope end (looking uphill). Lines sloped platform areas (task 8.8).',
     {'weight': 0, 'note': SLOPE_BORDER}),
    # Bank top wall (task 8.9, decision 110): measured in the user's maps (138 bank fields: slope start
    # then slope straights side by side, driven across): beyond the top row of a bank stands
    # CircuitBorderSlopeStraightTop, 2 levels above the top slope straight's y, facing the same way
    # (431 times; next most common: nothing, or PlatformWallBorder). Decoration: no road ends.
    ('StadiumCircuitBorderSlopeStraightTop', 0, 'circuit-border-slope-straight-top', 'Border wall along the high edge of a platform bank (a row of slope straights driven across), '
     'standing in the cell beyond it, 2 levels above the slope straight. Lines banked platform areas (task 8.9).',
     {'weight': 0, 'note': 'placement: in the user\'s maps beyond the top row of 138 banks (slope start + slope straights), 2 levels above the slope straight, facing the same way, 431 times (decision 110)'}),
    # Bank top wall corners (task 8.17, decision 114): measured in the user's maps (358 Stadium maps):
    # where a bank's top row ends in the slope straight's side border (the shape the layout lays), the
    # cell beside the top wall's end holds CircuitBorderSlopeDiagOut{Left,Right}Top (17 of 24; the side
    # looking uphill), CornerOut...Top 6, nothing once; at the wall's y, facing the same way. Decoration.
    ('StadiumCircuitBorderSlopeDiagOutLeftTop', 0, 'circuit-border-slope-diag-out-left-top', 'Diagonal corner closing the left end (looking uphill) of a platform bank\'s top wall, '
     'in the cell beside the wall\'s end, at its y and facing the same way. Lines banked platform areas (task 8.17).',
     {'weight': 0, 'note': BANK_CORNER}),
    ('StadiumCircuitBorderSlopeDiagOutRightTop', 0, 'circuit-border-slope-diag-out-right-top', 'Diagonal corner closing the right end (looking uphill) of a platform bank\'s top wall, '
     'in the cell beside the wall\'s end, at its y and facing the same way. Lines banked platform areas (task 8.17).',
     {'weight': 0, 'note': BANK_CORNER}),
    # Stepped slope rows (task 8.19, decision 115): measured in the user's maps (358 Stadium maps, 3 x 3
    # neighbourhoods of every piece, in the slope pieces' own frame): where a row of slope straights is
    # shorter than the row above or below it, its end cell holds an inner piece (DiagIn if the other row
    # is one cell longer, else CornerIn; Bottom when the longer row is above, Top when below) at the row's
    # y; the longer row's edge over the gap gets its wall (StraightBottom 1 below the row above, the top
    # wall on the row below's high side), and the cell next to the longer row's end cell an outer piece
    # (DiagOut/CornerOut, at the wall's y). All face uphill like the slope. Decoration: no road ends.
    # The game has no CircuitBorderSlopeCornerOutLeftBottom: CircuitSlopeCornerInLeftBottom stands
    # where it would (beside StraightBottom, a slope straight diagonally up and in, 1 above).
    ('StadiumCircuitBorderSlopeStraightBottom', 0, 'circuit-border-slope-straight-bottom', 'Border wall along the low edge of a platform slope straight row where no row lies below it, in the cell beneath, 1 level below the slope straight. Lines stepped sloped platform areas (task 8.19).',
     {'weight': 0, 'note': SLOPE_STEP}),
    ('StadiumCircuitBorderSlopeDiagInLeftTop', 0, 'circuit-border-slope-diag-in-left-top', 'Diagonal inner piece at the left end (looking uphill) of a slope straight row one cell shorter than the row below it, at the row y. Lines stepped sloped platform areas (task 8.19).',
     {'weight': 0, 'note': SLOPE_STEP}),
    ('StadiumCircuitBorderSlopeCornerInLeftTop', 0, 'circuit-border-slope-corner-in-left-top', 'Square inner corner at the left end (looking uphill) of a slope straight row two or more cells shorter than the row below it, at the row y. Lines stepped sloped platform areas (task 8.19).',
     {'weight': 0, 'note': SLOPE_STEP}),
    ('StadiumCircuitBorderSlopeCornerOutLeftTop', 0, 'circuit-border-slope-corner-out-left-top', 'Square outer corner above the left end cell (looking uphill) of a slope row two or more cells longer than the row above it, at the y of that row wall. Lines stepped sloped platform areas (task 8.19).',
     {'weight': 0, 'note': SLOPE_STEP}),
    ('StadiumCircuitBorderSlopeDiagInLeftBottom', 0, 'circuit-border-slope-diag-in-left-bottom', 'Diagonal inner piece at the left end (looking uphill) of a slope straight row one cell shorter than the row above it, at the row y. Lines stepped sloped platform areas (task 8.19).',
     {'weight': 0, 'note': SLOPE_STEP}),
    ('StadiumCircuitBorderSlopeCornerInLeftBottom', 0, 'circuit-border-slope-corner-in-left-bottom', 'Square inner corner at the left end (looking uphill) of a slope straight row two or more cells shorter than the row above it, at the row y. Lines stepped sloped platform areas (task 8.19).',
     {'weight': 0, 'note': SLOPE_STEP}),
    ('StadiumCircuitBorderSlopeDiagOutLeftBottom', 0, 'circuit-border-slope-diag-out-left-bottom', 'Diagonal outer piece beneath the left end cell (looking uphill) of a slope row one cell longer than the row below it, 1 level below the longer row. Lines stepped sloped platform areas (task 8.19).',
     {'weight': 0, 'note': SLOPE_STEP}),
    ('StadiumCircuitSlopeCornerInLeftBottom', 0, 'circuit-border-slope-corner-out-left-bottom', 'Square outer corner beneath the left end cell (looking uphill) of a slope row two or more cells longer than the row below it, at the y of that row wall. The game names this piece CircuitSlopeCornerInLeftBottom (it has no CircuitBorderSlopeCornerOutLeftBottom). Lines stepped sloped platform areas (task 8.19).',
     {'weight': 0, 'note': SLOPE_STEP}),
    ('StadiumCircuitBorderSlopeDiagInRightTop', 0, 'circuit-border-slope-diag-in-right-top', 'Diagonal inner piece at the right end (looking uphill) of a slope straight row one cell shorter than the row below it, at the row y. Lines stepped sloped platform areas (task 8.19).',
     {'weight': 0, 'note': SLOPE_STEP}),
    ('StadiumCircuitBorderSlopeCornerInRightTop', 0, 'circuit-border-slope-corner-in-right-top', 'Square inner corner at the right end (looking uphill) of a slope straight row two or more cells shorter than the row below it, at the row y. Lines stepped sloped platform areas (task 8.19).',
     {'weight': 0, 'note': SLOPE_STEP}),
    ('StadiumCircuitBorderSlopeCornerOutRightTop', 0, 'circuit-border-slope-corner-out-right-top', 'Square outer corner above the right end cell (looking uphill) of a slope row two or more cells longer than the row above it, at the y of that row wall. Lines stepped sloped platform areas (task 8.19).',
     {'weight': 0, 'note': SLOPE_STEP}),
    ('StadiumCircuitBorderSlopeDiagInRightBottom', 0, 'circuit-border-slope-diag-in-right-bottom', 'Diagonal inner piece at the right end (looking uphill) of a slope straight row one cell shorter than the row above it, at the row y. Lines stepped sloped platform areas (task 8.19).',
     {'weight': 0, 'note': SLOPE_STEP}),
    ('StadiumCircuitBorderSlopeCornerInRightBottom', 0, 'circuit-border-slope-corner-in-right-bottom', 'Square inner corner at the right end (looking uphill) of a slope straight row two or more cells shorter than the row above it, at the row y. Lines stepped sloped platform areas (task 8.19).',
     {'weight': 0, 'note': SLOPE_STEP}),
    ('StadiumCircuitBorderSlopeDiagOutRightBottom', 0, 'circuit-border-slope-diag-out-right-bottom', 'Diagonal outer piece beneath the right end cell (looking uphill) of a slope row one cell longer than the row below it, 1 level below the longer row. Lines stepped sloped platform areas (task 8.19).',
     {'weight': 0, 'note': SLOPE_STEP}),
    ('StadiumCircuitBorderSlopeCornerOutRightBottom', 0, 'circuit-border-slope-corner-out-right-bottom', 'Square outer corner beneath the right end cell (looking uphill) of a slope row two or more cells longer than the row below it, at the y of that row wall. Lines stepped sloped platform areas (task 8.19).',
     {'weight': 0, 'note': SLOPE_STEP}),
    # Curved slope step pieces (task 8.20, decision 117): all 8 catalogued; only the inner Bottom ones are laid.
    ('StadiumCircuitBorderSlopeGTCurve2InLeftTop', 0, 'circuit-border-slope-curve-in-left-top', "Curved inner corner at the left end (looking uphill) of a slope row two or more cells shorter than the row below it, where the row above ends flush with it: covers the row's end cell, the next cell of the lower row's top wall and the upper row's end cell, at the row's y. Not laid by the generator: real maps close this step with the square pieces more often (task 8.20).",
     {'weight': 0, 'note': SLOPE_CURVE_IN, 'noteRef': 'docs/decisions/'}),
    ('StadiumCircuitBorderSlopeGTCurve2InLeftBottom', 0, 'circuit-border-slope-curve-in-left-bottom', "Curved inner corner at the left end (looking uphill) of a slope straight row two or more cells shorter than the row above it, where the row below ends flush with it: covers the row's end cell, the next cell of the upper row's bottom wall and the lower row's end cell, 2 levels below the row. Rounds off stepped sloped platform areas (task 8.20).",
     {'weight': 0, 'note': SLOPE_CURVE_IN, 'noteRef': 'docs/decisions/'}),
    ('StadiumCircuitBorderSlopeGTCurve2InRightTop', 0, 'circuit-border-slope-curve-in-right-top', "Curved inner corner at the right end (looking uphill) of a slope row two or more cells shorter than the row below it, where the row above ends flush with it: covers the row's end cell, the next cell of the lower row's top wall and the upper row's end cell, at the row's y. Not laid by the generator: real maps close this step with the square pieces more often (task 8.20).",
     {'weight': 0, 'note': SLOPE_CURVE_IN, 'noteRef': 'docs/decisions/'}),
    ('StadiumCircuitBorderSlopeGTCurve2InRightBottom', 0, 'circuit-border-slope-curve-in-right-bottom', "Curved inner corner at the right end (looking uphill) of a slope straight row two or more cells shorter than the row above it, where the row below ends flush with it: covers the row's end cell, the next cell of the upper row's bottom wall and the lower row's end cell, 2 levels below the row. Rounds off stepped sloped platform areas (task 8.20).",
     {'weight': 0, 'note': SLOPE_CURVE_IN, 'noteRef': 'docs/decisions/'}),
    ('StadiumCircuitBorderSlopeGTCurve2OutLeftTop', 0, 'circuit-border-slope-curve-out-left-top', "Curved outer corner at the left end (looking uphill) of the top slope row where the row below is one cell longer: rounds the top wall's end and the step (in place of the diagonal pair and the top wall's corner piece). Not laid by the generator: real maps use the diagonal pieces there far more often (task 8.20).",
     {'weight': 0, 'note': SLOPE_CURVE_OUT, 'noteRef': 'docs/decisions/'}),
    ('StadiumCircuitBorderSlopeGTCurve2OutLeftBottom', 0, 'circuit-border-slope-curve-out-left-bottom', "Curved outer corner at the left end (looking uphill) of the bottom slope row where the row above is one cell longer: rounds the bottom wall's end and the step (in place of the diagonal pair). Not laid by the generator: real maps use the diagonal pair there far more often (task 8.20).",
     {'weight': 0, 'note': SLOPE_CURVE_OUT, 'noteRef': 'docs/decisions/'}),
    ('StadiumCircuitBorderSlopeGTCurve2OutRightTop', 0, 'circuit-border-slope-curve-out-right-top', "Curved outer corner at the right end (looking uphill) of the top slope row where the row below is one cell longer: rounds the top wall's end and the step (in place of the diagonal pair and the top wall's corner piece). Not laid by the generator: real maps use the diagonal pieces there far more often (task 8.20).",
     {'weight': 0, 'note': SLOPE_CURVE_OUT, 'noteRef': 'docs/decisions/'}),
    ('StadiumCircuitBorderSlopeGTCurve2OutRightBottom', 0, 'circuit-border-slope-curve-out-right-bottom', "Curved outer corner at the right end (looking uphill) of the bottom slope row where the row above is one cell longer: rounds the bottom wall's end and the step (in place of the diagonal pair). Not laid by the generator: real maps use the diagonal pair there far more often (task 8.20).",
     {'weight': 0, 'note': SLOPE_CURVE_OUT, 'noteRef': 'docs/decisions/'}),
    ('StadiumPlatformToRoadMain', 0, 'platform-to-road', 'Platform to road: the road end is one level above the platform cell.',
     {'surface': ['0,0,0 South']}),
    # --- stunt pieces and walls without road ends (task 9.13, decisions 65, 129): cars ride on them, which
    #     the physics doesn't model yet (wallrides, task 10.1); catalogued for the prefabs only (user: never
    #     generated), weight 0
    ('StadiumCircuitLoopStart', 0, 'circuit-quarter-pipe', 'Platform quarter pipe (the circuit set), 5 high, no road ends; cars drive into it from its North side at the platform height '
     'and ride along it. For prefabs only (task 10.1).', {'weight': 0, 'note': STUNT}),
    ('StadiumPlatformLoopEnd', 0, 'platform-loop-end', 'Platform stunt piece (the game\'s PlatformLoopEnd), 4 high, no road ends; cars ride across its East and West sides '
     'on every level. Stands on a quarter pipe like a wall: its riding face is at the South edge low down and curls forward over the top (the replays, decision 141). For stunts (dynamic prefabs) only (task 10.2).', {'weight': 0, 'note': STUNT}),
    ('StadiumPlatformWall1', 0, 'platform-wall-h1', 'Straight platform wall, 1 high, no road ends. For prefabs only (task 10.1).', {'weight': 0, 'note': WALL}),
    ('StadiumPlatformWallPub2', 0, 'platform-wall-pub-h2', "Straight platform wall, 2 high (the game's WallPub2 version), no road ends. The platform area's stunt sign: in real maps an arrow showing which way to go (mostly in double-thick quarter-pipe loops), never a plain wall of a walled turn (the user, decision 143). "
     "Its arrow is the block's skin, one of the game's own animated signs (decision 164): laid at the foot of a lane-swap loop's entry column, "
     "the arrow showing the side the car swaps to (task 10.7f); the up arrow at the foot of a gap loop's front column (task L2, decision 190). "
     "Not generated on its own (weight 0): laid by stunts and prefabs only.",
     {'weight': 0, 'note': WALL,
      'skins': {'left': 'Skins\\Any\\Advertisement\\SignLeft.bik', 'right': 'Skins\\Any\\Advertisement\\SignRight.bik',
                'up': 'Skins\\Any\\Advertisement\\SignUp.bik'},
      'sources': [
          {'type': 'survey', 'ref': 'docs/decisions/', 'note': "skins (decision 164): of 11,429 WallPub2 blocks in the user's maps every one is skinned; "
           "SignRight.bik (523) and SignLeft.bik (335) are the game's own arrows, on the entry column of lane-swap loops swapping right (27 rides) "
           "and left (15), never the other way"},
          {'type': 'survey', 'ref': 'docs/decisions/190.md', 'note': "SignUp.bik (or a downloaded up arrow) on the front column of 25 of 50 gap loops driven up "
           "in the user's replays, at the foot of its wall under the gap; the down arrow (SignDown.bik) rarer and hard to see (the user)"}]}),
    ('StadiumPlatformGTCurve3Wall1', 0, 'platform-wall-curve3-h1', 'Curved platform wall (3 x 3 cells, 5 of them), 1 high, no road ends. For prefabs only (task 10.1).',
     {'weight': 0, 'note': WALL}),
    ('StadiumPlatformGTCurve3Wall2', 0, 'platform-wall-curve3-h2', 'Curved platform wall (3 x 3 cells, 5 of them), 2 high, no road ends. For prefabs only (task 10.1).',
     {'weight': 0, 'note': WALL}),
    ('StadiumPlatformGTCurve3Wall4', 0, 'platform-wall-curve3-h4', 'Curved platform wall (3 x 3 cells, 5 of them), 4 high, no road ends. For prefabs only (task 10.1).',
     {'weight': 0, 'note': WALL}),
    ('StadiumPlatformWallBorder', 0, 'platform-wall-border', 'Platform wall piece one cell across, 1 high, no road ends; not the wall that rings platform areas '
     '(the user, decision 95). For prefabs only.', {'weight': 0, 'note': WALL}),
]


def load(path):
    with open(path, encoding='utf-8') as f:
        return json.load(f)


def clip_name(c):
    return c['file'].split('/')[-1].split('.')[0] if c and 'file' in c else None


def parse_end(text):
    cell, side = text.split(' ')[:2]
    x, y, z = (int(v) for v in cell.split(','))
    return (x, y, z, side)


def main():
    dump = {b['name']: b for b in load(DUMP)['blocks'] if 'name' in b}
    survey = load(SURVEY)
    usage = {b['name']: b for b in survey['blocks']}
    old = load(CATALOG)
    kept = {b['id']: b for b in old['blocks'] if b['id'] in KEEP}
    missing = [i for i in KEEP if i not in kept]
    if missing:
        sys.exit(f'KEEP ids not in the catalog: {missing}')

    # Measured road ends: (block, x, y, z, side) -> survey end. Surface ends are normalised to the
    # cell whose floor lies below the platform surface; for the thin platform slopes that is the
    # cell beneath the block (decision 129).
    measured = {}
    for b in survey['blocks']:
        cells = {(u['x'], u['y'], u['z']) for u in units_of(dump.get(b['name']))}
        for e in b['ends']:
            key = (e['x'], e['y'], e['z'], e['side'])
            h = e.get('height')
            if 'clip' not in e and h is not None and h < -0.5 and ((e['x'], e['y'] - 1, e['z']) in cells or b['name'] in BELOW):
                key = (e['x'], e['y'] - 1, e['z'], e['side'])
                e = dict(e, height=h + 8, y=e['y'] - 1)
            if key not in measured.get(b['name'], {}) or e['in'] + e['out'] > measured[b['name']][key]['in'] + measured[b['name']][key]['out']:
                measured.setdefault(b['name'], {})[key] = e

    types = ['StadiumRoadMainClip']
    blocks = [kept[bid] for bid in KEEP]
    report = []

    for game, variant, bid, description, opts in BLOCKS:
        info = dump.get(game)
        if info is None:
            sys.exit(f'{game} is not in the game data')
        units = units_of(info)
        cells = [(u['x'], u['y'], u['z']) for u in units]
        unconfirmed = set()
        notes = []

        # Road ends: clips (all, the smart road variant's sides, or the listed ones) + platform surface ends.
        ends = []
        clips = {(u['x'], u['y'], u['z'], SIDES[i]): clip_name(c) for u in units for i, c in enumerate(u['clips']['all']) if clip_name(c)}
        if info['class'] == 'CGameCtnBlockInfoRoad':
            sides = SMART[variant].split(' ')
            wanted = [(x, y, z, s) for (x, y, z, s) in clips if s in sides]
            check_variant(usage.get(game), variant, sides, report, bid)
        elif 'ends' in opts:
            wanted = [parse_end(e) for e in opts['ends']]
        else:
            wanted = list(clips)
        # (road end, connector type, survey end or None, incline when the survey has no grade)
        for key in wanted:
            if key not in clips:
                sys.exit(f'{bid}: {key} is not a clip of {game}')
            ends.append((key, clips[key], measured.get(opts.get('directionFrom', game), {}).get(key), None))
        user = 'user' in opts
        needed = 0 if user else MIN_SURFACE_CROSSINGS
        for text in opts.get('surface', []):
            key, given = parse_end(text), incline_given(text, user, bid)
            if key[:3] not in cells and not (game in BELOW and (key[0], key[1] + 1, key[2]) in cells):
                sys.exit(f'{bid}: surface end {text} is not on a cell of {game}')
            e = measured.get(game, {}).get(key)
            n = 0 if e is None else e['in'] + e['out'] - e['airborne']
            height_ok = e is not None and e.get('height') is not None and abs(e['height'] - PLATFORM_HEIGHT) <= PLATFORM_TOLERANCE
            if n < needed or (not height_ok and not (user and (e is None or e.get('height') is None))):
                sys.exit(f'{bid}: surface end {text} is not backed by the survey ({e})')
            ends.append((key, PLATFORM, e, given))
        for text in opts.get('bank', []):
            key = parse_end(text)
            if key[:3] not in cells or key[1] != 0:
                sys.exit(f'{bid}: bank end {text} must be on a bottom cell of {game}')
            ctype = bank_type(key[3], opts.get('high'), bid)
            e = bank_end(game, key, cells, measured)
            if e['in'] + e['out'] - e['airborne'] < needed or not e['heightsOk']:
                sys.exit(f'{bid}: bank end {text} is not backed by the survey ({e})')
            ends.append((key, ctype, e, 'flat'))
        for text in opts.get('lip', []):
            key, ctype = parse_end(text), text.split(' ')[2]
            # (a platform ramp's lip is measured in the cell above, where the car leaves it)
            e = measured.get(game, {}).get(key) or measured.get(game, {}).get((key[0], key[1] + 1, key[2], key[3]))
            if key[:3] not in cells or e is None or e['out'] < MIN_LIP_CROSSINGS:
                sys.exit(f'{bid}: lip {text} is not backed by the survey ({e})')
            ends.append((key, ctype, e, 'up'))
        for text in opts.get('hoop', []):
            key = parse_end(text)
            if key[:3] not in cells:
                sys.exit(f'{bid}: hoop {text} is not on a cell of {game}')
            ends.append((key, HOOP, None, 'flat'))
        lips = {parse_end(t) for t in opts.get('lip', [])}
        ends.sort(key=lambda k: (SIDES.index(k[0][3]) != 2, k[0]))  # the South end first, as the old entries do
        if 'bank' in opts:
            check_bank_neighbours(game, bid, ends, usage, report)

        connectors = []
        directional = opts.get('directional', False)
        counts = []
        for key, ctype, e, given in ends:
            if ctype not in types:
                types.append(ctype)
            incline = given if ctype in (BANK_LEFT, BANK_RIGHT, HOOP) or key in lips else incline_of(e, ctype) or given
            # (the user's word over the survey, e.g. a bump's dip bends the grade measured near its end)
            incline = opts.get('inclines', {}).get(f'{key[0]},{key[1]},{key[2]} {key[3]}', incline)
            if incline is None:
                incline = 'flat'
                unconfirmed.add('connectors')
                notes.append(f'no slope data for {key[3]} end')
            c = {'x': key[0], 'y': key[1], 'z': key[2], 'side': key[3], 'type': ctype, 'flow': 'out' if key in lips else 'both'}
            if incline != 'flat':
                c['incline'] = incline
            connectors.append(c)
            counts.append((0, 0) if e is None else (e['in'], e['out']))
        if directional:
            if len(connectors) != 2:
                sys.exit(f'{bid}: a directional block needs 2 road ends')
            (in0, out0), (in1, out1) = counts
            if in0 + out1 == in1 + out0:
                unconfirmed.add('connectors')
                notes.append('no driving direction data')
            first_in = in0 + out1 >= in1 + out0
            connectors[0]['flow'], connectors[1]['flow'] = ('in', 'out') if first_in else ('out', 'in')

        role = {'Start': 'start', 'Finish': 'finish', 'Checkpoint': 'checkpoint'}.get(info.get('wayPointType'), 'normal')
        entry = {'id': bid, 'gameName': game, 'role': role}
        if variant:
            entry['variant'] = variant
        if (game, variant) in GROUND_LOOKS:
            entry['groundLooks'] = GROUND_LOOKS[game, variant]
        if not info['airUnits']:
            entry['placement'] = 'ground'
        elif not info['groundUnits']:
            entry['placement'] = 'air'
        if role == 'checkpoint' and 'hoop' not in opts:
            ins = [c[0] for c in counts]
            if 'entry' in opts:
                entry['intendedEntry'] = opts['entry']
            else:
                if max(ins) == 0:
                    unconfirmed.add('intendedEntry')
                entry['intendedEntry'] = ins.index(max(ins))
        entry['cells'] = [{'x': x, 'y': y, 'z': z} for (x, y, z) in cells]
        if terrain := terrain_of(game, info['groundUnits']):
            entry['terrain'] = terrain
        entry['connectors'] = connectors
        if 'weight' in opts or game in THIN:
            entry['weight'] = 0 if game in THIN else opts['weight']
        elif opts.get('passes'):
            entry['weight'] = weight_of_passes(usage.get(game), {k[3] for k, *_ in ends})
        else:
            entry['weight'] = weight_of(usage.get(game), variant, info['class'] == 'CGameCtnBlockInfoRoad')
        if 'skins' in opts:
            entry['skins'] = opts['skins']
        why = 'junction' if bid in JUNCTIONS else 'thin' if game in THIN else None
        entry['description'] = description + (' ' + NOT_GENERATED[why] if why else '')
        sources = [{'type': 'blockinfo', 'ref': DUMP}]
        survey_note = 'platform road ends, slopes, driving direction' if opts.get('surface') or opts.get('bank') else 'slopes of the road ends, driving direction'
        if 'note' in opts:
            survey_note = opts['note']
        sources.append({'type': 'survey', 'ref': opts.get('noteRef', SURVEY), 'note': survey_note + ('; ' + '; '.join(notes) if notes else '')})
        if user:
            sources.append({'type': 'user', 'ref': 'docs/decisions/', 'note': opts['user']})
        sources += opts.get('sources', [])
        entry['sources'] = sources
        if unconfirmed:
            entry['unconfirmed'] = sorted(unconfirmed)
        blocks.append(entry)

    # Weights of the kept entries: the same measure, so old and new blocks mix like in real maps.
    for b in blocks[:len(KEEP)]:
        if len(b['connectors']) >= 2:
            b['weight'] = weight_of(usage.get(b['gameName']), b.get('variant', 0), dump[b['gameName']]['class'] == 'CGameCtnBlockInfoRoad')

    catalog = {
        'formatVersion': 1,
        'environment': 'Stadium',
        'grid': old['grid'],
        'connectorTypes': sorted(types),
        'connectorPairs': [p for p in PAIRS if all(t in types for t in p)],
        'openEndClip': OPEN_END_CLIP,
        'terrain': TERRAIN,
        'blocks': blocks,
        'areas': AREAS,
    }
    with open(CATALOG, 'w', encoding='utf-8', newline='\n') as f:
        f.write(dump_catalog(catalog))
    for line in report:
        print(line)
    print(f'{len(blocks)} blocks ({len(blocks) - len(KEEP)} generated), {len(types)} connector types -> {CATALOG}')


def incline_given(text, user, bid):
    """The incline named after a surface end ("x,y,z Side up"), allowed only for user-vouched blocks."""
    parts = text.split(' ')
    if len(parts) < 3:
        return None
    if not user or parts[2] not in ('up', 'down', 'flat'):
        sys.exit(f'{bid}: surface end {text}: an incline may only be named for a block the user vouches for')
    return parts[2]


def bank_type(side, high, bid):
    """Left/right bank end: where the high side is, looking out of the block through this end."""
    if high == RIGHT_OF[side]:
        return BANK_RIGHT
    if RIGHT_OF[high] == side:
        return BANK_LEFT
    sys.exit(f'{bid}: a bank end on the {side} side can\'t rise to the {high}')


def bank_end(game, key, cells, measured):
    """The survey's crossings of a bank end, summed over the block's levels (the car crosses the side
    anywhere between the low and the high edge), with whether every measured height lies on the bank."""
    x, _, z, side = key
    total = {'in': 0, 'out': 0, 'airborne': 0, 'heights': [], 'heightsOk': True}
    for (ex, ey, ez, es), e in measured.get(game, {}).items():
        if (ex, ez, es) != (x, z, side) or 'clip' in e:
            continue
        for k in ('in', 'out', 'airborne'):
            total[k] += e[k]
        if e.get('height') is not None and e['in'] + e['out'] - e['airborne'] > 0:
            h = e['height'] + ey * 8  # above the floor of the bottom cell
            total['heights'].append(round(h, 2))
            if not PLATFORM_HEIGHT - PLATFORM_TOLERANCE <= h <= PLATFORM_HEIGHT + BANK_RISE * 8 + PLATFORM_TOLERANCE:
                total['heightsOk'] = False
    return total


# Blocks with bank ends, by game name: side -> type, filled as the table is worked through (the
# neighbour check below needs both sides of a joint).
BANK_ENDS = {}


def check_bank_neighbours(game, bid, ends, usage, report):
    """In the user's maps a bank end must meet the other kind of bank end (left meets right): checked
    against every neighbour end already known, by how often cars drove across the joint."""
    own = {k[3]: t for k, t, *_ in ends if t in (BANK_LEFT, BANK_RIGHT)}
    BANK_ENDS.setdefault(game, {}).update(own)
    agree = disagree = 0
    for e in usage.get(game, {}).get('ends', []):
        if e['side'] not in own:
            continue
        for text in e['driven']:
            name, cell, side, count = text.split(' ')
            other = BANK_ENDS.get(name, {}).get(side)
            if other is None:
                continue
            if other != own[e['side']]:
                agree += int(count)
            else:
                disagree += int(count)
    if disagree > agree / 10:
        sys.exit(f'{bid}: its bank ends meet the same kind of bank end in the user\'s maps ({agree} right, {disagree} wrong): wrong high side?')
    report.append(f'{bid}: bank ends meet the other kind in {agree} crossings, the same kind in {disagree}')


def weight_of_passes(usage, sides):
    """Like weight_of, but only the passes between these sides (a block used in several ways)."""
    if usage is None:
        return 1
    n = sum(p['count'] for p in usage['passes'] if {p['from'].split(' ')[1], p['to'].split(' ')[1]} == sides)
    return max(1, round(n ** 0.5))


def units_of(info):
    if info is None:
        return []
    return info['groundUnits'] or info['airUnits']


def incline_of(e, ctype):
    """flat/up/down from the measured median grade (seen driving out); None when there is no data."""
    if e is None or e.get('grade') is None or e['in'] + e['out'] - e['airborne'] < MIN_GRADE_SAMPLES:
        return None
    t = SLOPE.get(ctype, SLOPE['default'])
    g = e['grade']
    return 'up' if g >= t else 'down' if g <= -t else 'flat'


def weight_of(usage, variant, smart):
    """How often cars drove into the block in the replays (a smart road's share by how often each
    variant is placed), square-rooted: the mix of real maps, with a chance for rare blocks."""
    if usage is None:
        return 1
    entries = sum(e['in'] for e in usage['ends'])
    if smart:
        # (The dead end, variant 1, is only laid by gap loops, task 10.7b: the share stays among the others.)
        variants = {int(k): v for k, v in usage['variants'].items() if int(k) in SMART and int(k) != 1}
        total = sum(variants.values())
        entries = entries * variants.get(variant, 0) / total if total else 0
    return max(1, round(entries ** 0.5))


def check_variant(usage, variant, sides, report, bid):
    """The variant's road ends must be the sides most often joined in real maps (survey)."""
    if usage is None:
        return
    for v in usage.get('roadVariants', []):
        if v['variant'] == variant:
            top = max(v['joinedSides'].items(), key=lambda kv: kv[1])[0]
            if sorted(top) != sorted(''.join(s[0] for s in sides)):
                sys.exit(f'{bid}: variant {variant} is mostly joined on {top}, not {sides}')
            report.append(f'{bid}: variant {variant} joined on {top} in {v["joinedSides"][top]} of {v["count"]} placements')


# Wide platform floor (task 8.5, decision 94): full-speed maps drive on platform areas 2-4
# cells wide (median 3; 174 full-speed replays, docs/platform-areas.md). Weighted towards 3,
# wider sections allowed (user).
AREAS = [
    {
        'id': 'platform-area',
        'floor': 'circuit-base',
        'connectorType': 'platform-surface',
        'clearance': 1,
        # Smoother borders (task 8.10, decision 120): the curves where the floor around them has the shape
        # measured in the user's maps (their own frame, facing North; the cells in >= 60 % of placements
        # floor, <= 10 % open, the arms' straight walls beyond them open), largest first; else the
        # diagonal pieces along 45-degree stair steps.
        'border': {'straight': 'circuit-border-straight', 'innerCorner': 'circuit-border-corner-in', 'outerCorner': 'circuit-border-corner-out',
                   'diagIn': 'circuit-border-diag-in', 'diagOut': 'circuit-border-diag-out',
                   'curves': [
                               {'block': 'circuit-border-curve-gt4',
                                'floor': [{'x': 4, 'z': 0}, {'x': 4, 'z': 1}, {'x': 4, 'z': 2}, {'x': 3, 'z': 3}, {'x': 4, 'z': 3}, {'x': 0, 'z': 4}, {'x': 1, 'z': 4}, {'x': 2, 'z': 4}, {'x': 3, 'z': 4}],
                                'open': [{'x': 3, 'z': -1}, {'x': 0, 'z': 0}, {'x': 1, 'z': 0}, {'x': 2, 'z': 0}, {'x': 0, 'z': 1}, {'x': 1, 'z': 1}, {'x': 2, 'z': 1}, {'x': 0, 'z': 2}, {'x': 1, 'z': 2}, {'x': -1, 'z': 3}]},
                               {'block': 'circuit-border-curve-gt4-out',
                                'floor': [{'x': -1, 'z': 1}, {'x': -1, 'z': 2}, {'x': 0, 'z': 2}, {'x': 1, 'z': 2}, {'x': 1, 'z': 3}, {'x': 2, 'z': 4}],
                                'open': [{'x': -1, 'z': 0}, {'x': 2, 'z': 0}, {'x': 3, 'z': 0}, {'x': 3, 'z': 1}, {'x': 3, 'z': 4}]},
                               {'block': 'circuit-border-curve-gt3',
                                'floor': [{'x': 3, 'z': 0}, {'x': 3, 'z': 1}, {'x': 3, 'z': 2}, {'x': 0, 'z': 3}, {'x': 1, 'z': 3}, {'x': 2, 'z': 3}],
                                'open': [{'x': 2, 'z': -1}, {'x': 0, 'z': 0}, {'x': 1, 'z': 0}, {'x': 0, 'z': 1}, {'x': -1, 'z': 2}]},
                               {'block': 'circuit-border-curve-gt3-out',
                                'floor': [{'x': -2, 'z': 1}, {'x': -1, 'z': 1}, {'x': -1, 'z': 2}, {'x': 0, 'z': 2}, {'x': 0, 'z': 3}, {'x': 1, 'z': 3}, {'x': 1, 'z': 4}],
                                'open': [{'x': -2, 'z': 0}, {'x': -1, 'z': 0}, {'x': 2, 'z': 0}, {'x': 2, 'z': 3}, {'x': 2, 'z': 4}]},
                               {'block': 'circuit-border-curve-gt2',
                                'floor': [{'x': 2, 'z': 0}, {'x': 2, 'z': 1}, {'x': 0, 'z': 2}, {'x': 1, 'z': 2}],
                                'open': [{'x': 1, 'z': -1}, {'x': 0, 'z': 0}, {'x': -1, 'z': 1}]},
                               {'block': 'circuit-border-curve-gt2-out',
                                'floor': [{'x': -2, 'z': 1}, {'x': -1, 'z': 1}, {'x': -1, 'z': 2}, {'x': 0, 'z': 2}, {'x': 0, 'z': 3}],
                                'open': [{'x': -2, 'z': 0}, {'x': -1, 'z': 0}, {'x': 1, 'z': 0}, {'x': 1, 'z': 2}, {'x': 1, 'z': 3}]}]},
        'strips': ['circuit-turbo'],
        'checkpoints': ['platform-checkpoint'],
        'slope': {
            'start': 'circuit-slope-start', 'straight': 'circuit-slope-straight', 'end': 'circuit-slope-end',
            'border': {'startLeft': 'circuit-border-slope-start-left', 'startRight': 'circuit-border-slope-start-right',
                       'straightLeft': 'circuit-border-slope-straight-left', 'straightRight': 'circuit-border-slope-straight-right',
                       'endLeft': 'circuit-border-slope-end-left', 'endRight': 'circuit-border-slope-end-right',
                       'top': 'circuit-border-slope-straight-top',
                       'topLeft': 'circuit-border-slope-diag-out-left-top', 'topRight': 'circuit-border-slope-diag-out-right-top',
                       'steps': {'bottom': 'circuit-border-slope-straight-bottom', 'diagInLeftTop': 'circuit-border-slope-diag-in-left-top',
                                 'diagOutLeftTop': 'circuit-border-slope-diag-out-left-top', 'cornerInLeftTop': 'circuit-border-slope-corner-in-left-top',
                                 'cornerOutLeftTop': 'circuit-border-slope-corner-out-left-top', 'diagInLeftBottom': 'circuit-border-slope-diag-in-left-bottom',
                                 'diagOutLeftBottom': 'circuit-border-slope-diag-out-left-bottom', 'cornerInLeftBottom': 'circuit-border-slope-corner-in-left-bottom',
                                 'cornerOutLeftBottom': 'circuit-border-slope-corner-out-left-bottom', 'diagInRightTop': 'circuit-border-slope-diag-in-right-top',
                                 'diagOutRightTop': 'circuit-border-slope-diag-out-right-top', 'cornerInRightTop': 'circuit-border-slope-corner-in-right-top',
                                 'cornerOutRightTop': 'circuit-border-slope-corner-out-right-top', 'diagInRightBottom': 'circuit-border-slope-diag-in-right-bottom',
                                 'diagOutRightBottom': 'circuit-border-slope-diag-out-right-bottom', 'cornerInRightBottom': 'circuit-border-slope-corner-in-right-bottom',
                                 'cornerOutRightBottom': 'circuit-border-slope-corner-out-right-bottom'},
                       'curves': {'inLeftTop': 'circuit-border-slope-curve-in-left-top', 'inLeftBottom': 'circuit-border-slope-curve-in-left-bottom', 'inRightTop': 'circuit-border-slope-curve-in-right-top', 'inRightBottom': 'circuit-border-slope-curve-in-right-bottom', 'outLeftTop': 'circuit-border-slope-curve-out-left-top', 'outLeftBottom': 'circuit-border-slope-curve-out-left-bottom', 'outRightTop': 'circuit-border-slope-curve-out-right-top', 'outRightBottom': 'circuit-border-slope-curve-out-right-bottom'}},
            'bank': {'straight': 'circuit-bank-straight', 'turbos': ['circuit-turbo-left', 'circuit-turbo-right'],
                     'checkpoints': ['platform-checkpoint-left', 'platform-checkpoint-right']},
        },
        'stunt': {'pipe': 'circuit-quarter-pipe',
                  'walls': ['platform-wall-h1', 'platform-wall-h2', 'platform-wall-h4'],
                  'top': 'platform-loop-end',
                  'gap': {'pipe': 'platform-quarter-pipe', 'road': 'road-dead-end', 'ramp': 'circuit-ramp-small-1x1'},
                  'hop': {'ramp': 'circuit-ramp-small-1x1', 'ring': 'checkpoint-ring', 'ringRamp': 'circuit-ramp-small-1x05'},
                  'corners': ['platform-wall-curve3-h1', 'platform-wall-curve3-h2', 'platform-wall-curve3-h4',
                              'platform-wall-curve2-h1', 'platform-wall-curve2-h2', 'platform-wall-curve2-h4'],
                  'signs': ['platform-wall-pub-h2']},
        'widthWeights': {'2': 20, '3': 40, '4': 16, '5': 10, '6': 6, '7': 3, '8': 2},
        'description': 'Open platform floor: circuit-base on every cell, crossed along the piece\'s own line.',
        'sources': [
            {'type': 'survey', 'ref': 'docs/platform-areas.md', 'note': 'widths across the driving direction in 174 full-speed replays: 2 20 %, 3 24 %, 4 16 %, 5 10 %, 6 6 %, 7+ 10 %'},
            {'type': 'user', 'ref': 'docs/decisions/', 'note': 'decision 94: weighted towards 3 cells, wider sections allowed; the cell above the floor stays empty (the road surface is 6.7 m up the cell)'},
            {'type': 'survey', 'ref': 'data/raw/stadium-survey.json', 'note': 'border: in the user\'s maps a CircuitBorderStraight has floor on its North side and void on its South, border pieces left and right; CornerIn has floor North and West; CornerOut has border pieces North and East, the floor diagonally North-East (decision 95)'},
            {'type': 'user', 'ref': 'docs/decisions/', 'note': 'decision 97: turbos on the platform are a strip across the whole area, not a one-cell neck'},
            {'type': 'user', 'ref': 'docs/decisions/', 'note': 'decision 95: the circuit border pieces (not StadiumPlatformWallBorder), on both sides of the platform, not where another piece joins'},
            {'type': 'survey', 'ref': 'docs/decisions/', 'note': 'decision 101: slopes across the whole width (the user\'s maps: CircuitSlopeStart/Straight/End side by side at the same y, facing the same way, 2005/3448/890 times; Start, Straight rows, End in a row), with the sloped border pieces beside them'},
            {'type': 'user', 'ref': 'docs/decisions/', 'note': 'decision 101: slopes span the whole area, transitions (slope start/end) too'},
            {'type': 'user', 'ref': 'docs/decisions/', 'note': 'decision 104: a checkpoint replaces the one floor cell the driving line passes, not a one-cell neck between areas'},
            {'type': 'survey', 'ref': 'docs/decisions/', 'note': 'decision 110: banks (slope rows beside the floor, driven across) in the user\'s maps: a slope start row on the flat floor, 1-4 slope straight rows, CircuitBorderSlopeStraightTop beyond the top row (431 of 138 banks\' top cells), the slope\'s side borders at the rows\' ends'},
            {'type': 'survey', 'ref': 'docs/decisions/', 'note': "decision 117: the curved step pieces (CircuitBorderSlopeGTCurve2…) in the user's maps; the inner Bottom ones where a row is 2+ cells shorter than the row above and flush with the row below (about 68 times, the square pieces there 32)"},
            {'type': 'survey', 'ref': 'docs/decisions/', 'note': 'decision 114: the top wall\'s ends closed by CircuitBorderSlopeDiagOutLeft/RightTop beside them (17 of 24 banks ending in a side border)'},
            {'type': 'survey', 'ref': 'docs/decisions/', 'note': 'decision 111: banked turbos and checkpoints (CircuitTurboLeft/Right, PlatformCheckpointLeft/Right) sit in banks\' slope straight rows, driven along the bank (every banked turbo and checkpoint sits between side-by-side slopes, decision 99)'},
            {'type': 'survey', 'ref': 'docs/decisions/', 'note': "decision 141: stunt parts in the user's 358 Stadium maps: CircuitLoopStart has CircuitBase at its own y on its North side (4882 of its quarter pipes; PlatformLoopStart sits beside roads and platform-to-road ramps instead); walls and PlatformLoopEnd stand directly on top of it (+5 levels), turned the same way (Wall4 1159, LoopEnd 2294, Wall1/Wall2/WallPub2 627-663 times); GTCurve3Wall1/2/4 corners at the same height; in 321 replays the car climbs towards the pipe's South edge and rides the walls on their South edge"},
            {'type': 'survey', 'ref': 'docs/decisions/', 'note': "decision 157: gap loops (task 10.7b) in the user's maps: the front column a CircuitLoopStart with walls, a one-level gap over a dead-end road (RoadMain variant 1, facing back) and walls up to a PlatformLoopEnd; one cell back the exit PlatformLoopStart on a dead-end road facing on (42 of 42), its loop end level with the front one"},
            {'type': 'survey', 'ref': 'docs/decisions/', 'note': "decision 144: of the 82 GTCurve3Wall corners with circuit quarter pipes on both sides, 62 are 4 high (2: 2, 3: 7, 5: 6, 6: 4, 8: 1), stacked from the 1/2/4-high pieces highest first; the straight walls beside them are as high in 70; no PlatformLoopEnd on the pipes next to a corner. The floor is a 1-2 cell lane along each pipe row (97 % / 87 % of the cells one / two away from it), the corner's inside and the diagonal of the lanes' crossing mostly empty (the cell next to the corner 74 %)"},
            {'type': 'survey', 'ref': 'docs/decisions/', 'note': "decision 153: radius-2 corner walls (GTCurve2Wall1/2/4) on the circuit quarter pipes too, 139 corners in 58 of the user's maps (radius 3: 357 in 158), standing on the pipes' height with the rows ending beside the curved wall's two ends"},
            {'type': 'survey', 'ref': 'data/raw/stadium-survey.json', 'note': 'checkpoints: the cars drove from StadiumPlatformCheckpoint into StadiumCircuitBase and back (its South and North ends, 95 + 85 times the most driven neighbour), almost never across its sides (3 of 591 passes)'},
        ],
    },
]


# ------------------------------------------------------------------------------ output

def dump_catalog(catalog):
    """Readable, stable JSON: one line per cell, connector and source."""
    def entries(items):
        out = []
        for i, item in enumerate(items):
            out.append('    {')
            fields = list(item.items())
            for j, (k, v) in enumerate(fields):
                end = ',' if j < len(fields) - 1 else ''
                if isinstance(v, list) and v and isinstance(v[0], dict):
                    out.append(f'      "{k}": [')
                    out += [f'        {compact(x)}{"," if n < len(v) - 1 else ""}' for n, x in enumerate(v)]
                    out.append(f'      ]{end}')
                else:
                    out.append(f'      "{k}": {compact(v)}{end}')
            out.append('    }' + (',' if i < len(items) - 1 else ''))
        return out

    lines = ['{']
    lines.append(f'  "formatVersion": {catalog["formatVersion"]},')
    lines.append(f'  "environment": {json.dumps(catalog["environment"])},')
    lines.append(f'  "grid": {compact(catalog["grid"])},')
    lines.append(f'  "connectorTypes": [{", ".join(json.dumps(t) for t in catalog["connectorTypes"])}],')
    lines.append(f'  "connectorPairs": [{", ".join(compact(p) for p in catalog["connectorPairs"])}],')
    lines.append(f'  "openEndClip": {compact(catalog["openEndClip"])},')
    lines.append('  "terrain": {')
    lines += [f'    "{k}": {compact(v)},' for k, v in catalog['terrain'].items() if k != 'tiles']
    lines.append('    "tiles": [')
    tiles = catalog['terrain']['tiles']
    lines += [f'      {compact(t)}{"," if n < len(tiles) - 1 else ""}' for n, t in enumerate(tiles)]
    lines += ['    ]', '  },']
    lines.append('  "blocks": [')
    lines += entries(catalog['blocks'])
    lines.append('  ],')
    lines.append('  "areas": [')
    lines += entries(catalog['areas'])
    lines.append('  ]')
    lines.append('}')
    return '\n'.join(lines) + '\n'


def compact(v):
    return json.dumps(v, ensure_ascii=False, separators=(', ', ': '))


if __name__ == '__main__':
    main()
