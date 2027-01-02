"""Draws the picture for the Steam Workshop. Run: python make_cover.py ../steam/cover.png"""
import sys
from kanim import *
from make_art import LANES, cable, plug, port

W, CELL = 1024, 256
S = CELL / 200


def words(y, size, content, fill='#f4ecd6', spacing=0):
    return (f'<text x="{W / 2}" y="{y}" text-anchor="middle" font-family="Arial Black, Arial" font-weight="900" font-size="{size}" '
            f'letter-spacing="{spacing}" fill="{fill}" stroke="{INK}" stroke-width="{size * .16}" stroke-linejoin="round" paint-order="stroke">{content}</text>')


def cover(target):
    out = ['<defs><radialGradient id="g" cx=".5" cy=".5" r=".75"><stop offset="0" stop-color="#8a8497"/><stop offset="1" stop-color="#3a3848"/></radialGradient></defs>',
           f'<rect width="{W}" height="{W}" fill="url(#g)"/>']
    # Tiles of a base at the top and bottom, so the cable hangs in a room.
    for y in (0, W - 56):
        for x in range(0, W, 128):
            out.append(f'<rect x="{x + 3}" y="{y + 3}" width="122" height="50" rx="8" fill="#56525f" stroke="{INK}" stroke-width="6"/>'
                       f'<path d="M{x + 16} {y + 14} L{x + 80} {y + 14}" stroke="#7d788a" stroke-width="5" stroke-linecap="round"/>')
    top, low = 468, 468 + CELL
    for i in range(4):
        x = CELL * (i + .5)
        out.append(group(art(cable, 'LRD')(), x, top, S))
        out.append(group(art(cable, 'U')(), x, low, S))
        out.append(group(art((plug, port, port, plug)[i], i)(), x, low, S * 1.15))
    out.append(words(222, 142, 'MULTI-WIRE', spacing=-4))
    out.append(words(306, 54, ''.join(f'<tspan fill="{c}">{t}</tspan>' for t, c in zip(('FOUR ', 'CIRCUITS, ', 'ONE ', 'CABLE'), LANES))))
    out.append(words(926, 54, 'PLUGS RIGHT INTO MACHINES'))
    render(f'<svg xmlns="http://www.w3.org/2000/svg" width="{W}" height="{W}" viewBox="0 0 {W} {W}">{"".join(out)}</svg>', W, W, target)


if __name__ == '__main__': cover(sys.argv[1])
