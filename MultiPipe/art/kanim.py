"""Drawing and kanim tools, taken from StorageNetwork/art/make_art.py.

Everything is SVG, rendered by headless Edge. One cell is 200 x 200 units; x = 0 is the middle of the building, y = 0 the
floor, and up is negative.
"""
import os, struct, subprocess, tempfile

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, '..', 'anim', 'assets')
EDGE = r'C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe'

INK, BODY, SHADE, LIGHT, DARK = '#1d1b20', '#74868c', '#566469', '#9db0b3', '#2c3338'
BRASS, BRASS_D = '#b88f52', '#8a6737'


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
