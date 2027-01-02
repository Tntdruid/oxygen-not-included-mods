"""Draws the mod's graphics and writes them in the game's animation format (kanim) to anim/assets.

Everything is SVG, rendered by headless Edge. One cell is 200 x 200 units; x = 0 is the middle of the building, y = 0 the
floor, and up is negative. Run: python make_art.py [preview.png]
"""
import math, os, struct, subprocess, sys, tempfile
from concurrent.futures import ThreadPoolExecutor

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, '..', 'anim', 'assets')
EDGE = r'C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe'

INK, BODY, SHADE, LIGHT, DARK = '#1d1b20', '#74868c', '#566469', '#9db0b3', '#2c3338'
BRASS, BRASS_D, CYAN, CYAN_D, GLASS = '#b88f52', '#8a6737', '#7be6f2', '#2f9fb5', '#1f3a42'
GREEN, GREEN_D, ORANGE, ORANGE_D, LAMP_OFF = '#8fe07a', '#3f8a3c', '#ffb057', '#b8662a', '#4a5054'


# Body, shade, light and trim of the drives.
STEEL = (BODY, SHADE, LIGHT, BRASS)
LARGE = ('#5f7d95', '#455d72', '#8fb0c6', '#c9d2d6')
HUGE = ('#5b5165', '#42394b', '#8a7d97', '#e0b04c')
FROST = ('#b9d3de', '#8fb0c0', '#e6f5fa', '#e8f7fb')
WATER, WATER_D, FUME, FUME_D = '#4ba3e0', '#2c6da8', '#b9d977', '#7d9c45'


class Pen:
    """Draws in colour, or as the white drawing the game shows for blueprints."""
    def __init__(self, blueprint=False): self.b, self.o = blueprint, []
    def _style(self, fill, stroke, width):
        if self.b:
            fill = 'none' if fill == 'none' else 'rgba(255,255,255,.10)'
            stroke = '#ffffff' if stroke != 'none' else 'none'
            width = width * .7
        return f'fill="{fill}" stroke="{stroke}" stroke-width="{width}" stroke-linejoin="round" stroke-linecap="round"'
    def path(self, d, fill='none', stroke=INK, w=7): self.o.append(f'<path d="{d}" {self._style(fill, stroke, w)}/>')
    def poly(self, pts, fill, stroke=INK, w=7): self.path('M' + ' L'.join(f'{x} {y}' for x, y in pts) + ' Z', fill, stroke, w)
    def rect(self, x, y, wd, h, fill, stroke=INK, w=7, r=6):
        self.o.append(f'<rect x="{x}" y="{y}" width="{wd}" height="{h}" rx="{r}" {self._style(fill, stroke, w)}/>')
    def circle(self, x, y, r, fill, stroke=INK, w=7):
        self.o.append(f'<circle cx="{x}" cy="{y}" r="{r}" {self._style(fill, stroke, w)}/>')
    def tone(self, d, colour, opacity=1.0):
        """Shading: left out of blueprints."""
        if not self.b: self.o.append(f'<path d="{d}" fill="{colour}" opacity="{opacity}"/>')
    def scratch(self, d, colour=SHADE, w=3):
        if not self.b: self.o.append(f'<path d="{d}" fill="none" stroke="{colour}" stroke-width="{w}" stroke-linecap="round"/>')
    def rivet(self, x, y):
        if not self.b: self.circle(x, y, 5, LIGHT, INK, 3)
    def svg(self): return ''.join(self.o)


def art(draw, *args):
    def make(blueprint=False):
        pen = Pen(blueprint); draw(pen, *args); return pen.svg()
    return make


# --- controller, 2 x 2 ---
def controller(p, on):
    p.rect(-176, -34, 58, 32, DARK); p.rect(118, -34, 58, 32, DARK)
    if not p.b: p.path('M-60 -372 C-62 -404 -20 -404 -22 -372', 'none', INK, 20)
    p.path('M-60 -372 C-62 -404 -20 -404 -22 -372', 'none', BRASS, 8)
    p.poly([(-186, -330), (-158, -374), (160, -378), (187, -332), (184, -24), (-184, -20)], BODY)
    p.tone('M-180 -326 L-155 -368 L157 -372 L180 -330 L140 -322 L-140 -320 Z', LIGHT, .9)
    p.tone('M-181 -90 L181 -94 L181 -28 L-181 -24 Z', SHADE, .8)
    p.tone('M146 -326 L181 -330 L181 -28 L150 -27 Z', SHADE, .7)
    p.path('M-184 -330 L-140 -320 L142 -322 L186 -332', 'none', INK, 5)
    p.poly([(-150, -300), (92, -303), (94, -64), (-152, -60)], SHADE)
    p.circle(-29, -182, 101, BRASS); p.tone('M-118 -150 A95 95 0 0 0 60 -150 A110 110 0 0 1 -118 -150', BRASS_D, .9)
    for a in range(0, 360, 45): p.rivet(-29 + 87 * math.cos(math.radians(a + 22)), -182 + 87 * math.sin(math.radians(a + 22)))
    p.circle(-29, -182, 71, DARK)
    p.rect(110, -300, 58, 236, DARK)
    p.rivet(-168, -48); p.rivet(168, -48); p.rivet(-168, -306)
    for x in (-128, -84, -40, 4, 48): p.path(f'M{x} -44 L{x + 26} -44', 'none', INK, 7)
    p.scratch('M-172 -250 L-168 -210 M-170 -190 L-172 -172'); p.scratch('M-120 -352 L-40 -354 M-20 -350 L10 -351', '#c4d3d3')
    for i, y in enumerate((-354,)): p.circle(118, y, 9, (GREEN if on else LAMP_OFF), INK, 5)

def core(p, glow):
    """The cube in the window: dark, or lit in three strengths."""
    x, y, r = 0, 0, 60
    p.circle(x, y, r, GLASS if glow == 0 else ['', '#1d5866', '#23707f', '#2a8798'][glow], INK, 6)
    top, left, right = [('#3a474c', '#2f3a3f', '#273136'), ('#8feaf3', '#48bfd0', '#2f9fb5'), ('#a9f3f8', '#5bcfdd', '#3aafc3'), ('#cbfbfc', '#74dfe9', '#48c1d2')][glow]
    p.poly([(0, -40), (35, -21), (0, -2), (-35, -21)], top, INK, 5)
    p.poly([(-35, -21), (0, -2), (0, 39), (-35, 19)], left, INK, 5)
    p.poly([(35, -21), (0, -2), (0, 39), (35, 19)], right, INK, 5)
    p.tone('M-44 -30 A54 54 0 0 1 -10 -53 A66 66 0 0 0 -44 -30', '#ffffff', .55)

def gauge(p, level):
    """Fill meter of the controller: ten lamps."""
    for i in range(10):
        lit = i < level
        colour = (CYAN if i < 7 else ORANGE) if lit else '#3b454a'
        p.rect(-19, 92 - i * 21, 38, 14, colour, INK, 4, 3)


# --- disk drive, 1 x 2 ---
def drive(p, on, colours=STEEL, size=1, window=True):
    BODY, SHADE, LIGHT, TRIM = colours
    p.rect(-84, -24, 40, 22, DARK); p.rect(44, -24, 40, 22, DARK)
    p.poly([(-93, -352), (-74, -384), (76, -386), (94, -354), (92, -16), (-92, -14)], BODY)
    p.tone('M-88 -350 L-71 -379 L73 -381 L89 -352 L66 -344 L-66 -343 Z', LIGHT, .9)
    p.tone('M-89 -58 L89 -60 L89 -20 L-89 -18 Z', SHADE, .85); p.tone('M74 -346 L90 -350 L89 -20 L76 -20 Z', SHADE, .7)
    p.path('M-92 -352 L-66 -343 L67 -344 L93 -354', 'none', INK, 5)
    p.rect(-73, -328, 146, 262, DARK)
    for i in range(size if size > 1 else 0): p.rect(-8 + (i - (size - 1) / 2) * 26, -372, 16, 16, TRIM, INK, 4, 3)
    p.path('M-62 -40 L-14 -40', 'none', INK, 7); p.path('M-62 -29 L-14 -29', 'none', INK, 5)
    p.circle(56, -39, 10, (CYAN if on else LAMP_OFF), INK, 5); p.circle(28, -39, 7, (GREEN if on else LAMP_OFF), INK, 4)
    p.path('M-52 -386 L-52 -396 L52 -396 L52 -386', TRIM, INK, 6)
    p.rivet(-82, -330); p.rivet(83, -330); p.scratch('M-60 -364 L-10 -366 M8 -363 L26 -364' if size == 1 else 'M-62 -364 L-42 -365', '#c4d3d3'); p.scratch('M-83 -200 L-83 -160')

def disks(p, level):
    """Eight disks; the lit ones show how full the drive is."""
    for i in range(8):
        y = 97 - i * 31; lit = i < level
        p.rect(-62, y, 124, 24, '#8b6a86' if i % 3 == 0 else '#5d7f8a' if i % 3 == 1 else '#a07c4a', INK, 5, 4)
        p.tone(f'M-58 {y + 15} L58 {y + 15} L58 {y + 21} L-58 {y + 21} Z', '#000000', .22)
        p.rect(-50, y + 7, 46, 9, '#d9d3bd', INK, 3, 2)
        p.circle(44, y + 12, 6.5, CYAN if lit else '#343c40', INK, 4)


