# Draws the Roblob icon: the classic red R inside a wobbly red jelly blob.
# python IconGenerator/jelly_icon.py OUTFOLDER [R|square]
import sys, io, struct
import numpy as np
from PIL import Image, ImageDraw

N = 1024
yy, xx = np.mgrid[0:N, 0:N].astype(float)
u, v = (xx + .5) / N * 2 - 1, (yy + .5) / N * 2 - 1

def blur(a, r):
    f = np.exp(-2 * (np.pi * r * np.fft.rfftfreq(N)) ** 2)
    for _ in range(2): a = np.fft.irfft(np.fft.rfft(a, axis=1) * f, N, axis=1).T
    return a
def smooth(a, b, x): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)
def poly(points):
    im = Image.new('L', (N, N)); ImageDraw.Draw(im).polygon([(x * N, y * N) for x, y in points], fill=255)
    return np.asarray(im) / 255.

def blob():
    # slumped jelly: wide at the bottom, soft bumps all round
    a = np.arctan2(v + .02, u); r = np.hypot(u, v + .02)
    edge = .845 + .035 * np.sin(3 * a + .6) + .028 * np.sin(5 * a - .9) + .016 * np.sin(7 * a + 2.1) + .05 * np.abs(np.sin(2 * a)) ** 1.5 + .02 * np.sin(a)
    return (edge - r)

def classic_r():
    out = poly([(.30, .285), (.655, .235), (.725, .43), (.69, .485), (.555, .51), (.735, .735), (.535, .755), (.44, .53), (.425, .53), (.445, .75), (.315, .73)])
    return np.clip(out - poly([(.40, .365), (.515, .355), (.525, .43), (.41, .445)]), 0, 1)

def square():
    c, s = np.cos(.26), np.sin(.26); x, y = u * c + v * s, -u * s + v * c
    return ((np.maximum(abs(x), abs(y)) < .43) & (np.maximum(abs(x), abs(y)) > .115)).astype(float)

def draw(mark, small=False):
    d = blob(); alpha = smooth(-.004, .004, d)
    t = np.clip(d / .42, 0, 1)                      # 0 at the skin, 1 deep inside
    height = np.sqrt(1 - (1 - t) ** 2)
    gy, gx = np.gradient(blur(height, 14)); n = np.dstack([-gx * 150, -gy * 150, np.ones_like(gx)]); n /= np.linalg.norm(n, axis=2, keepdims=True)

    # light goes in at the top left and glows out at the bottom right, that is what makes it jelly
    deep, body, glow = np.array([150, 6, 14.]), np.array([228, 30, 28.]), np.array([255, 112, 88.])
    k = np.clip(.5 + .5 * (u * .35 + v * .8), 0, 1)
    c = body + (deep - body) * (smooth(.5, 0, t) * (1 - k) * .75)[..., None]
    c = c + (glow - c) * (np.clip(smooth(.9, .1, t) * smooth(.35, 1, k), 0, 1) * .9)[..., None]
    c = c + (deep - c) * (smooth(.05, 0, d) * .55)[..., None]

    m = classic_r() if mark == 'R' else square()
    if small: m = blur(m, 5) > .3
    m = smooth(.40, .60, blur(m, 13))               # soft corners, as if it was cast in jelly
    wide = smooth(.10, .22, blur(m, 20 if not small else 12))
    shadow = np.roll(blur(m, 26), (26, 12), (0, 1))
    c *= (1 - .42 * shadow * (1 - m))[..., None]
    c = c + (np.array([176, 8, 16.]) - c) * (wide * (1 - m) * .75)[..., None]
    my, mx = np.gradient(blur(m, 12)); light = np.clip((mx * -.5 + my * -.85) * -26, -1, 1)
    white = np.array([255, 250, 248.]) - (np.clip(v + .45, 0, 1) * .22)[..., None] * np.array([10, 90, 90.])
    white = white - (np.clip(light, 0, 1) * 0 + np.clip(-light, 0, 1) * .55)[..., None] * np.array([25, 105, 105.])
    c = c + (white - c) * m[..., None]

    # shine: a big soft window on top, a hard glint, and a wet edge
    top = blob() - .075; arc = smooth(0, .05, top) * smooth(.34, .08, top) * smooth(-.12, -.62, v + u * .18)
    c = c + (255 - c) * (arc * .62)[..., None]
    def glint(x, y, w, h, turn, s):
        q, p = np.cos(turn), np.sin(turn); a, b = (u - x) * q + (v - y) * p, -(u - x) * p + (v - y) * q
        return smooth(1.12, .82, np.hypot(a / w, b / h)) * s
    for g in ((-.50, -.55, .165, .075, -.72, .96), (-.685, -.31, .045, .06, -.3, .9), (.56, .60, .11, .028, -.78, .55)): c = c + (255 - c) * glint(*g)[..., None]
    spec = np.clip((n * np.array([.45, .62, .64])).sum(2), 0, 1) ** 16 * smooth(.02, .1, d) * smooth(.4, .15, d)
    c = c + (np.array([255, 190, 170.]) - c) * (spec * .55)[..., None]
    if not small:                                   # little bubbles stuck inside
        for x, y, r in ((.60, -.34, .040), (.70, -.16, .024), (-.62, .30, .032), (-.52, .52, .046), (.05, .72, .028), (-.66, .08, .018)):
            q = np.hypot(u - x, v - y) / r; ring = smooth(1.05, .9, q) * smooth(.45, .95, q)
            c = c + (np.array([255, 170, 150.]) - c) * (ring * .5)[..., None]
            c = c + (255 - c) * (smooth(.4, .15, np.hypot(u - x + r * .35, v - y + r * .35) / r) * .85)[..., None]
    return Image.fromarray(np.dstack([np.clip(c, 0, 255), alpha * 255]).round().astype('uint8'), 'RGBA')

if __name__ == '__main__':
    out, mark = sys.argv[1], (sys.argv[2] if len(sys.argv) > 2 else 'R')
    big, tiny = draw(mark), draw(mark, True)
    sizes = [256, 128, 96, 80, 72, 64, 48, 32, 24, 16]; data = []
    for s in sizes:
        # squeezed with premultiplied alpha so the edge does not turn dark
        im = (tiny if s <= 32 else big).convert('RGBa').resize((s, s), Image.LANCZOS).convert('RGBA'); b = io.BytesIO(); im.save(b, 'PNG'); data.append(b.getvalue())
    head, off = struct.pack('<HHH', 0, 1, len(sizes)), 6 + 16 * len(sizes)
    for s, b in zip(sizes, data): head += struct.pack('<BBBBHHII', s % 256, s % 256, 0, 0, 1, 32, len(b), off); off += len(b)
    open(f'{out}/Bloxstrap.ico', 'wb').write(head + b''.join(data)); open(f'{out}/Bloxstrap.png', 'wb').write(data[0]); big.save(f'{out}/roblob-big.png')
