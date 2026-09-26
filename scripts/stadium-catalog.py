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
import re
import sys
from collections import Counter, defaultdict

DUMP = 'data/raw/tmnf-blocks.json'
SURVEY = 'data/raw/stadium-survey.json'
CATALOG = 'data/catalog/Stadium.json'

SIDES = ['North', 'East', 'South', 'West']
OPPOSITE = {'North': 'South', 'South': 'North', 'East': 'West', 'West': 'East'}

# Our own connector type for road ends without a clip: the flat top of the platform blocks.
PLATFORM = 'platform-surface'
PLATFORM_HEIGHT = 6.68           # measured: surface above the floor of the block's cell (m)
PLATFORM_TOLERANCE = 0.8
MIN_SURFACE_CROSSINGS = 12       # a platform road end needs this many measured crossings on the ground

# Clip types that join each other instead of themselves (survey: 1413 Left-Right joints, no Left-Left).
PAIRS = [['StadiumRoadTiltClipLeft', 'StadiumRoadTiltClipRight'],
         ['StadiumRoadDirtHillTiltClipLeft', 'StadiumRoadDirtHillTiltClipRight']]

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

# (game name, variant, our id, description, options)
# options: ends = the road ends to use, as "x,y,z Side" (default: every clip of the block, or for
#          smart road blocks the sides of the variant); surface = platform road ends to use
#          ("x,y,z Side" after normalising to the platform height); directional = a turbo: the end
#          cars drive in through is "in", the other "out"; weight = fixed generator weight
#          (0 = the generator never picks it, e.g. behaviour not modelled yet).
SMART = {2: 'North East', 3: 'North South', 4: 'North East South', 5: 'North East South West'}
BLOCKS = [
    # --- plain road ---------------------------------------------------------------------------
    ('StadiumRoadMain', 4, 'road-junction-t', 'T junction (smart road, variant 4): road ends North, East and South.', {}),
    ('StadiumRoadMain', 5, 'road-crossing', 'Crossing (smart road, variant 5): road ends on all 4 sides.', {}),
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
    ('StadiumRoadMainCheckpointUp', 0, 'road-checkpoint-up', 'Checkpoint on a straight slope.', {}),
    ('StadiumRoadMainCheckpointDown', 0, 'road-checkpoint-down', 'Checkpoint on a straight slope (the other way).', {}),
    ('StadiumRoadMainCheckpointLeft', 0, 'road-checkpoint-left', 'Checkpoint on banked road.', {}),
    ('StadiumRoadMainCheckpointRight', 0, 'road-checkpoint-right', 'Checkpoint on banked road (banked the other way).', {}),
    ('StadiumRoadMainFW', 0, 'road-free-wheel', 'Free wheel: the engine is off after it until the next checkpoint (turbos still work).', {}),
    ('StadiumRoadMainYShapedCurve2', 0, 'road-y-curve2-left', 'Y junction of two GT curves, driven through its East branch.', {'ends': ['1,0,1 North', '0,0,0 East']}),
    ('StadiumRoadMainYShapedCurve2', 0, 'road-y-curve2-right', 'Y junction of two GT curves, driven through its West branch.', {'ends': ['1,0,1 North', '2,0,0 West']}),
    ('StadiumRoadMainYShapedDiag2', 0, 'road-y-diag2-left', 'Y junction of two diagonals, driven through one branch.', {'ends': ['1,0,1 North', '0,0,0 South']}),
    ('StadiumRoadMainYShapedDiag2', 0, 'road-y-diag2-right', 'Y junction of two diagonals, driven through the other branch.', {'ends': ['1,0,1 North', '2,0,0 South']}),
    ('StadiumRoadMainYShapedDiag2SlopeUp', 0, 'road-y-diag2-slope-up-left', 'Sloped Y junction of two diagonals, one branch.', {'ends': ['1,0,1 North', '0,2,0 South']}),
    ('StadiumRoadMainYShapedDiag2SlopeUp', 0, 'road-y-diag2-slope-up-right', 'Sloped Y junction of two diagonals, the other branch.', {'ends': ['1,0,1 North', '2,2,0 South']}),
    ('StadiumRoadMainYShapedDiag2SlopeDown', 0, 'road-y-diag2-slope-down-left', 'Sloped Y junction of two diagonals, one branch.', {'ends': ['1,2,1 North', '0,0,0 South']}),
    ('StadiumRoadMainYShapedDiag2SlopeDown', 0, 'road-y-diag2-slope-down-right', 'Sloped Y junction of two diagonals, the other branch.', {'ends': ['1,2,1 North', '2,0,0 South']}),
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
    ('StadiumBump1', 0, 'road-bump', 'Straight road with a bump (how it throws the car is not modelled yet).', {'weight': 0}),
    ('StadiumBump1Slope', 0, 'road-bump-slope', 'Straight slope with a bump (not modelled yet).', {'weight': 0}),
    ('StadiumBump1Tilt', 0, 'road-bump-tilt', 'Banked road with a bump (not modelled yet).', {'weight': 0}),
    ('StadiumRamp', 0, 'road-ramp', 'Jump ramp: road end at its foot, the car leaves over its lip (jumps are not modelled yet).', {'weight': 0}),
    ('StadiumRampLow', 0, 'road-ramp-low', 'Low jump ramp (jumps are not modelled yet).', {'weight': 0}),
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
    ('StadiumRoadDirt', 4, 'dirt-junction-t', 'Dirt road, T junction (variant 4).', {}),
    ('StadiumRoadDirt', 5, 'dirt-crossing', 'Dirt road, crossing (variant 5).', {}),
    ('StadiumRoadDirtCheckpoint', 0, 'dirt-checkpoint', 'Checkpoint on dirt road.', {}),
    ('StadiumRoadDirtDiagonaleLeft', 0, 'dirt-diag-left', 'Dirt road diagonal S-bend.', {}),
    ('StadiumRoadDirtDiagonaleRight', 0, 'dirt-diag-right', 'Dirt road diagonal S-bend (other way).', {}),
    ('StadiumRoadDirtFenceStraight', 0, 'dirt-fence-straight', 'Straight dirt road with fences.', {}),
    ('StadiumRoadDirtFenceCorner', 0, 'dirt-fence-corner', 'Dirt road corner with fences.', {}),
    ('StadiumRoadDirtGTCurve2', 0, 'dirt-curve-gt2', 'Dirt GT curve, 2 x 2.', {}),
    ('StadiumRoadDirtGTCurve3', 0, 'dirt-curve-gt3', 'Dirt GT curve, 3 x 3.', {}),
    ('StadiumRoadDirtHillSlope', 0, 'dirt-hill-slope', 'Dirt road up a hill, 2 levels.', {}),
    ('StadiumRoadDirtHillSlope2', 0, 'dirt-hill-slope2', 'Dirt road up a hill, 2 cells long.', {}),
    ('StadiumRoadDirtHillSlopeGT2', 0, 'dirt-hill-slope-gt2', 'Dirt GT curve up a hill.', {}),
    ('StadiumRoadDirtHillSlopeGT2Bis', 0, 'dirt-hill-slope-gt2-bis', 'Dirt GT curve up a hill (other version).', {}),
    ('StadiumRoadDirtHillWave', 0, 'dirt-hill-wave', 'Wavy dirt road over a hill (bumps not modelled yet).', {'weight': 0}),
    ('StadiumRoadDirtWave_x1', 0, 'dirt-wave1', 'Wavy dirt road (bumps not modelled yet).', {'weight': 0}),
    ('StadiumRoadDirtWave_x2', 0, 'dirt-wave2', 'Wavier dirt road (bumps not modelled yet).', {'weight': 0}),
    ('StadiumRoadDirtTurbo', 0, 'dirt-turbo', 'Turbo on dirt road.', {'directional': True}),
    ('StadiumRoadDirtToRoad', 0, 'dirt-to-road', 'Dirt road to plain road.', {}),
    ('StadiumRoadDirtToRoadDirtHigh', 0, 'dirt-to-dirt-high', 'Dirt road up to high dirt road.', {}),
    ('StadiumRoadDirtToRoadDirtHigh2', 0, 'dirt-to-dirt-high2', 'Dirt road up to high dirt road over 2 cells.', {}),
    ('StadiumRoadDirtToRoadDirtHighBridge', 0, 'dirt-high-bridge-high', 'High dirt road crossing over dirt road, driven on top.',
     {'ends': ['0,0,0 East', '0,0,0 West']}),
    ('StadiumRoadDirtToRoadDirtHighBridge', 0, 'dirt-high-bridge-low', 'High dirt road crossing over dirt road, driven underneath.',
     {'ends': ['0,0,0 North', '0,0,0 South']}),
    ('StadiumRoadDirtToRoadDirtHighCross', 0, 'dirt-high-cross-high', 'High dirt road crossing dirt road at one level, driven along the high road.',
     {'ends': ['0,0,0 East', '0,0,0 West']}),
    ('StadiumRoadDirtToRoadDirtHighCross', 0, 'dirt-high-cross-low', 'High dirt road crossing dirt road at one level, driven along the dirt road.',
     {'ends': ['0,0,0 North', '0,0,0 South']}),
    ('StadiumRoadDirtHillTiltStraight', 0, 'dirt-hill-tilt-straight', 'Dirt road along a hillside (banked).', {}),
    ('StadiumRoadDirtHillTiltCornerIn', 0, 'dirt-hill-tilt-corner-in', 'Banked dirt corner along a hillside (inside).', {}),
    ('StadiumRoadDirtHillTiltCornerOut', 0, 'dirt-hill-tilt-corner-out', 'Banked dirt corner along a hillside (outside).', {}),
    ('StadiumRoadDirtHillTiltCornerLeft', 0, 'dirt-hill-tilt-corner-left', 'Dirt road turning from a hillside onto flat dirt road.', {}),
    ('StadiumRoadDirtHillTiltCornerRight', 0, 'dirt-hill-tilt-corner-right', 'Dirt road turning from a hillside onto flat dirt road (other side).', {}),
    ('StadiumRoadDirtHillTiltToRoadLeft', 0, 'dirt-hill-tilt-to-dirt-left', 'Hillside dirt road to flat dirt road.', {}),
    ('StadiumRoadDirtHillTiltToRoadRight', 0, 'dirt-hill-tilt-to-dirt-right', 'Hillside dirt road to flat dirt road (other side).', {}),
    ('StadiumRoadDirtHigh', 2, 'dirt-high-corner', 'High dirt road, tight corner (smart road, variant 2).', {}),
    ('StadiumRoadDirtHigh', 3, 'dirt-high-straight', 'High dirt road, straight (variant 3).', {}),
    ('StadiumRoadDirtHigh', 4, 'dirt-high-junction-t', 'High dirt road, T junction (variant 4).', {}),
    ('StadiumRoadDirtHigh', 5, 'dirt-high-crossing', 'High dirt road, crossing (variant 5).', {}),
    ('StadiumRoadDirtHighCheckpoint', 0, 'dirt-high-checkpoint', 'Checkpoint on high dirt road.', {}),
    ('StadiumRoadDirtHighFenceStraight', 0, 'dirt-high-fence-straight', 'Straight high dirt road with fences.', {}),
    ('StadiumRoadDirtHighFenceCorner', 0, 'dirt-high-fence-corner', 'High dirt road corner with fences.', {}),
    ('StadiumRoadDirtHighGTCurve3', 0, 'dirt-high-curve-gt3', 'High dirt GT curve, 3 x 3.', {}),
    ('StadiumRoadDirtHighToRoad', 0, 'dirt-high-to-road', 'High dirt road to plain road.', {}),
    # --- platform: flat surfaces without clips (road ends measured in replays) -----------------
    ('StadiumCircuitBase', 0, 'circuit-base', 'Platform cell: drivable in every direction.',
     {'surface': ['0,0,0 North', '0,0,0 East', '0,0,0 South', '0,0,0 West']}),
    ('StadiumCircuitTurbo', 0, 'circuit-turbo', 'Turbo pad on the platform, driven one way only.',
     {'surface': ['0,0,0 South', '0,0,0 North'], 'directional': True}),
    ('StadiumCircuitTurboUp', 0, 'circuit-turbo-up', 'Turbo on a platform slope, driven uphill (2 levels).',
     {'surface': ['0,0,0 South', '0,2,0 North'], 'directional': True}),
    ('StadiumPlatformTurbo', 0, 'platform-turbo', 'Turbo pad on the platform (the thin platform set), one way only.',
     {'surface': ['0,0,0 South', '0,0,0 North'], 'directional': True}),
    ('StadiumPlatformCheckpoint', 0, 'platform-checkpoint', 'Checkpoint on the platform.',
     {'surface': ['0,0,0 South', '0,0,0 North']}),
    ('StadiumCircuitSlopeStart', 0, 'circuit-slope-start', 'Platform slope start: flat to climbing, one level.',
     {'surface': ['0,0,0 South', '0,1,0 North']}),
    ('StadiumCircuitSlopeStraight', 0, 'circuit-slope-straight', 'Platform slope: climbs 2 levels in one cell.',
     {'surface': ['0,0,0 South', '0,2,0 North']}),
    ('StadiumCircuitSlopeEnd', 0, 'circuit-slope-end', 'Platform slope end: climbing to flat, one level.',
     {'surface': ['0,0,0 South', '0,1,0 North']}),
    ('StadiumPlatformBiSlope2Start', 0, 'platform-slope-start', 'Platform slope start (thin platform set): flat to climbing.',
     {'surface': ['0,0,0 South', '0,1,0 North']}),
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
    ('StadiumPlatformToRoadMain', 0, 'platform-to-road', 'Platform to road: the road end is one level above the platform cell.',
     {'surface': ['0,0,0 South']}),
]


