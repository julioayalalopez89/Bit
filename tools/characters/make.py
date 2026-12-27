# Writes game/Assets/_Project/Resources/Characters/*.txt for the animals in land.py and sea.py.
# Run from the repo root: python tools/characters/make.py
# Dog, Robot and Ghost were drawn separately and are not touched.
# Files changed in Unity with Bit > Drawing Editor have the line in EDITED and are not touched either.
from multiprocessing import Pool
import os
import land, sea
from ras import sizes, bits
OUT = 'game/Assets/_Project/Resources/Characters/'
EDITED = "; edited by hand"
HEAD = """; One character = one bit. Drawings go from fewer bits to more. "== Name" starts a drawing.
; # body  d dark body  b bright body  h head  + dark head or ear  n nose (bright)  o eye (dark, lights up when closed)
; j jaw (opens to call)  t tail or tentacle (swings)  1 2 3 4 legs, back to front  5 6 7 8 the same legs, dark
; moves: walk, swim (fish) or drift (tentacles hang and sway)
"""
ALL = {**land.A, **sea.A}

def make(name):
    if os.path.exists(OUT + name + '.txt') and EDITED in open(OUT + name + '.txt').read():
        return name, 'edited by hand, not touched'
    d = ALL[name]
    out = HEAD + 'color ' + d.color + '\nmoves ' + d.moves + '\n'
    counts = []
    for r in sizes(d):
        counts.append(bits(r))
        out += '== %d bits\n' % bits(r) + '\n'.join(row or '.' for row in r) + '\n'
    open(OUT + name + '.txt', 'w', newline='\n').write(out)
    return name, counts

if __name__ == '__main__':
    with Pool(4) as pool:
        for name, counts in pool.imap(make, ALL):
            print(name, counts)
