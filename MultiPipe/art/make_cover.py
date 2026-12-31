"""Draws the picture for the Steam Workshop. Run: python make_cover.py ../steam/cover.png"""
import sys
from kanim import *
from make_art import LANES, SIZES, pipe, port

W, CELL = 1024, 256
S = CELL / 200


def words(y, size, content, fill='#f4ecd6', spacing=0):
    return (f'<text x="{W / 2}" y="{y}" text-anchor="middle" font-family="Arial Black, Arial" font-weight="900" font-size="{size}" '
            f'letter-spacing="{spacing}" fill="{fill}" stroke="{INK}" stroke-width="{size * .16}" stroke-linejoin="round" paint-order="stroke">{content}</text>')


def cover(target):
    out = ['<defs><radialGradient id="g" cx=".5" cy=".5" r=".75"><stop offset="0" stop-color="#7f968c"/><stop offset="1" stop-color="#3b4a48"/></radialGradient></defs>',
           f'<rect width="{W}" height="{W}" fill="url(#g)"/>']
    # Tiles of a base at the top and bottom, so the pipe hangs in a room.
    for y in (0, W - 56):
        for x in range(0, W, 128):
            out.append(f'<rect x="{x + 3}" y="{y + 3}" width="122" height="50" rx="8" fill="#56625f" stroke="{INK}" stroke-width="6"/>'
                       f'<path d="M{x + 16} {y + 14} L{x + 80} {y + 14}" stroke="#7d8c88" stroke-width="5" stroke-linecap="round"/>')
    _, width, trim = SIZES[2]
    top, low = 468, 468 + CELL
    for i in range(4):
        x = CELL * (i + .5)
        out.append(group(art(pipe, ('LRD', 'LD', 'RD', 'LRD')[i], width, trim, i > 1)(), x, top, S))
        out.append(group(art(pipe, 'U', width, trim, i > 1)(), x, low, S))
        out.append(group(art(port, (True, None, None, False)[i], i, i > 1)(), x, low, S * 1.05))
    # Drops in the lanes, as in the game. None in the middle, where liquid ends and gas begins.
    for i in (0, 1, 3, 4):
        for lane, colour in enumerate(('#ffd9d5', '#dcebff', '#ddffe2', '#fff3c4')):
            x = CELL * i + (-14, 10, -6, 16)[lane]; y = top + (-22.5, -7.5, 7.5, 22.5)[lane] * width * S
            out.append(f'<rect x="{x - 15}" y="{y - 6}" width="30" height="12" rx="6" fill="{colour}" stroke="{INK}" stroke-width="3"/>')
    out.append(words(222, 142, 'MULTI-PIPE', spacing=-2))
    spans = ''.join(f'<tspan fill="{c}">{t}</tspan>' for t, c in zip(('FOUR ', 'CHANNELS, ', 'ONE ', 'PIPE'), LANES))
    out.append(words(306, 54, spans))
    out.append(words(926, 54, 'LIQUID AND GAS'))
    render(f'<svg xmlns="http://www.w3.org/2000/svg" width="{W}" height="{W}" viewBox="0 0 {W} {W}">{"".join(out)}</svg>', W, W, target)


if __name__ == '__main__': cover(sys.argv[1])