def load(path):
    with open(path, encoding='utf-8') as f:
        return json.load(f)


def clip_name(c):
    return c['file'].split('/')[-1].split('.')[0] if c and 'file' in c else None


def parse_end(text):
    cell, side = text.split(' ')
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
    # cell whose floor lies below the platform surface.
    measured = {}
    for b in survey['blocks']:
        cells = {(u['x'], u['y'], u['z']) for u in units_of(dump.get(b['name']))}
        for e in b['ends']:
            key = (e['x'], e['y'], e['z'], e['side'])
            h = e.get('height')
            if 'clip' not in e and h is not None and h < -0.5 and (e['x'], e['y'] - 1, e['z']) in cells:
                key = (e['x'], e['y'] - 1, e['z'], e['side'])
                e = dict(e, height=h + 8, y=e['y'] - 1)
            if key not in measured.get(b['name'], {}) or e['in'] + e['out'] > measured[b['name']][key]['in'] + measured[b['name']][key]['out']:
                measured.setdefault(b['name'], {})[key] = e

    types = ['StadiumRoadMainClip']
    blocks = []
    report = []
    for bid in KEEP:
        blocks.append(kept[bid])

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
        for key in wanted:
            if key not in clips:
                sys.exit(f'{bid}: {key} is not a clip of {game}')
            ends.append((key, clips[key]))
        for text in opts.get('surface', []):
            key = parse_end(text)
            if key[:3] not in cells:
                sys.exit(f'{bid}: surface end {text} is not on a cell of {game}')
            e = measured.get(game, {}).get(key)
            n = 0 if e is None else e['in'] + e['out'] - e['airborne']
            if e is None or e.get('height') is None or abs(e['height'] - PLATFORM_HEIGHT) > PLATFORM_TOLERANCE or n < MIN_SURFACE_CROSSINGS:
                sys.exit(f'{bid}: surface end {text} is not backed by the survey ({e})')
            ends.append((key, PLATFORM))
        ends.sort(key=lambda k: (SIDES.index(k[0][3]) != 2, k[0]))  # the South end first, as the old entries do

        connectors = []
        directional = opts.get('directional', False)
        counts = []
        for key, ctype in ends:
            if ctype not in types:
                types.append(ctype)
            e = measured.get(game, {}).get(key)
            incline = incline_of(e, ctype)
            if incline is None:
                incline = 'flat'
                unconfirmed.add('connectors')
                notes.append(f'no slope data for {key[3]} end')
            c = {'x': key[0], 'y': key[1], 'z': key[2], 'side': key[3], 'type': ctype, 'flow': 'both'}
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
        if not info['airUnits']:
            entry['placement'] = 'ground'
        elif not info['groundUnits']:
            entry['placement'] = 'air'
        if role == 'checkpoint':
            ins = [c[0] for c in counts]
            if max(ins) == 0:
                unconfirmed.add('intendedEntry')
            entry['intendedEntry'] = ins.index(max(ins))
        entry['cells'] = [{'x': x, 'y': y, 'z': z} for (x, y, z) in cells]
        entry['connectors'] = connectors
        entry['weight'] = opts['weight'] if 'weight' in opts else weight_of(usage.get(game), variant, info['class'] == 'CGameCtnBlockInfoRoad')
        entry['description'] = description
        sources = [{'type': 'blockinfo', 'ref': DUMP}]
        survey_note = 'slopes of the road ends, driving direction' if not opts.get('surface') else 'platform road ends, slopes, driving direction'
        if 'note' in opts:
            survey_note = opts['note']
        sources.append({'type': 'survey', 'ref': SURVEY, 'note': survey_note + ('; ' + '; '.join(notes) if notes else '')})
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
        'blocks': blocks,
        'areas': AREAS,
    }
    with open(CATALOG, 'w', encoding='utf-8', newline='\n') as f:
        f.write(dump_catalog(catalog))
    for line in report:
        print(line)
    print(f'{len(blocks)} blocks ({len(blocks) - len(KEEP)} generated), {len(types)} connector types -> {CATALOG}')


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
        variants = {int(k): v for k, v in usage['variants'].items() if int(k) in SMART}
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
        'border': {'straight': 'circuit-border-straight', 'innerCorner': 'circuit-border-corner-in', 'outerCorner': 'circuit-border-corner-out'},
        'strips': ['circuit-turbo'],
        'widthWeights': {'2': 20, '3': 40, '4': 16, '5': 10, '6': 6, '7': 3, '8': 2},
        'description': 'Open platform floor: circuit-base on every cell, crossed along the piece\'s own line.',
        'sources': [
            {'type': 'survey', 'ref': 'docs/platform-areas.md', 'note': 'widths across the driving direction in 174 full-speed replays: 2 20 %, 3 24 %, 4 16 %, 5 10 %, 6 6 %, 7+ 10 %'},
            {'type': 'user', 'ref': 'docs/decisions.md', 'note': 'decision 94: weighted towards 3 cells, wider sections allowed; the cell above the floor stays empty (the road surface is 6.7 m up the cell)'},
            {'type': 'survey', 'ref': 'data/raw/stadium-survey.json', 'note': 'border: in the user\'s maps a CircuitBorderStraight has floor on its North side and void on its South, border pieces left and right; CornerIn has floor North and West; CornerOut has border pieces North and East, the floor diagonally North-East (decision 95)'},
            {'type': 'user', 'ref': 'docs/decisions.md', 'note': 'decision 97: turbos on the platform are a strip across the whole area, not a one-cell neck'},
            {'type': 'user', 'ref': 'docs/decisions.md', 'note': 'decision 95: the circuit border pieces (not StadiumPlatformWallBorder), on both sides of the platform, not where another piece joins'},
        ],
    },
]


