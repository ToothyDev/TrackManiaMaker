#!/usr/bin/env python3
"""Makes the app's lettering (src/TrackManiaMaker.Gui/Assets/Fonts/GilliusMenu-*.ttf) from Gillius ADF No2.

TMNF sets its menus in a Gill Sans that is stretched sideways, a little heavier and tighter than Gillius. The numbers below
come from fitting Gillius to the lettering in 1280x720 frames of the game (decision 201); its word spaces are narrow, too. Baked into the font they hold
everywhere, and extra weight is something the app could not add by itself. Capitals are centred in their line.

Gillius ADF No2 is by Arkandis Digital Foundry (GPL 2 or later with font exception); get the .otf files from CTAN, "gillius".
Needs fonttools and skia-pathops.

    python3 scripts/gui-fonts.py <folder with GilliusADFNo2-*.otf> src/TrackManiaMaker.Gui/Assets/Fonts
"""
import sys

import pathops
from fontTools import subset
from fontTools.fontBuilder import FontBuilder
from fontTools.pens.cu2quPen import Cu2QuPen
from fontTools.pens.transformPen import TransformPen
from fontTools.pens.ttGlyphPen import TTGlyphPen
from fontTools.ttLib import TTFont, newTable

FAMILY = "Gillius Menu"
# cut -> stretch, extra stroke on each side, extra space between letters (thousandths of the size)
CUTS = {
    "Regular": (1.10, 4, -10),
    "Italic": (1.13, 6, -8),
    "Bold": (1.42, 14, -33),
    "BoldItalic": (1.53, 14, -27),
}
CAPITALS, BELOW = 692, 250


def make(source, cut, target):
    stretch, extra, spacing = CUTS[cut]
    font = TTFont(f"{source}/GilliusADFNo2-{cut}.otf")
    options = subset.Options(layout_features=[], legacy_kern=True, notdef_outline=True, name_IDs=["*"])
    subsetter = subset.Subsetter(options)
    subsetter.populate(unicodes=[*range(0x20, 0x180), *range(0x2010, 0x2040), 0x20AC, 0x2122])
    subsetter.subset(font)

    glyphs, metrics, names = {}, {}, font.getGlyphSet()
    for name in font.getGlyphOrder():
        path = pathops.Path()
        names[name].draw(TransformPen(path.getPen(glyphSet=names), (stretch, 0, 0, 1, 0, 0)))
        path.simplify()
        outline = pathops.Path(path)
        outline.stroke(2 * extra, pathops.LineCap.BUTT_CAP, pathops.LineJoin.MITER_JOIN, 4)
        result = pathops.op(path, outline, pathops.PathOp.UNION)
        result.convertConicsToQuads()
        pen = TTGlyphPen(None)
        result.draw(Cu2QuPen(pen, 0.5, reverse_direction=False))
        glyphs[name] = pen.glyph()
        metrics[name] = round(font["hmtx"][name][0] * stretch + spacing)

    metrics["space"] = round(metrics["space"] * 0.8)

    builder = FontBuilder(1000, isTTF=True)
    builder.setupGlyphOrder(font.getGlyphOrder())
    builder.setupCharacterMap(font.getBestCmap())
    builder.setupGlyf(glyphs)
    builder.setupHorizontalMetrics({n: (w, getattr(glyphs[n], "xMin", 0)) for n, w in metrics.items()})
    up = CAPITALS + BELOW
    builder.setupHorizontalHeader(ascent=up, descent=-BELOW)
    old = font["name"]
    builder.setupNameTable(dict(
        familyName=FAMILY, styleName=cut.replace("BoldItalic", "Bold Italic"), psName=f"GilliusMenu-{cut}",
        uniqueFontIdentifier=f"GilliusMenu-{cut}", fullName=f"{FAMILY} {cut}", version="Version 1.0",
        copyright=f"{old.getDebugName(0)} Stretched and emboldened for TrackManiaMaker from Gillius ADF No2.",
        licenseDescription=old.getDebugName(13), licenseInfoURL=old.getDebugName(14)))
    bold, italic = "Bold" in cut, "Italic" in cut
    builder.setupOS2(sTypoAscender=up, sTypoDescender=-BELOW, sTypoLineGap=0, usWinAscent=up, usWinDescent=BELOW,
                     sCapHeight=CAPITALS, sxHeight=451, usWeightClass=700 if bold else 400,
                     fsSelection=(0x20 if bold else 0) | (1 if italic else 0) or 0x40)
    builder.setupPost(italicAngle=font["post"].italicAngle if italic else 0)
    result = builder.font
    result["head"].macStyle = (1 if bold else 0) | (2 if italic else 0)
    result["head"].created = result["head"].modified = 0  # the same file every time
    result.recalcTimestamp = False
    if "kern" in font:
        result["kern"] = newTable("kern")
        result["kern"].version, result["kern"].kernTables = 0, font["kern"].kernTables
        for table in result["kern"].kernTables:
            table.kernTable = {pair: round(by * stretch) for pair, by in table.kernTable.items()}
    result.save(f"{target}/GilliusMenu-{cut}.ttf")


if __name__ == "__main__":
    for name in CUTS:
        make(sys.argv[1], name, sys.argv[2])