def rack(p, level):
    """Sixteen half-width disks for the largest drive, two for every step."""
    for i in range(16):
        x, y = -64 + (i % 2) * 66, 97 - (i // 2) * 31; lit = i // 2 < level
        p.rect(x, y, 62, 24, '#6d5a86' if (i // 2 + i) % 2 else '#8f7440', INK, 5, 4)
        p.tone(f'M{x + 4} {y + 15} L{x + 58} {y + 15} L{x + 58} {y + 21} L{x + 4} {y + 21} Z', '#000000', .22)
        p.rect(x + 8, y + 8, 22, 8, '#d9d3bd', INK, 3, 2); p.circle(x + 47, y + 12, 6, CYAN if lit else '#343c40', INK, 4)

def larder(p, level):
    """Four frosted shelves with food, filled in eight steps."""
    p.rect(-62, -128, 124, 256, '#26465c', INK, 6, 12)
    foods = (('#e08a6a', 0), ('#9ccf6a', 1), ('#d9b25a', 2), ('#c96a86', 1), ('#e9dcc0', 0), ('#7fb86a', 2), ('#d98f3f', 1), ('#b98ad0', 0))
    for row in range(4):
        y = 120 - row * 62
        p.path(f'M-58 {y} L58 {y}', 'none', '#cfeaf5', 6)
        for side in (0, 1):
            i = row * 2 + side
            if i >= level: continue
            x = -29 + side * 58; colour, shape = foods[i]
            if shape == 0: p.path(f'M{x - 20} {y - 6} Q{x - 24} {y - 34} {x} {y - 36} Q{x + 24} {y - 34} {x + 20} {y - 6} Z', colour, INK, 5)
            elif shape == 1: p.circle(x, y - 22, 17, colour, INK, 5); p.path(f'M{x} {y - 39} L{x + 6} {y - 46}', 'none', INK, 5)
            else: p.rect(x - 20, y - 32, 40, 26, colour, INK, 5, 5); p.path(f'M{x - 20} {y - 19} L{x + 20} {y - 19}', 'none', INK, 3)
    for x, y, r in ((-44, -112, 15), (46, -108, 11), (-50, 30, 9), (50, 92, 13)):
        for a in (0, 60, 120):
            u, v = r * math.cos(math.radians(a)), r * math.sin(math.radians(a)); p.scratch(f'M{x - u:.1f} {y - v:.1f} L{x + u:.1f} {y + v:.1f}', '#ffffff', 3)
    p.tone('M-58 60 L-58 -122 L10 -122 Z', '#ffffff', .13)


def feeder(p, on):
    """A hopper with a window over a trough, and a lamp."""
    body, shade, light = '#8a7a4f', '#685b39', '#b9a976'
    p.poly([(-76, -384), (76, -386), (88, -300), (-88, -298)], light); p.tone('M50 -380 L72 -381 L83 -304 L58 -303 Z', shade, .6)
    p.poly([(-86, -304), (86, -306), (66, -118), (-66, -116)], body); p.tone('M52 -300 L80 -302 L62 -122 L40 -121 Z', shade, .7)
    p.path('M-54 -282 L54 -283 L43 -150 L-43 -149 Z', DARK, INK, 6)
    for i, (x, y) in enumerate(((-26, -164), (0, -166), (26, -164), (-32, -188), (-8, -190), (16, -188), (36, -192), (-22, -212), (4, -214), (28, -214), (-36, -234), (-10, -238), (18, -238), (40, -238))):
        p.circle(x, y, 13, ('#c98f4a', '#9a6b3a', '#a9b05a')[i % 3], INK, 4)
    p.tone('M-50 -278 L-14 -278 L-30 -156 L-40 -156 Z', '#ffffff', .16)
    p.rect(-60, -120, 18, 62, shade, INK, 6, 3); p.rect(42, -120, 18, 62, shade, INK, 6, 3); p.rect(-22, -122, 44, 40, shade, INK, 6, 4)
    for i, x in enumerate((-52, -28, -4, 20, 46)): p.circle(x, -56 - (i % 2) * 7, 13, ('#9a6b3a', '#c98f4a', '#a9b05a')[i % 3], INK, 4)
    p.path('M-94 -58 L94 -58 L80 -6 Q78 -2 72 -2 L-72 -2 Q-78 -2 -80 -6 Z', body, INK, 7); p.tone('M-76 -22 L77 -22 L74 -6 L-74 -6 Z', shade, .8)
    p.path('M-94 -58 L94 -58', 'none', INK, 12); p.path('M-92 -58 L92 -58', 'none', BRASS, 5)
    p.circle(0, -344, 21, BRASS, INK, 6); p.circle(0, -344, 11, CYAN if on else LAMP_OFF, INK, 4)
    p.rivet(-62, -366); p.rivet(62, -367); p.circle(56, -326, 7, GREEN if on else LAMP_OFF, INK, 4)


def tank(p, level, gas):
    """The glass of a liquid or gas drive, filled in eight steps."""
    main, dark = (FUME, FUME_D) if gas else (WATER, WATER_D)
    p.rect(-58, -122, 116, 244, GLASS, INK, 6, 26)
    if level:
        top = 112 - level * 27
        if gas:
            for k in range(level * 2):
                x, y = [-26, 24, 2, -30, 30, -6][k % 6], 98 - k * 13.5
                p.tone(f'M{x - 20} {y} a20 15 0 1 0 40 0 a20 15 0 1 0 -40 0', dark if k % 2 else main, .75)
        else:
            p.tone(f'M-52 {top} Q-26 {top - 9} 0 {top} T52 {top} L52 {98} Q52 116 34 116 L-34 116 Q-52 116 -52 98 Z', main)
            p.tone(f'M-52 {max(top + 14, 70)} L52 {max(top + 14, 70)} L52 98 Q52 116 34 116 L-34 116 Q-52 116 -52 98 Z', dark, .6)
            for x, y in ((-24, 92), (16, 78), (30, 100)):
                if y > top + 12: p.circle(x, y, 5, 'none', '#bfe4ff', 3)
    p.scratch('M-40 -84 L-40 20 M-40 38 L-40 50', '#ffffff', 6)
    for y in (-61, 0, 61): p.path(f'M36 {y} L56 {y}', 'none', INK, 5)
    p.rect(-68, -130, 136, 20, BRASS, INK, 6, 5); p.rect(-68, 110, 136, 20, BRASS, INK, 6, 5)


# --- terminal, 1 x 2 ---
def terminal(p, on):
    p.poly([(-70, -22), (70, -22), (84, -2), (-84, -2)], DARK)
    p.poly([(-58, -168), (58, -168), (66, -18), (-66, -18)], BODY)
    p.tone('M-55 -166 L55 -166 L56 -140 L-56 -140 Z', INK, .45); p.tone('M36 -150 L56 -150 L62 -22 L42 -22 Z', SHADE, .8)
    p.rect(-42, -122, 84, 58, DARK); p.path('M-32 -76 L32 -76', 'none', BRASS, 8)
    p.scratch('M-50 -46 L-20 -46 M-50 -36 L-30 -36', INK, 4); p.circle(34, -41, 8, (GREEN if on else LAMP_OFF), INK, 5)
    p.poly([(-92, -190), (92, -192), (86, -148), (-86, -146)], BRASS); p.tone('M-88 -166 L88 -168 L83 -151 L-83 -149 Z', BRASS_D, .8)
    for i, x in enumerate((-66, -36, -6)): p.rect(x, -178, 20, 13, [CYAN_D, GREEN_D, ORANGE_D][i] if not on else [CYAN, GREEN, ORANGE][i], INK, 4, 3)
    p.path('M30 -166 L64 -167', 'none', INK, 6)
    p.poly([(-90, -366), (-76, -388), (77, -390), (92, -368), (90, -196), (-90, -194)], BODY)
    p.tone('M-86 -364 L-73 -383 L74 -385 L88 -366 L70 -360 L-70 -359 Z', LIGHT, .9); p.tone('M74 -360 L87 -364 L86 -201 L74 -200 Z', SHADE, .7)
    p.rect(-73, -350, 146, 138, DARK); p.rivet(-82, -204); p.rivet(82, -206)

def screen(p, state):
    """0 is off; 1 and 2 are lit with the marked item in two places."""
    p.rect(-63, -58, 126, 116, ['#24333a', '#1f6674', '#1f6674'][state], INK, 5, 8)
    items = ['#d8a657', '#b8c4c6', '#8fe07a', '#e58d6f', '#7be6f2', '#c9a0dc', '#e8dcae', '#9db0b3', '#d8a657']
    if state:
        p.rect(-53, -48, 82, 13, '#0f3942', INK, 3, 3); p.circle(42, -41, 6, 'none', '#bff6fa', 4); p.path('M46 -37 L52 -31', 'none', '#bff6fa', 4)
        for i, c in enumerate(items):
            x, y = -53 + (i % 3) * 37, -26 + (i // 3) * 27
            p.rect(x, y, 31, 21, '#12444f' if i != (4 if state == 1 else 2) else '#bff6fa', INK, 3, 3); p.circle(x + 15.5, y + 10.5, 6.5, c, INK, 3)
    p.tone('M-56 34 L-56 -50 L6 -50 Z', '#ffffff', .08 if state else .05)


# --- autocrafter, 1 x 2 ---
def autocrafter(p, on):
    drive(p, on, ('#8a7a63', '#65594a', '#b5a489', '#d9d2c0'))
    p.poly([(-73, -200), (73, -200), (73, -186), (-73, -186)], BRASS, INK, 5)
    for i in range(9):
        x, y = -47 + (i % 3) * 34, -316 + (i // 3) * 36
        used = i in (0, 1, 2, 4, 7)
        p.rect(x, y, 27, 27, ('#1f6674' if on else '#24333a') if used else '#171c20', INK, 4, 4)
        if used: p.rect(x + 8, y + 8, 11, 11, ORANGE if on and i < 3 else CYAN if on else LAMP_OFF, INK, 3, 2)

def link(p, on):
    p.rect(-84, -24, 40, 22, DARK); p.rect(44, -24, 40, 22, DARK)
    p.poly([(-34, -196), (34, -196), (46, -150), (-46, -150)], BRASS)
    p.poly([(-88, -138), (-70, -164), (72, -166), (90, -140), (88, -16), (-88, -14)], BODY)
    p.tone('M-83 -136 L-67 -159 L69 -161 L85 -138 L64 -130 L-62 -129 Z', LIGHT, .9)
    p.tone('M-85 -48 L85 -50 L85 -20 L-85 -18 Z', SHADE, .85)
    p.path('M-88 -138 L-62 -129 L64 -130 L89 -140', 'none', INK, 5)
    p.rect(-62, -112, 124, 54, DARK)
    for i in range(5): p.rect(-52 + i * 22, -100, 15, 30, (ORANGE if i < 2 else CYAN) if on else LAMP_OFF, INK, 4, 3)
    p.path('M-62 -36 L-14 -36', 'none', INK, 7)
    p.circle(56, -36, 10, (CYAN if on else LAMP_OFF), INK, 5); p.circle(28, -36, 7, (GREEN if on else LAMP_OFF), INK, 4)
    p.circle(0, -290, 90, BODY); p.tone('M-80 -262 A84 84 0 0 0 80 -262 A96 96 0 0 1 -80 -262', SHADE, .9)
    for a in range(0, 360, 60): p.rivet(77 * math.cos(math.radians(a + 30)), -290 + 77 * math.sin(math.radians(a + 30)))
    p.circle(0, -290, 64, BRASS); p.circle(0, -290, 53, DARK)
    p.scratch('M-70 -330 L-58 -346')

def portal(p, turn):
    """The eye of the link: dark, or a swirl of three arms."""
    p.circle(0, 0, 50, GLASS if turn is None else '#1d5866', INK, 5)
    for arm in range(3):
        pts = [(r * math.cos(math.radians((turn or 0) + arm * 120 + r * 3)), r * math.sin(math.radians((turn or 0) + arm * 120 + r * 3))) for r in range(12, 43, 5)]
        p.path('M' + ' L'.join(f'{x:.1f} {y:.1f}' for x, y in pts), 'none', '#2f3a3f' if turn is None else CYAN, 8)
    p.circle(0, 0, 13, '#3a474c' if turn is None else '#e6ffff', INK, 4)


def gear(p, teeth, r, turn, colour, dark):
    pts = []
    for i in range(teeth):
        for f, k in ((-.30, 1), (-.17, 1.28), (.17, 1.28), (.30, 1)):
            a = math.radians(turn) + (i + f) * 2 * math.pi / teeth
            pts.append((round(r * k * math.cos(a), 1), round(r * k * math.sin(a), 1)))
    p.poly(pts, colour, INK, 5); p.circle(0, 0, r * .62, dark, INK, 4); p.circle(0, 0, r * .2, LIGHT, INK, 4)


# --- the machines, 2 x 2: one cabinet, and what goes on behind the window ---
MACHINES = {  # body, shade, light, trim
    'smelter': ('#7a5a50', '#5a4039', '#a8837a', '#d9a05a'), 'crusher': ('#7d7668', '#5e584c', '#aaa392', BRASS),
    'kitchen': ('#8fa39a', '#6b7d75', '#c4d3cb', '#d98a6a'), 'purifier': ('#5a7f8f', '#426070', '#8db3c2', BRASS),
    'terrarium': ('#5f7f63', '#456049', '#93b596', BRASS), 'workshop': ('#6a6490', '#4f4a6e', '#9d97c0', '#d9b25a'),
    'generator': ('#9a7f45', '#735d31', '#cdb47a', '#c9d2d6'),
    'press': ('#8a6a7c', '#684e5d', '#bd9db0', BRASS),
    'refinery': ('#6f5f4a', '#524534', '#a39078', '#d98f3f'), 'electrolyzer': ('#4f7f94', '#395f70', '#86b7ca', '#c9d2d6'),
    'fossilminer': ('#8a7f6d', '#675e50', '#bdb19c', '#7fd0d8')}

def machine(p, on, kind):
    BODY, SHADE, LIGHT, TRIM = MACHINES[kind]
    p.rect(-176, -34, 58, 32, DARK); p.rect(118, -34, 58, 32, DARK)
    if kind == 'smelter':
        p.poly([(76, -376), (84, -398), (148, -398), (156, -376)], DARK)
    elif kind == 'crusher':
        p.poly([(-122, -396), (64, -396), (32, -366), (-90, -366)], TRIM); p.tone('M-108 -384 L52 -384 L36 -369 L-92 -369 Z', DARK, .55)
    elif kind == 'kitchen':
        p.path('M-150 -372 C-150 -398 -110 -398 -100 -392 L70 -392', 'none', INK, 18); p.path('M-150 -372 C-150 -398 -110 -398 -100 -392 L70 -392', 'none', TRIM, 7)
    else:
        for x in (-120, 46): p.rect(x, -396, 44, 30, TRIM, INK, 6, 5)
    p.poly([(-186, -340), (-164, -372), (164, -374), (187, -342), (184, -24), (-184, -20)], BODY)
    p.tone('M-180 -336 L-160 -367 L160 -369 L181 -339 L146 -330 L-146 -329 Z', LIGHT, .9)
    p.tone('M-181 -74 L181 -78 L181 -28 L-181 -24 Z', SHADE, .8); p.tone('M160 -334 L182 -338 L181 -28 L162 -27 Z', SHADE, .7)
    p.path('M-184 -340 L-146 -329 L146 -330 L186 -342', 'none', INK, 5)
    p.rect(-164, -314, 226, 226, TRIM, INK, 7, 20); p.rect(-150, -300, 198, 198, DARK, INK, 6, 12)
    p.rect(82, -314, 68, 130, DARK)
    for i in range(3):
        p.rect(92, -302 + i * 38, 48, 28, ('#1f6674' if on else '#24333a'), INK, 4, 4)
        p.rect(99, -293 + i * 38, (34, 20, 27)[i], 10, (CYAN, ORANGE, GREEN)[i] if on else LAMP_OFF, INK, 3, 2)
    p.circle(116, -138, 27, TRIM, INK, 6); p.circle(116, -138, 14, CYAN if on else LAMP_OFF, INK, 5)
    for x in (-150, -110, -70, -30, 10): p.path(f'M{x} -54 L{x + 24} -54', 'none', INK, 7)
    p.circle(146, -54, 9, GREEN if on else LAMP_OFF, INK, 5)
    for x, y in ((-170, -48), (78, -48), (-172, -318), (168, -318)): p.rivet(x, y)
    p.scratch('M-140 -350 L-70 -352 M-52 -349 L-24 -350', LIGHT)

def work(p, kind, n):
    """Twelve steps of work behind the window; -1 is at rest."""
    go = n >= 0; turn = n if go else 0
    wave = lambda phase: math.sin((turn + phase) / 6 * math.pi)
    p.rect(-93, -93, 186, 186, {'smelter': '#3a1d17' if go else '#231f22', 'crusher': '#2a2823', 'kitchen': '#33403c', 'purifier': '#1f3540', 'terrarium': '#22382f', 'workshop': '#2b2a3d', 'generator': '#2a2420', 'press': '#2c2430', 'refinery': '#2b231c', 'electrolyzer': '#1c3340', 'fossilminer': '#2e2833'}[kind], 'none', 0, 9)
    if kind == 'smelter':
        for i, x in enumerate((-56, -28, 0, 28, 56)):
            if go:
                h = 34 + 12 * wave(i * 5); p.path(f'M{x - 15} 90 Q{x - 16} {90 - h * .6:.1f} {x} {90 - h:.1f} Q{x + 16} {90 - h * .6:.1f} {x + 15} 90 Z', ORANGE, ORANGE_D, 5)
            else: p.path(f'M{x - 11} 88 L{x + 11} 88', 'none', '#4a4044', 9)
        p.path('M-66 -34 L66 -34 L52 40 Q48 50 36 50 L-36 50 Q-48 50 -52 40 Z', '#5d6468', INK, 7); p.tone('M34 -28 L58 -28 L46 38 Q42 46 30 46 Z', '#3d4347', .8)
        p.path('M-62 -34 A62 13 0 0 1 62 -34 A62 13 0 0 1 -62 -34 Z', '#ffd27a' if go else '#6d6a68', INK, 6)
        if go:
            for i, x in enumerate((-30, 6, 34)):
                y = -48 - ((turn + i * 4) % 12) * 3.2; p.circle(x + 4 * wave(i * 3), round(y, 1), 5, '#fff0b0', ORANGE_D, 3)
    elif kind == 'crusher':
        for i in range(4):
            y = -84 + ((turn + i * 3) % 12) * 4.5 if go else -84 + i * 13
            x = (-14, 12, -4, 18)[i]; r = 13 - i % 2 * 3
            p.poly([(x - r, round(y, 1)), (x - r * .3, round(y - r, 1)), (x + r, round(y - r * .4, 1)), (x + r * .6, round(y + r * .8, 1)), (x - r * .6, round(y + r * .7, 1))], ('#a07c5a', '#8b8478')[i % 2], INK, 4)
        for side in (-1, 1):
            pen = Pen(p.b); gear(pen, 8, 34, side * -turn * 3.75 + (0 if side < 0 else 22.5), '#b9c0c2', '#6b7478'); p.o.append(group(pen.svg(), side * 43, 6))
        p.path('M-86 90 Q-40 62 0 58 Q44 62 86 90 Z', '#d0b27a', INK, 5)
        if go:
            for i in range(5): p.circle((-10, 6, -4, 12, 0)[i], round(28 + ((turn + i * 5) % 12) * 2.6, 1), 4, '#d0b27a', INK, 2)
    elif kind == 'kitchen':
        for x in (-30, 0, 30): p.path(f'M{x - 12} 84 L{x + 12} 84', 'none', ORANGE if go else '#4a4f4c', 9)
        p.path('M-66 -20 L66 -20 L60 58 Q58 72 44 72 L-44 72 Q-58 72 -60 58 Z', '#c9d2d6', INK, 7); p.tone('M36 -14 L60 -14 L54 56 Q52 66 40 66 L30 66 Z', '#8f9a9f', .8)
        p.path('M-66 4 L-86 4 M66 4 L86 4', 'none', INK, 13)
        lift = 4 + 4 * wave(0) if go else 0
        p.path(f'M-72 {-22 - lift:.1f} Q0 {-62 - lift:.1f} 72 {-22 - lift:.1f} Z', '#d98a6a', INK, 6); p.circle(0, round(-50 - lift, 1), 9, BRASS, INK, 5)
        if go:
            for i, x in enumerate((-40, 0, 38)):
                y = -58 - ((turn + i * 4) % 12) * 1.6; p.tone(f'M{x - 11} {y:.1f} a11 9 0 1 0 22 0 a11 9 0 1 0 -22 0', '#ffffff', round(.65 - ((turn + i * 4) % 12) * .05, 2))
    elif kind == 'generator':
        # A rotor above the fire, with sparks at its poles.
        for i, x in enumerate((-60, -30, 0, 30, 60)):
            if go:
                h = 30 + 10 * wave(i * 5); p.path(f'M{x - 15} 90 Q{x - 16} {90 - h * .6:.1f} {x} {90 - h:.1f} Q{x + 16} {90 - h * .6:.1f} {x + 15} 90 Z', ORANGE, ORANGE_D, 5)
            else: p.path(f'M{x - 11} 88 L{x + 11} 88', 'none', '#4a4440', 9)
        for s in (-1, 1): p.rect(-88 if s < 0 else 66, -48, 22, 62, '#b5553f' if s < 0 else '#4f7fa8', INK, 5, 4)
        p.circle(0, -18, 54, '#5d6468', INK, 7)
        for i in range(6):
            a = math.radians(turn * 5 + i * 60); b = a + .55
            p.path(f'M0 -18 L{48 * math.cos(a):.1f} {-18 + 48 * math.sin(a):.1f} A48 48 0 0 1 {48 * math.cos(b):.1f} {-18 + 48 * math.sin(b):.1f} Z', BRASS if go else '#7d7468', INK, 4)
        p.circle(0, -18, 15, LIGHT, INK, 5)
        if go and turn % 4 < 2:
            for s in (-1, 1): p.path(f'M{s * 64} -34 L{s * 56} -24 L{s * 66} -14 L{s * 57} -2', 'none', '#fff3a8', 5)
    elif kind == 'press':
        # A ram comes down on a block of plastic, and a little steam gets out.
        down = (0, 8, 24, 44, 52, 52, 52, 40, 26, 14, 5, 0)[turn] if go else 0
        for s in (-1, 1): p.rect(-82 if s < 0 else 66, -92, 16, 176, '#8b8478', INK, 5, 3)
        p.rect(-16, -92, 32, 46 + down, '#b9c0c2', INK, 5)
        p.rect(-60, -50 + down, 120, 30, BRASS if go else '#8d8474', INK, 6, 5); p.tone(f'M-54 {-30 + down} L54 {-30 + down} L54 {-24 + down} L-54 {-24 + down} Z', BRASS_D, .8)
        top = max(-4 + 0, -18 + down) if go else 14
        p.rect(-46, top, 92, 62 - top, '#e7a3c4' if go else '#a98a9a', INK, 6, 7); p.tone(f'M-38 {top + 7} L-10 {top + 7} L-20 {54} L-38 {54} Z', '#ffffff', .3)
        p.rect(-88, 62, 176, 24, '#5d6468', INK, 6, 4)
        if go:
            for i, x in enumerate((-60, 60, -54, 56)):
                y = 44 - ((turn + i * 3) % 12) * 5; p.circle(round(x + 4 * wave(i * 3), 1), y, (7, 6, 5, 7)[i], '#f0e9f2', INK, 2)
    elif kind == 'refinery':
        # Crude oil boils in the column, and petroleum runs into the glass beside it.
        for i, x in enumerate((-64, -40, -16)):
            if go:
                h = 24 + 8 * wave(i * 5); p.path(f'M{x - 12} 90 Q{x - 13} {90 - h * .6:.1f} {x} {90 - h:.1f} Q{x + 13} {90 - h * .6:.1f} {x + 12} 90 Z', ORANGE, ORANGE_D, 4)
            else: p.path(f'M{x - 8} 88 L{x + 8} 88', 'none', '#4a4440', 8)
        p.path('M-76 46 L-76 -62 Q-76 -84 -40 -84 Q-4 -84 -4 -62 L-4 46 Q-4 58 -16 58 L-64 58 Q-76 58 -76 46 Z', '#8d979b', INK, 7); p.tone('M-24 -74 Q-10 -70 -10 -56 L-10 46 Q-12 52 -24 52 Z', '#5d6468', .8)
        for y in (-44, -8, 28): p.path(f'M-76 {y} L-4 {y}', 'none', INK, 5)
        p.rect(-62, -32, 30, 54, '#1b1512', INK, 5, 9)
        if go:
            for i, x in enumerate((-54, -42, -48)):
                y = 14 - ((turn + i * 4) % 12) * 3; p.circle(x, round(y, 1), 4, '#7a5a34', INK, 2)
        p.path('M-4 -60 L52 -60 L52 -34', 'none', INK, 18); p.path('M-4 -60 L52 -60 L52 -36', 'none', BRASS, 8)
        top = 30 + (2 * wave(0) if go else 0)
        p.path('M20 -24 L84 -24 L84 70 Q84 82 72 82 L32 82 Q20 82 20 70 Z', GLASS, INK, 6)
        p.tone(f'M24 {top:.1f} Q38 {top - 5:.1f} 52 {top:.1f} T80 {top:.1f} L80 70 Q80 78 72 78 L32 78 Q24 78 24 70 Z', '#e0a13c' if go else '#a87f42')
        if go:
            y = -28 + (turn % 6) * 9; p.path(f'M52 {y - 8} Q60 {y + 4} 52 {y + 7} Q44 {y + 4} 52 {y - 8} Z', '#e0a13c', INK, 3)
    elif kind == 'fossilminer':
        # A diamond drill goes down beside a bone in the rock, and chips fly.
        p.path('M-91 90 L-91 24 L-58 10 L-22 22 L14 6 L56 18 L91 8 L91 90 Z', '#a08f7c', INK, 6); p.tone('M-88 88 L-88 62 L-30 70 L30 60 L88 68 L88 88 Z', '#75675a', .8)
        bone = '#f1e6cf' if go else '#c9bea8'
        p.path('M-62 58 L-18 42', 'none', INK, 21)
        for x, y in ((-68, 50), (-62, 67), (-18, 32), (-11, 49)): p.circle(x, y, 10, bone, INK, 5)
        p.path('M-62 58 L-18 42', 'none', bone, 12)
        for x, y in ((-68, 50), (-62, 67), (-18, 32), (-11, 49)): p.circle(x, y, 7, bone, bone, 1)
        down = 8 + 6 * wave(0) if go else -12
        p.rect(18, -92, 52, round(46 + down, 1), '#8b979b', INK, 6, 4); p.tone(f'M54 -88 L66 -88 L66 {-52 + down:.1f} L54 {-52 + down:.1f} Z', '#5d6468', .8)
        p.rect(10, round(-50 + down, 1), 68, 18, BRASS if go else '#8d8474', INK, 6, 4)
        p.poly([(18, round(-32 + down, 1)), (70, round(-32 + down, 1)), (44, round(34 + down, 1))], '#a8f0f4' if go else '#7f9a9e', INK, 6)
        for i in range(3):
            k = ((turn * 2 + i * 8) % 24) / 24; w = 26 * (1 - k); y = -32 + down + 66 * k
            p.path(f'M{44 - w:.1f} {y:.1f} L{44 + w * .8:.1f} {y + 7:.1f}', 'none', INK, 4)
        if go:
            for i, s in enumerate((-1, 1, -1, 1, 1)):
                k = ((turn + i * 5) % 12) / 12; p.circle(round(44 + s * (12 + 34 * k), 1), round(20 - 62 * k * (1.5 - k), 1), (6, 5, 4, 6, 4)[i], '#c9b79f', INK, 3)
    elif kind == 'electrolyzer':
        # Two tubes in the water: many bubbles of hydrogen in one, and larger ones of oxygen in the other.
        top = 14 + (2 * wave(0) if go else 0)
        p.tone(f'M-91 {top:.1f} Q-46 {top - 6:.1f} 0 {top:.1f} T91 {top:.1f} L91 90 L-91 90 Z', WATER_D)
        p.tone(f'M-91 {top:.1f} Q-46 {top - 6:.1f} 0 {top:.1f} T91 {top:.1f} L91 {top + 8:.1f} L-91 {top + 8:.1f} Z', WATER)
        for s, gas, low in ((-1, '#f3a9c8', 4), (1, '#bfefff', -16)):
            x = s * 44
            p.path(f'M{x - 26} 66 L{x - 26} -56 Q{x - 26} -80 {x} -80 Q{x + 26} -80 {x + 26} -56 L{x + 26} 66', '#27495a', INK, 6)
            level = low + (3 * wave(s * 3) if go else 0)
            p.tone(f'M{x - 23} {level:.1f} L{x + 23} {level:.1f} L{x + 23} 66 L{x - 23} 66 Z', WATER)
            p.tone(f'M{x - 23} {level:.1f} L{x - 23} -56 Q{x - 22} -77 {x} -77 Q{x + 22} -77 {x + 23} -56 L{x + 23} {level:.1f} Z', gas if go else '#6f8790', .55)
            p.path(f'M{x} 90 L{x} 34', 'none', INK, 15); p.path(f'M{x} 88 L{x} 36', 'none', (ORANGE if s < 0 else CYAN) if go else '#7d8890', 7)
            if go:
                for i in range(5 if s < 0 else 3):
                    y = 40 - ((turn + i * (12 // (5 if s < 0 else 3))) % 12) * 4; p.circle(round(x + (-13, 12, -6, 15, 4)[i] + 2 * wave(i * 2), 1), round(y, 1), 4 if s < 0 else 6.5, '#ffffff', INK, 2)
        if go and turn % 4 < 2: p.path('M-14 -30 L0 -44 L-4 -28 L14 -42', 'none', '#fff3a8', 5)
    elif kind == 'workshop':
        # A helmet on a stand, and a welding arm going back and forth.
        x = 34 * wave(0) if go else 46
        p.path('M-44 84 L-30 52 L30 52 L44 84 Z', '#5d6468', INK, 6)
        p.path('M-54 46 Q-62 -40 0 -44 Q62 -40 54 46 Q0 64 -54 46 Z', '#d6dcdf', INK, 7); p.tone('M34 -28 Q56 -6 48 42 Q38 50 26 52 Q44 10 34 -28 Z', '#98a4a9', .8)
        p.path('M-38 24 Q-42 -20 0 -22 Q42 -20 38 24 Q0 36 -38 24 Z', '#c98a3a' if go else '#5c5548', INK, 5); p.tone('M-28 14 Q-30 -12 -6 -14 Q-20 -2 -18 16 Z', '#ffffff', .4)
        p.path('M-90 -76 L90 -76', 'none', INK, 15); p.path('M-90 -76 L90 -76', 'none', BRASS, 6)
        p.rect(round(x - 15, 1), -88, 30, 24, '#9aa5aa', INK, 5, 4); p.path(f'M{x:.1f} -64 L{x:.1f} -52', 'none', INK, 9)
        if go:
            r = 8 + turn % 3 * 3
            for a in range(0, 360, 45):
                u, v = math.cos(math.radians(a + turn * 15)), math.sin(math.radians(a + turn * 15)); p.path(f'M{x + u * 4:.1f} {-46 + v * 4:.1f} L{x + u * r:.1f} {-46 + v * r:.1f}', 'none', '#fff0b0', 3)
            p.circle(round(x, 1), -46, 5, '#ffffff', CYAN, 3)
    elif kind == 'terrarium':
        # Algae swaying in the water, and oxygen on its way up.
        top = -50 + (2 * wave(0) if go else 0)
        p.tone(f'M-91 {top:.1f} Q-46 {top - 6:.1f} 0 {top:.1f} T91 {top:.1f} L91 88 L-91 88 Z', WATER_D)
        p.tone(f'M-91 {top:.1f} Q-46 {top - 6:.1f} 0 {top:.1f} T91 {top:.1f} L91 {top + 9:.1f} L-91 {top + 9:.1f} Z', WATER)
        for i, (x, h) in enumerate(((-66, 78), (-36, 104), (-4, 86), (28, 112), (62, 80))):
            s = 7 * wave(i * 3) if go else 0; y = 84 - h
            p.path(f'M{x - 11} 86 Q{x - 17 + s * .4:.1f} {84 - h * .5:.1f} {x + s:.1f} {y} Q{x + 17 + s * .4:.1f} {84 - h * .5:.1f} {x + 11} 86 Z', (GREEN, '#6cbf5e')[i % 2] if go else ('#6f9468', '#5d8159')[i % 2], INK, 5)
        p.tone('M-91 90 L-91 80 Q-40 68 0 78 T91 76 L91 90 Z', '#3f6b3a')
        if go:
            for i, x in enumerate((-52, -20, 12, 46, 74)):
                y = 60 - ((turn + i * 5) % 12) * 9; p.circle(round(x + 3 * wave(i * 2), 1), round(y, 1), (5, 7, 4, 6, 5)[i], '#d9f6ff', INK, 3)
    else:
        dirty, sand = '#a08a3f', '#d9bd84'
        p.path('M-60 -84 L60 -84 L60 70 Q60 84 46 84 L-46 84 Q-60 84 -60 70 Z', GLASS, INK, 6)
        top = -64 + (2 * wave(0) if go else 0)
        p.tone(f'M-56 {top:.1f} Q-28 {top - 5:.1f} 0 {top:.1f} T56 {top:.1f} L56 -16 L-56 -16 Z', dirty)
        p.tone('M-56 34 L56 34 L56 70 Q56 80 46 80 L-46 80 Q-56 80 -56 70 Z', WATER)
        p.rect(-58, -18, 116, 32, sand, INK, 5, 3)
        for i in range(9): p.tone(f'M{-50 + i * 12} {-6 + i % 3 * 6} l5 0 l0 4 l-5 0 Z', '#a88a52')
        if go:
            for i, x in enumerate((-34, 0, 34)):
                y = 18 + ((turn + i * 4) % 12) * 1.3; p.path(f'M{x} {y - 7:.1f} Q{x + 8} {y + 4:.1f} {x} {y + 6:.1f} Q{x - 8} {y + 4:.1f} {x} {y - 7:.1f} Z', WATER, INK, 2)
                p.circle(x + 12, round(-30 - ((turn + i * 4) % 12) * 2.2, 1), 4, 'none', '#e8dcae', 3)
        for y in (-84, 84): p.rect(-68, y - 8, 136, 16, BRASS, INK, 5, 4)
    p.tone('M-88 40 L-88 -88 L-6 -88 Z', '#ffffff', .07)


# --- importer and exporter, 1 x 1, small enough to show the machine behind ---
def port(p, inward, on, fluid=None, direct=False):
    """A direct one has a brass face, since it takes the place of a pipe."""
    body, light, shade = (BRASS, '#d9b679', BRASS_D) if direct else (BODY, LIGHT, SHADE)
    main, dark = (GREEN, GREEN_D) if inward else (ORANGE, ORANGE_D)
    if inward == 2: main, dark = CYAN, CYAN_D
    if not on: main, dark = '#69736f', '#464e4c'
    p.rect(-79, -121, 20, 42, BRASS, INK, 6, 4); p.rect(59, -121, 20, 42, BRASS, INK, 6, 4)
    p.poly([(-62, -152), (-50, -164), (52, -165), (64, -152), (63, -48), (51, -37), (-51, -36), (-63, -48)], body)
    p.tone('M-58 -150 L-48 -160 L50 -161 L60 -150 L44 -144 L-44 -143 Z', light, .9); p.tone('M-58 -62 L58 -63 L59 -50 L50 -41 L-49 -40 L-59 -50 Z', shade, .9)
    p.circle(0, -100, 41, DARK, INK, 6)
    if fluid:
        # A ring in the colour of the contents, and a drop or a puff.
        ring = FUME if fluid == 'gas' else WATER
        p.circle(0, -100, 47, 'none', INK, 16); p.circle(0, -100, 47, 'none', ring, 8)
        if fluid == 'gas':
            p.path('M28 -40 a12 12 0 0 1 4 -22 a15 15 0 0 1 28 0 a12 12 0 0 1 2 22 Z', ring, INK, 5)
        else:
            p.path('M46 -78 C54 -64 62 -56 62 -46 A16 16 0 0 1 30 -46 C30 -56 38 -64 46 -78 Z', ring, INK, 5)
    d = [(-11, -126), (11, -126), (11, -101), (27, -101), (0, -73), (-27, -101), (-11, -101)]
    if not inward: d = [(x, -200 - y) for x, y in d]
    if inward == 2: d = [(0, -136), (25, -112), (10, -112), (10, -88), (25, -88), (0, -64), (-25, -88), (-10, -88), (-10, -112), (-25, -112)]
    p.poly(d, main, INK, 5)
    if on and inward != 2: p.tone('M-7 -122 L-1 -122 L-1 -97 L-7 -97 Z' if inward else 'M-7 -78 L-1 -78 L-1 -103 L-7 -103 Z', '#ffffff', .45)
    for x, y in ((-49, -149), (49, -150), (-49, -52)) + (() if fluid else ((49, -53),)): p.rivet(x, y)


# --- liquid sweeper, 1 x 1: a pump on an arm with a hose ---
def sweeper(p, on):
    if not p.b: p.path('M-46 -128 C-92 -150 -94 -52 -52 -34', 'none', INK, 24)
    p.path('M-46 -128 C-92 -150 -94 -52 -52 -34', 'none', CYAN_D if on else '#59666a', 11)
    p.poly([(-78, -36), (-28, -36), (-18, -5), (-88, -5)], BRASS); p.tone('M-84 -15 L-22 -15 L-20 -9 L-86 -9 Z', DARK, .5)
    p.poly([(-54, -182), (-42, -194), (72, -195), (86, -182), (85, -66), (73, -54), (-41, -53), (-54, -66)], BODY)
    p.tone('M-50 -180 L-40 -190 L70 -191 L81 -180 L66 -174 L-36 -173 Z', LIGHT, .9); p.tone('M-50 -78 L81 -79 L81 -68 L71 -58 L-39 -57 L-50 -68 Z', SHADE, .9)
    p.rect(-4, -54, 42, 26, SHADE); p.rect(-14, -28, 62, 24, DARK)
    p.circle(17, -124, 47, BRASS, INK, 6); p.circle(17, -124, 36, GLASS, INK, 5)
    p.circle(72, -70, 7, GREEN if on else LAMP_OFF, INK, 4)
    for x, y in ((-40, -180), (71, -181), (-40, -68)): p.rivet(x, y)

# --- item sweeper, 1 x 1: a cabinet with a claw in front that opens and shuts ---
def itemsweeper(p, on):
    p.rect(-62, -24, 34, 20, DARK); p.rect(28, -24, 34, 20, DARK)
    p.poly([(-80, -180), (-66, -194), (66, -195), (81, -180), (80, -32), (67, -18), (-66, -17), (-80, -32)], BODY)
    p.tone('M-76 -178 L-64 -190 L64 -191 L76 -178 L62 -171 L-62 -170 Z', LIGHT, .9); p.tone('M-76 -44 L76 -45 L76 -34 L65 -22 L-64 -21 L-76 -34 Z', SHADE, .9)
    p.rect(-60, -164, 120, 112, BRASS, INK, 6, 14); p.rect(-49, -153, 98, 90, GLASS, INK, 5, 8)
    p.circle(60, -35, 8, GREEN if on else LAMP_OFF, INK, 4); p.path('M-58 -35 L-22 -35 M-8 -35 L28 -35', 'none', INK, 6)
    for x, y in ((-66, -178), (66, -179), (-66, -36)): p.rivet(x, y)

def claw(p, step, on):
    """Open at 0, shut around its catch at 6."""
    shut = (1 - math.cos(step / 6 * math.pi)) / 2; w = 30 - 14 * shut; steel = '#b9c0c2' if on else '#7d878b'
    p.path('M0 -44 L0 -22', 'none', INK, 15); p.path('M0 -44 L0 -22', 'none', BRASS, 6)
    if on and shut > .5: p.poly([(-11, 14), (-2, 4), (11, 10), (9, 24), (-7, 26)], '#a07c5a', INK, 4)
    for s in (-1, 1):
        d = f'M{s * 7} -16 L{s * w:.1f} 2 L{s * (w - 9):.1f} 28'
        p.path(d, 'none', INK, 17); p.path(d, 'none', steel, 8)
    p.circle(0, -18, 12, ORANGE if on else LAMP_OFF, INK, 5)

def slosh(p, step):
    """The water in the window: none, or a wave in one of twelve places."""
    if step is None: return p.circle(0, 0, 30, '#2f3a3f', INK, 3)
    p.circle(0, 0, 30, '#1d5866', INK, 3)
    a = step / 12 * 2 * math.pi; tilt = 9 * math.sin(a)
    x0, x1 = -28, 28
    p.path(f'M{x0} {tilt:.1f} Q0 {-tilt * .8 - 4:.1f} {x1} {-tilt:.1f} A28.5 28.5 0 0 1 {x0} {tilt:.1f} Z', WATER, INK, 3)
    for i in range(3):
        y = 20 - ((step + i * 4) % 12) * 1.7
        if not p.b: p.circle(-12 + i * 12, round(y, 1), 3.5, '#d3efff', 'none', 0)


# --- farm tile, 1 x 1: metal frame, soil on top, and vents below for the heat ---
def farmtile(p, on):
    p.rect(-97, -197, 194, 194, BODY, INK, 6, 8)
    p.tone('M-93 -60 L93 -60 L93 -9 L-93 -9 Z', SHADE, .85)
    p.poly([(-86, -192), (86, -192), (76, -134), (-76, -134)], '#5b4030'); p.tone('M-80 -188 L80 -188 L78 -174 L-78 -174 Z', '#7d5a41', .9)
    for x, y in ((-52, -158), (-14, -148), (30, -160), (56, -148)): p.circle(x, y, 5, '#3e2b20', 'none', 0)
    p.rect(-84, -122, 168, 14, BRASS, INK, 5, 4)
    p.circle(0, -72, 27, DARK, INK, 6); p.circle(0, -72, 17, CYAN if on else LAMP_OFF, INK, 4)
    p.path('M0 -62 L0 -76 M0 -72 C-12 -72 -12 -82 -11 -83 C-2 -83 0 -78 0 -72 M0 -68 C10 -68 12 -76 11 -78 C3 -78 0 -74 0 -68', 'none', INK, 4)
    for x in (-76, 40): 
        for y in (-88, -72, -56): p.path(f'M{x} {y} L{x + 36} {y}', 'none', INK, 6)
    for x in (-60, -20, 20, 60): p.rect(x - 14, -28, 28, 14, DARK, INK, 4, 3)
    for x, y in ((-86, -98), (86, -98)): p.rivet(x, y)

def airflow(p, step):
    """Lamps that run along the brass strip while it works."""
    for i in range(6): p.circle(-65 + i * 26, 0, 5, '#3b454a' if step is None else CYAN if (i - step) % 3 == 0 else '#2f6f7c', INK, 3)


# --- deodorizer, 1 x 1: a fan behind a round grille, and a small lemon-green lamp ---
def deodorizer(p, on):
    p.rect(-60, -24, 34, 20, DARK); p.rect(26, -24, 34, 20, DARK)
    p.poly([(-84, -178), (-70, -192), (70, -193), (85, -178), (84, -32), (70, -18), (-69, -17), (-84, -32)], BODY)
    p.tone('M-80 -176 L-68 -188 L68 -189 L80 -176 L64 -169 L-64 -168 Z', LIGHT, .9); p.tone('M-80 -46 L80 -47 L80 -34 L68 -22 L-67 -21 L-80 -34 Z', SHADE, .9)
    p.circle(0, -110, 60, BRASS, INK, 6); p.circle(0, -110, 48, DARK, INK, 5)
    p.path('M-58 -34 L-22 -34', 'none', INK, 6); p.path('M-8 -34 L28 -34', 'none', INK, 6)
    p.circle(60, -36, 8, FUME if on else LAMP_OFF, INK, 4)
    for x, y in ((-70, -176), (70, -177), (-71, -34)): p.rivet(x, y)

def fan(p, turn, on, colour=FUME):
    """Four blades. A quarter of a turn looks like the start again."""
    for i in range(4):
        a = math.radians(turn + i * 90); b = a + .85
        x, y, u, v = 39 * math.cos(a), 39 * math.sin(a), 39 * math.cos(b), 39 * math.sin(b)
        p.path(f'M0 0 L{x:.1f} {y:.1f} A39 39 0 0 1 {u:.1f} {v:.1f} Z', colour if on else '#7d877f', INK, 4)
    p.circle(0, 0, 10, BRASS, INK, 4)


# --- air purifier, 1 x 1: a pale cabinet with a fan behind the round grille, and a gas gauge below ---
def airpurifier(p, on):
    p.rect(-66, -24, 34, 20, DARK); p.rect(32, -24, 34, 20, DARK)
    p.poly([(-80, -184), (-66, -196), (66, -197), (81, -184), (80, -30), (67, -18), (-66, -17), (-80, -30)], '#c3ced0')
    p.tone('M-76 -182 L-64 -192 L64 -193 L76 -182 L62 -175 L-62 -174 Z', '#e8eff0', .9); p.tone('M-76 -40 L76 -41 L76 -32 L65 -22 L-64 -21 L-76 -32 Z', '#8c9a9e', .9)
    p.circle(0, -124, 55, CYAN_D, INK, 6); p.circle(0, -124, 45, DARK, INK, 5)
    p.rect(-52, -60, 82, 26, GLASS, INK, 5, 12)
    p.tone('M-44 -54 L4 -54 L4 -40 L-44 -40 Z', FUME if on else '#46545a')
    p.circle(56, -47, 9, GREEN if on else LAMP_OFF, INK, 4)
    for x, y in ((-66, -180), (66, -181)): p.rivet(x, y)


# --- sensor, 1 x 1: a small meter with two marks, and a lamp that shows the signal ---
def sensor(p, state):
    """0 is off, 1 is red and 2 is green."""
    lamp, glow = ((LAMP_OFF, '#3a3f43'), ('#ff6a5a', '#7d2a24'), (GREEN, GREEN_D))[state]
    p.poly([(-62, -170), (-50, -182), (50, -183), (63, -170), (62, -30), (50, -18), (-49, -17), (-62, -30)], BODY)
    p.tone('M-58 -168 L-48 -178 L48 -179 L59 -168 L46 -161 L-46 -160 Z', LIGHT, .9); p.tone('M-58 -44 L58 -45 L58 -32 L48 -22 L-47 -21 L-58 -32 Z', SHADE, .9)
    p.rect(-46, -156, 38, 108, BRASS, INK, 6, 8); p.rect(-38, -148, 22, 92, GLASS, INK, 4, 4)
    h = (20, 74, 34)[state]; p.tone(f'M-36 {-58 - h} L-18 {-58 - h} L-18 -58 L-36 -58 Z', CYAN if state else '#46545a')
    p.path('M-8 -132 L6 -132 M-8 -78 L6 -78', 'none', INK, 6)
    p.circle(32, -104, 22, glow, INK, 6); p.circle(32, -104, 12, lamp, INK, 4)
    p.path('M14 -38 L48 -38', 'none', INK, 6)
    for x, y in ((-50, -170), (50, -171), (50, -60)): p.rivet(x, y)


# --- battery, 2 x 2: three places for cells, filled one by one as it is upgraded, a gauge for the charge and a lamp for the signal ---
def battery(p, on):
    p.rect(-176, -34, 58, 32, DARK); p.rect(118, -34, 58, 32, DARK)
    p.rect(-150, -396, 62, 32, BRASS); p.rect(20, -396, 62, 32, BRASS)
    p.poly([(-186, -350), (-166, -374), (164, -376), (187, -350), (184, -26), (-184, -22)], '#4f6b74')
    p.tone('M-180 -346 L-163 -368 L161 -370 L180 -348 L160 -336 L-160 -334 Z', '#8fb0b8', .9); p.tone('M-181 -66 L181 -68 L181 -30 L-181 -26 Z', '#37505a', .9)
    p.rect(-164, -322, 258, 246, '#20292d')
    for x in (-121, -35, 51): p.rect(x - 32, -96, 64, 14, SHADE, INK, 5, 3); p.path(f'M{x} -250 L{x} -150', 'none', '#3b474c', 6)
    p.rect(110, -300, 58, 236, DARK)
    for x, y in ((-170, -44), (170, -44)): p.rivet(x, y)
    for x in (-110, -66, -22, 22): p.path(f'M{x} -48 L{x + 26} -48', 'none', INK, 7)

def cell(p, glow, number):
    """Drawn around its middle."""
    body, dark, light = (('#c9a24a', '#8f7230', '#ecd28c'), ('#5f93b5', '#3f6a87', '#a8cee4'), ('#8a6bb0', '#614981', '#c3aae0'))[number]
    p.rect(-14, -116, 28, 20, BRASS, INK, 6, 4); p.rect(-34, -100, 68, 200, body, INK, 7, 10)
    p.tone('M-26 -88 L-14 -88 L-14 88 L-26 88 Z', light, .8); p.tone('M18 -90 L29 -90 L29 90 L18 90 Z', dark, .9)
    p.circle(0, 0, 27, DARK, INK, 5)
    p.poly([(5, -20), (-12, 4), (-1, 4), (-5, 20), (12, -5), (1, -5)], ('#5a666b', '#7fdcec', '#c8fbff')[glow], INK, 3)

def signal(p, on): p.circle(0, 0, 11, GREEN if on else LAMP_OFF, INK, 5)


# --- cooler, 1 x 1: a frosty cabinet with a fan; and the radiator, with ribs that glow ---
def cooler(p, on):
    p.rect(-66, -24, 34, 20, DARK); p.rect(32, -24, 34, 20, DARK)
    p.poly([(-84, -182), (-70, -195), (70, -196), (85, -182), (84, -32), (70, -18), (-69, -17), (-84, -32)], '#6f9fc0')
    p.tone('M-80 -180 L-68 -191 L68 -192 L80 -180 L64 -172 L-64 -171 Z', '#b9dcf0', .9); p.tone('M-80 -46 L80 -47 L80 -34 L68 -22 L-67 -21 L-80 -34 Z', '#4c7592', .9)
    p.circle(0, -116, 58, '#d8eef8', INK, 6); p.circle(0, -116, 46, DARK, INK, 5)
    for x, h in ((-62, 14), (-46, 22), (-30, 12), (34, 18), (50, 11)): p.poly([(x - 7, -52), (x + 7, -52), (x, -52 + h)], '#f2fbff', INK, 3)
    p.circle(64, -34, 7, CYAN if on else LAMP_OFF, INK, 4); p.path('M-20 -36 L24 -36', 'none', INK, 6)

def radiator(p, on):
    p.rect(-74, -28, 30, 24, DARK); p.rect(44, -28, 30, 24, DARK)
    p.rect(-88, -180, 176, 20, BRASS, INK, 6, 8); p.rect(-88, -46, 176, 20, BRASS, INK, 6, 8)
    p.circle(72, -36, 6, '#ff8a4a' if on else LAMP_OFF, INK, 3)

def ribs(p, heat):
    """0 is cold; 1 to 4 glow more and more."""
    colour = ('#8b9499', '#c27a5a', '#dc7a48', '#f08a3e', '#ffa648')[heat]
    for x in (-62, -31, 0, 31, 62): p.rect(x - 11, -62, 22, 124, colour, INK, 6, 8); p.tone(f'M{x - 5} -50 L{x - 1} -50 L{x - 1} 48 L{x - 5} 48 Z', '#ffffff', .35)


# --- wireless charger, 1 x 2: a coil on a stand, with rings of power around the ball on top ---
def charger(p, on):
    p.rect(-74, -26, 34, 24, DARK); p.rect(40, -26, 34, 24, DARK)
    p.poly([(-82, -128), (-66, -148), (66, -149), (83, -128), (82, -16), (-82, -14)], '#4f7f86')
    p.tone('M-77 -126 L-63 -143 L63 -144 L78 -126 L62 -119 L-62 -118 Z', '#a3ccd0', .9); p.tone('M-79 -46 L79 -48 L79 -20 L-79 -18 Z', '#3a6168', .85)
    p.rect(-50, -108, 100, 50, DARK, INK, 6, 7)
    p.poly([(8, -104), (-22, -80), (-4, -80), (-10, -62), (22, -87), (4, -87)], '#ffd75a' if on else LAMP_OFF, INK, 3)
    p.circle(58, -32, 8, GREEN if on else LAMP_OFF, INK, 4); p.path('M-60 -32 L-16 -32', 'none', INK, 6)
    p.rect(-15, -270, 30, 124, '#8b9499', INK, 6, 4)
    for y in (-166, -188, -210, -232): p.rect(-38, y - 9, 76, 18, BRASS, INK, 5, 9)
    p.circle(0, -290, 42, '#c9d2d6', INK, 7); p.tone('M-32 -276 A34 34 0 0 0 32 -276 A42 42 0 0 1 -32 -276', '#7d888d', .8)
    p.circle(0, -290, 20, CYAN if on else LAMP_OFF, INK, 5); p.tone('M-26 -306 A30 30 0 0 1 -6 -322 L-8 -314 A24 24 0 0 0 -20 -302 Z', '#ffffff', .6)

def waves(p, n):
    """Rings on their way out; -1 is none."""
    if n < 0: return
    for i in range(2):
        r = 52 + (n + i * 6) % 12 * 3.4
        for s in (-1, 1):
            a = [(s * r * math.cos(math.radians(t)), r * math.sin(math.radians(t))) for t in (-42, 42)]
            p.path(f'M{a[0][0]:.1f} {a[0][1]:.1f} A{r:.1f} {r:.1f} 0 0 {1 if s > 0 else 0} {a[1][0]:.1f} {a[1][1]:.1f}', 'none', CYAN, 7)


# --- suit return, 1 x 2: a cabinet with a suit on a hook behind glass ---
def suits(p, on):
    p.rect(-78, -24, 36, 22, DARK); p.rect(42, -24, 36, 22, DARK)
    p.poly([(-86, -368), (-70, -386), (70, -387), (87, -368), (86, -32), (70, -16), (-70, -15), (-86, -32)], '#7a6a9c')
    p.tone('M-82 -366 L-68 -382 L68 -383 L82 -366 L66 -358 L-66 -357 Z', '#b9add3', .9); p.tone('M-82 -48 L82 -49 L82 -34 L68 -20 L-68 -19 L-82 -34 Z', '#564a73', .9)
    p.rect(-66, -350, 132, 262, BRASS, INK, 6, 16); p.rect(-54, -338, 108, 238, '#2b3a40', INK, 5, 10)
    p.rect(-54, -334, 108, 14, '#8b9499', INK, 4, 3)
    p.path('M34 -54 L-20 -54 M-4 -70 L-22 -54 L-4 -38', 'none', INK, 14); p.path('M34 -54 L-20 -54 M-4 -70 L-22 -54 L-4 -38', 'none', CYAN if on else LAMP_OFF, 6)
    p.circle(62, -54, 8, GREEN if on else LAMP_OFF, INK, 4)
    for x, y in ((-74, -368), (74, -369)): p.rivet(x, y)

def hungsuit(p, cloth='#e8ecec', legs='#d9dfe0', trim='#c65f3f'):
    """Hangs from its middle top, 0 0 is the centre of the suit."""
    p.path('M0 -92 L0 -70', 'none', INK, 12); p.path('M0 -92 L0 -70', 'none', BRASS, 5)
    p.rect(-38, -18, 14, 56, trim, INK, 5, 5); p.rect(24, -18, 14, 56, trim, INK, 5, 5)
    p.rect(-21, 30, 18, 46, legs, INK, 5, 5); p.rect(3, 30, 18, 46, legs, INK, 5, 5)
    p.poly([(-28, -24), (28, -24), (24, 40), (-24, 40)], cloth); p.rect(-23, 18, 46, 9, trim, INK, 4)
    p.circle(0, -46, 27, cloth, INK, 6); p.rect(-18, -56, 36, 20, CYAN, INK, 4, 9)


# --- suit dock, 2 x 4: the suit hangs behind glass, with gauges for oxygen and fuel below ---
def suitdock(p, on, body='#7a6a9c', shade='#564a73', light='#b9add3'):
    p.rect(-170, -26, 70, 24, DARK); p.rect(100, -26, 70, 24, DARK)
    p.poly([(-182, -300), (-160, -322), (160, -323), (183, -300), (181, -36), (158, -16), (-158, -15), (-181, -36)], body)
    p.tone('M-177 -298 L-157 -317 L157 -318 L178 -298 L150 -288 L-150 -287 Z', light, .9); p.tone('M-177 -62 L177 -63 L177 -38 L156 -20 L-156 -19 L-177 -38 Z', shade, .9)
    p.rect(-150, -716, 300, 404, BRASS, INK, 7, 70); p.rect(-132, -698, 264, 376, '#2b3a40', INK, 6, 56)
    if on: p.tone('M-118 -640 Q-112 -686 -60 -688 L60 -688 Q112 -686 118 -640 L118 -334 L-118 -334 Z', '#3d6a74', .55)
    p.rect(-124, -345, 248, 22, '#8b9499', INK, 5, 5)
    p.poly([(-120, -716), (-98, -762), (98, -763), (121, -716)], body); p.tone('M-112 -722 L-94 -756 L94 -757 L104 -738 Z', light, .8)
    p.rect(-44, -786, 88, 26, DARK, INK, 6, 6)
    p.circle(0, -738, 11, GREEN if on else LAMP_OFF, INK, 5)
    for x in (-82, 82): p.circle(x, -176, 74, BRASS, INK, 7); p.circle(x, -176, 58, DARK, INK, 5)
    p.path('M-120 -52 L-30 -52 M-120 -40 L-60 -40', 'none', INK, 6)
    p.path('M34 -50 L66 -50 M58 -62 L72 -50 L58 -38', 'none', INK, 13); p.path('M34 -50 L66 -50 M58 -62 L72 -50 L58 -38', 'none', CYAN if on else LAMP_OFF, 6)
    p.circle(140, -50, 9, CYAN if on else LAMP_OFF, INK, 5)
    for x, y in ((-162, -292), (163, -293), (-162, -90), (163, -91)): p.rivet(x, y)

def suitdock_small(p, on):
    """1 x 3, with one gauge."""
    body, shade, light = '#5f86a8', '#456582', '#a3c3dc'
    p.rect(-72, -24, 36, 22, DARK); p.rect(36, -24, 36, 22, DARK)
    p.poly([(-87, -192), (-71, -208), (71, -209), (88, -192), (87, -32), (71, -15), (-71, -14), (-87, -32)], body)
    p.tone('M-83 -190 L-69 -204 L69 -205 L83 -190 L67 -182 L-67 -181 Z', light, .9); p.tone('M-83 -44 L83 -45 L83 -34 L69 -19 L-69 -18 L-83 -34 Z', shade, .9)
    p.rect(-78, -556, 156, 356, BRASS, INK, 6, 40); p.rect(-66, -544, 132, 332, '#2b3a40', INK, 5, 30)
    if on: p.tone('M-58 -510 Q-54 -538 -28 -539 L28 -539 Q54 -538 58 -510 L58 -228 L-58 -228 Z', '#3d6a74', .55)
    p.rect(-62, -234, 124, 18, '#8b9499', INK, 5, 4)
    p.poly([(-64, -552), (-50, -582), (50, -583), (65, -552)], body); p.tone('M-58 -557 L-47 -577 L47 -578 L54 -566 Z', light, .8)
    p.circle(0, -566, 8, GREEN if on else LAMP_OFF, INK, 4)
    p.circle(0, -112, 74, BRASS, INK, 7); p.circle(0, -112, 58, DARK, INK, 5)
    for x, y in ((-74, -186), (74, -187), (-74, -38), (74, -39)): p.rivet(x, y)

def dial(p, level, fuel):
    """Ten lamps around a bubble (oxygen), a drop (1, fuel) or a bolt (2, battery)."""
    colour = (CYAN, ORANGE, '#ffe066')[fuel]
    for i in range(10):
        a = math.radians(130 + i * 31); p.circle(round(43 * math.cos(a), 1), round(43 * math.sin(a), 1), 7, colour if i < level else '#3b454a', INK, 3)
    lit = colour if level else '#5b676c'
    if fuel == 2: p.poly([(6, -28), (-17, 5), (-3, 5), (-7, 28), (17, -6), (3, -6)], lit, INK, 4)
    elif fuel: p.path('M0 -25 C14 -6 20 2 20 10 A20 20 0 0 1 -20 10 C-20 2 -14 -6 0 -25 Z', lit, INK, 5)
    else: p.circle(-4, 4, 17, lit, INK, 5); p.circle(15, -16, 8, lit, INK, 4)

def bubbles(p, n):
    """Oxygen that rises past the suit, or the still glass."""
    for k, x in enumerate((-94, -76, 84, 100, -102, 74)):
        if n is not None: p.circle(x, 150 - (k * 97 + n * 25) % 300, 7 + k % 3 * 2, 'none', '#bff3f8', 4)
    p.scratch('M-98 -120 L-98 20 M-98 46 L-98 64', '#ffffff', 7)


# --- monitor, 1 x 1: a screen with a curve and bars ---
def monitor(p, state):
    """0 is off, 1 is well and 2 is a warning."""
    line, lamp = (('#46545a', LAMP_OFF), (CYAN, GREEN), ('#ff8a6a', '#ff6a5a'))[state]
    p.poly([(-26, -44), (26, -44), (40, -16), (-40, -16)], DARK)
    p.poly([(-88, -170), (-76, -184), (76, -185), (89, -170), (88, -56), (76, -42), (-76, -41), (-88, -56)], BODY)
    p.tone('M-84 -168 L-74 -180 L74 -181 L84 -168 L72 -162 L-72 -161 Z', LIGHT, .9); p.tone('M-84 -62 L84 -63 L84 -58 L74 -46 L-73 -45 L-84 -58 Z', SHADE, .9)
    p.rect(-74, -168, 148, 100, GLASS, INK, 6, 8)
    for i, h in enumerate((20, 34, 26, 44, 38)): p.tone(f'M{-62 + i * 26} -76 L{-62 + i * 26} {-76 - h} L{-46 + i * 26} {-76 - h} L{-46 + i * 26} -76 Z', line, .35)
    p.path('M-62 -106 L-36 -126 L-12 -114 L16 -146 L36 -132 L62 -152' if state < 2 else 'M-62 -152 L-36 -138 L-12 -144 L16 -116 L36 -108 L62 -88', 'none', line, 8)
    p.circle(70, -54, 7, lamp, INK, 4); p.path('M-70 -54 L-34 -54', 'none', INK, 5)


# --- carbon skimmer, 1 x 1: air goes in through the slats above and is washed behind the round window ---
def skimmer(p, on):
    body, shade, light = '#5f6f86', '#465469', '#93a5be'
    p.rect(-62, -24, 34, 20, DARK); p.rect(28, -24, 34, 20, DARK)
    p.poly([(-82, -176), (-68, -191), (68, -192), (83, -176), (82, -32), (69, -18), (-68, -17), (-82, -32)], body)
    p.tone('M-78 -174 L-66 -187 L66 -188 L78 -174 L64 -168 L-64 -167 Z', light, .9); p.tone('M-78 -44 L78 -45 L78 -34 L67 -22 L-66 -21 L-78 -34 Z', shade, .9)
    p.rect(-56, -180, 112, 30, DARK, INK, 5, 6)
    for x in (-38, -13, 12, 37): p.path(f'M{x - 6} -171 L{x + 6} -159', 'none', light, 6)
    p.circle(0, -88, 47, BRASS, INK, 6); p.circle(0, -88, 36, GLASS, INK, 5)
    p.circle(62, -34, 7, GREEN if on else LAMP_OFF, INK, 4)
    for x, y in ((-68, -140), (68, -141), (-68, -34)): p.rivet(x, y)


# --- cable ---
def cable(p, sides):
    ends = {'L': (-101, 0), 'R': (101, 0), 'U': (0, -101), 'D': (0, 101)}
    lines = ' '.join(f'M0 0 L{ends[s][0]} {ends[s][1]}' for s in sides)
    if p.b:
        for x, y in (ends[s] for s in sides):
            if y == 0: p.path(f'M{18 * (1 if x > 0 else -1)} -13 L{x} -13 M{18 * (1 if x > 0 else -1)} 13 L{x} 13', 'none', INK, 7)
            else: p.path(f'M-13 {18 * (1 if y > 0 else -1)} L-13 {y} M13 {18 * (1 if y > 0 else -1)} L13 {y}', 'none', INK, 7)
    elif sides:
        # Butt ends at the cell border, so two cells meet without a bulge.
        for colour, w in ((INK, 36), (SHADE, 25), (DARK, 13), (CYAN, 6)):
            p.o.append(f'<path d="{lines}" fill="none" stroke="{colour}" stroke-width="{w}"/>')
        for x, y in (ends[s] for s in sides):
            a, b = x * .62, y * .62
            p.rect(a - (6 if y == 0 else 19), b - (19 if y == 0 else 6), 12 if y == 0 else 38, 38 if y == 0 else 12, BRASS, INK, 5, 3)
    if set(sides) not in ({'L', 'R'}, {'U', 'D'}):
        p.rect(-25, -25, 50, 50, BRASS, INK, 7, 9); p.circle(0, 0, 11, CYAN, INK, 5)


# --- kanim ---
def sdbm(name):
    h = 0
    for c in name.lower(): h = (ord(c) + (h << 6) + (h << 16) - h) & 0xFFFFFFFF
    return h - (1 << 32) if h >= 1 << 31 else h

def text(s): return struct.pack('<i', len(s)) + s.encode()

class Kanim:
    """symbols: name -> [(width, height, svg)], drawn around their middle. anims: name -> [[(symbol, frame, x, y)]]."""
    def __init__(self, name): self.name, self.symbols, self.anims = name, {}, {}
    def symbol(self, name, w, h, *frames): self.symbols[name] = [(w, h, f) for f in frames]
    def anim(self, name, *frames): self.anims[name] = frames

    def pack(self):
        boxes = sorted(((w, h, s, i) for s, fr in self.symbols.items() for i, (w, h, _) in enumerate(fr)), key=lambda b: -b[1])
        for width in (256, 512, 1024, 2048):
            x = y = row = 0; self.place = {}
            for w, h, s, i in boxes:
                if x + w + 4 > width: x, y, row = 0, y + row, 0
                self.place[s, i] = (x + 2, y + 2); x += w + 4; row = max(row, h + 4)
            height = 64
            while height < y + row: height *= 2
            if height <= width: break
        self.size = (width, height)

    def write(self):
        self.pack(); w, h = self.size
        folder = os.path.join(OUT, self.name); os.makedirs(folder, exist_ok=True)
        body = ''.join(f'<svg x="{x}" y="{y}" width="{fw}" height="{fh}" viewBox="{-fw / 2} {-fh / 2} {fw} {fh}">{svg}</svg>'
                       for (s, i), (x, y) in self.place.items() for fw, fh, svg in [self.symbols[s][i]])
        render(f'<svg xmlns="http://www.w3.org/2000/svg" width="{w}" height="{h}">{body}</svg>', w, h, os.path.join(folder, self.name + '_0.png'))
        names = set()
        def h_(s): names.add(s); return struct.pack('<i', sdbm(s))
        out = b''
        for s, frames in self.symbols.items():
            out += h_(s) + h_(s) + struct.pack('<iii', 0, 0, len(frames))
            for i, (fw, fh, _) in enumerate(frames):
                x, y = self.place[s, i]
                out += struct.pack('<iii8f', i, 1, 0, 0, 0, fw, fh, x / w, y / h, (x + fw) / w, (y + fh) / h)
        table = lambda: struct.pack('<i', len(names)) + b''.join(struct.pack('<i', sdbm(n)) + text(n) for n in sorted(names))
        with open(os.path.join(folder, self.name + '_build.bytes'), 'wb') as f:
            f.write(b'BILD' + struct.pack('<iii', 10, len(self.symbols), sum(map(len, self.symbols.values()))) + text(self.name) + out + table())
        names.clear(); out = b''; elements = frames_ = most = 0
        for a, frames in self.anims.items():
            out += text(a) + h_(self.name) + struct.pack('<fi', 30.0, len(frames))
            for parts in frames:
                edges = [(x - self.symbols[s][i][0] / 2, y - self.symbols[s][i][1] / 2, x + self.symbols[s][i][0] / 2, y + self.symbols[s][i][1] / 2) for s, i, x, y in parts]
                x0, y0, x1, y1 = min(e[0] for e in edges), min(e[1] for e in edges), max(e[2] for e in edges), max(e[3] for e in edges)
                out += struct.pack('<4fi', (x0 + x1) / 2, (y0 + y1) / 2, x1 - x0, y1 - y0, len(parts))
                for s, i, x, y in parts:
                    out += h_(s) + struct.pack('<i', i) + h_(s) + struct.pack('<i11f', 0, 1, 1, 1, 1, 1, 0, 0, 1, x, y, 0)
                elements += len(parts); frames_ += 1; most = max(most, len(parts))
        with open(os.path.join(folder, self.name + '_anim.bytes'), 'wb') as f:
            f.write(b'ANIM' + struct.pack('<iiii', 5, elements, frames_, len(self.anims)) + out + struct.pack('<i', most) + table())

def render(svg, w, h, target):
    with tempfile.TemporaryDirectory() as tmp:
        page = os.path.join(tmp, 'a.html')
        with open(page, 'w', encoding='utf-8') as f: f.write(f'<body style="margin:0;overflow:hidden">{svg}</body>')
        if os.path.exists(target): os.remove(target)
        subprocess.run([EDGE, '--headless', '--disable-gpu', '--hide-scrollbars', '--force-device-scale-factor=1', '--default-background-color=00000000',
                        f'--user-data-dir={tmp}/profile', f'--window-size={w},{h}', f'--screenshot={os.path.abspath(target)}', 'file:///' + page.replace('\\', '/')],
                       check=True, capture_output=True, timeout=60)
    if not os.path.exists(target): raise SystemExit('Edge made no picture for ' + target)

def group(svg, dx=0, dy=0, k=1): return f'<g transform="translate({dx} {dy}) scale({k})">{svg}</g>'

def whole(name, w, h, bodies, extra, icon):
    """A building whose body is a symbol with the frames off and on. extra(on) lists the parts in front of it."""
    k = Kanim(name); off, on = (group(b(), 0, h / 2) for b in bodies)
    H = h + 30
    k.symbol('body', w + 20, H, off, on)
    k.symbol('place', w + 20, H, group(bodies[1](True), 0, h / 2) + icon(True))
    size = 230 / max(w, h)
    k.symbol('ui', 250, 250, group(on + icon(False), 0, 0, size))
    k.anim('place', [('place', 0, 0, -h / 2)])
    k.anim('ui', [('ui', 0, 0, -h / 2)])
    k.anim('off', [*extra(0), ('body', 0, 0, -h / 2)])
    return k


def build_all():
    made = []
    # The first part of a frame is drawn in front.
    k = whole('storagenetwork_controller', 400, 400, (art(controller, 0), art(controller, 1)),
              lambda on: [('meter_target', 0, 139, -182), ('core', 0, -29, -182)],
              lambda b: group(art(core, 2)(b), -29, 18) + group(art(gauge, 5)(b), 139, 18))
    k.symbol('core', 130, 130, *(art(core, g)() for g in range(4)))
    k.symbol('meter_target', 50, 230, art(gauge, 0)()); k.symbol('meter_level', 50, 230, *(art(gauge, i)() for i in range(11)))
    pulse = [1 + round(1 + math.sin(i / 60 * 2 * math.pi)) for i in range(60)]
    k.anim('on', *([('meter_target', 0, 139, -182), ('core', g, -29, -182), ('body', 1, 0, -200)] for g in pulse))
    k.anim('meter', *([('meter_level', i, 0, 0)] for i in range(11))); made.append(k)

    for name, colours, size, fill in (
            ('drive', STEEL, 1, lambda n: art(disks, n)), ('drive_large', LARGE, 2, lambda n: art(disks, n)),
            ('drive_huge', HUGE, 3, lambda n: art(rack, n)),
            *((f'drive_{size}{kind}', colours, number, lambda n, gas=kind == 'gas': art(tank, n, gas)) for kind in ('liquid', 'gas')
              for size, colours, number in (('', STEEL, 1), ('large_', LARGE, 2), ('huge_', HUGE, 3))),
            ('freezer', FROST, 1, lambda n: art(larder, n))):
        k = whole('storagenetwork_' + name, 200, 400, (art(drive, 0, colours, size), art(drive, 1, colours, size)),
                      lambda on: [('meter_target', 0, 0, -197)], lambda b, fill=fill: group(fill(5)(b), 0, 3))
        k.symbol('meter_target', 140, 270, fill(0)()); k.symbol('meter_level', 140, 270, *(fill(i)() for i in range(9)))
        k.anim('on', [('meter_target', 0, 0, -197), ('body', 1, 0, -200)])
        k.anim('meter', *([('meter_level', i, 0, 0)] for i in range(9))); made.append(k)

    k = whole('storagenetwork_feeder', 200, 400, (art(feeder, 0), art(feeder, 1)), lambda on: [], lambda b: '')
    k.anim('on', [('body', 1, 0, -200)]); made.append(k)

    k = whole('storagenetwork_terminal', 200, 400, (art(terminal, 0), art(terminal, 1)), lambda on: [('screen', 0, 0, -281)],
              lambda b: group(art(screen, 1)(b), 0, -81))
    k.symbol('screen', 140, 130, *(art(screen, s)() for s in range(3)))
    k.anim('on', *([('screen', 1 if i < 60 else 2, 0, -281), ('body', 1, 0, -200)] for i in range(120))); made.append(k)

    k = whole('storagenetwork_autocrafter', 200, 400, (art(autocrafter, 0), art(autocrafter, 1)),
              lambda on: [('small', 0, 34, -103), ('large', 0, -20, -132)],
              lambda b: group(art(gear, 8, 20, 22, '#c9d2d6', STEEL[1])(b), 34, 97) + group(art(gear, 10, 31, 0, BRASS, BRASS_D)(b), -20, 68))
    # A turn of one tooth looks like the start again.
    k.symbol('large', 90, 90, *(art(gear, 10, 31, i * 3, BRASS, BRASS_D)() for i in range(12)))
    k.symbol('small', 64, 64, *(art(gear, 8, 20, 22 - i * 3.75, '#c9d2d6', STEEL[1])() for i in range(12)))
    k.anim('on', *([('small', i // 4, 34, -103), ('large', i // 4, -20, -132), ('body', 1, 0, -200)] for i in range(48))); made.append(k)

    k = whole('storagenetwork_link', 200, 400, (art(link, 0), art(link, 1)),
              lambda on: [('portal', 0, 0, -290)], lambda b: group(art(portal, 0)(b), 0, -90))
    k.symbol('portal', 116, 116, art(portal, None)(), *(art(portal, i * 10)() for i in range(12)))
    k.anim('on', *([('portal', 1 + i // 3, 0, -290), ('body', 1, 0, -200)] for i in range(36))); made.append(k)

    for kind in MACHINES:
        window = (0, -51, -201)
        k = whole('storagenetwork_' + kind, 400, 400, (art(machine, 0, kind), art(machine, 1, kind)),
                  lambda on: [('work', *window)], lambda b, kind=kind: group(art(work, kind, 3)(b), -51, -1))
        k.symbol('work', 200, 200, *(art(work, kind, n)() for n in range(-1, 12)))
        idle = [('work', *window), ('body', 1, 0, -200)]
        for name in ('on', 'working_pre', 'working_pst', 'working_pst_complete'): k.anim(name, idle)
        k.anim('working_loop', *([('work', 1 + i // 4, -51, -201), ('body', 1, 0, -200)] for i in range(48))); made.append(k)

    for name, inward, fluid in [(n + ('_' + f if f else ''), n == 'importer', f) for f in (None, 'liquid', 'gas') for n in ('importer', 'exporter')]:
        k = whole('storagenetwork_' + name, 200, 200, (art(port, inward, 0, fluid), art(port, inward, 1, fluid)), lambda on: [], lambda b: '')
        k.anim('on', [('body', 1, 0, -100)]); made.append(k)

    # Both ways: the network puts in and takes out.
    k = whole('storagenetwork_external', 200, 200, (art(port, 2, 0), art(port, 2, 1)), lambda on: [], lambda b: '')
    k.anim('on', [('body', 1, 0, -100)]); made.append(k)

    k = whole('storagenetwork_suits', 200, 400, (art(suits, 0), art(suits, 1)), lambda on: [('suit', 0, 0, -222)], lambda b: group(art(hungsuit)(b), 0, -22))
    k.symbol('suit', 110, 210, art(hungsuit)())
    k.anim('on', [('suit', 0, 0, -222), ('body', 1, 0, -200)])
    k.anim('working_loop', *([('suit', 0, round(9 * math.sin(i / 36 * 2 * math.pi), 1), -222), ('body', 1, 0, -200)] for i in range(36))); made.append(k)

    atmo = ('#e9dfc4', '#d6caa9', '#4d8fc0'); lead = ('#8f9a8a', '#7d8878', '#d1a83c')
    for name, w, h, draw, colours, suit, size, hang, air, dials in (
            ('suitdock', 400, 800, suitdock, (), (), 1.9, -500, -510, ((0, -82, -176), (1, 82, -176))),
            ('suitdock_lead', 400, 800, suitdock, ('#75845c', '#566343', '#b4c396'), lead, 1.9, -500, -510, ((0, -82, -176), (2, 82, -176))),
            ('suitdock_atmo', 200, 600, suitdock_small, (), atmo, 1.35, -385, -385, ((0, 0, -112),))):
        gauges = [('meter_target' + '_2' * i, 0, x, y) for i, (_, x, y) in enumerate(dials)]
        hung, still, bubble = ('suit', 0, 0, hang), ('bubbles', 0, 0, air), size / 1.9 if w > 200 else .58
        k = whole('storagenetwork_' + name, w, h, (art(draw, 0, *colours), art(draw, 1, *colours)), lambda on, gauges=gauges: gauges,
                  lambda b, h=h, suit=suit, size=size, hang=hang, dials=dials: group(art(hungsuit, *suit)(b), 0, hang + h / 2, size)
                  + ''.join(group(art(dial, 7, fuel)(b), x, y + h / 2) for fuel, x, y in dials))
        k.symbol('suit', round(220 * size / 1.9), round(390 * size / 1.9), group(art(hungsuit, *suit)(), 0, 0, size))
        k.symbol('bubbles', round(250 * bubble), round(350 * bubble), *(group(art(bubbles, n)(), 0, 0, bubble) for n in (None, *range(12))))
        for i, (fuel, _, _) in enumerate(dials):
            k.symbol('meter_target' + '_2' * i, 110, 110, art(dial, 0, fuel)()); k.symbol('meter_level' + '_2' * i, 110, 110, *(art(dial, n, fuel)() for n in range(11)))
            k.anim(('meter', 'meter_fuel')[i], *([('meter_level' + '_2' * i, n, 0, 0)] for n in range(11)))
        on, off = ('body', 1, 0, -h / 2), ('body', 0, 0, -h / 2)
        for a in ('no_suit_pre', 'no_suit', 'no_suit_pst', 'awaiting_suit', 'on'): k.anim(a, [*gauges, still, on])
        for a in ('charging_pre', 'charging_pst', 'has_suit'): k.anim(a, [*gauges, still, hung, on])
        for a in ('no_o2_loop', 'not_charging_loop'): k.anim(a, [*gauges, still, hung, off])
        k.anim('charging_loop', *([*gauges, ('bubbles', 1 + i // 3, 0, air), hung, on] for i in range(36))); made.append(k)

    k = whole('storagenetwork_charger', 200, 400, (art(charger, 0), art(charger, 1)), lambda on: [], lambda b: group(art(waves, 2)(b), 0, -90))
    k.symbol('waves', 200, 200, *(art(waves, n)() for n in range(12)))
    k.anim('on', [('body', 1, 0, -200)])
    k.anim('working_loop', *([('waves', i // 3, 0, -290), ('body', 1, 0, -200)] for i in range(36))); made.append(k)

    for fluid in ('liquid', 'gas'):
        for inward, name in ((1, 'importer'), (0, 'exporter')):
            k = whole(f'storagenetwork_{name}_direct_{fluid}', 200, 200, (art(port, inward, 0, fluid, True), art(port, inward, 1, fluid, True)), lambda on: [], lambda b: '')
            k.anim('on', [('body', 1, 0, -100)]); made.append(k)

    window = (17, -124)
    k = whole('storagenetwork_sweeper_liquid', 200, 200, (art(sweeper, 0), art(sweeper, 1)), lambda on: [('water', 0, *window)],
              lambda b: group(art(slosh, 2)(b), 17, -24))
    k.symbol('water', 70, 70, art(slosh, None)(), *(art(slosh, i)() for i in range(12)))
    k.anim('on', [('water', 1, *window), ('body', 1, 0, -100)])
    k.anim('working_loop', *([('water', 1 + i // 4, *window), ('body', 1, 0, -100)] for i in range(48))); made.append(k)

    k = whole('storagenetwork_sweeper_item', 200, 200, (art(itemsweeper, 0), art(itemsweeper, 1)), lambda on: [('claw', 0, 0, -108)],
              lambda b: group(art(claw, 0, 1)(b), 0, -8))
    k.symbol('claw', 90, 100, art(claw, 0, 0)(), *(art(claw, i, 1)() for i in range(12)))
    k.anim('on', [('claw', 1, 0, -108), ('body', 1, 0, -100)])
    k.anim('working_loop', *([('claw', 1 + i // 4, 0, -108), ('body', 1, 0, -100)] for i in range(48))); made.append(k)

    k = whole('storagenetwork_farmtile', 200, 200, (art(farmtile, 0), art(farmtile, 1)), lambda on: [('lamps', 0, 0, -115)],
              lambda b: group(art(airflow, 0)(b), 0, -15))
    k.symbol('lamps', 160, 20, art(airflow, None)(), *(art(airflow, i)() for i in range(3)))
    k.anim('on', [('lamps', 0, 0, -115), ('body', 1, 0, -100)])
    k.anim('working_loop', *([('lamps', 1 + i // 8, 0, -115), ('body', 1, 0, -100)] for i in range(24))); made.append(k)

    k = whole('storagenetwork_deodorizer', 200, 200, (art(deodorizer, 0), art(deodorizer, 1)), lambda on: [('fan', 0, 0, -110)],
              lambda b: group(art(fan, 20, 1)(b), 0, -10))
    k.symbol('fan', 90, 90, art(fan, 20, 0)(), art(fan, 20, 1)(), *(art(fan, 20 + i * 11.25, 1)() for i in range(8)))
    k.anim('on', [('fan', 1, 0, -110), ('body', 1, 0, -100)])
    k.anim('working_loop', *([('fan', 2 + i // 2, 0, -110), ('body', 1, 0, -100)] for i in range(16))); made.append(k)

    k = whole('storagenetwork_airpurifier', 200, 200, (art(airpurifier, 0), art(airpurifier, 1)), lambda on: [('fan', 0, 0, -124)],
              lambda b: group(art(fan, 20, 1, CYAN)(b), 0, -24))
    k.symbol('fan', 90, 90, art(fan, 20, 0)(), art(fan, 20, 1, CYAN)(), *(art(fan, 20 + i * 11.25, 1, CYAN)() for i in range(8)))
    k.anim('on', [('fan', 1, 0, -124), ('body', 1, 0, -100)])
    k.anim('working_loop', *([('fan', 2 + i // 2, 0, -124), ('body', 1, 0, -100)] for i in range(16))); made.append(k)

    k = whole('storagenetwork_sensor', 200, 200, (art(sensor, 0), art(sensor, 2)), lambda on: [], lambda b: '')
    k.symbol('red', 220, 230, group(art(sensor, 1)(), 0, 100))
    k.anim('green', [('body', 1, 0, -100)]); k.anim('on', [('body', 1, 0, -100)]); k.anim('red', [('red', 0, 0, -100)]); made.append(k)

    places = [('cell1', -121, -200), ('cell2', -35, -200), ('cell3', 51, -200)]
    def cells(glow): return [('logicmeter_target', 0, 139, -330), ('meter_target', 0, 139, -182), *((name, glow, x, y) for name, x, y in places)]
    k = whole('storagenetwork_battery', 400, 400, (art(battery, 0), art(battery, 1)), lambda on: cells(0),
              lambda b: ''.join(group(art(cell, 1, i)(b), x, y + 200) for i, (_, x, y) in enumerate(places)) + group(art(gauge, 7)(b), 139, 18) + group(art(signal, 1)(b), 139, -130))
    for i, (name, _, _) in enumerate(places): k.symbol(name, 90, 250, *(art(cell, g, i)() for g in range(3)))
    k.symbol('meter_target', 50, 230, art(gauge, 0)()); k.symbol('meter_level', 50, 230, *(art(gauge, i)() for i in range(11)))
    k.symbol('logicmeter_target', 36, 36, art(signal, 0)()); k.symbol('logicmeter_lamp', 36, 36, art(signal, 0)(), art(signal, 1)())
    for name, glows in (('on', (0,)), ('working_pre', (1,)), ('working_loop', [1 + (i % 60 >= 40) for i in range(60)]), ('working_pst', (1,))):
        k.anim(name, *([*cells(g), ('body', 1, 0, -200)] for g in glows))
    k.anim('meter', *([('meter_level', i, 0, 0)] for i in range(11))); k.anim('logicmeter', *([('logicmeter_lamp', i, 0, 0)] for i in range(2))); made.append(k)

    k = whole('storagenetwork_cooler', 200, 200, (art(cooler, 0), art(cooler, 1)), lambda on: [('fan', 0, 0, -116)],
              lambda b: group(art(fan, 20, 1, CYAN)(b), 0, -16))
    k.symbol('fan', 90, 90, art(fan, 20, 0)(), art(fan, 20, 1, CYAN)(), *(art(fan, 20 + i * 11.25, 1, CYAN)() for i in range(8)))
    k.anim('on', [('fan', 1, 0, -116), ('body', 1, 0, -100)])
    k.anim('working_loop', *([('fan', 2 + i // 2, 0, -116), ('body', 1, 0, -100)] for i in range(16))); made.append(k)

    k = whole('storagenetwork_radiator', 200, 200, (art(radiator, 0), art(radiator, 1)), lambda on: [('ribs', 0, 0, -103)],
              lambda b: group(art(ribs, 3)(b), 0, -3))
    k.symbol('ribs', 170, 150, *(art(ribs, h)() for h in range(5)))
    k.anim('on', [('ribs', 0, 0, -103), ('body', 1, 0, -100)])
    k.anim('working_loop', *([('ribs', (1, 2, 3, 4, 4, 3, 2, 1)[i // 6], 0, -103), ('body', 1, 0, -100)] for i in range(48))); made.append(k)

    k = whole('storagenetwork_monitor', 200, 200, (art(monitor, 0), art(monitor, 1)), lambda on: [], lambda b: '')
    k.symbol('alarm', 220, 230, group(art(monitor, 2)(), 0, 100))
    k.anim('on', [('body', 1, 0, -100)]); k.anim('alarm', *([('alarm', 0, 0, -100) if i < 18 else ('body', 0, 0, -100)] for i in range(30))); made.append(k)

    window = (0, -88)
    k = whole('storagenetwork_skimmer', 200, 200, (art(skimmer, 0), art(skimmer, 1)), lambda on: [('water', 0, *window)],
              lambda b: group(art(slosh, 2)(b), 0, 12))
    k.symbol('water', 70, 70, art(slosh, None)(), *(art(slosh, i)() for i in range(12)))
    k.anim('on', [('water', 1, *window), ('body', 1, 0, -100)])
    k.anim('working_loop', *([('water', 1 + i // 4, *window), ('body', 1, 0, -100)] for i in range(48))); made.append(k)

    k = Kanim('storagenetwork_cable')
    sides = [''.join(s for i, s in enumerate('LRUD') if n >> i & 1) for n in range(16)]
    k.symbol('cable', 202, 202, *(art(cable, s)() for s in sides)); k.symbol('cable_place', 202, 202, *(art(cable, s)(True) for s in sides))
    k.symbol('ui', 250, 250, group(art(cable, 'LRU')(), 0, 20, 1.15))
    for i, s in enumerate(sides):
        k.anim(s or 'None', [('cable', i, 0, -100)]); k.anim((s or 'None') + '_place', [('cable_place', i, 0, -100)])
    k.anim('place', [('cable_place', 0, 0, -100)]); k.anim('off', [('cable', 0, 0, -100)]); k.anim('ui', [('ui', 0, 0, -100)]); made.append(k)
    return made


def preview(made, target):
    """A scene composed from the kanim data itself, so it also tests the positions."""
    kan = {k.name.split('_', 1)[1]: k for k in made}; out = []
    def show(name, anim, x, y, frame=0, meter=None):
        k = kan[name]
        for s, i, px, py in reversed(k.anims[anim][frame]):
            if s == 'meter_target' and meter is not None: s, i = 'meter_level', meter
            fw, fh, svg = k.symbols[s][i]; out.append(group(svg, x + px, y + py))
    out.append('<rect width="2200" height="1300" fill="#6d8078"/><rect y="500" width="2200" height="60" fill="#8b6f52"/><rect y="1000" width="2200" height="60" fill="#8b6f52"/>')
    for i in range(1, 9): show('cable', 'LR' if 1 < i < 8 else 'R' if i == 1 else 'LU', 100 + i * 200, 500)
    show('cable', 'UD', 1700, 300); show('cable', 'LD', 1700, 100)
    show('controller', 'on', 500, 500, 15, 6); show('drive', 'on', 900, 500, meter=5); show('drive', 'on', 1100, 500, meter=1)
    show('terminal', 'on', 1300, 500); show('importer', 'on', 300, 500); show('exporter', 'on', 1500, 500)
    out.append('<rect y="1300" width="2200" height="600" fill="#6d8078"/><rect y="1750" width="2200" height="60" fill="#8b6f52"/>')
    for i, (n, level) in enumerate((('drive', 5), ('drive_large', 5), ('drive_huge', 5), ('drive_liquid', 5), ('drive_gas', 5), ('autocrafter', None), ('link', None))): show(n, 'on', 110 + i * 190, 1750, meter=level)
    for i, n in enumerate(('importer', 'importer_liquid', 'importer_gas', 'exporter', 'exporter_liquid', 'exporter_gas')): show(n, 'on', 1480 + i % 3 * 240, 1500 + i // 3 * 230)
    show('controller', 'off', 300, 1000, meter=0); show('drive', 'off', 700, 1000, meter=0); show('terminal', 'off', 900, 1000)
    show('importer', 'off', 1100, 1000); show('exporter', 'off', 1100, 800)
    show('controller', 'place', 1400, 1000); show('drive', 'place', 1700, 1000); show('terminal', 'place', 1900, 1000); show('importer', 'place', 2100, 1000); show('cable', 'LRU_place', 2100, 800)
    out.append('<rect y="1860" width="2200" height="500" fill="#6d8078"/><rect y="2270" width="2200" height="60" fill="#8b6f52"/>')
    bigger = [f'drive_{size}_{kind}' for kind in ('liquid', 'gas') for size in ('large', 'huge')]
    for i, n in enumerate(('importer_direct_liquid', 'importer_direct_gas')): show(n, 'on', 2110, 1500 + i * 230)
    for i, n in enumerate(bigger): show(n, 'on', 110 + i * 190, 2270, meter=5 + i % 2); show(n, 'ui', 950 + i * 160, 2190); show(n, 'place', 1650 + i * 150, 2270)
    for i, n in enumerate(n for n in kan if n not in bigger and 'direct' not in n and n not in MACHINES): show(n, 'ui', 90 + i * 135, 1290 if n.startswith(('importer', 'exporter', 'cable')) else 1390)
    out.append('<rect y="2360" width="2200" height="960" fill="#6d8078"/><rect y="2800" width="2200" height="60" fill="#8b6f52"/><rect y="3260" width="2200" height="60" fill="#8b6f52"/>')
    for i, n in enumerate(MACHINES):
        show(n, 'working_loop', 240 + i * 440, 2800, 13); show(n, 'off', 240 + i * 440, 3260); show(n, 'ui', 1950, 2520 + i * 200)
    for i, n in enumerate(('exporter_direct_liquid', 'exporter_direct_gas')): show(n, 'on', 900 + i * 200, 2240)
    show('sweeper_liquid', 'working_loop', 1700, 2240, 13); show('sweeper_liquid', 'off', 1900, 2240); show('sweeper_liquid', 'ui', 2080, 2240)
    out.append('<rect y="3320" width="2200" height="2040" fill="#6d8078"/>')
    for i, (a, f) in enumerate((('working_loop', 24), ('working_loop', 0), ('off', 0), ('ui', 0), ('place', 0))): show('sweeper_item', a, 200 + i * 250, 3960, f)
    for i, a in enumerate(('on', 'alarm', 'off', 'ui', 'place')): show('monitor', a, 200 + i * 250, 4260, 0)
    for j, kind in enumerate(('cooler', 'radiator')):
        for i, (a, f) in enumerate((('working_loop', 15), ('on', 0), ('off', 0), ('ui', 0), ('place', 0))): show(kind, a, 200 + i * 250, 4520 + j * 260, f)
    for i, (a, f) in enumerate((('working_loop', 45), ('on', 0), ('ui', 0), ('place', 0))): show('battery', a, 300 + i * 450, 5280, f, 7 if a == 'working_loop' else None)
    for i, (a, f) in enumerate((('working_loop', 8), ('off', 0), ('ui', 0), ('place', 0))): show('generator', a, 1400 + i % 2 * 440, 3560 + i // 2 * 420, f)
    show('airpurifier', 'working_loop', 300, 3500, 5); show('airpurifier', 'off', 550, 3500); show('airpurifier', 'ui', 800, 3500); show('airpurifier', 'place', 1050, 3500); show('deodorizer', 'on', 1300, 3500)
    show('external', 'on', 1300, 2240); show('external', 'off', 1500, 2240)
    show('smelter', 'place', 1950, 3500)
    out.append('<rect y="5340" width="2200" height="460" fill="#6d8078"/>')
    for i, (a, f) in enumerate((('working_loop', 4), ('working_loop', 18), ('off', 0), ('ui', 0), ('place', 0))): show('press', a, 240 + i * 430, 5780, f)
    out.append('<rect y="5800" width="2200" height="440" fill="#6d8078"/>')
    for i, (a, f) in enumerate((('working_loop', 4), ('working_loop', 20), ('on', 0), ('off', 0), ('ui', 0), ('place', 0))): show('charger', a, 200 + i * 330, 6220, f)
    out.append('<rect y="6240" width="2200" height="440" fill="#6d8078"/>')
    for i, (a, f) in enumerate((('working_loop', 9), ('working_loop', 27), ('on', 0), ('off', 0), ('ui', 0), ('place', 0))): show('suits', a, 200 + i * 330, 6660, f)
    out.append('<rect y="6680" width="2200" height="900" fill="#6d8078"/>')
    for i, a in enumerate(('charging_loop', 'no_suit', 'not_charging_loop', 'ui', 'place')): show('suitdock', a, 240 + i * 430, 7540)
    out.append('<rect y="7580" width="2200" height="1600" fill="#6d8078"/>')
    for i, a in enumerate(('charging_loop', 'no_suit', 'not_charging_loop', 'ui', 'place')): show('suitdock_lead', a, 240 + i * 430, 8440); show('suitdock_atmo', a, 240 + i * 430, 9120)
    out.append('<rect y="9180" width="2200" height="1400" fill="#6d8078"/>')
    for j, kind in enumerate(('refinery', 'electrolyzer')):
        for i, (a, f) in enumerate((('working_loop', 4), ('working_loop', 22), ('off', 0), ('ui', 0), ('place', 0))): show(kind, a, 240 + i * 430, 9620 + j * 440, f)
    for i, a in enumerate(('on', 'off', 'ui', 'place')): show('freezer', a, 140 + i * 260, 10520, 0, (6, 0)[a != 'on'] if a in ('on', 'off') else None); show('feeder', a, 1240 + i * 260, 10520)
    out.append('<rect y="10580" width="2200" height="460" fill="#6d8078"/>')
    for i, (a, f) in enumerate((('working_loop', 4), ('working_loop', 22), ('off', 0), ('ui', 0), ('place', 0))): show('fossilminer', a, 240 + i * 430, 11000, f)
    render(f'<svg xmlns="http://www.w3.org/2000/svg" width="1100" height="5520" viewBox="0 0 2200 11040">{"".join(out)}</svg>', 1100, 5520, target)


if __name__ == '__main__':
    made = build_all()
    with ThreadPoolExecutor(5) as pool: list(pool.map(Kanim.write, made))
    for k in made: print(k.name, *k.size)
    if len(sys.argv) > 1: preview(made, sys.argv[1])
