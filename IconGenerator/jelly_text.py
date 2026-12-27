# Draws the word Roblob as red jelly, to match the icon. Needs numpy, scipy and pillow.
# python IconGenerator/jelly_text.py OUT.png [WORD]
import sys
import numpy as np
from PIL import Image, ImageDraw, ImageFont
from scipy.ndimage import distance_transform_edt as edt, gaussian_filter as blur, map_coordinates

word = sys.argv[2] if len(sys.argv) > 2 else 'Roblob'
H = 640
font = ImageFont.truetype('seguibl.ttf', 430)
turn, lift, grow = [-5, 4, -3, 5, -4, 4], [0, 10, -6, 6, 8, -6], [1.04, 1, 1.03, 1.02, 1, 1.05]

mask = Image.new('L', (3000, H)); x = 90
for i, ch in enumerate(word):
    l, t, r, b = font.getbbox(ch); g = Image.new('L', (700, H)); ImageDraw.Draw(g).text((150, 500), ch, font=font, fill=255, anchor='ls')
    k = i % len(turn); s = grow[k]
    g = g.rotate(turn[k], Image.BICUBIC, center=(150 + (r + l) / 2, 380)).transform(g.size, Image.AFFINE, (1 / s, 0, 0, 0, 1 / s, 500 * (1 - 1 / s) - lift[k]), Image.BICUBIC)
    box = g.getbbox(); mask.paste(255, (int(x - box[0]), 0), g); x += box[2] - box[0] + 14
W = int(x + 76); m = np.asarray(mask.crop((0, 0, W, H))) / 255.
yy, xx = np.mgrid[0:H, 0:W].astype(float)
m = map_coordinates(m, [yy + 7 * np.sin(xx / 95 + 1), xx + 6 * np.sin(yy / 70)], order=1)

def sdf(a): return edt(a > .5) - edt(a <= .5)
def smooth(a, b, x): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)
d = sdf(sdf(m) > 20) + 20 + 13          # corners rounded off, then puffed up
d = blur(d, 5); alpha = smooth(-1.5, 1.5, d)

height = blur(np.sqrt(1 - (1 - np.clip(d / 58, 0, 1)) ** 2), 7)
gy, gx = np.gradient(height); n = np.dstack([-gx * 55, -gy * 55, np.ones_like(gx)]); n /= np.linalg.norm(n, axis=2, keepdims=True)
up, down = np.clip(-n[..., 1], 0, 1), np.clip(n[..., 1], 0, 1)
v = np.clip((yy - 120) / 400, 0, 1)

deep, body, glow = np.array([168, 8, 18.]), np.array([236, 34, 32.]), np.array([255, 128, 104.])
c = np.ones((H, W, 3)) * body
c += (deep - c) * (up * .35)[..., None]
c += (glow - c) * (down * .85)[..., None]
c += (glow - c) * (v * .18)[..., None]
c += (deep - c) * (smooth(9, 0, d) * .55)[..., None]
shine = smooth(9, 17, d) * smooth(34, 24, d) * smooth(.30, .75, up)       # wet streak along the top of every letter
c += (255 - c) * (shine * .85)[..., None]
spec = np.clip((n * np.array([-.42, -.60, .68])).sum(2), 0, 1) ** 26 * smooth(5, 14, d)
c += (255 - c) * (spec * .45)[..., None]
rng = np.random.default_rng(4); left = 14
while left:
    a, b, r = rng.uniform(40, W - 40), rng.uniform(230, 540), rng.uniform(6, 12)
    if d[int(b), int(a)] < 26: continue
    q = np.hypot(xx - a, yy - b) / r
    c += (np.array([255, 180, 160.]) - c) * (smooth(1.1, .9, q) * smooth(.4, .95, q) * .55)[..., None]
    c += (255 - c) * (smooth(.45, .2, np.hypot(xx - a + r * .35, yy - b + r * .35) / r) * .9)[..., None]; left -= 1

im = Image.fromarray(np.dstack([np.clip(c, 0, 255), alpha * 255]).round().astype('uint8'), 'RGBA'); im = im.crop(im.getbbox())
h = 192; im.convert('RGBa').resize((round(im.width * h / im.height), h), Image.LANCZOS).convert('RGBA').save(sys.argv[1], optimize=True)
