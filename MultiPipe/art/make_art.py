"""Draws the mod's graphics to anim/assets. Run: python make_art.py [preview.png]"""
import sys
from concurrent.futures import ThreadPoolExecutor
from kanim import *

# Red, blue, green, yellow: the same as ModStrings.ChannelColors. Then the darker side of each.
LANES = ('#ff6961', '#64aaff', '#6ee178', '#ffd750')
LANES_D = ('#b03a38', '#3468b0', '#358c42', '#b08a20')
CLOSED, CLOSED_D, CREAM = '#8d9698', '#5e676a', '#f4ecd6'
# Shell, shade, clamp, clamp shade and clamp light of the three sizes, and how wide they are.
SIZES = (('pipe', 1.0, (BRASS, BRASS_D, '#e2c08a')), ('large', 1.22, ('#c9d2d6', '#8b989e', '#ffffff')), ('huge', 1.48, ('#8a6bb0', '#5b4280', '#c4a8e6')))


def pipe(p, sides, k=1.0, trim=SIZES[0][2], gas=False):
    """Gas pipes have a pale shell and round junctions; liquid pipes are dark and square."""
    metal, metal_d, metal_l = trim
    shell = '#c3cdca' if gas else SHADE
    ends = {'L': (-101, 0), 'R': (101, 0), 'U': (0, -101), 'D': (0, 101)}
    straight = set(sides) in ({'L', 'R'}, {'U', 'D'})
    offsets = [o * k for o in (-22.5, -7.5, 7.5, 22.5)]
    half, hub = 33 * k, 46 * (1 + (k - 1) * .75)
    for s in sides:
        x, y = ends[s]; flat = y == 0; sign = (x + y) // 101
        if p.b:
            start = 0 if straight else (hub - 8) * sign
            for o in (-34 * k, -15 * k, 0, 15 * k, 34 * k):
                w = 7 if abs(o) > 30 else 3
                p.path(f'M{start} {o} L{x} {o}' if flat else f'M{o} {start} L{o} {y}', 'none', INK, w)
            continue
        # Butt ends at the cell border, so two cells meet without a bulge.
        for colour, w in ((INK, 2 * half + 12), (shell, 2 * half), (DARK, 61 * k - (4 if gas else 0))):
            p.o.append(f'<path d="M0 0 L{x} {y}" fill="none" stroke="{colour}" stroke-width="{w}"/>')
        for o, main, dark in zip(offsets, LANES, LANES_D):
            for shift, colour, w in ((0, dark, 11 * k), (-2 * k, main, 6 * k)):
                a = o + shift
                d = f'M0 {a} L{x} {a}' if flat else f'M{a} 0 L{a} {y}'
                p.o.append(f'<path d="{d}" fill="none" stroke="{colour}" stroke-width="{w}"/>')
    c = half + 10
    for s in sides:
        # A metal clamp on every arm.
        x, y = ends[s]; a, b = x * .72, y * .72
        if y == 0:
            p.rect(a - 8, -c, 16, 2 * c, metal, INK, 6, 4); p.tone(f'M{a - 5} {c * .3} L{a + 5} {c * .3} L{a + 5} {c - 4} L{a - 5} {c - 4} Z', metal_d, .8)
        else:
            p.rect(-c, b - 8, 2 * c, 16, metal, INK, 6, 4); p.tone(f'M{c * .3} {b - 5} L{c - 4} {b - 5} L{c - 4} {b + 5} L{c * .3} {b + 5} Z', metal_d, .8)
    if straight: return
    # The junction hides where the lanes cross, and shows them as four lamps.
    h, r = hub, hub * .67
    if gas:
        h *= 1.12
        p.circle(0, 0, h, metal, INK, 7)
        p.tone(f'M{-h * .85} {h * .35} A{h * .92} {h * .92} 0 0 0 {h * .85} {h * .35} Z', metal_d, .7)
        p.scratch(f'M{-h * .6} {-h * .64} A{h * .88} {h * .88} 0 0 1 {h * .1} {-h * .87}', metal_l, 4)
        p.circle(0, 0, r * 1.18, DARK, INK, 5)
    else:
        p.rect(-h, -h, 2 * h, 2 * h, metal, INK, 7, 14)
        p.tone(f'M{4 - h} {h * .3} L{h - 4} {h * .3} L{h - 4} {h - 12} Q{h - 4} {h - 4} {h - 12} {h - 4} L{12 - h} {h - 4} Q{4 - h} {h - 4} {4 - h} {h - 12} Z', metal_d, .7)
        p.scratch(f'M{14 - h} {8 - h} L{h * .26} {8 - h}', metal_l, 4)
        p.rect(-r, -r, 2 * r, 2 * r, DARK, INK, 5, 9)
    q, w = h * (.28 if gas else .305), h * .2
    for (x, y), main, dark in zip(((-q, -q), (q, -q), (-q, q), (q, q)), LANES, LANES_D):
        p.circle(x, y, w, main, INK, 4); p.tone(f'M{x - w * .7} {y + 2} A{w * .75} {w * .75} 0 0 0 {x + w * .7} {y + 2} Z', dark, .7)


