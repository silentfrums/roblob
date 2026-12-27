# Colors the grey block pictures from stud_blocks.py and puts them on one sheet.
# python IconGenerator/cartoon_blocks.py INFOLDER OUT.png
import sys, numpy as np
from PIL import Image
src, out = sys.argv[1:3]; C = 96; ink = (92, 8, 26)
tones = [((222, 142, 0), (255, 200, 30), (255, 236, 130)), ((18, 88, 200), (48, 142, 250), (145, 208, 255)), ((20, 138, 62), (62, 198, 88), (165, 240, 160)), ((186, 186, 206), (240, 240, 248), (255, 255, 255)), ((170, 14, 32), (234, 42, 50), (255, 130, 120))]
sheet = Image.new('RGBA', (24 * C, 5 * C))
for i in range(24):
    a = np.asarray(Image.open(f'{src}/{i:02d}.png').convert('RGBA'), float); g = a[..., 0]
    for r, t in enumerate(tones):
        stops = [0, 89, 170, 255]; cols = np.array([ink, *t], float)
        rgb = np.stack([np.interp(g, stops, cols[:, k]) for k in range(3)], -1)
        im = Image.fromarray(np.dstack([rgb, a[..., 3]]).astype('uint8'), 'RGBA'); sheet.paste(im.resize((C, C), 1), (i * C, r * C))
sheet.save(out, optimize=True)
