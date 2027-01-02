"""Draws the picture for the Steam Workshop. Run: python make_cover.py ../steam/cover.png"""
import math
import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'MultiPipe', 'art'))
from kanim import INK, render

W = 1024
FLOOR_LEFT, FLOOR_RIGHT = 860, 700
SIZE = 310


def words(y, size, content, fill='#f4ecd6', spacing=0):
    return (f'<text x="{W / 2}" y="{y}" text-anchor="middle" font-family="Arial Black, Arial" font-weight="900" font-size="{size}" '
            f'letter-spacing="{spacing}" fill="{fill}" stroke="{INK}" stroke-width="{size * .16}" stroke-linejoin="round" paint-order="stroke">{content}</text>')


def gear(x, y, r, fill):
    teeth = ''.join(f'<rect x="{-r * .2}" y="{-r * 1.3}" width="{r * .4}" height="{r * .6}" rx="4" transform="rotate({a})"/>' for a in range(0, 360, 45))
    return (f'<g transform="translate({x} {y})" fill="{fill}" stroke="{INK}" stroke-width="7" stroke-linejoin="round">{teeth}<circle r="{r}"/>'
            f'<circle r="{r * .35}" fill="#35505a"/></g>')


def machine(x, floor):
    """A machine with its contents: a window with gears, a shelf with goods, and lamps."""
    s = SIZE
    goods = ''.join(f'<path d="M{34 + i * 62} 262 l10 -32 h32 l10 32 z" fill="{c}" stroke="{INK}" stroke-width="7" stroke-linejoin="round"/>' for i, c in enumerate(('#ffd646', '#6ee1ff', '#82dc5a')))
    lamps = ''.join(f'<circle cx="267" cy="{62 + i * 42}" r="12" fill="{c}" stroke="{INK}" stroke-width="6"/>' for i, c in enumerate(('#82dc5a', '#82dc5a', '#ffd646')))
    return (f'<g transform="translate({x} {floor - s})">'
            f'<rect x="30" y="{s - 22}" width="44" height="22" fill="#6b5a4c" stroke="{INK}" stroke-width="8"/><rect x="{s - 74}" y="{s - 22}" width="44" height="22" fill="#6b5a4c" stroke="{INK}" stroke-width="8"/>'
            f'<rect x="92" y="-26" width="70" height="40" rx="8" fill="#a8744a" stroke="{INK}" stroke-width="9"/>'
            f'<rect x="6" y="6" width="{s - 12}" height="{s - 26}" rx="26" fill="#d9a066" stroke="{INK}" stroke-width="12"/>'
            f'<path d="M30 24 h{s - 76}" stroke="#f0c692" stroke-width="10" stroke-linecap="round"/>'
            f'<rect x="28" y="42" width="208" height="134" rx="18" fill="#35505a" stroke="{INK}" stroke-width="9"/>'
            + gear(96, 112, 32, '#c9d4cf') + gear(172, 116, 25, '#9fb0ab') +
            f'<rect x="22" y="196" width="206" height="70" rx="10" fill="#7a5334" stroke="{INK}" stroke-width="8"/>{goods}{lamps}</g>')


def ghost(x, floor):
    """Where it stood, as on a blueprint."""
    s = SIZE
    line = 'fill="none" stroke="#cfe9f5" stroke-width="9" stroke-dasharray="26 17" stroke-linecap="round"'
    return (f'<g transform="translate({x} {floor - s})" opacity=".8"><rect x="6" y="6" width="{s - 12}" height="{s - 14}" rx="26" fill="#cfe9f5" opacity=".16"/>'
            f'<rect x="6" y="6" width="{s - 12}" height="{s - 14}" rx="26" {line}/><rect x="28" y="42" width="208" height="134" rx="18" {line}/></g>')


def tiles(x, y, count):
    return ''.join(f'<rect x="{x + i * 104}" y="{y}" width="104" height="64" rx="8" fill="{"#8b95a0" if i % 2 else "#97a2ad"}" stroke="{INK}" stroke-width="10"/>'
                   f'<path d="M{x + i * 104 + 18} {y + 18} h66" stroke="#c3ccd4" stroke-width="7" stroke-linecap="round"/>' for i in range(count))


def arrow():
    # A curve from above the old place to the side of the new one, and the head along its end.
    x0, y0, x1, y1, x2, y2 = 235, 515, 285, 335, 508, 428
    angle = math.degrees(math.atan2(y2 - y1, x2 - x1))
    path = f'M{x0} {y0} Q{x1} {y1} {x2} {y2}'
    head = f'<path transform="translate({x2} {y2}) rotate({angle})" d="M-8 -46 L62 0 L-8 46 Z" fill="#ffd646" stroke="{INK}" stroke-width="12" stroke-linejoin="round"/>'
    return (f'<path d="{path}" fill="none" stroke="{INK}" stroke-width="52" stroke-linecap="round"/>{head}'
            f'<path d="{path}" fill="none" stroke="#ffd646" stroke-width="28" stroke-linecap="round"/>')


def cover(target):
    out = ['<defs><radialGradient id="g" cx=".5" cy=".5" r=".75"><stop offset="0" stop-color="#7f968c"/><stop offset="1" stop-color="#3b4a48"/></radialGradient></defs>',
           f'<rect width="{W}" height="{W}" fill="url(#g)"/>',
           tiles(-20, FLOOR_LEFT, 5), tiles(548, FLOOR_RIGHT, 5),
           ghost(80, FLOOR_LEFT), machine(620, FLOOR_RIGHT), arrow(),
           words(160, 112, 'MOVE BUILDING', spacing=-4),
           words(246, 46, '<tspan fill="#ffd646">CONTENTS </tspan><tspan fill="#6ee1ff">AND SETTINGS </tspan><tspan fill="#82dc5a">INCLUDED</tspan>'),
           words(990, 46, 'NO NEED TO TEAR IT DOWN')]
    render(f'<svg xmlns="http://www.w3.org/2000/svg" width="{W}" height="{W}" viewBox="0 0 {W} {W}">{"".join(out)}</svg>', W, W, target)


if __name__ == '__main__': cover(sys.argv[1])
