"""Packs the surface pictures of the realistic district. Needs numpy and Pillow.

python Models/surfaces.py <folder with the ambientCG 1K-JPG zips>
Source: ambientCG (https://ambientcg.com), CC0 1.0. Panot and roof tiles are drawn here.
Each surface becomes two pictures in Assets/Game/Resources/Real:
  <nn>_look.jpg   colour
  <nn>_form.jpg   slope along u and v in red and green, roughness in blue
"""
import io, os, sys, zipfile
import numpy as np
from PIL import Image, ImageFilter

SRC, OUT = sys.argv[1], os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'Assets', 'Game', 'Resources', 'Real')
# The order is the layer number used by the shader.
LAYERS = ['Plaster001', 'Plaster007', 'PaintedPlaster017', 'Concrete034', 'Asphalt031', 'panot', 'Tiles143', 'Bricks097', 'Bricks059', 'RoofingTiles014A', 'rasilla', 'Gravel022', 'Bark012']
N = 1024
rng = np.random.default_rng(1859)

def opened(name):
    z = zipfile.ZipFile(next(p for p in (os.path.join(SRC, name, 'a.zip'), os.path.join(SRC, name + '.zip'), os.path.join(SRC, name + '_1K-JPG.zip')) if os.path.exists(p)))
    def one(tag, mode):
        n = [x for x in z.namelist() if x.endswith(tag + '.jpg') or x.endswith(tag + '.png')]
        return Image.open(io.BytesIO(z.read(n[0]))).convert(mode) if n else None
    return one