# ------------------------------------------------------------------------------ output

def dump_catalog(catalog):
    """Readable, stable JSON: one line per cell, connector and source."""
    lines = ['{']
    lines.append(f'  "formatVersion": {catalog["formatVersion"]},')
    lines.append(f'  "environment": {json.dumps(catalog["environment"])},')
    lines.append(f'  "grid": {compact(catalog["grid"])},')
    lines.append(f'  "connectorTypes": [{", ".join(json.dumps(t) for t in catalog["connectorTypes"])}],')
    lines.append(f'  "connectorPairs": [{", ".join(compact(p) for p in catalog["connectorPairs"])}],')
    lines.append('  "blocks": [')
    for i, b in enumerate(catalog['blocks']):
        lines.append('    {')
        fields = list(b.items())
        for j, (k, v) in enumerate(fields):
            end = ',' if j < len(fields) - 1 else ''
            if isinstance(v, list) and v and isinstance(v[0], dict):
                lines.append(f'      "{k}": [')
                for n, item in enumerate(v):
                    lines.append(f'        {compact(item)}{"," if n < len(v) - 1 else ""}')
                lines.append(f'      ]{end}')
            else:
                lines.append(f'      "{k}": {compact(v)}{end}')
        lines.append('    }' + (',' if i < len(catalog['blocks']) - 1 else ''))
    lines.append('  ],')
    lines.append('  "areas": [')
    for i, a in enumerate(catalog['areas']):
        lines.append('    {')
        fields = list(a.items())
        for j, (k, v) in enumerate(fields):
            end = ',' if j < len(fields) - 1 else ''
            if k == 'sources':
                lines.append(f'      "{k}": [')
                for n, item in enumerate(v):
                    lines.append(f'        {compact(item)}{"," if n < len(v) - 1 else ""}')
                lines.append(f'      ]{end}')
            else:
                lines.append(f'      "{k}": {compact(v)}{end}')
        lines.append('    }' + (',' if i < len(catalog['areas']) - 1 else ''))
    lines.append('  ]')
    lines.append('}')
    return '\n'.join(lines) + '\n'


def compact(v):
    return json.dumps(v, ensure_ascii=False, separators=(', ', ': '))


if __name__ == '__main__':
    main()
