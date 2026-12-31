"""Draws the picture for the Steam Workshop. Run: python make_cover.py ../steam/cover.png"""
import base64
import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'MultiPipe', 'art'))
from kanim import INK, render

W = 1024
HERE = os.path.dirname(os.path.abspath(__file__))
# The map in screenshot.png (a real base): left, top, width and height of the part shown, and how much it is enlarged.
SHOT_W, SHOT_H = 306, 425
CUT_X, CUT_Y, CUT_W, CUT_H, SCALE = 18, 200, 182, 109, 4.8
LEFT, TOP = (W - CUT_W * SCALE) / 2, 376


def words(y, size, content, fill='#f4ecd6', spacing=0):
    return (f'<text x="{W / 2}" y="{y}" text-anchor="middle" font-family="Arial Black, Arial" font-weight="900" font-size="{size}" '
            f'letter-spacing="{spacing}" fill="{fill}" stroke="{INK}" stroke-width="{size * .16}" stroke-linejoin="round" paint-order="stroke">{content}</text>')


def cover(target):
    out = ['<defs><radialGradient id="g" cx=".5" cy=".5" r=".75"><stop offset="0" stop-color="#7f968c"/><stop offset="1" stop-color="#3b4a48"/></radialGradient></defs>',
           f'<rect width="{W}" height="{W}" fill="url(#g)"/>']
    w, h = CUT_W * SCALE, CUT_H * SCALE
    with open(os.path.join(HERE, 'screenshot.png'), 'rb') as f: shot = base64.b64encode(f.read()).decode()
    # The window, with the same title bar as in the game.
    out.append(f'<rect x="{LEFT - 12}" y="{TOP - 62}" width="{w + 24}" height="{h + 74}" rx="14" fill="#303443" stroke="{INK}" stroke-width="12"/>'
               f'<rect x="{LEFT - 6}" y="{TOP - 56}" width="{w + 12}" height="50" rx="8" fill="#7f3d5e"/>'
               f'<path d="M{LEFT + 12} {TOP - 42} h150" stroke="#b0708f" stroke-width="7" stroke-linecap="round"/>'
               f'<path d="M{LEFT + w - 40} {TOP - 31} h22" stroke="#f4ecd6" stroke-width="8" stroke-linecap="round"/>')
    out.append(f'<svg x="{LEFT}" y="{TOP}" width="{w}" height="{h}" viewBox="{CUT_X} {CUT_Y} {CUT_W} {CUT_H}">'
               f'<image href="data:image/png;base64,{shot}" width="{SHOT_W}" height="{SHOT_H}" style="image-rendering:pixelated;filter:brightness(1.3)"/></svg>')
    # Mouse pointer.
    out.append(f'<path transform="translate({LEFT + (153 - CUT_X) * SCALE} {TOP + (277 - CUT_Y) * SCALE}) scale(1.7)" d="M0 0 L0 50 L12 39 L20 57 L30 53 L22 35 L38 35 Z" fill="#f4ecd6" stroke="{INK}" stroke-width="6" stroke-linejoin="round"/>')
    out.append(words(186, 160, 'MINIMAP', spacing=-2))
    out.append(words(276, 50, '<tspan fill="#ffd646">CLICK </tspan><tspan fill="#6ee1ff">TO MOVE </tspan><tspan fill="#82dc5a">THE CAMERA</tspan>'))
    out.append(words(980, 46, 'EASY ON THE FRAME RATE'))
    render(f'<svg xmlns="http://www.w3.org/2000/svg" width="{W}" height="{W}" viewBox="0 0 {W} {W}">{"".join(out)}</svg>', W, W, target)


if __name__ == '__main__': cover(sys.argv[1])
