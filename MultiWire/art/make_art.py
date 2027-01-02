"""Draws the mod's graphics to anim/assets. Run: python make_art.py [preview.png]"""
import sys
from concurrent.futures import ThreadPoolExecutor
from kanim import *

# Red, blue, green, yellow: the same as ModStrings.ChannelColors. Then the darker side of each.
LANES = ('#ff6961', '#64aaff', '#6ee178', '#ffd750')
LANES_D = ('#b03a38', '#3468b0', '#358c42', '#b08a20')
CLOSED, CLOSED_D, CREAM = '#8d9698', '#5e676a', '#f4ecd6'
RUBBER, RUBBER_L, COPPER, COPPER_D, COPPER_L = '#3a3f4a', '#566070', '#c9794a', '#8f4f2c', '#eeb08a'
BOLT = [(8, -36), (-22, 6), (-3, 6), (-9, 36), (22, -8), (3, -8)]


def cable(p, sides):
    """A black rubber tray with four wires, held by copper straps. Thinner than a Multi-Pipe."""
    ends = {'L': (-101, 0), 'R': (101, 0), 'U': (0, -101), 'D': (0, 101)}
    straight = set(sides) in ({'L', 'R'}, {'U', 'D'})
    offsets, half, hub = (-16.5, -5.5, 5.5, 16.5), 27, 38
    for s in sides:
        x, y = ends[s]; flat = y == 0; sign = (x + y) // 101
        if p.b:
            start = 0 if straight else (hub - 4) * sign
            for o in (-half, -9, 9, half):
                p.path(f'M{start} {o} L{x} {o}' if flat else f'M{o} {start} L{o} {y}', 'none', INK, 7 if abs(o) > 20 else 3)
            continue
        # Butt ends at the cell border, so two cells meet without a bulge.
        for colour, w in ((INK, 2 * half + 12), (RUBBER_L, 2 * half), (RUBBER, 2 * half - 6)):
            p.o.append(f'<path d="M0 0 L{x} {y}" fill="none" stroke="{colour}" stroke-width="{w}"/>')
        for o, main, dark in zip(offsets, LANES, LANES_D):
            for shift, colour, w in ((0, dark, 8.5), (-1.3, main, 5)):
                a = o + shift
                d = f'M0 {a} L{x} {a}' if flat else f'M{a} 0 L{a} {y}'
                p.o.append(f'<path d="{d}" fill="none" stroke="{colour}" stroke-width="{w}"/>')
    c = half + 7
    for s in sides:
        # A narrow strap on every arm, with a screw on each side.
        x, y = ends[s]; a, b = x * .66, y * .66
        if y == 0:
            p.rect(a - 6, -c, 12, 2 * c, COPPER, INK, 5, 4); p.tone(f'M{a - 3.5} 6 L{a + 3.5} 6 L{a + 3.5} {c - 3} L{a - 3.5} {c - 3} Z', COPPER_D, .8)
        else:
            p.rect(-c, b - 6, 2 * c, 12, COPPER, INK, 5, 4); p.tone(f'M6 {b - 3.5} L{c - 3} {b - 3.5} L{c - 3} {b + 3.5} L6 {b + 3.5} Z', COPPER_D, .8)
    if straight: return
    # The junction hides where the wires cross.
    h = hub
    p.poly([(-h, -h + 14), (-h + 14, -h), (h - 14, -h), (h, -h + 14), (h, h - 14), (h - 14, h), (-h + 14, h), (-h, h - 14)], COPPER, INK, 7)
    p.tone(f'M{4 - h} 12 L{h - 4} 12 L{h - 4} {h - 16} L{h - 16} {h - 4} L{16 - h} {h - 4} L{4 - h} {h - 16} Z', COPPER_D, .7)
    p.scratch(f'M{20 - h} {7 - h} L8 {7 - h}', COPPER_L, 4)
    p.circle(0, 0, 27, DARK, INK, 5)
    for (x, y), main in zip(((-9.5, -9.5), (9.5, -9.5), (-9.5, 9.5), (9.5, 9.5)), LANES): p.circle(x, y, 7, main, INK, 3)


def port(p, channel):
    """A socket with a bolt. The ring has the colour of the channel; a closed port is grey with a bar across."""
    closed = channel < 0
    main, dark = (CLOSED, CLOSED_D) if closed else (LANES[channel], LANES_D[channel])
    for x in (-1, 1): p.rect(62 * x - 12, -20, 24, 40, COPPER, INK, 6, 5)
    p.circle(0, 0, 64, main, INK, 8)
    p.tone('M-55 24 A60 60 0 0 0 55 24 Z', dark, .75)
    p.scratch('M-38 -43 A57 57 0 0 1 10 -56 M22 -53 A57 57 0 0 1 30 -49', '#ffffff', 5)
    p.circle(0, 0, 45, DARK, INK, 6)
    if not p.b: p.circle(0, 0, 38, 'none', dark, 4)
    p.poly([(x * .92, y * .92) for x, y in BOLT], CLOSED if closed else CREAM, INK, 5)
    if closed: p.poly([(-41, 27), (27, -41), (41, -27), (-27, 41)], '#c8553d', INK, 5)