def port(p, inward, channel, gas=False):
    """Drawn around its middle. The frame has the colour of the channel; closed ports are grey with a bar across.
    Channel 4 is sorting, with all four colours."""
    closed, sort = channel < 0, channel == 4
    main, dark = (CLOSED, CLOSED_D) if closed or sort else (LANES[channel], LANES_D[channel])
    if gas:
        p.circle(0, 0, 85, main, INK, 8)
        if sort:
            for (x, y, sweep), colour in zip(((-81, -81, 1), (81, -81, 0), (-81, 81, 0), (81, 81, 1)), LANES):
                p.tone(f'M0 0 L{x} 0 A81 81 0 0 {sweep} 0 {y} Z', colour, 1)
        if not sort: p.tone('M-74 32 A81 81 0 0 0 74 32 Z', dark, .75)
        p.scratch('M-52 -56 A76 76 0 0 1 14 -75 M28 -71 A76 76 0 0 1 38 -66', '#ffffff', 5)
        p.circle(0, 0, 63, '#c3cdca', INK, 6)
        p.tone('M-53 26 A59 59 0 0 0 53 26 Z', '#94a19f', .9)
    else:
        p.poly([(-84, -66), (-66, -84), (66, -84), (84, -66), (84, 66), (66, 84), (-66, 84), (-84, 66)], main, INK, 8)
        if sort:
            for (x, y), colour in zip(((-1, -1), (1, -1), (-1, 1), (1, 1)), LANES):
                p.tone(f'M0 0 L{80 * x} 0 L{80 * x} {64 * y} L{64 * x} {80 * y} L0 {80 * y} Z', colour, 1)
        else: p.tone('M-80 34 L80 34 L80 64 L64 80 L-64 80 L-80 64 Z', dark, .75)
        p.scratch('M-60 -76 L20 -76 M34 -76 L46 -76', '#ffffff', 5)
        p.rect(-59, -59, 118, 118, BODY, INK, 6, 12)
        p.tone('M-55 26 L55 26 L55 46 Q55 55 46 55 L-46 55 Q-55 55 -55 46 Z', SHADE, .9)
    p.circle(0, 0, 47, DARK, INK, 6)
    if not p.b: p.circle(0, 0, 40, 'none', dark, 5)
    # Input: down into the pipe. Output: up and out of it.
    d = [(-11, -30), (11, -30), (11, -2), (29, -2), (0, 31), (-29, -2), (-11, -2)]
    # Connector: both ways, since it follows the building.
    if inward is None: d = [(0, -34), (25, -8), (10, -8), (10, 8), (25, 8), (0, 34), (-25, 8), (-10, 8), (-10, -8), (-25, -8)]
    elif not inward: d = [(x, -y) for x, y in d]
    p.poly(d, CLOSED if closed else CREAM, INK, 5)
    if closed: p.poly([(-41, 27), (27, -41), (41, -27), (-27, 41)], '#c8553d', INK, 5)
    if not gas:
        for x, y in ((-49, -49), (49, -49), (-49, 49), (49, 49)): p.rivet(x, y)