def cloud(cell, n=N):
    """Smooth noise that tiles, 0 to 1."""
    g = rng.random((n // cell, n // cell)).astype('float32')
    im = Image.fromarray(np.tile(g, (3, 3)) * 255).resize((3 * n, 3 * n), Image.BICUBIC)
    return np.clip(np.asarray(im)[n:2 * n, n:2 * n] / 255, 0, 1)

def slope(h, strength):
    dx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * strength; dy = (np.roll(h, 1, 0) - np.roll(h, -1, 0)) * strength
    l = np.sqrt(dx * dx + dy * dy + 1)
    return -dx / l * .5 + .5, dy / l * -.5 + .5

def tiles(nx, ny, bond, joint, spread):
    """Height and a shade for every tile of a bond."""
    y, x = np.mgrid[0:N, 0:N] / N
    fy = y * ny; row = np.floor(fy).astype(int)
    fx = x * nx + (row % 2) * bond; c = np.floor(fx).astype(int) % nx
    ex = np.minimum(fx % 1, 1 - fx % 1) / nx; ey = np.minimum(fy % 1, 1 - fy % 1) / ny
    edge = np.clip(np.minimum(ex, ey) / joint, 0, 1)
    shade = (rng.normal(0, spread, (ny, nx)))[row % ny, c]
    return fx % 1, fy % 1, edge, shade

def panot():
    """Barcelona's 20 cm pavement tiles, eight to a side: several patterns, as on real streets."""
    u, v, e, s = tiles(8, 8, 0, .004, .05)
    a, r = np.arctan2(v - .5, u - .5), np.hypot(u - .5, v - .5)
    flower = np.clip(np.abs(r - (.24 + .12 * np.abs(np.cos(2 * a)))) / .035, 0, 1) * np.clip(np.abs(r - .09) / .03, 0, 1)
    squares = np.clip(np.minimum(np.abs(u - .5), np.abs(v - .5)) / .035, 0, 1)
    y, x = np.mgrid[0:N, 0:N] * 2 // N
    h = np.where((x + y) % 2 == 0, flower, squares) * .6 * e + .4 * e
    g = .56 + s + (cloud(128) - .5) * .16 + (cloud(16) - .5) * .07 + rng.normal(0, .012, (N, N)) - (1 - h) * .16
    return np.stack([g * 1.0, g * .985, g * .95], -1), h, .8 + (1 - h) * .1

def rasilla():
    """The fired clay tiles of Catalan flat roofs, 14 by 28 cm."""
    u, v, e, s = tiles(6, 12, .5, .0035, .075)
    d = cloud(128) * .6 + cloud(32) * .4
    g = 1 + s + (d - .5) * .42 + rng.normal(0, .02, (N, N))
    c = np.stack([.60 * g, .375 * g + (d - .5) * .05, .285 * g + (d - .5) * .07], -1)
    grout = np.array([.46, .42, .37])
    return c * e[..., None] + grout * (1 - e[..., None]), e, .78 + (1 - d) * .15

def leaves():
    """A spray of plane leaves cut from a CC0 leaf scan, with its outline in alpha."""
    one = opened('LeafSet010'); col, op = one('Color', 'RGB'), one('Opacity', 'L')
    a = np.asarray(op) > 90
    half = a.shape[0] // 2, a.shape[1] // 2
    cut = []
    for j in (0, 1):
        for i in (0, 1):
            m = a[j * half[0]:(j + 1) * half[0], i * half[1]:(i + 1) * half[1]]
            ys, xs = np.where(m)
            if not len(ys): continue
            box = (i * half[1] + xs.min(), j * half[0] + ys.min(), i * half[1] + xs.max(), j * half[0] + ys.max())
            im = col.crop(box); im.putalpha(op.crop(box)); cut.append(im)
    n = 512; sheet = Image.new('RGBA', (n, n), (70, 88, 34, 0))
    for k in range(150):
        im = cut[rng.integers(len(cut))]; s = rng.uniform(.085, .15) * n / max(im.size)
        im = im.resize((int(im.width * s), int(im.height * s)), Image.LANCZOS).rotate(rng.uniform(0, 360), expand=True, resample=Image.BICUBIC)
        r, t = np.sqrt(rng.random()) * .43 * n, rng.uniform(0, 2 * np.pi)
        x, y = int(n / 2 + r * np.cos(t) - im.width / 2), int(n / 2 + r * np.sin(t) - im.height / 2)
        x, y = min(max(x, 2), n - im.width - 2), min(max(y, 2), n - im.height - 2)
        shade = .5 + .5 * k / 150 * rng.uniform(.8, 1.1)
        d = np.asarray(im).astype('float32'); d[..., :3] *= np.array([.62, .74, .60]) * shade
        sheet.alpha_composite(Image.fromarray(np.clip(d, 0, 255).astype('uint8')), (x, y))
    # Colour runs on under the clear parts, so small mip levels keep no dark rims.
    a = np.asarray(sheet).astype('float32'); flat = a[..., :3][a[..., 3] > 128].mean(0)
    a[..., :3] = np.where(a[..., 3:] > 8, a[..., :3], flat)
    Image.fromarray(a.astype('uint8')).save(os.path.join(OUT, 'leaves.png'), optimize=True)

os.makedirs(OUT, exist_ok=True)
for k, name in enumerate(LAYERS):
    if name in ('panot', 'rasilla'):
        c, h, rough = globals()[name]()
        nx, ny = slope(np.asarray(Image.fromarray((h * 255).astype('uint8')).filter(ImageFilter.GaussianBlur(1))) / 255., 1.6)
        look = Image.fromarray((np.clip(c, 0, 1) * 255).astype('uint8'))
        form = Image.fromarray((np.clip(np.stack([nx, ny, rough], -1), 0, 1) * 255).astype('uint8'))
    else:
        one = opened(name); look = one('Color', 'RGB').resize((N, N)); nr = one('NormalGL', 'RGB').resize((N, N)); ro = one('Roughness', 'L')
        r, g, _ = nr.split(); form = Image.merge('RGB', (r, g, ro.resize((N, N)) if ro else Image.new('L', (N, N), 200)))
    look.save(os.path.join(OUT, f'{k:02d}_look.jpg'), quality=88); form.save(os.path.join(OUT, f'{k:02d}_form.jpg'), quality=90, subsampling=0)
    print(k, name, np.round(np.asarray(look).reshape(-1, 3).mean(0) / 255, 3).tolist())
leaves()