def plug(p, channel):
    """Square, with two prongs up into the machine, so it is not mistaken for the round port."""
    closed = channel < 0
    main, dark = (CLOSED, CLOSED_D) if closed else (LANES[channel], LANES_D[channel])
    for x in (-24, 24): p.rect(x - 8, -84, 16, 34, COPPER_L, INK, 6, 4)
    p.poly([(-58, -42), (-44, -56), (44, -56), (58, -42), (58, 34), (34, 62), (-34, 62), (-58, 34)], main, INK, 8)
    p.tone('M-54 22 L54 22 L54 33 L32 58 L-32 58 L-54 33 Z', dark, .75)
    p.scratch('M-40 -48 L14 -48 M26 -48 L36 -48', '#ffffff', 5)
    p.circle(0, 0, 38, DARK, INK, 6)
    p.poly([(x * .8, y * .8) for x, y in BOLT], CLOSED if closed else CREAM, INK, 5)
    if closed: p.poly([(-37, 24), (24, -37), (37, -24), (-24, 37)], '#c8553d', INK, 5)


def build_all():
    sides = [''.join(s for i, s in enumerate('LRUD') if n >> i & 1) for n in range(16)]
    k = Kanim('multiwire_cable')
    k.symbol('body', 202, 202, *(art(cable, s)() for s in sides))
    k.symbol('place', 202, 202, *(art(cable, s)(True) for s in sides))
    k.symbol('ui', 250, 250, group(art(cable, 'LRU')(), 0, 20, 1.2))
    for i, s in enumerate(sides):
        k.anim(s or 'None', [('body', i, 0, -100)]); k.anim((s or 'None') + '_place', [('place', i, 0, -100)])
    k.anim('place', [('place', 0, 0, -100)]); k.anim('off', [('body', 0, 0, -100)]); k.anim('ui', [('ui', 0, 0, -100)])
    return [k, joint('multiwire_port', port), joint('multiwire_plug', plug)]


def joint(name, draw):
    """Port or plug, in every colour."""
    q = Kanim(name)
    q.symbol('body', 190, 190, *(art(draw, c)() for c in range(-1, 4)))
    # For the buttons: the game only takes the first frame of a symbol.
    for c in range(-1, 4): q.symbol('iconoff' if c < 0 else f'icon{c}', 190, 190, art(draw, c)())
    q.symbol('place', 190, 190, art(draw, 0)(True))
    q.symbol('ui', 250, 250, group(art(draw, 0)(), 0, 0, 1.4))
    q.anim('off', [('body', 0, 0, -100)])
    for c in range(4): q.anim(f'channel{c}', [('body', c + 1, 0, -100)])
    q.anim('place', [('place', 0, 0, -100)]); q.anim('ui', [('ui', 0, 0, -100)])
    return q


def preview(made, target):
    """A scene composed from the kanim data itself, so it also tests the positions."""
    kan = {k.name: k for k in made}
    out = ['<rect width="2400" height="1000" fill="#6d8078"/>']
    def show(name, anim, column, row):
        k = kan['multiwire_' + name]
        for s, i, px, py in reversed(k.anims[anim][0]):
            out.append(group(k.symbols[s][i][2], 100 + column * 200 + px, 200 + row * 200 + py))
    cells = {(c, 2) for c in range(8)} | {(2, 1), (2, 0), (5, 3), (5, 4), (6, 4), (5, 1)}
    for c, r in cells:
        show('cable', ''.join(s for s, d in (('L', (c - 1, r)), ('R', (c + 1, r)), ('U', (c, r - 1)), ('D', (c, r + 1))) if d in cells) or 'None', c, r)
    for (c, r), a in {(0, 2): 'channel0', (7, 2): 'channel0', (2, 0): 'channel1', (6, 4): 'channel1', (5, 1): 'channel2', (4, 2): 'off'}.items(): show('port', a, c, r)
    show('plug', 'channel3', 3, 2); show('plug', 'ui', 10.5, 0); show('plug', 'place', 10.5, 4)
    show('cable', 'ui', 9, 1); show('port', 'ui', 10.5, 1); show('cable', 'LRU_place', 9, 3); show('port', 'place', 10.5, 3)
    render(f'<svg xmlns="http://www.w3.org/2000/svg" width="1200" height="500" viewBox="0 0 2400 1000">{"".join(out)}</svg>', 1200, 500, target)


if __name__ == '__main__':
    made = build_all()
    with ThreadPoolExecutor(2) as pool: list(pool.map(Kanim.write, made))
    for k in made: print(k.name, *k.size)
    if len(sys.argv) > 1: preview(made, sys.argv[1])
