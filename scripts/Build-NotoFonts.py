"""Cuts the three desktop fonts from the variable Noto Sans that the phone apps ship.

    pip install fonttools
    python scripts/Build-NotoFonts.py <NotoSans.ttf, variable, version 2.015> src/Esti.UI.Carbon/Fonts

Windows and the PDF writer need one file per weight. Latin, Greek, punctuation and currency are kept, which makes the
apps and the PDFs that embed the fonts smaller. Windows supplies the other scripts from its own fonts.
"""
import os
import sys

from fontTools import subset
from fontTools.ttLib import TTFont
from fontTools.varLib import instancer

KEEP = [(0x20, 0x24F), (0x2B0, 0x3FF), (0x1E00, 0x1EFF), (0x2000, 0x20CF), (0x2100, 0x22FF), (0x25A0, 0x25FF), (0xFB00, 0xFB06)]
CUTS = (('Regular', 'Noto Sans', 400, 100), ('SemiBold', 'Noto Sans SemiBold', 600, 100), ('Condensed', 'Noto Sans Condensed', 400, 75))

source, target = sys.argv[1:]
for cut, family, weight, width in CUTS:
    font = instancer.instantiateVariableFont(TTFont(source), {'wght': weight, 'wdth': width}, inplace=True)
    options = subset.Options(layout_features=['*'], name_IDs=['*'], notdef_outline=True, hinting=False)
    cutter = subset.Subsetter(options)
    cutter.populate(unicodes=[code for first, last in KEEP for code in range(first, last + 1)])
    cutter.subset(font)
    names = font['name']
    file = 'NotoSans-' + cut
    texts = {1: family, 2: 'Regular', 3: '2.015;GOOG;' + file, 4: family + (' Regular' if cut == 'Regular' else ''), 6: file}
    if cut != 'Regular':
        texts.update({16: 'Noto Sans', 17: cut})
    for number, text in texts.items():
        names.setName(text, number, 3, 1, 0x409)
    names.removeNames(nameID=25)
    font['OS/2'].usWeightClass, font['OS/2'].usWidthClass = weight, 5 if width == 100 else 3
    if 'STAT' in font:
        del font['STAT']
    path = os.path.join(target, file + '.ttf')
    font.save(path)
    print(file, os.path.getsize(path))