def build_all():
    made = []
    sides = [''.join(s for i, s in enumerate('LRUD') if n >> i & 1) for n in range(16)]
    for gas in (False, True):
        prefix = 'multipipe_gas_' if gas else 'multipipe_'
        for name, width, trim in SIZES:
            k = Kanim(prefix + name)
            k.symbol('pipe', 202, 202, *(art(pipe, s, width, trim, gas)() for s in sides))
            k.symbol('pipe_place', 202, 202, *(art(pipe, s, width, trim, gas)(True) for s in sides))
            k.symbol('ui', 250, 250, group(art(pipe, 'LRU', width, trim, gas)(), 0, 20, 1.15))
            for i, s in enumerate(sides):
                k.anim(s or 'None', [('pipe', i, 0, -100)]); k.anim((s or 'None') + '_place', [('pipe_place', i, 0, -100)])
            k.anim('place', [('pipe_place', 0, 0, -100)]); k.anim('off', [('pipe', 0, 0, -100)]); k.anim('ui', [('ui', 0, 0, -100)])
            made.append(k)
        for name, inward in (('input', True), ('output', False), ('connector', None)):
            k = Kanim(prefix + name)
            k.symbol('body', 190, 190, *(art(port, inward, c, gas)() for c in range(-1, 5)))
            k.symbol('place', 190, 190, art(port, inward, 0, gas)(True))
            k.symbol('ui', 250, 250, group(art(port, inward, {True: 0, False: 1, None: 2}[inward], gas)(), 0, 0, 1.3))
            k.anim('off', [('body', 0, 0, -100)])
            for c in range(4): k.anim(f'channel{c}', [('body', c + 1, 0, -100)])
            k.anim('sort', [('body', 5, 0, -100)])
            k.anim('place', [('place', 0, 0, -100)]); k.anim('ui', [('ui', 0, 0, -100)]); made.append(k)
    return made


def preview(made, target):
    """A scene composed from the kanim data itself, so it also tests the positions."""
    kan = {k.name.split('_', 1)[1]: k for k in made}
    out = ['<rect width="3200" height="1800" fill="#6d8078"/>']
    def show(name, anim, column, row):
        k = kan[name]
        for s, i, px, py in reversed(k.anims[anim][0]):
            out.append(group(k.symbols[s][i][2], 100 + column * 200 + px, 200 + row * 200 + py))
    def net(prefix, top):
        # All three sizes joined, with a branch on each.
        cells = {(c, top + 1): ('pipe', 'large', 'huge')[c // 4] for c in range(12)}
        for c, size in ((2, 'pipe'), (6, 'large'), (10, 'huge')): cells[c, top] = cells[c, top + 2] = size
        for (c, r), size in cells.items():
            name = ''.join(s for s, d in (('L', (c - 1, r)), ('R', (c + 1, r)), ('U', (c, r - 1)), ('D', (c, r + 1))) if d in cells)
            show(prefix + size, name or 'None', c, r)
        for c, (n, a) in enumerate((('input', 'channel0'), ('input', 'channel1'), ('output', 'channel2'), ('output', 'channel3'), ('connector', 'channel2'), ('connector', 'sort'))):
            show(prefix + n, a, c + 3 + (c > 2) * 1, top + 2.2)
        for i, n in enumerate(('pipe', 'large', 'huge')): show(prefix + n, 'ui', 13, top + i * 1.1); show(prefix + n, 'LRD_place', 14.6, top + i * 1.1)
    net('', 0); net('gas_', 4)
    show('input', 'ui', 0, 8); show('output', 'ui', 1.5, 8); show('gas_input', 'ui', 3, 8); show('gas_output', 'ui', 4.5, 8)
    # Gas and liquid crossing in the same cell.
    for c in (7, 8, 9): show('gas_large', 'LR', c, 8)
    show('large', 'UD', 8, 8); show('gas_input', 'place', 11, 8); show('input', 'place', 12, 8)
    render(f'<svg xmlns="http://www.w3.org/2000/svg" width="1600" height="900" viewBox="0 0 3200 1800">{"".join(out)}</svg>', 1600, 900, target)


if __name__ == '__main__':
    made = build_all()
    with ThreadPoolExecutor(5) as pool: list(pool.map(Kanim.write, made))
    for k in made: print(k.name, *k.size)
    if len(sys.argv) > 1: preview(made, sys.argv[1])
