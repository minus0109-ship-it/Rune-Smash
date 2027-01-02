"""Builds the photographic board: the crossing of Carrer de Pau Claris and Carrer de València.

Run from the repository root: python Models/eixample.py
Output: Assets/Game/Resources/Maps/Eixample.json. Needs only Python.

Outlines and storeys, here in LOTS and in the output: (c) OpenStreetMap contributors, ODbL 1.0,
https://www.openstreetmap.org/copyright

Everything here is written in real metres, x along València (towards the Besòs), z along Pau
Claris (towards the mountains), 0,0 where the two streets cross. K turns metres into game units.
Lot widths, depths and storeys follow OpenStreetMap outlines (see Models/data); storey height,
windows, balconies, roofs and everything on the street are made up in keeping with the district.
"""
import gzip, json, math, os, random, zlib

HERE = os.path.dirname(os.path.abspath(__file__))
K = .4
from outline import num, scaled, item, area, ccw, middle, inside, clip, shrink, box, ears
GROUND, STOREY = 4.6, 3.4
R = random.Random(1859)
STRUCT, SCENE, BUILDS = [], {}, []

def tone(c, k=5):
    d = R.randint(-2, 2) * k
    return '%02X%02X%02X' % tuple(max(0, min(255, int(c[i:i + 2], 16) + d)) for i in (0, 2, 4))

def scene(group, *a, solid=False, flat=False, **kw):
    g = SCENE.setdefault(group, dict(id=group, solid=solid, flat=flat, items=[]))
    g['items'].append(item(*a, **kw))

# ------------------------------------------------------------ outlines

def street(x, z):
    return -9.7 < x < 10.2 or -9.3 < z < 10.4 or abs(x) + abs(z) < 35.3 or -74.5 < x < -69.9 and z > 0

# name, outline, storeys, sort. Outlines are simplified to convex ones from the real lots.
LOTS = [
    ('nw0', [(-26, 10.7), (-23, 10.7), (-9.8, 23.9), (-9.8, 29), (-26, 29)], 7, 'grand'),
    ('nw1', box(-34, -26, 10.8, 29.1), 6, 'classic'), ('nw2', box(-42.4, -34, 10.8, 28.5), 6, 'classic'),
    ('nw3', box(-57, -42.4, 10.9, 37.1), 6, 'classic'), ('nw4', box(-69.8, -57, 10.9, 39), 8, 'modern'),
    ('nw5', box(-35, -9.7, 29.1, 45.6), 7, 'classic'), ('nw6', box(-32.2, -9.6, 45.6, 60), 6, 'classic'),
    ('nw7', box(-39.2, -9.7, 60, 76), 6, 'classic'), ('nw8', box(-38, -9.7, 76, 91), 7, 'modern'),
    ('ne0', [(10.3, 26.4), (11.6, 23.2), (22.9, 11.8), (25.8, 10.5), (39.5, 10.5), (39.5, 46.2), (10.3, 46.2)], 7, 'modern'),
    ('ne1', box(39.5, 56.1, 10.5, 27.6), 9, 'modern'), ('ne2', box(56.1, 63.8, 10.5, 38), 7, 'classic'),
    ('ne3', box(63.8, 74.5, 10.5, 38.2), 6, 'grand'), ('ne4', box(74.5, 92, 10.5, 38.5), 8, 'modern'),
    ('ne5', box(10.3, 38.1, 46.2, 53.2), 6, 'classic'), ('ne6', box(10.3, 38.1, 53.2, 60.2), 6, 'classic'),
    ('ne7', box(10.3, 38.5, 60.2, 88.8), 8, 'modern'),
    ('se0', [(10, -34.5), (10, -24.3), (11.4, -21.8), (23.3, -10.2), (25, -9.5), (34.7, -9.5), (34.7, -34.5)], 6, 'grand'),
    ('se1', box(34.7, 55.9, -26.5, -9.5), 5, 'classic'), ('se2', box(55.9, 73.4, -35.7, -9.5), 4, 'grand'),
    ('se3', box(73.4, 87.9, -33.8, -9.4), 7, 'classic'),
    ('se4', box(10, 37.8, -43.4, -34.5), 6, 'classic'), ('se5', box(10, 37.8, -52.5, -43.4), 7, 'classic'),
    ('se6', box(10, 37.8, -61.7, -52.5), 6, 'classic'), ('se7', box(10, 37.8, -71.1, -61.7), 6, 'classic'),
    ('se8', box(10.1, 37.8, -89.8, -71.1), 10, 'modern'),
    ('sw0', [(-29.5, -35.2), (-29.5, -9.2), (-25.2, -9.2), (-22.1, -10.8), (-10.8, -22.4), (-9.7, -25.1), (-9.7, -35.2)], 6, 'grand'),
    ('sw1', box(-39.2, -29.5, -38, -9.1), 7, 'classic'), ('sw2', box(-51.3, -39.2, -36.7, -9.1), 9, 'modern'),
    ('sw3', box(-63.5, -51.3, -38.5, -9.1), 7, 'classic'), ('sw4', box(-77.5, -63.5, -38.5, -9), 6, 'classic'),
    ('sw5', box(-92, -77.5, -35.6, -9), 9, 'modern'),
    ('sw6', box(-29.5, -9.8, -49.8, -35.2), 6, 'classic'), ('sw7', box(-39.2, -9.8, -62.1, -49.8), 6, 'classic'),
    ('sw8', box(-39.2, -9.8, -77.6, -62.1), 8, 'modern'), ('sw9', box(-39, -9.8, -91, -77.6), 6, 'classic'),
]
# Low buildings that fill the middle of the blocks.
YARDS = [box(-57, -35.2, 37.3, 60), box(-69.6, -57, 39, 91), box(-57, -39.4, 60, 91), box(39.7, 56, 27.8, 60), box(56.2, 92, 38.6, 91), box(38.7, 56, 60, 91),
         box(37.9, 49, -71, -34.7), box(49, 55.7, -67.5, -26.7), box(56, 92, -91, -36), box(37.9, 55.7, -91, -71), box(-63.3, -51.5, -63, -38.7), box(-51.2, -39.4, -91, -37), box(-92, -63.7, -91, -38.8)]

# ------------------------------------------------------------ buildings

CREAMS = ['D9CDB6', 'CFC0A4', 'E2DCCF', 'C4B69C', 'D5CABA', 'BFB3A0', 'D0B49C', 'C9C4B6', 'ADA592', 'E4E0D6', 'B9A189', 'C69F86', 'B5B5A6', 'C7CBC8', 'D8D6D0', 'A8ABA6']
STONES = ['C9BA9C', 'BDAE93', 'D2C5AA', 'B5A78F']
BRICKS = ['9C5B42', 'A8694A', '8C4F3B', 'B07F5F']
SHUTTERS = ['3E5A48', '6B4A30', '5B3F2A', '4B5F5C', '7A6B52', '8A8C86', '2F4A3C', 'A39B88', '5C6E73']
IRON = '1C1D1F'
AWNINGS = ['2F5D46', '1F4B3A', 'B5683A', 'C9B27F', '7A2E2A', 'D8D2C0', '3A5570']
SHOPS = ['7A1F1C', '1E3F5A', '23543F', 'C8A24A', '2B2B2D', 'D8D4C8', '8A3F1E', '3B2C4A', 'B9402E', 'E3DFD2']

class Lot:
    def __init__(s, sid, outline, storeys, sort):
        s.sid, s.out, s.n, s.sort = sid, ccw(outline), storeys, sort
        x, z = middle(s.out); s.cx, s.cz = x, z
        s.d = dict(id=sid, name='Carrer ' + sid, crafted=True, at=scaled((x, 0, z)), parts=[], bonds=[])
        STRUCT.append(s.d); BUILDS.append(s)
        s.modern = sort == 'modern'
        s.wall = R.choice(BRICKS if s.modern and R.random() < .55 else CREAMS)
        s.brick = s.wall in BRICKS
        s.stone = R.choice(STONES); s.shut = R.choice(SHUTTERS); s.blind = R.choice((1, 1, 2)) if not s.modern else 3
        s.awn = R.choice(AWNINGS) if R.random() < .6 else None
        s.h = GROUND + STOREY * (storeys - 1) - (.35 * (storeys - 1) if s.modern else 0)
        s.step = STOREY - .35 if s.modern else STOREY

    def part(s, pid, plan, y, h, color, mat, on=None, beside=(), role='wall', **kw):
        x, z = middle(plan)
        w = max(a for a, _ in plan) - min(a for a, _ in plan); l = max(b for _, b in plan) - min(b for _, b in plan)
        d = item('taper', (x - s.cx, y + h / 2, z - s.cz), (w, h, l), color, mat, plan=[v for a, b in plan for v in (a - x, b - z)], **kw)
        d['id'] = pid; d['role'] = role
        s.d['parts'].append(d)
        if on is None: d['anchored'] = True
        else: s.bond(on, pid, (x, y, z))
        for o, at in beside: s.bond(o, pid, at, 'corner')
        return Skin(d, x, y + h / 2, z)
    def bond(s, a, b, at, kind='mortar'):
        s.d['bonds'].append(dict(id=a + '~' + b, a=a, b=b, at=scaled((at[0] - s.cx, at[1], at[2] - s.cz)), kind=kind))

class Skin:
    """Places fittings on a part. Takes places on the board."""
    def __init__(s, d, x, y, z): s.d, s.x, s.y, s.z = d, x, y, z
    def add(s, shape, at, *a, **kw):
        s.d.setdefault('fittings', []).append(item(shape, (at[0] - s.x, at[1] - s.y, at[2] - s.z), *a, **kw))

def sides(plan):
    for a, b in zip(plan, plan[1:] + plan[:1]):
        l = math.dist(a, b)
        if l < .3: continue
        tx, tz = (b[0] - a[0]) / l, (b[1] - a[1]) / l
        yield a, b, l, tx, tz, tz, -tx       # along, then outward for an outline that runs counter-clockwise

def row(k, shape, a, t, o, off, start, gap, count, y, rise, floors, size, color, mat=None, **kw):
    """Things repeated along a wall and up it."""
    yaw = math.degrees(math.atan2(o[0], o[1]))
    k.add(shape, (a[0] + t[0] * start + o[0] * off, y, a[1] + t[1] * start + o[1] * off), size, color, mat, yaw,
          n=[count, floors], du=(t[0] * gap, 0, t[1] * gap), dv=(0, rise, 0), **kw)

def front(s, k, edge, y, floors, first, last):
    """Upper storeys of a street front."""
    a, b, l, tx, tz, nx, nz = edge; t, o = (tx, tz), (nx, nz); rise = s.step
    if l < 2:
        return
    def R_(shape, off, start, gap, count, up, size, color, mat=None, f=floors, skip=0, **kw):
        row(k, shape, a, t, o, off, start, gap, count, y + rise * skip + up, rise, f - skip, size, color, mat, **kw)
    if s.modern:
        wide = 2.5; n = max(1, round(l / 4.1)); gap = l / n
        deep = 1.25 if l > 5 else .2
        R_('pane', .02, gap * .36, gap, n, .1, (2.3, 2.45, 1), s.shut, sides=3)
        R_('pane', .02, gap * .8, gap, n, .9, (1.2, 1.65, 1), s.shut, sides=3)
        if l > 5:
            run = l - .5 if l < 12 else l - .9
            slab = tone('CFC8BA', 4)
            R_('box', deep / 2, l / 2, 0, 1, -.1, (run, .2, deep), slab, 'concrete')
            if s.rail == 'solid': R_('box', deep - .06, l / 2, 0, 1, .42, (run, .86, .1), slab if not s.brick else s.wall, 'concrete' if not s.brick else 'brick')
            else: R_('lace', deep - .05, l / 2, 0, 1, 0, (run, 1.05, 1), IRON)
            for e in (.25, l - .25):
                yaw = math.degrees(math.atan2(tx, tz)) + (180 if e < 1 else 0)
                k.add('lace', (a[0] + tx * e + nx * deep / 2, y, a[1] + tz * e + nz * deep / 2), (deep, 1.05, 1), IRON, None, yaw, n=[1, floors], du=(0, 0, 0), dv=(0, rise, 0))
            # Partitions between flats.
            if n > 2: R_('box', deep / 2, gap * 2, gap * 2, (n - 1) // 2, 1.2, (.1, 2.5, deep * .92), tone('D8D2C6', 3), 'plaster')
            if s.awn:
                for f in range(floors):
                    for i in range(n):
                        if R.random() < .38:
                            row(k, 'taper', a, t, o, deep * .62, gap * (i + .36), 0, 1, y + rise * f + 2.28, 0, 1, (2.5, .5, deep * 1.25), s.awn, 'cloth', top=(1, .02), shift=(0, 0, 0)[:2])
        return
    n = max(1, round(l / (2.75 if s.sort == 'classic' else 3.05))); gap = l / n
    w, h = 1.62, 2.95
    grand = first and s.sort == 'grand'
    R_('pane', .02, gap / 2, gap, n, .02, (w, h, 1), s.shut, sides=s.blind)
    # Moulding over each opening and the line between storeys.
    if s.sort == 'grand' or s.trim: R_('box', .09, gap / 2, gap, n, h + .06, (w + .22, .15, .24), s.stone, 'stone')
    R_('box', .05, l / 2, 0, 1, -.14, (l, .17, .14), s.stone, 'stone')
    if first and (s.sort == 'grand' or s.joined) and n > 1:
        # The main floor has one long balcony.
        run = l - .7
        row(k, 'box', a, t, o, .5, l / 2, 0, 1, y - .06, 0, 1, (run, .16, 1.05), s.stone, 'stone')
        row(k, 'lace', a, t, o, .97, l / 2, 0, 1, y, 0, 1, (run, 1.05, 1), IRON, sides=1)
        for e in (.35, l - .35):
            k.add('lace', (a[0] + tx * e + nx * .5, y, a[1] + tz * e + nz * .5), (1, 1.05, 1), IRON, None, math.degrees(math.atan2(tx, tz)) + (180 if e < 1 else 0), sides=1)
        m = max(2, round(run / 1.4)); row(k, 'box', a, t, o, .36, .5, (l - 1) / (m - 1), m, y - .32, 0, 1, (.2, .4, .68), s.stone, 'stone')
        skip = 1
    else: skip = 0
    if floors > skip:
        bw = min(w + .45, gap - .15)
        R_('box', .33, gap / 2, gap, n, -.05, (bw, .13, .68), s.stone, 'stone', skip=skip)
        R_('lace', .63, gap / 2, gap, n, 0, (bw, 1.02, 1), IRON, skip=skip, sides=s.iron)
        for e in (-1, 1):
            yaw = math.degrees(math.atan2(tx, tz)) + (180 if e < 0 else 0)
            p = (a[0] + tx * (gap / 2 + e * bw / 2) + nx * .33, y + rise * skip, a[1] + tz * (gap / 2 + e * bw / 2) + nz * .33)
            k.add('lace', p, (.64, 1.02, 1), IRON, None, yaw, n=[n, floors - skip], du=(tx * gap, 0, tz * gap), dv=(0, rise, 0), sides=s.iron)
        # What people keep on them.
        for f in range(skip, floors):
            for i in range(n):
                q = (a[0] + tx * (gap * (i + .5) + R.uniform(-.5, .5)) + nx * .42, y + rise * f + .28, a[1] + tz * (gap * (i + .5) + R.uniform(-.5, .5)) + nz * .42)
                c = R.random()
                if c < .17: k.add('ball', q, (.5, .6, .45), R.choice(['3F5A2C', '4F6B33', '31491F']), 'grass')
                elif c < .24: k.add('box', (q[0], y + rise * f + .45, q[2]), (.8, .62, .3), 'C9CAC6', 'metal', math.degrees(math.atan2(nx, nz)))
                elif c < .31: k.add('box', (a[0] + tx * gap * (i + .5) + nx * .66, y + rise * f + .6, a[1] + tz * gap * (i + .5) + nz * .66), (1.1, .75, .03), R.choice(['D9DDE0', '5B7FA6', 'B34A3C', 'E0D3A8']), 'cloth', math.degrees(math.atan2(nx, nz)))

def tribune(s, k, edge, y, floors):
    """The glazed bay of a main floor."""
    a, b, l, tx, tz, nx, nz = edge; m = l / 2; yaw = math.degrees(math.atan2(nx, nz)); h = s.step * floors
    c = (a[0] + tx * m + nx * .75, a[1] + tz * m + nz * .75); w = min(3.6, l - 1.5)
    k.add('box', (c[0], y + h / 2, c[1]), (w - .05, h - .1, 1.44), s.stone, 'stone', yaw)
    for f in range(floors):
        k.add('pane', (c[0] + nx * .75, y + s.step * f + .15, c[1] + nz * .75), (w - .1, s.step - .5, 1), 'C9C0AC', None, yaw, sides=7)
        for e in (-1, 1): k.add('pane', (c[0] + e * tx * w / 2, y + s.step * f + .15, c[1] + e * tz * w / 2), (1.3, s.step - .5, 1), 'C9C0AC', None, math.degrees(math.atan2(e * tx, e * tz)), sides=7)
        k.add('box', (c[0], y + s.step * (f + 1) - .12, c[1]), (w + .25, .22, 1.7), s.stone, 'stone', yaw)
    k.add('taper', (c[0], y - .3, c[1]), (w, .6, 1.5), s.stone, 'stone', yaw, turn=(180, yaw, 0), top=(.6, .3), shift=(0, 0))
    k.add('lace', (c[0] + nx * .78, y + h, c[1] + nz * .78), (w + .1, .9, 1), IRON, None, yaw, sides=1)

def crown(s, k, edge, y):
    """Cornice and parapet along one side of a roof."""
    a, b, l, tx, tz, nx, nz = edge; t, o = (tx, tz), (nx, nz)
    seen = street(a[0] + tx * l / 2 + nx, a[1] + tz * l / 2 + nz)
    if seen and not s.modern and l > 1:
        for off, up, hh, dd in ((.12, -.62, .22, .34), (.24, -.16, .2, .66), (.32, .0, .14, .86)):
            row(k, 'box', a, t, o, off, l / 2, 0, 1, y + up, 0, 1, (l + off * .8, hh, dd), s.stone, 'stone')
        m = max(2, round(l / .85)); row(k, 'box', a, t, o, .2, .3, (l - .6) / (m - 1), m, y - .38, 0, 1, (.16, .3, .5), s.stone, 'stone')
        if s.sort == 'grand' or R.random() < .35:
            row(k, 'lace', a, t, o, -.12, l / 2, 0, 1, y + .1, 0, 1, (l, 1, 1), s.stone)
            m = max(2, round(l / 3)); row(k, 'box', a, t, o, -.12, .2, (l - .4) / (m - 1), m, y + .62, 0, 1, (.4, 1.15, .4), s.stone, 'stone')
            return
    c = s.wall if seen else 'C2AE93'
    row(k, 'box', a, t, o, -.13, l / 2, 0, 1, y + .5, 0, 1, (l, 1.05, .24), c, 'plaster' if seen else 'render')
    row(k, 'box', a, t, o, -.13, l / 2, 0, 1, y + 1.05, 0, 1, (l, .07, .34), '94705C' if not s.modern else 'BDB7AA', 'rasilla' if not s.modern else 'concrete')

def street_level(s, k, edge):
    a, b, l, tx, tz, nx, nz = edge; t, o = (tx, tz), (nx, nz)
    if l < 2: return
    n = max(1, round(l / 3.5)); gap = l / n; door = R.randrange(n)
    for i in range(n):
        m = gap * (i + .5)
        if i == door and l > 5: row(k, 'pane', a, t, o, .02, m, 0, 1, .02, 0, 1, (2.3, 3.9, 1), R.choice(['4A2F1E', '2C3A33', '3B2A20']), sides=6); continue
        c = R.random()
        row(k, 'pane', a, t, o, .02, m, 0, 1, .02, 0, 1, (gap - .45, 3.95, 1), R.choice(SHOPS) if c < .84 else R.choice(['8A8F92', '5E6568', '9AA0A0']), sides=4 if c < .84 else 5)
        if c < .34: row(k, 'taper', a, t, o, .75, m, 0, 1, 3.15, 0, 1, (gap - .5, .75, 1.5), R.choice(AWNINGS), 'cloth', top=(1, .03), shift=(0, -.7 if False else 0))
        elif c < .5: row(k, 'box', a, t, o, .55, m + gap * .4, 0, 1, 3.3, 0, 1, (.1, .8, .9), R.choice(SHOPS), 'lacquer')
    row(k, 'box', a, t, o, .06, l / 2, 0, 1, 4.3, 0, 1, (l, .3, .2), s.stone, 'stone')
    m = n + 1; row(k, 'box', a, t, o, .03, .2, (l - .4) / (m - 1), m, 2.1, 0, 1, (.36, 4.2, .12), s.stone, 'stone')

def rear(s, k, edge, y, floors):
    a, b, l, tx, tz, nx, nz = edge
    if l < 3: return
    n = max(1, round(l / 3.3)); gap = l / n
    row(k, 'pane', a, (tx, tz), (nx, nz), .02, gap / 2, gap, n, y + .2, s.step, floors, (2.6, s.step - .7, 1), R.choice(['C9C2B0', 'B8BDB6', '9C8A6A']), sides=7)
    row(k, 'box', a, (tx, tz), (nx, nz), .5, l / 2, 0, 1, y - .05, s.step, floors, (l - .8, .14, 1), 'B8AE9C', 'concrete')
    row(k, 'lace', a, (tx, tz), (nx, nz), .97, l / 2, 0, 1, y, s.step, floors, (l - .8, 1, 1), '4A4B48')

def clear_run(s, edge):
    """The longest stretch of a rear wall with no neighbour against it."""
    a, b, l, tx, tz, nx, nz = edge; best = (0, 0); start = None; n = max(1, int(l / .5))
    for i in range(n + 1):
        u = l * (i + .5) / n
        free = i < n and not any(L[0] != s.sid and inside(L[1], a[0] + tx * u + nx * .9, a[1] + tz * u + nz * .9) for L in LOTS)
        if free and start is None: start = l * i / n
        if not free and start is not None:
            if l * i / n - start > best[1] - best[0]: best = (start, l * i / n)
            start = None
    u, v = best
    return (a[0] + tx * u, a[1] + tz * u), (a[0] + tx * v, a[1] + tz * v), v - u, tx, tz, nx, nz

def rooftop(s, k, plan, y, top):
    """Things on a flat roof. k is the roof part."""
    x0, x1 = min(a for a, _ in plan) + 1.1, max(a for a, _ in plan) - 1.1
    z0, z1 = min(b for _, b in plan) + 1.1, max(b for _, b in plan) - 1.1
    safe = shrink(plan, 1.2); used = []
    def spot(w, l, tries=14):
        for _ in range(tries):
            x, z = R.uniform(x0, x1), R.uniform(z0, z1)
            if all(inside(safe, x + i * w / 2, z + j * l / 2) for i in (-1, 1) for j in (-1, 1)) and all(abs(x - u) > (w + c) / 2 + .25 or abs(z - v) > (l + d) / 2 + .25 for u, v, c, d in used):
                used.append((x, z, w, l)); return x, z
    def put(w, l, draw):
        q = spot(w, l)
        if q: draw(*q)
    size = abs(area(plan))
    def stair(x, z):
        h = 2.7
        k.add('box', (x, y + h / 2, z), (2.8, h, 3.9), tone('D6C8B0'), 'plaster'); k.add('box', (x, y + h + .06, z), (3.1, .14, 4.2), '94695A', 'rasilla')
        k.add('pane', (x + 1.41, y, z + .8), (1.15, 2.2, 1), '5B6B5A', None, 90, sides=6)
    if top: put(2.8, 3.9, stair)
    def well(x, z):   # light well, glazed over or open
        k.add('box', (x, y + .35, z), (3.4, .7, 2.4), 'CFC4B0', 'plaster'); k.add('box', (x, y + .72, z), (2.9, .06, 1.9), R.choice(['8D9A9C', '6F7C7E', 'A7B0AE']), 'concrete')
        for i in range(5): k.add('box', (x - 1.3 + i * .65, y + .78, z), (.06, .06, 1.95), 'B8BCB8', 'metal')
    for _ in range(max(1, int(size / 260))): put(3.4, 2.4, well)
    def ac(x, z):
        k.add('box', (x, y + .55, z), (.95, .8, .4), 'D6D8D4', 'metal'); k.add('cylinder', (x, y + .57, z + .2), (.62, .04, .62), '2A2C2E', None, turn=(90, 0, 0), sides=10)
    for _ in range(R.randint(2, 5) + int(size / 90)): put(1.1, .6, ac)
    def big(x, z):
        k.add('box', (x, y + .85, z), (2.4, 1.4, 1.3), 'C4C8C6', 'metal')
        for e in (-.6, .6): k.add('cylinder', (x + e, y + 1.58, z), (.9, .1, .9), '303336', 'metal', sides=10)
    if s.modern or R.random() < .3: put(2.6, 1.5, big)
    def chimney(x, z):
        h = R.uniform(1.3, 2.2); k.add('box', (x, y + h / 2, z), (.9, h, .55), tone('C6B59A'), 'render'); k.add('box', (x, y + h + .05, z), (1.1, .1, .75), '94695A', 'rasilla')
        for e in (-.25, .25): k.add('cylinder', (x + e, y + h + .3, z), (.2, .45, .2), '98705C', sides=6)
    for _ in range(R.randint(1, 3) + int(size / 200)): put(1, .7, chimney)
    def mast(x, z):
        h = R.uniform(2.5, 4); k.add('cylinder', (x, y + h / 2, z), (.06, h, .06), '8A8D8C', 'metal', sides=4)
        for i in range(4): k.add('box', (x, y + h - .2 - i * .28, z), (1.1 - i * .15, .03, .03), '9A9D9C', 'metal', R.choice([20, 50]))
    for _ in range(R.randint(1, 3)): put(.4, .4, mast)
    def tank(x, z): k.add('cylinder', (x, y + .95, z), (1.3, 1.5, 1.3), R.choice(['8FA3A8', 'B8B4A6', '5F7F93']), 'concrete', sides=12)
    if R.random() < .4: put(1.5, 1.5, tank)
    def laundry(x, z):
        for e in (-2, 2): k.add('cylinder', (x + e, y + .95, z), (.07, 1.9, .07), 'B0B2AE', 'metal', sides=4)
        u = -1.8
        while u < 1.6:
            w = R.uniform(.5, 1.1); k.add('box', (x + u + w / 2, y + 1.35, z + R.uniform(-.05, .05)), (w, R.uniform(.7, 1), .03), R.choice(['EEF0F0', 'DDE3E8', '6F8FB5', 'C46A58', 'F0E6C8', '4A5A70', 'E8E8E4']), 'cloth'); u += w + .1
    if R.random() < .5: put(4.4, 1, laundry)
    def solar(x, z):
        for i in range(3): k.add('box', (x + i * 1.1 - 1.1, y + .55, z), (1.02, .06, 1.75), '1A2536', 'glass', turn=(-28, 0, 0))
    if R.random() < .3: put(3.6, 1.8, solar)
    def garden(x, z):
        k.add('box', (x, y + .09, z), (3.6, .12, 2.8), '9A7B58', 'wood')
        for _ in range(5): k.add('ball', (x + R.uniform(-1.6, 1.6), y + .5, z + R.choice([-1.2, 1.2])), (R.uniform(.6, 1.1),) * 3, R.choice(['3F5A2C', '55703A', '2F4A22']), 'grass')
        k.add('taper', (x, y + 2.3, z), (2.4, .45, 2.4), R.choice(['E6DFCC', 'C9B27F']), 'cloth', top=(.05, .05), shift=(0, 0)); k.add('cylinder', (x, y + 1.2, z), (.06, 2.3, .06), 'CFCFCA', 'metal', sides=5)
    if R.random() < .45: put(3.8, 3, garden)

def build(sid, outline, storeys, sort):
    s = Lot(sid, outline, storeys, sort)
    s.rail = R.choice(['solid', 'lace', 'lace']); s.trim = R.random() < .5; s.joined = R.random() < .5; s.iron = R.choice([0, 0, 1])
    # Deep lots are two columns, one on the street and one on the yard.
    w = [max(p[i] for p in s.out) - min(p[i] for p in s.out) for i in (0, 1)]
    pieces = [('', s.out)]; s.split = None
    if len(s.out) == 4 and max(w) > 17:
        i = 0 if w[0] > w[1] else 1
        lo = min(p[i] for p in s.out); hi = lo + w[i]; near_low = street(*(((lo - 1, s.cz) if i == 0 else (s.cx, lo - 1))))
        cut = lo + w[i] * (.5 if storeys < 8 else .46) if near_low else hi - w[i] * .5
        n = (1, 0) if i == 0 else (0, 1)
        A, B = clip(s.out, n[0], n[1], cut), clip(s.out, -n[0], -n[1], -cut)
        pieces = [('f', A), ('b', B)] if near_low else [('f', B), ('b', A)]
        s.split = (i, cut)
    levels = [('0', 0, GROUND, 1)]; y = GROUND; left = storeys - 1; i = 1
    while left:
        c = 2 if left != 3 or i > 1 else 3; c = min(c, left)
        if left - c == 1: c += 1
        levels.append((str(i), y, c * s.step, c)); y += c * s.step; left -= c; i += 1
    body = ('brick' if s.brick else 'plaster')
    for tag, plan in pieces:
        prev = None; back = tag == 'b'
        es = list(sides(plan))
        for li, (nm, y, h, floors) in enumerate(levels):
            pid = tag + nm
            m, c = ('render', tone('BFA98A')) if back and not s.brick else (body, s.wall)
            if li == 0: m, c = ('stone', s.stone) if not back else ('render', 'B5A48C')
            beside = [('f' + nm, (*[(middle(pieces[0][1])[j] + middle(pieces[1][1])[j]) / 2 for j in (0,)], y + h / 2, (middle(pieces[0][1])[1] + middle(pieces[1][1])[1]) / 2))] if back else []
            k = s.part(pid, plan, y, h, c, m, on=prev, beside=beside)
            for e in es:
                a, b, l, tx, tz, nx, nz = e; q = (a[0] + tx * l / 2 + nx * .9, a[1] + tz * l / 2 + nz * .9)
                if street(*q):
                    if li == 0: street_level(s, k, e)
                    else:
                        front(s, k, e, y, floors, li == 1, li == len(levels) - 1)
                        if li == 1 and sort == 'grand' and l > 8: tribune(s, k, e, y, min(2, floors))
                elif li: rear(s, k, clear_run(s, e), y, floors)
            prev = pid
        y = levels[-1][1] + levels[-1][2]
        flat = R.random() < (.6 if s.modern else .22)
        k = s.part(tag + 'roof', plan, y, .3, 'B7AF9F' if flat else tone(R.choice(['9C715B', 'A27A64', '8F6B58', 'A98672', '94786A']), 4), 'gravel' if flat else 'rasilla', on=prev, role='roof')
        for e in es:
            a, b, l, tx, tz, nx, nz = e
            q = (a[0] + tx * l / 2 + nx * .9, a[1] + tz * l / 2 + nz * .9)
            if not inside(s.out, *q): crown(s, k, e, y + .3)
        top = plan
        if s.modern and not back and len(plan) == 4 and min(w) > 9:
            # A flat set back on the roof.
            att = shrink(plan, 2.6)
            k2 = s.part(tag + 'attic', att, y + .3, 2.9, 'D9D3C6', 'plaster', on=tag + 'roof')
            for e in sides(att):
                a, b, l, tx, tz, nx, nz = e; n = max(1, round(l / 3))
                row(k2, 'pane', a, (tx, tz), (nx, nz), .02, l / n / 2, l / n, n, y + .35, 0, 1, (2.3, 2.3, 1), '8A8C86', sides=3)
            k3 = s.part(tag + 'lid', att, y + 3.2, .25, 'B7AF9F', 'gravel', on=tag + 'attic', role='roof')
            for e in sides(att): row(k3, 'box', e[0], (e[3], e[4]), (e[5], e[6]), .1, e[2] / 2, 0, 1, y + 3.3, 0, 1, (e[2] + .5, .3, .3), 'D9D3C6', 'plaster')
            rooftop(s, k3, att, y + 3.45, False)
        else: rooftop(s, k, plan, y + .3, tag != 'b' or R.random() < .4)

# ------------------------------------------------------------ the bones of a house

def spread(lo, hi, want):
    """Lines that divide a stretch evenly into bays of about this width."""
    n = max(1, round((hi - lo) / want)); return [lo + (hi - lo) * i / n for i in range(1, n)]

def frame(s, lines=None, well=None, seed=None):
    """The walls and floors that carry a house. An old one has brick outer walls one window wide, brick
    inner walls along `lines` (x values, z values), floors that span between them, and a stair in room
    `well`. A modern one has concrete columns where the lines cross, slabs on them, two stiff concrete
    walls and brick panels that only fill the outside. What was built before is the look of the untouched
    house; the game swaps it for these pieces when the house is first damaged. Weights are in kN, lengths
    in metres of the real house."""
    Q = random.Random(zlib.crc32(s.sid.encode()) if seed is None else seed); P, B = [], []
    T, t, D = (.25, .25, .3) if s.modern else (.45, .28, .32)      # outer wall, inner wall, floor
    if lines is None:
        ends = [(min(p[i] for p in s.out), max(p[i] for p in s.out)) for i in (0, 1)]
        lines = [spread(*e, 5.6 if s.modern else 5.3) for e in ends]
    if well is None: well = (len(lines[0]) // 2, len(lines[1]) // 2)
    out = [(x - s.cx, z - s.cz) for x, z in s.out]; inn = shrink(out, T)
    gx, gz = [v - s.cx for v in lines[0]], [v - s.cz for v in lines[1]]
    levels = [(0, GROUND)] + [(GROUND + s.step * i, s.step) for i in range(s.n - 1)]
    top = levels[-1][0] + levels[-1][1]
    PAPER = ['D8D2C0', 'B9C6C4', 'CDB48F', 'B7BE9C', 'D3C0BA', 'C7B9CE', 'E0DACB']
    def r3(v): return [round(float(x), 4) + 0.0 for x in v]
    def part(pid, plan, y0, y1, color, mat, role, weight, face=None, turn=None):
        x, z = middle(plan); w = max(a for a, _ in plan) - min(a for a, _ in plan); l = max(b for _, b in plan) - min(b for _, b in plan)
        d = item('taper', (x, (y0 + y1) / 2, z), (w, y1 - y0, l), color, mat, plan=[v for a, b in plan for v in (a - x, b - z)])
        d.update(id=pid, role=role, weight=round(weight, 2), fittings=[])
        if face: d['face'] = r3(face)
        P.append(d); return d
    def fit(d, shape, at, *a, **kw): d['fittings'].append(item(shape, [at[i] - d['at'][i] / K for i in range(3)], *a, **kw))
    def bond(a, b, at, wide, deep, kind, solid=1):
        B.append(dict(id='%s~%s#%d' % (a['id'], b['id'], len(B)), a=a['id'], b=b['id'], at=scaled(at), kind=kind, wide=scaled(wide), deep=scaled(deep), solid=round(solid, 2)))
    # ---- walls: each is a stretch u0..u1 of a line from a along d, its middle plane offset by mid
    W = []
    def behind(x, z, y):
        for d in s.d['parts']:
            mx, my, mz = (v / K for v in d['at']); q = d['plan']
            if abs(y - my) < d['size'][1] / K / 2 and inside([(q[i] / K + mx, q[i + 1] / K + mz) for i in range(0, len(q), 2)], x, z): return d
        return s.d['parts'][0]
    def wall(tag, lv, k, a, d, n, off, thick, u0, u1, quad, solid, role):
        y, h = levels[lv]; l = u1 - u0
        if s.modern and lv < len(levels) - 1: h -= D   # stops under the slab
        p = part('%d/%s/%d' % (lv, tag, k), quad, y, y + h, Q.choice(['9C5B42', 'A06246', '94543C']), 'brick', role, l * h * thick * 18 * (.55 + .45 * solid), (n[0], 0, n[1]))
        if lv == 0: p['anchored'] = True
        W.append(dict(p=p, tag=tag, lv=lv, a=a, d=d, n=n, off=off, t=thick, u0=u0, u1=u1, solid=solid, role=role)); return W[-1]
    def at(w, u, off=0): return w['a'][0] + w['d'][0] * u + w['n'][0] * (w['off'] + off), w['a'][1] + w['d'][1] * u + w['n'][1] * (w['off'] + off)
    edges = list(sides(out)); corner = []
    for ei, (a, b, l, tx, tz, nx, nz) in enumerate(edges):
        facing = street(a[0] + s.cx + tx * l / 2 + nx * .9, a[1] + s.cz + tz * l / 2 + nz * .9)
        world = ((a[0] + s.cx, a[1] + s.cz), (b[0] + s.cx, b[1] + s.cz), l, tx, tz, nx, nz)
        run0 = clear_run(s, world); u_ = [(q[0] - world[0][0]) * tx + (q[1] - world[0][1]) * tz for q in run0[:2]] if run0[2] >= 3 and not facing else (0, 0)
        for lv, (y, h) in enumerate(levels):
            if s.modern: h -= D if lv < len(levels) - 1 else 0
            wide = 3.5 if lv == 0 else 4.1 if s.modern else 3.05 if s.sort == 'grand' else 2.75
            n = max(1, round(l / (wide if facing else 4.2 if u_[1] - u_[0] < 3 else 3.3)))
            for k in range(n):
                u0, u1 = l * k / n, l * (k + 1) / n
                strip = clip(clip(out, -tx, -tz, -(a[0] * tx + a[1] * tz + u0)), tx, tz, a[0] * tx + a[1] * tz + u1)
                # Cut along the mitre at either end, and along the inner face.
                strip = clip(strip, -nx, -nz, -(a[0] * nx + a[1] * nz - T))
                for end, (p, q) in ((0, (edges[ei - 1], k == 0)), (1, (edges[(ei + 1) % len(edges)], k == n - 1))):
                    if not q: continue
                    c = a if end == 0 else b; mx, mz = nx - p[5], nz - p[6]   # keeps the side nearer to this edge than to its neighbour
                    strip = clip(strip, -mx, -mz, -(c[0] * mx + c[1] * mz))
                open_ = s.sid != 'nw0' and u_[0] - .3 < (u0 + u1) / 2 < u_[1] + .3 and u_[1] - u_[0] >= 3
                solid = (.5 if lv == 0 else .55) if facing else .62 if open_ and lv else 1
                w = wall('w%d' % ei, lv, k, a, (tx, tz), (nx, nz), -T / 2, T, u0, u1, strip, solid, 'wall'); d = w['p']
                mu = (u0 + u1) / 2; big = behind(a[0] + tx * mu - nx * .3, a[1] + tz * mu - nz * .3, y + 1); mu, yaw = (u0 + u1) / 2, math.degrees(math.atan2(nx, nz))
                e0 = .0 if k else .03; e1 = .0 if k < n - 1 else .03
                # Plaster outside, paper inside; the brick shows where either has gone.
                for off, color, mat, y0, y1, trim in ((T / 2 + .006, big['color'], big['material'], y, y + levels[lv][1], 0), (-T / 2 - .006, Q.choice(PAPER), 'plaster', y, y + h - (0 if s.modern else D), T)):
                    v0, v1 = u0 + e0 + (trim if k == 0 else 0), u1 - e1 - (trim if k == n - 1 else 0)
                    if v1 - v0 < .2: continue
                    x, z = at(w, (v0 + v1) / 2, off); fit(d, 'box', (x, (y0 + y1) / 2, z), (v1 - v0, y1 - y0, .02), color, mat, yaw)
                if (facing or open_) and lv:   # the window seen from the room
                    x, z = at(w, mu, -T / 2 - .03); fit(d, 'box', (x, y + 1.5, z), (1.5, 2.8, .03), 'E9E6DC', 'wood', yaw); fit(d, 'box', (x - nx * .01, y + 1.55, z - nz * .01), (1.24, 2.5, .04), '9FB2BA', 'glass', yaw)
    def run(tag, along, c):   # an inner wall on x = c (along z) or z = c (along x)
        n, d = ((1, 0), (0, 1)) if along else ((0, 1), (1, 0))
        cut = clip(clip(inn, n[0], n[1], c + 1e-3), -n[0], -n[1], -(c - 1e-3)); v = [q[1 if along else 0] for q in cut]
        lo, hi = min(v), max(v); marks = [lo] + [m for m in (gz if along else gx) if lo + .6 < m < hi - .6] + [hi]
        a = (c, 0) if along else (0, c)
        for lv, (y, h) in enumerate(levels):
            k = 0
            for m0, m1 in zip(marks, marks[1:]):
                cnt = max(1, round((m1 - m0) / 2.9)); door = Q.randrange(cnt)
                for j in range(cnt):
                    u0, u1 = m0 + (m1 - m0) * j / cnt, m0 + (m1 - m0) * (j + 1) / cnt
                    g0 = t / 2 if along and m0 != lo and j == 0 else .012 if m0 == lo and j == 0 else 0; g1 = t / 2 if along and m1 != hi and j == cnt - 1 else .012 if m1 == hi and j == cnt - 1 else 0
                    # The end against the cut corner follows it.
                    quad = box(c - t / 2, c + t / 2, u0 + g0, u1 - g1) if along else box(u0 + g0, u1 - g1, c - t / 2, c + t / 2)
                    for e in sides(inn): quad = clip(quad, e[5], e[6], e[0][0] * e[5] + e[0][1] * e[6] - .004)
                    w = wall(tag, lv, k, a, d, n, 0, t, u0, u1, quad, .72 if j == door else 1, 'inner'); k += 1; w['m'] = (m0, m1)
                    p = w['p']; yaw = 90 if along else 0
                    for e in (-1, 1):
                        x, z = at(w, (u0 + g0 + u1 - g1) / 2, e * (t / 2 + .004)); fit(p, 'box', (x, y + (h - D) / 2, z), (u1 - u0 - g0 - g1 - .02, h - D, .02), Q.choice(PAPER), 'plaster', yaw)
                        if j == door:
                            x, z = at(w, (u0 + u1) / 2, e * (t / 2 + .03)); fit(p, 'box', (x, y + 1.1, z), (1.05, 2.2, .05), 'E4DFD2', 'wood', yaw); fit(p, 'box', (x + n[0] * e * .01, y + 1.05, z + n[1] * e * .01), (.82, 2.05, .05), Q.choice(['7A5A3C', '5B4632', 'C9C0AC']), 'wood', yaw)
    if not s.modern:
        for i, c in enumerate(gx): run('x%d' % i, True, c)
        for i, c in enumerate(gz): run('z%d' % i, False, c)
    # ---- how the walls hold together
    for i, w in enumerate(W):
        y, h = levels[w['lv']]
        for v in W[i + 1:]:
            if v['tag'] == w['tag'] and v['lv'] == w['lv'] + 1 and not s.modern:
                lo, hi = max(w['u0'], v['u0']), min(w['u1'], v['u1'])
                if hi - lo > .1:
                    x, z = at(w, (lo + hi) / 2); bond(w['p'], v['p'], (x, y + h, z), [q * (hi - lo) for q in (w['d'][0], 0, w['d'][1])], [q * w['t'] for q in (w['n'][0], 0, w['n'][1])], 'mortar', min(w['solid'], v['solid']))
            if v['lv'] != w['lv'] or s.modern: continue     # panels that only fill a frame are not tied to each other
            if v['tag'] == w['tag']:
                if abs(v['u0'] - w['u1']) < .01: x, z = at(w, w['u1']); bond(w['p'], v['p'], (x, y + h / 2, z), [q * w['t'] for q in (w['n'][0], 0, w['n'][1])], (0, h, 0), 'corner', .55 if w['solid'] < 1 and w['role'] == 'wall' else .8)
                continue
            for p, q in ((w, v), (v, w)):       # an end of p meets q
                for u, sg in ((p['u0'], -1), (p['u1'], 1)):
                    x, z = at(p, u); o = (x - q['a'][0]) * q['d'][0] + (z - q['a'][1]) * q['d'][1]; away = (x - q['a'][0]) * q['n'][0] + (z - q['a'][1]) * q['n'][1] - q['off']
                    ends = min(abs(o - q['u0']), abs(o - q['u1'])) < .5
                    if p['role'] == 'wall' == q['role']:
                        if p is w and ends and abs(away) < T and o > q['u0'] - .5 and o < q['u1'] + .5: bond(p['p'], q['p'], (x, y + h / 2, z), [T * 1.2 * c for c in (p['n'][0], 0, p['n'][1])], (0, h, 0), 'corner', .8)
                    elif p['role'] == 'inner' and abs(away) < (q['t'] + .1) and q['u0'] - .05 <= o < q['u1'] + .05:
                        if q['role'] == 'inner' and p['tag'][0] == 'z': continue
                        bond(q['p'], p['p'], (x, y + h / 2, z), [t * c for c in (p['n'][0], 0, p['n'][1])], (0, h, 0), 'corner', .6 if s.sid == 'nw0' else .7)
    # ---- floors
    xs, zs = [-99] + gx + [99], [-99] + gz + [99]
    def carried(d, plan, lv, y, tol, span, drop=D / 2):
        for a, b, l, tx, tz, nx, nz in sides(plan):
            for w in W:
                if w['lv'] != lv or abs(w['d'][0] * tz - w['d'][1] * tx) > .03: continue
                if abs((a[0] - w['a'][0]) * w['n'][0] + (a[1] - w['a'][1]) * w['n'][1] - w['off']) > w['t'] / 2 + tol: continue
                o = sorted((p[0] - w['a'][0]) * w['d'][0] + (p[1] - w['a'][1]) * w['d'][1] for p in (a, b)); lo, hi = max(o[0], w['u0']), min(o[1], w['u1'])
                if hi - lo < .15: continue
                m = (lo + hi) / 2; x, z = w['a'][0] + w['d'][0] * m, w['a'][1] + w['d'][1] * m; f = (a[0] - x) * nx + (a[1] - z) * nz
                # Joists end in the walls they run to; along the others the floor only touches.
                main = abs(nx * span[0] + nz * span[1]) > .6
                bond(w['p'], d, (x + nx * f, y - drop, z + nz * f), [q * (hi - lo) for q in (w['d'][0], 0, w['d'][1])], (0, D, 0), 'rest', 1 if main else .35)
    def furnish(d, plan, y):
        safe = shrink(plan, .55)
        if len(safe) < 3 or abs(area(safe)) < 2: return
        for _ in range(3):
            for _ in range(12):
                x = Q.uniform(min(p[0] for p in safe), max(p[0] for p in safe)); z = Q.uniform(min(p[1] for p in safe), max(p[1] for p in safe)); yaw = Q.choice([0, 90])
                if inside(safe, x, z): break
            else: continue
            c = Q.random()
            if c < .25: fit(d, 'box', (x, y + .2, z), (1.3, .4, 1.9), '6B4A30', 'wood', yaw); fit(d, 'box', (x, y + .48, z), (1.25, .2, 1.8), Q.choice(['D9DDE0', '8FA6B8', 'B9806A', 'E0D3A8']), 'cloth', yaw)
            elif c < .5: fit(d, 'box', (x, y + .74, z), (1.3, .05, .8), '8A6444', 'wood', yaw); fit(d, 'box', (x, y + .36, z), (.9, .7, .1), '6B4A30', 'wood', yaw)
            elif c < .7: fit(d, 'box', (x, y + .95, z), (1.2, 1.9, .5), Q.choice(['7A5A3C', 'D8D2C0', '4B3A2C']), 'wood', yaw)
            elif c < .85: fit(d, 'box', (x, y + .25, z), (1.8, .5, .8), Q.choice(['5B6E7A', '8A5A4A', '6E7A58']), 'cloth', yaw); fit(d, 'box', (x, y + .6, z), (1.8, .5, .25), '5B6068', 'cloth', yaw)
            else: fit(d, 'box', (x, y + .02, z), (1.6, .02, 2.2), Q.choice(['8C3B2E', '3F5A6B', 'B08D4F']), 'cloth', yaw)
    roofs = []
    if s.modern: concrete(s, Q, P, W, out, gx, gz, levels, T, D, part, fit, bond, at, behind, furnish, roofs)
    for i in range(0 if s.modern else len(xs) - 1):
        for j in range(len(zs) - 1):
            for lv in range(1, len(levels) + 1):
                roof = lv == len(levels); y = top + .3 if roof else levels[lv][0]; base = out if roof else inn; g = 0 if roof else t / 2
                room = base
                for nx, nz, d in ((-1, 0, -(xs[i] + g)), (1, 0, xs[i + 1] - g), (0, -1, -(zs[j] + g)), (0, 1, zs[j + 1] - g)): room = clip(room, nx, nz, d)
                if len(room) < 3 or abs(area(room)) < 1.5: continue
                if not roof: room = shrink(room, .004)
                wx = max(p[0] for p in room) - min(p[0] for p in room); wz = max(p[1] for p in room) - min(p[1] for p in room); cx, cz = middle(room)
                span = (1, 0) if wx <= wz or (i, j) == well and not roof else (0, 1)
                if abs(area(room)) < 12: halves = [room]
                else:
                    c = cx if span[0] else cz; halves = [clip(room, span[0], span[1], c), clip(room, -span[0], -span[1], -c)]
                stairs = (i, j) == well and not roof; made = []
                for hi, plan in enumerate(halves):
                    pid = '%d/%s%d%d/%d' % (lv, 'r' if roof else 'f', i, j, hi)
                    if stairs and hi == 1:
                        # A flight up to this floor in place of half of it.
                        x0, x1 = min(p[0] for p in plan), max(p[0] for p in plan); z0, z1 = min(p[1] for p in plan), max(p[1] for p in plan); y0, h = levels[lv - 1]
                        up = lv % 2; L = math.hypot(z1 - z0, h); lean = math.degrees(math.atan2(h, z1 - z0)) * (-1 if up else 1); xm = x0 + .75
                        d = item('box', (xm, y0 + h / 2 - .1, cz), (1.3, .24, L - .35), 'A8A296', 'concrete', turn=(lean, 0, 0)); d.update(id=pid, role='stair', weight=round(L * 1.3 * 6, 2), fittings=[]); P.append(d)
                        for q in range(12):
                            f = (q + .5) / 12 - .5; d['fittings'].append(item('box', (0, .17, f * (L - .5)), (1.25, .17, .3), '9C7B5E', 'wood', turn=(-lean, 0, 0)))
                        for zz, yy in ((z0, y0 + (.15 if up else h - .3)), (z1, y0 + (h - .3 if up else .15))):
                            for w in W:
                                if w['lv'] == lv - 1 and abs(w['d'][1]) < .03 and abs(w['a'][1] + w['off'] * w['n'][1] - zz) < w['t'] / 2 + .1 and w['u0'] - .01 <= (xm - w['a'][0]) * w['d'][0] < w['u1'] + .01: bond(w['p'], d, (xm, yy, zz), (1.3, 0, 0), (0, .25, 0), 'rest')
                        continue
                    m = behind(*middle(plan), top + .15) if roof else None
                    d = part(pid, plan, y - (.3 if roof else D), y, m['color'] if roof else '9E988E', m['material'] if roof else 'concrete', 'roof' if roof else 'floor', abs(area(plan)) * (5.5 if roof else 6))
                    carried(d, plan, lv - 1, y, .3 if roof else .05, span, .3 if roof else D / 2)
                    if roof: roofs.append((d, plan)); made.append((d, plan)); continue
                    px, pz = middle(plan); tiles = Q.choice([('A9795C', 'rasilla'), ('B7A58C', 'rasilla'), ('8C6746', 'wood'), ('9A7650', 'wood')])
                    fl = shrink(plan, .02); qx, qz = middle(fl)
                    fit(d, 'taper', (qx, y + .008, qz), (max(p[0] for p in fl) - min(p[0] for p in fl), .02, max(p[1] for p in fl) - min(p[1] for p in fl)), tiles[0], tiles[1], plan=[v for a, b in fl for v in (a - qx, b - qz)])
                    for q in range(4):       # joists under it
                        f = (q + .5) / 4; lo, hi2 = (min(p[1] for p in plan), max(p[1] for p in plan)) if span[0] else (min(p[0] for p in plan), max(p[0] for p in plan)); g = lo + (hi2 - lo) * f
                        row_ = clip(clip(plan, 0, 1, g + .01), 0, -1, -(g - .01)) if span[0] else clip(clip(plan, 1, 0, g + .01), -1, 0, -(g - .01)); v = [p[0 if span[0] else 1] for p in row_]
                        if not v or max(v) - min(v) < .5: continue
                        mid, ln = (max(v) + min(v)) / 2, max(v) - min(v) - .03
                        fit(d, 'box', (mid, y - D - .07, g) if span[0] else (g, y - D - .07, mid), (ln, .15, .12) if span[0] else (.12, .15, ln), '70503A', 'wood')
                    if (i, j) != well: furnish(d, plan, y)
                    made.append((d, plan))
                if len(made) == 2:
                    lo, hi = (min(p[1] for p in room), max(p[1] for p in room)) if span[0] else (min(p[0] for p in room), max(p[0] for p in room))
                    bond(made[0][0], made[1][0], (c, y - D / 2, (lo + hi) / 2) if span[0] else ((lo + hi) / 2, y - D / 2, c), (0, 0, hi - lo) if span[0] else (hi - lo, 0, 0), (0, D, 0), 'fastened')
    # ---- what was fixed to the shell goes to the piece of wall or roof behind it
    lid = [q for q in roofs if len(q) > 2]; roofs = [q[:2] for q in roofs]
    for big in s.d['parts']:
        roof, ground, over = big['id'].endswith('roof'), big['id'].endswith('0'), big['id'].endswith(('attic', 'lid'))
        for f in big.get('fittings', []):
            f = dict(f); n = f.pop('n', [1, 1]); du, dv = f.pop('du', [0, 0, 0]), f.pop('dv', [0, 0, 0]); n = n + [1] * (2 - len(n))
            for i in range(n[0]):
                for j in range(n[1]):
                    c = [(f['at'][q] + du[q] * i + dv[q] * j + big['at'][q]) / K for q in range(3)]; yaw = f.get('turn', [0, 0, 0])[1]; wide = f['size'][0] / K
                    if over:
                        # A flat set back on the roof: whatever of it is nearest.
                        near = [q for q in P if q['id'].startswith('%d/' % (len(levels) + (big['id'].endswith('lid')))) and q.get('over')]
                        if wide > 3 and f['shape'] == 'box':
                            # As long as the whole side: in lengths, each to the piece behind it.
                            r_ = math.radians(yaw); t_, n_ = (math.cos(r_), -math.sin(r_)), (math.sin(r_), math.cos(r_)); runs = []
                            for q in near:
                                v = [(q['plan'][o] + q['at'][0] - c[0] * K, q['plan'][o + 1] + q['at'][2] - c[2] * K) for o in range(0, len(q['plan']), 2)]
                                v = [(p[0] * t_[0] + p[1] * t_[1]) / K for p in v if abs(p[0] * n_[0] + p[1] * n_[1]) / K < .7]
                                if len(v) > 1 and max(v) - min(v) > .4: runs.append((min(v), max(v), q))
                            runs.sort(key=lambda q: q[0])
                            for o, (lo, hi, q) in enumerate(runs):
                                lo = -wide / 2 if o == 0 else max(lo, -wide / 2); hi = wide / 2 if o == len(runs) - 1 else min(runs[o + 1][0], wide / 2)
                                if hi - lo < .02: continue
                                g = dict(f); m_ = (c[0] + t_[0] * (lo + hi) / 2, c[1], c[2] + t_[1] * (lo + hi) / 2); g['at'] = [num(m_[w] * K - q['at'][w]) for w in range(3)]; g['size'] = [num((hi - lo) * K)] + f['size'][1:]; q['fittings'].append(g)
                            if runs: continue
                        d = min(near, key=lambda q: math.dist(c[::2], (q['at'][0] / K, q['at'][2] / K))); g = dict(f); g['at'] = [num(c[q] * K - d['at'][q]) for q in range(3)]; d['fittings'].append(g); continue
                    if s.split and not roof and abs(c[s.split[0] * 2] + (s.cx, s.cz)[s.split[0]] - s.split[1]) < 1.3 and abs((math.sin, math.cos)[s.split[0]](math.radians(yaw))) > .9: continue   # between the two halves of the lot
                    if roof and abs(c[1] - top) > .9 and not (0 < c[1] - top < 1.5 and wide > 4) or roof and inside(inn, c[0], c[2]) and wide < 4.5:
                        hosts = [(d, p) for d, p in roofs if inside(p, c[0], c[2])]
                        give = [(hosts[0][0], c, wide)] if hosts else []
                    else: give = []
                    if not give:
                        # The wall it is on, and how far along.
                        e = min(range(len(edges)), key=lambda q: abs((c[0] - edges[q][0][0]) * edges[q][5] + (c[2] - edges[q][0][1]) * edges[q][6]) + 9 * max(0, -((c[0] - edges[q][0][0]) * edges[q][3] + (c[2] - edges[q][0][1]) * edges[q][4]), (c[0] - edges[q][0][0]) * edges[q][3] + (c[2] - edges[q][0][1]) * edges[q][4] - edges[q][2]))
                        a, b, l, tx, tz, nx, nz = edges[e]; u = (c[0] - a[0]) * tx + (c[2] - a[1]) * tz; y = c[1] + .4
                        lv = max([q for q in range(len(levels)) if levels[q][0] <= y]); flat = abs(math.cos(math.radians(yaw - math.degrees(math.atan2(nx, nz))))) > .9
                        if not ground and lv == 0: lv = 1
                        if ground: lv = 0
                        if roof:
                            # Cornice and parapet: to the roof, in lengths.
                            own = [(w, next((d for d, p in roofs if inside(p, *at(w, (w['u0'] + w['u1']) / 2))), None)) for w in W if w['tag'] == 'w%d' % e and w['lv'] == len(levels) - 1]
                        else: own = [(w, w['p']) for w in W if w['tag'] == 'w%d' % e and w['lv'] == lv]
                        for w, d in own:
                            lo, hi = w['u0'] if w['u0'] > .01 else -1, w['u1'] if w['u1'] < l - .01 else l + 1
                            if wide > 1.5 and flat and f['shape'] != 'taper' and not (lo - .2 <= u - wide / 2 and u + wide / 2 <= hi + .2) and wide > 4 or wide > 6:
                                p0, p1 = max(lo, u - wide / 2), min(hi, u + wide / 2)
                                if p1 - p0 > .02: give.append((d, [c[0] + tx * ((p0 + p1) / 2 - u), c[1], c[2] + tz * ((p0 + p1) / 2 - u)], p1 - p0))
                            elif lo <= u < hi: give.append((d, c, wide)); break
                    for d, at_, wd in give:
                        if d is None: continue
                        g = dict(f); g['at'] = [num(at_[q] * K - d['at'][q]) for q in range(3)]; g['size'] = [num(wd * K)] + f['size'][1:]; d['fittings'].append(g)
    for d in P: d.pop('over', None)
    s.d['frame'] = 'Eixample/' + s.sid
    return dict(parts=P, bonds=B)

def concrete(s, Q, P, W, out, gx, gz, levels, T, D, part, fit, bond, at, behind, furnish, roofs):
    """Columns, slabs and two stiff walls of a house of the sixties. The brick outside only fills it."""
    n = len(levels); top = levels[-1][0] + levels[-1][1]; GREY, PAPER = 'A9A398', ['D8D2C0', 'B9C6C4', 'E0DACB', 'D3C0BA']
    attic = next((d for d in s.d['parts'] if d['id'].endswith('attic')), None); att = None
    if attic: q = attic['plan']; att = [(q[i] / K + attic['at'][0] / K, q[i + 1] / K + attic['at'][2] / K) for i in range(0, len(q), 2)]
    def bays(base):
        xs, zs = [-99] + gx + [99], [-99] + gz + [99]; made = []
        for i in range(len(xs) - 1):
            for j in range(len(zs) - 1):
                b = base
                for nx, nz, d in ((-1, 0, -xs[i]), (1, 0, xs[i + 1]), (0, -1, -zs[j]), (0, 1, zs[j + 1])): b = clip(b, nx, nz, d) if len(b) > 2 else b
                if len(b) > 2 and abs(area(b)) > .8: made.append(((i, j), ccw(b)))
        return made
    def near(p, poly):
        """The point of a convex outline nearest to p, or p when it lies inside."""
        if inside(poly, *p): return p
        best = None
        for a, b, l, tx, tz, nx, nz in sides(poly):
            f = max(0, min(l, (p[0] - a[0]) * tx + (p[1] - a[1]) * tz)); q = (a[0] + tx * f, a[1] + tz * f)
            if best is None or math.dist(p, q) < math.dist(p, best): best = q
        return best
    rooms = bays(out); safe = shrink(out, T + .32); posts = []
    spots = [(x, z) for x in gx for z in gz if inside(safe, x, z)] + [v for _, b in rooms for v in b]
    for v in spots:
        q = near(v, safe)
        if all(math.dist(q, o) > 2 for o in posts): posts.append(q)
    stand = {}                                   # (level, post) -> its part
    high = [(i, q) for i, q in enumerate(posts) if att and inside(shrink(att, .7), *q)]
    def post(lv, i, q, y, h, c):
        d = part('%d/c%d/0' % (lv, i), box(q[0] - c / 2, q[0] + c / 2, q[1] - c / 2, q[1] + c / 2), y, y + h, GREY, 'concrete', 'column', c * c * h * 25)
        if lv == 0: d['anchored'] = True
        elif (lv - 1, i) in stand: bond(stand[lv - 1, i], d, (q[0], y - D / 2, q[1]), (c, 0, 0), (0, 0, c), 'cast')
        stand[lv, i] = d
    for lv, (y, h) in enumerate(levels):
        for i, q in enumerate(posts): post(lv, i, q, y, h - (D if lv < n - 1 else 0), max(.35, round(.3 + .027 * (n - lv), 2)))
    for i, q in high: post(n, i, q, top + .3, 2.9, .35)
    # Two concrete walls by the stair, square to each other: without them a frame sways.
    cores = []
    def line(axis, v): return sorted((q[1 - axis], i) for i, q in enumerate(posts) if abs(q[axis] - v) < .2)
    for axis, lines in ((0, gx), (1, gz)):
        if not lines: continue
        v = lines[len(lines) // 2]; on = line(axis, v)
        if len(on) < 2: continue
        k = (len(on) - 1) // 2; a, b = on[k][0] + .45, on[k + 1][0] - .45
        if b - a > 1: cores.append((axis, v, a, b, []))
    for ci, (axis, v, a, b, made) in enumerate(cores):
        for lv, (y, h) in enumerate(levels):
            h -= D if lv < n - 1 else 0; quad = box(v - .125, v + .125, a, b) if axis == 0 else box(a, b, v - .125, v + .125)
            d = part('%d/k%d/0' % (lv, ci), quad, y, y + h, GREY, 'concrete', 'core', (b - a) * h * .25 * 25, (1, 0, 0) if axis == 0 else (0, 0, 1)); m = (a + b) / 2
            if lv == 0: d['anchored'] = True
            else: bond(made[-1], d, (v, y - D / 2, m) if axis == 0 else (m, y - D / 2, v), (0, 0, b - a) if axis == 0 else (b - a, 0, 0), (.25, 0, 0) if axis == 0 else (0, 0, .25), 'cast')
            made.append(d)
    # Slabs: one to a bay, on the column heads, joined to the next bay along its edges.
    plates = {}
    for lv in range(1, n + 2):
        roof = lv == n; lid = lv == n + 1
        if lid and not att: break
        y = top + 3.45 if lid else top + .3 if roof else levels[lv][0]; thick = .25 if lid else D; row_ = []
        for (i, j), plan in (bays(att) if lid else rooms):
            plan = shrink(plan, .004); cx, cz = middle(plan)
            if len(plan) < 3: continue
            m = behind(cx, cz, y - .1) if roof or lid else None
            d = part('%d/%s%d%d/0' % (lv, 'l' if lid else 'r' if roof else 's', i, j), plan, y - thick, y, m['color'] if m else '9E988E', m['material'] if m else 'concrete', 'roof' if m else 'slab', abs(area(plan)) * (6.5 if m else 7.5))
            if lid: d['over'] = True
            seats = []
            for v in plan:
                o = min(range(len(posts)), key=lambda q: math.dist(posts[q], v))
                if o not in seats and math.dist(posts[o], v) < 2.4: seats.append(o)
            for o in seats:
                q = posts[o]; l = max(.01, math.dist(q, (cx, cz))); w = (q[0] + (cx - q[0]) / l * .2, q[1] + (cz - q[1]) / l * .2)
                e = near(w, plan); w = ((w[0] + e[0]) / 2, (w[1] + e[1]) / 2)   # one just beside the slab reaches it with its head
                if (lv - 1, o) in stand: bond(stand[lv - 1, o], d, (w[0], y - thick, w[1]), (.5, 0, 0), (0, 0, .5), 'cast', .3 if roof else .2)
                if (lv, o) in stand: bond(d, stand[lv, o], (w[0], y, w[1]), (.5, 0, 0), (0, 0, .5), 'cast', .2)
            for axis, v, a, b, made in cores:
                if lid: break
                lo, hi = max(a, min(p[1 - axis] for p in plan)), min(b, max(p[1 - axis] for p in plan))
                if hi - lo < .3 or min(abs(p[axis] - v) for p in plan) > .05: continue
                o = v + (.08 if (cx, cz)[axis] > v else -.08); m_ = (lo + hi) / 2; w = (o, m_) if axis == 0 else (m_, o)
                face = ((0, 0, hi - lo) if axis == 0 else (hi - lo, 0, 0), (.15, 0, 0) if axis == 0 else (0, 0, .15))
                bond(made[lv - 1], d, (w[0], y - thick, w[1]), *face, 'cast', .5)
                if lv < n: bond(d, made[lv], (w[0], y, w[1]), *face, 'cast', .5)
            for (i2, j2), plan2, d2 in row_:
                if abs(i - i2) + abs(j - j2) != 1: continue
                axis = 0 if i != i2 else 1; v = (gx if axis == 0 else gz)[min(i, i2) if axis == 0 else min(j, j2)]
                e = [sorted(p[1 - axis] for p in q if abs(p[axis] - v) < .05) for q in (plan, plan2)]
                if min(len(q) for q in e) < 2: continue
                lo, hi = max(q[0] for q in e), min(q[-1] for q in e)
                if hi - lo > .3: bond(d2, d, (v, y - thick / 2, (lo + hi) / 2) if axis == 0 else ((lo + hi) / 2, y - thick / 2, v), (0, 0, hi - lo) if axis == 0 else (hi - lo, 0, 0), (0, thick, 0), 'fastened', 1 if roof or lid else .5)
            row_.append(((i, j), plan, d))
            if roof: roofs.append((d, plan))
            if lid: roofs.append((d, plan, 1))
            if roof or lid: continue
            # What is seen of the flat: a floor, thin walls round the rooms, furniture.
            fl = shrink(plan, .02); qx, qz = middle(fl); tile = Q.choice([('A9795C', 'rasilla'), ('B7A58C', 'rasilla'), ('9A7650', 'wood'), ('C9C2B4', 'concrete')])
            fit(d, 'taper', (qx, y + .008, qz), (max(p[0] for p in fl) - min(p[0] for p in fl), .02, max(p[1] for p in fl) - min(p[1] for p in fl)), tile[0], tile[1], plan=[v for a, b in fl for v in (a - qx, b - qz)])
            furnish(d, plan, y); h = levels[lv][1] - (D if lv < n - 1 else 0) - .02
            for axis, lines in ((0, gx), (1, gz)):
                for v in lines:
                    e = sorted(p[1 - axis] for p in plan if abs(p[axis] - v) < .05)
                    if len(e) < 2 or (cx, cz)[axis] > v or Q.random() < .22 or any(k[0] == axis and abs(k[1] - v) < .1 and k[2] < (e[0] + e[-1]) / 2 < k[3] for k in cores): continue
                    lo, hi = e[0] + .3, e[-1] - .3
                    if hi - lo < 1.6: continue
                    gap = Q.uniform(lo + .2, hi - 1.1); c = Q.choice(PAPER); o = v - .07
                    for a, b, y0 in ((lo, gap, 0), (gap + .9, hi, 0), (gap, gap + .9, 2.1)):
                        if b - a > .05: fit(d, 'box', (o, y + (y0 + h) / 2, (a + b) / 2) if axis == 0 else ((a + b) / 2, y + (y0 + h) / 2, o), (.1, h - y0, b - a) if axis == 0 else (b - a, h - y0, .1), c, 'plaster')
        plates[lv] = row_
    # The outside stands on the edge of each slab, and is kept upright by the next. A panel over the gap
    # between two slabs goes by the one with more of it.
    for w in W:
        y, h = levels[w['lv']]
        for lv, head in ((w['lv'], False), (w['lv'] + 1, True)):
            best = None
            for _, plan, d in plates.get(lv, []):
                for a, b, l, tx, tz, nx, nz in sides(plan):
                    if nx * w['n'][0] + nz * w['n'][1] < .99 or abs((a[0] - w['a'][0]) * nx + (a[1] - w['a'][1]) * nz) > .05: continue
                    o = sorted((p[0] - w['a'][0]) * w['d'][0] + (p[1] - w['a'][1]) * w['d'][1] for p in (a, b)); lo, hi = max(o[0], w['u0']), min(o[1], w['u1'])
                    if hi - lo > .15 and (best is None or hi - lo > best[0]): best = (hi - lo, d)
            if best:
                    d = best[1]; x, z = at(w, (w['u0'] + w['u1']) / 2); run = [q * (w['u1'] - w['u0']) for q in (w['d'][0], 0, w['d'][1])]
                    if head: bond(d, w['p'], (x, y + h - (D if w['lv'] < n - 1 else 0), z), run, (0, .2, 0), 'tie')
                    else: bond(d, w['p'], (x, y, z), run, [q * T for q in (w['n'][0], 0, w['n'][1])], 'mortar', w['solid'])
    if not att: return
    # The flat set back on the roof stands on brick walls of its own.
    for e, (a, b, l, tx, tz, nx, nz) in enumerate(sides(att)):
        m = max(1, round(l / 3))
        for k in range(m):
            u0, u1 = l * k / m, l * (k + 1) / m; g0, g1 = (T if k == 0 and e % 2 else 0), (T if k == m - 1 and e % 2 else 0)
            quad = [(a[0] + tx * u - nx * o, a[1] + tz * u - nz * o) for u, o in ((u0 + g0, 0), (u1 - g1, 0), (u1 - g1, T), (u0 + g0, T))]
            d = part('%d/a%d/%d' % (n, e, k), ccw(quad), top + .3, top + 3.2, 'A06246', 'brick', 'wall', (u1 - u0) * 2.9 * T * 14, (nx, 0, nz)); d['over'] = True
            x, z = a[0] + tx * (u0 + g0 + u1 - g1) / 2, a[1] + tz * (u0 + g0 + u1 - g1) / 2; yaw = math.degrees(math.atan2(nx, nz))
            for o, c in ((.006, attic['color']), (-T - .006, Q.choice(PAPER))): fit(d, 'box', (x + nx * o, top + 1.75, z + nz * o), (u1 - u0 - g0 - g1 - .02, 2.9, .02), c, 'plaster', yaw)
            for lv, y, kind, deep, solid in ((n, top + .3, 'cast', (nx * T, 0, nz * T), .1), (n + 1, top + 3.2, 'cast', (nx * T, 0, nz * T), .1)):
                best = max(plates[lv], key=lambda q: sum(inside(q[1], a[0] + tx * (u0 + (u1 - u0) * (j + .5) / 12) - nx * T / 2, a[1] + tz * (u0 + (u1 - u0) * (j + .5) / 12) - nz * T / 2) for j in range(12)))
                for _, plan, o in plates[lv] if y > top + 1 else [best]:
                    f = [(j + .5) / 12 for j in range(12)] if y < top + 1 else [(j + .5) / 12 for j in range(12) if inside(plan, a[0] + tx * (u0 + (u1 - u0) * (j + .5) / 12) - nx * T / 2, a[1] + tz * (u0 + (u1 - u0) * (j + .5) / 12) - nz * T / 2)]
                    if len(f) < 2: continue
                    u = u0 + (u1 - u0) * sum(f) / len(f); q = (a[0] + tx * u - nx * T / 2, y, a[1] + tz * u - nz * T / 2); w = [(u1 - u0) * len(f) / 12 * c for c in (tx, 0, tz)]
                    if y > top + 1: bond(d, o, q, w, deep, kind, solid)
                    else: bond(o, d, q, w, deep, kind, solid)

for lot in LOTS: build(*lot)
# Where the walls or columns of the corner houses stand; the others are divided evenly.
LINES = {'nw0': ((-20.5, -15.2), (17, 22.9)), 'ne0': ((16.6, 22.9, 28.4, 34), (17.6, 23.2, 29, 34.7, 40.4)),
         'se0': ((16.2, 22.2, 28.4), (-15.4, -21.4, -28)), 'sw0': ((-22.6, -16.2), (-15.6, -21.9, -28.6))}
FRAMES = {}
for b in BUILDS:
    FRAMES[b.sid] = frame(b, *([[sorted(v) for v in LINES[b.sid]]] if b.sid in LINES else []), **(dict(well=(1, 2), seed=7) if b.sid == 'nw0' else {}))

# ------------------------------------------------------------ ground and street

def slab(group, plan, y0, y1, color, mat, **kw):
    x, z = middle(plan); w = max(a for a, _ in plan) - min(a for a, _ in plan); l = max(b for _, b in plan) - min(b for _, b in plan)
    scene(group, 'taper', (x, (y0 + y1) / 2, z), (w, y1 - y0, l), color, mat, plan=[v for a, b in plan for v in (a - x, b - z)], **kw)

FAR = 420
slab('road', box(-FAR, FAR, -FAR, FAR), -.6, 0, '5B5C5E', 'asphalt', solid=True, flat=True)
CURBX, CURBZ = (-4.9, 5.1), (-4.4, 5.6)   # edges of the roadways
def pavement(x0, x1, z0, z1, cut, near):
    """One block's pavement, with its corners cut. near: detailed."""
    p = [(x0 + cut, z0), (x1 - cut, z0), (x1, z0 + cut), (x1, z1 - cut), (x1 - cut, z1), (x0 + cut, z1), (x0, z1 - cut), (x0, z0 + cut)]
    if near:
        slab('paths', p, 0, .13, 'A9A49A', 'concrete', solid=True); slab('paths', shrink(p, .22), .13, .15, '98938A', 'paving')
    else: slab('paths', p, 0, .15, '98938A', 'paving')
M = 133.3
for i in range(-3, 3):
    for j in range(-3, 3):
        pavement(i * M + CURBX[1], (i + 1) * M + CURBX[0], j * M + CURBZ[1], (j + 1) * M + CURBZ[0], 17.9, i in (-1, 0) and j in (-1, 0))

def mark(x0, x1, z0, z1, c='D9D9D4', y=.012): scene('paint', 'box', ((x0 + x1) / 2, y, (z0 + z1) / 2), (x1 - x0, .01, z1 - z0), c, 'marking', flat=True)
# Crossings of Pau Claris: wide bars. Crossings of València: two lines of blocks, as surveyed.
for zc in (-23.4, 26.6):
    x = CURBX[0] + .4
    while x < CURBX[1] - .4: mark(x, x + .5, zc - 2, zc + 2); x += 1.0
for xc in (-25.3, 27.2):
    z = CURBZ[0] + .4
    while z < CURBZ[1] - .4: mark(xc - 2, xc + 2, z, z + .5); z += 1.0
# Stop lines, lanes, cycle tracks. Traffic comes down Pau Claris and runs towards +x on València.
mark(CURBX[0] + .2, 3.3, 30.0, 30.45); mark(-31.7, -31.25, CURBZ[0] + .2, 3.8)
mark(CURBX[0] + .2, 3.3, 33.2, 33.5); mark(-34.8, -34.5, CURBZ[0] + .2, 3.8)
def dashes(along, at, lo, hi, on, off, w=.12, c='D9D9D4'):
    u = lo
    while u + on < hi:
        mark(at - w / 2, at + w / 2, u, u + on, c) if along == 'z' else mark(u, u + on, at - w / 2, at + w / 2, c); u += on + off
for lane in (-2.15, .6):
    for lo, hi in ((35, 128), (-128, -27)): dashes('z', lane, lo, hi, 2, 3.5)
    for lo, hi in ((-128, -36), (31, 128)): dashes('x', lane + .5, lo, hi, 2, 3.5)
for lo, hi in ((31, 128), (-128, -27)):
    dashes('z', 3.45, lo, hi, 1.9, .05, .16); dashes('z', -4.75, lo, hi, 1.9, .05, .1, 'C9A63A')
for lo, hi in ((-128, -33), (31, 128)):
    dashes('x', 3.95, lo, hi, 1.9, .05, .16); dashes('x', -4.25, lo, hi, 1.9, .05, .1, 'C9A63A')
dashes('z', 3.45, -21, 24, .5, .5, .3); dashes('z', 4.95, -21, 24, .5, .5, .3); dashes('x', 3.95, -23, 25, .5, .5, .3); dashes('x', 5.45, -23, 25, .5, .5, .3)
def arrow(x, z, yaw):
    a = math.radians(yaw); fx, fz = math.sin(a), math.cos(a)
    scene('paint', 'box', (x, .012, z), (.16, .01, 2.6), 'D9D9D4', 'marking', yaw, flat=True)
    scene('paint', 'taper', (x + fx * 1.9, .012, z + fz * 1.9), (.7, .01, 1.2), 'D9D9D4', 'marking', plan=[v for u, w in ((-.4, -.6), (.4, -.6), (0, .7)) for v in (u * fz + w * fx, -u * fx + w * fz)], flat=True)
for l in (-3.5, -.8, 2): arrow(l, 40, 180); arrow(l, -40, 180)
for l in (-3, -.3, 2.3): arrow(-42, l + .2, 90); arrow(44, l + .2, 90)
# Loading bays along the cut corners, in yellow zigzag and white boxes.
def cornerline(sx, sz, d0, u0, u1, w, c='D9D9D4'):
    """A line along a cut corner; d0 is how far the line x+z lies from the middle."""
    h = math.sqrt(.5); mx, mz = sx * d0 * h, sz * d0 * h; tx, tz = -sx * h, sz * h; u = (u0 + u1) / 2
    scene('paint', 'box', (mx + tx * u, .012, mz + tz * u), (u1 - u0, .01, w), c, 'marking', math.degrees(math.atan2(-tz, tx)), flat=True)
CUTS = [(1, 1, (5.1 + 5.6 + 17.9) / math.sqrt(2)), (-1, 1, (4.9 + 5.6 + 17.9) / math.sqrt(2)), (1, -1, (5.1 + 4.4 + 17.9) / math.sqrt(2)), (-1, -1, (4.9 + 4.4 + 17.9) / math.sqrt(2))]
for sx, sz, d in CUTS:
    cornerline(sx, sz, d - 2.3, -8.5, 8.5, .12)
    for u in (-8.5, -3, 3, 8.5):
        h = math.sqrt(.5); tx, tz = -sx * h, sz * h
        scene('paint', 'box', (sx * (d - 1.15) * h + tx * u, .012, sz * (d - 1.15) * h + tz * u), (.12, .01, 2.3), 'D9D9D4', 'marking', math.degrees(math.atan2(-tz, tx)), flat=True)
for _ in range(26):   # manhole covers
    q = R.choice([(R.uniform(-4, 4), R.uniform(-85, 85)), (R.uniform(-85, 85), R.uniform(-3.5, 4.5))])
    scene('paint', 'cylinder', (q[0], .008, q[1]), (.68, .008, .68), '3E3F40', 'asphalt', sides=12, flat=True)

LEAF = ['8E9A4E', '7F9248', '97A057', '859A52', '738A44', 'A2A35A']
def tree(x, z, near=True):
    w = R.uniform(4.6, 6.4); h = R.uniform(8.2, 10.8)
    scene('trees' if near else 'far trees', 'tree', (x, .1, z), (w, h, w), R.choice(LEAF), sides=130 if near else 26)
    if near: scene('paint', 'box', (x, .155, z), (1.15, .02, 1.15), '4A3A2A', 'grass', flat=True)
ROWX, ROWZ = (CURBX[0] - .95, CURBX[1] + .95), (CURBZ[0] - .95, CURBZ[1] + .95)
for sgn in (-1, 1):
    u = 33.5
    while u < 125:
        for x in ROWX:
            if R.random() < .9: tree(x, sgn * u + R.uniform(-.3, .3), u < 96)
        for z in ROWZ:
            if R.random() < .9: tree(sgn * u + R.uniform(-.3, .3), z, u < 96)
        u += 8
for i in (-2, -1, 1, 2):   # the neighbouring streets
    u = -260
    while u < 260:
        if abs((u + M / 2) % M - M / 2) > 24:
            for e in (-6, 6.3):
                if R.random() < .8: tree(i * M + e, u, False)
                if R.random() < .8: tree(u, i * M + e, False)
        u += 9.5

def lamp(x, z, yaw):
    a = math.radians(yaw); ox, oz = math.sin(a), math.cos(a)
    scene('posts', 'cylinder', (x, 4.2, z), (.16, 8.4, .16), '3A3E3E', 'metal', sides=8); scene('posts', 'cylinder', (x, .5, z), (.3, 1, .3), '3A3E3E', 'metal', sides=8)
    for s_, r_, h_ in ((1, 2.2, 8.3), (-1, 1.1, 5)):
        scene('posts', 'box', (x + s_ * ox * r_ / 2, h_, z + s_ * oz * r_ / 2), (.07, .07, r_), '3A3E3E', 'metal', yaw)
        scene('posts', 'box', (x + s_ * ox * r_, h_ - .05, z + s_ * oz * r_), (.3, .12, .75), '4A4E4E', 'metal', yaw)
def signal(x, z, yaw, arm=0):
    a = math.radians(yaw); ox, oz = math.sin(a), math.cos(a)
    scene('posts', 'cylinder', (x, 1.9, z), (.13, 3.8, .13), '2E3232', 'metal', sides=8)
    def head(px, py, pz):
        scene('posts', 'box', (px, py, pz), (.34, .98, .26), '1C1E1E', 'metal', yaw)
        for i, c in enumerate(('3A0A08', '3A2806', '1FD07A')): scene('posts', 'cylinder', (px + ox * .14, py + .3 - i * .3, pz + oz * .14), (.22, .04, .22), c, 'lamp', turn=(90, yaw, 0), sides=10)
    head(x + ox * .2, 3, z + oz * .2); head(x + ox * .2, 1.9, z + oz * .2)
for sgn in (-1, 1):
    for u in (29, 53, 77): lamp(CURBX[1] + .7, sgn * u, -90); lamp(sgn * (u + 12), CURBZ[0] - .7, 0)
for sx, sz, d in CUTS:
    h = math.sqrt(.5); lamp(sx * (d + .8) * h, sz * (d + .8) * h, math.degrees(math.atan2(-sx, -sz)))
for x, z, yaw in ((-5.9, 29.6, 0), (5.9, 29.9, 0), (-31.2, -5.3, -90), (-31.2, 6.4, -90), (-5.7, -26, 0), (5.9, -26, 0), (30, -5.3, -90), (30, 6.4, -90)): signal(x, z, yaw)

# Vehicles. Colours as on the road: mostly white, grey and black.
PAINTS = ['E8E9E8', 'DADCDC', 'F0F0EE', '1A1B1D', '26282B', '8E9295', 'A9ADAF', '5A5E62', '2B3A55', '7C1A18', '3F4A3C', '8A7A62', 'B8BCC0', '1F3A4F']
SORTS = {0: (1.78, 1.47, 4.05), 1: (1.82, 1.45, 4.6), 2: (1.86, 1.64, 4.4), 3: (1.98, 2.3, 5.3), 4: (1.82, 1.5, 4.65), 5: (2.55, 3.05, 12), 6: (2.3, 3, 7), 7: (.7, 1.1, 1.95)}
def car(x, z, yaw, sort=None, color=None):
    if sort is None: sort = R.choices([0, 1, 2, 3, 4], [26, 14, 26, 12, 22])[0]
    c = color or (R.choice(['F0F0EE', 'E4E5E4', 'DADCDC', '3A5A78']) if sort in (3, 6) else 'B3121A' if sort == 5 else R.choice(PAINTS))
    scene('traffic', 'car', (x, .02, z), SORTS[sort], c, 'lacquer', yaw + R.uniform(-1.3, 1.3), sides=sort)
    return SORTS[sort][2]
def queue(along, lane, start, step, count, yaw, gap, p=.9, bus=False):
    u = start
    for i in range(count):
        sort = 5 if bus and i == 1 else None
        if R.random() < p or sort == 5:
            s_ = sort if sort is not None else R.choices([0, 1, 2, 3, 4], [26, 14, 26, 12, 22])[0]
            l = SORTS[s_][2]; u += step * l / 2
            x, z = (lane + R.uniform(-.15, .15), u) if along == 'z' else (u, lane + R.uniform(-.15, .15))
            car(x, z, yaw, s_); u += step * (l / 2 + R.uniform(*gap))
        else: u += step * 7
# Pau Claris waits at its light; València flows through the crossing.
for lane, b in ((-3.5, False), (-.8, False), (2.0, False)): queue('z', lane, 31.2 if lane != 2 else 34, 1, 9, 180, (1.1, 2.4), .93, b)
for lane in (-3.5, -.8, 2): queue('z', lane, -30 - R.uniform(0, 8), -1, 7, 180, (4, 14), .8)
for lane, b in ((-3.0, True), (-.25, False), (2.45, False)):
    queue('x', lane, -33 - R.uniform(3, 9), -1, 6, 90, (3, 10), .85, b); queue('x', lane, 31 + R.uniform(1, 8), 1, 7, 90, (2.5, 9), .85)
for x, z, s_ in ((-13, -.3, 4), (-3.5, 2.4, 0), (4.5, -2.9, 2), (14, .0, 1), (15.5, 2.6, 4), (-17, -3, 3), (-11, 2.7, 1), (-19, 2.3, 2), (5.5, .1, 4), (12, -3, 0), (22, -3.1, 1), (20, 2.5, 0)): car(x, z, 90, s_)
for sx, sz, d in CUTS:   # parked along the cut corners
    h = math.sqrt(.5); yaw = math.degrees(math.atan2(-sx, sz)); u = -7.6
    for _ in range(3):
        s_ = R.choice([0, 2, 3, 3, 6, 1]); l = SORTS[s_][2]
        if u + l > 9: break
        if R.random() < .9: car(sx * (d - 1.2) * h - sx * h * (u + l / 2), sz * (d - 1.2) * h + sz * h * (u + l / 2), yaw, s_)
        u += l + .9
    for i in range(R.randint(5, 9)):   # motorcycles on the pavement edge
        v = -7 + i * .95; scene('traffic', 'car', (sx * (d + .9) * h - sx * h * v, .15, sz * (d + .9) * h + sz * h * v), SORTS[7], R.choice(PAINTS), 'lacquer', yaw + 62, sides=7)
for i in (-1, 1):   # a few on the neighbouring streets
    for u in range(-120, 121, 9):
        if R.random() < .55: car(i * M + R.choice([-3, 0, 3]), u, 0)
        if R.random() < .55: car(u, i * M + R.choice([-3, 0, 3]), 90)

COATS = ['2A2D33', '1E1F22', '5A4632', '7C2A26', '33506B', 'C9BBA0', '8A8F92', 'D8D4CC', '4A5A3C', 'B5863A', '394248', '9C4A3C', 'E3E3E0', '6A4A66']
def person(x, z, yaw, y=.15): scene('people', 'person', (x, y, z), (.5, 1.7, .4), R.choice(COATS), 'cloth', yaw)
for _ in range(150):
    along = R.choice('xz'); u = R.choice((-1, 1)) * R.uniform(24, 92); off = R.choice((R.uniform(-8.6, -6.6), R.uniform(7.2, 9.3)))
    person(*((off, u) if along == 'z' else (u, off)), (0 if along == 'z' else 90) + R.choice((0, 180)) + R.uniform(-20, 20))
for zc in (-23.4, 26.6):
    for _ in range(9): person(R.uniform(-4, 4.5), zc + R.uniform(-1.6, 1.6), R.choice((90, -90)) + R.uniform(-15, 15), .02)
for xc in (-25.3, 27.2):
    for _ in range(5): person(xc + R.uniform(-1.6, 1.6), R.choice((-5.6, 6.8)) + R.uniform(-.8, .8), R.choice((0, 180)))
for sx, sz, d in CUTS:
    for _ in range(15):
        u, v = R.uniform(-9, 9), R.uniform(1.4, 4.2); h = math.sqrt(.5); person(sx * (d + v) * h - sx * h * u, sz * (d + v) * h + sz * h * u, R.uniform(0, 360))
# Terraces, bins, benches, kiosks.
for sx, sz, d in CUTS:
    h = math.sqrt(.5); yaw = math.degrees(math.atan2(-sx, sz)); sun = R.choice(['E9E2D0', 'B8452F', '2F5D46'])
    for i in range(3):
        u, v = -7 + i * 2.6, 2.9; x, z = sx * (d + v) * h - sx * h * u, sz * (d + v) * h + sz * h * u
        scene('corners', 'cylinder', (x, .88, z), (.7, .04, .7), 'C9CCCC', 'metal', sides=10); scene('corners', 'cylinder', (x, 1.3, z), (.06, 2.4, .06), 'D8D8D4', 'metal', sides=5)
        scene('corners', 'taper', (x, 2.6, z), (2.3, .4, 2.3), sun, 'cloth', yaw, top=(.05, .05), shift=(0, 0))
        for e in range(4):
            q = math.radians(90 * e + 45); scene('corners', 'box', (x + math.cos(q) * .75, .6, z + math.sin(q) * .75), (.42, .5, .42), '4A4E50', 'metal', yaw)
    for i in range(4):
        u = 3.5 + i * 1.5; x, z = sx * (d + .85) * h - sx * h * u, sz * (d + .85) * h + sz * h * u
        scene('corners', 'box', (x, .85, z), (1.35, 1.4, 1.1), ['7C8A4A', '3F6FA0', 'C9A63A', '6E7376'][i], 'lacquer', yaw); scene('corners', 'box', (x, 1.6, z), (1.4, .14, 1.15), '3A3E40', None, yaw)

# ------------------------------------------------------------ yards and the city beyond

for p in YARDS:
    x0, x1, z0, z1 = min(a for a, _ in p), max(a for a, _ in p), min(b for _, b in p), max(b for _, b in p)
    u = z0
    while u < z1 - 4:
        v = min(z1, u + R.uniform(9, 16)); h = R.uniform(3.6, 6)
        if z1 - v < 5: v = z1
        slab('yards', box(x0, x1, u, v), .15, h, 'C6B9A2', 'render', solid=True)
        slab('yards', box(x0 + .3, x1 - .3, u + .2, v - .2), h, h + .06, R.choice(['98705C', 'B7AF9F', '9A9488', '8C4F3B']), R.choice(['rasilla', 'gravel', 'concrete']))
        slab('yards', box(x0, x1, u, u + .25), h, h + .7, 'C6B9A2', 'render')
        for _ in range(int((x1 - x0) * (v - u) / 45)):
            x, z = R.uniform(x0 + 1.5, x1 - 1.5), R.uniform(u + 1.3, v - 1.3); c = R.random()
            if c < .3: scene('yards', 'box', (x, h + .5, z), (1.6, .9, .9), 'C4C8C6', 'metal')
            elif c < .55: scene('yards', 'box', (x, h + .25, z), (2.6, .5, 1.3), '8FA0A4', 'glass')
            elif c < .8: scene('yards', 'ball', (x, h + .5, z), (1.5, 1.2, 1.5), R.choice(['3F5A2C', '55703A', '2F4A22']), 'grass')
            else: scene('yards', 'box', (x, h + .8, z), (.7, 1.5, .7), 'B9A98C', 'render')
        u = v

data = json.load(open(os.path.join(HERE, 'data', 'pau_claris_valencia.json'), encoding='utf-8'))
def blockish(plan, h, color, roof):
    p = ccw([q for i, q in enumerate(plan) if math.dist(q, plan[i - 1]) > .3])
    if len(p) < 3: return
    x, z = middle(p); w = max(a for a, _ in p) - min(a for a, _ in p); l = max(b for _, b in p) - min(b for _, b in p)
    d = item('block', (x, 0, z), (w, h, l), color, 'backdrop', plan=[v for a, b in p for v in (a - x, b - z)]); d['cells'] = ears(p)
    g = SCENE.setdefault('beyond', dict(id='beyond', solid=True, flat=False, items=[])); g['items'].append(d)
    e = dict(d); e['at'] = scaled((x, h, z)); e['size'] = scaled((w, .25, l)); e['color'] = roof; e['material'] = 'rasilla' if roof[:2] in ('98','8F') or roof[0] in '89' and int(roof[:2],16)-int(roof[4:],16)>30 else 'gravel'; g['items'].append(e)
parts = [o for o in data['outlines'] if o['kind'] == 'part']; done = 0; BUILT = []
for o in data['outlines']:
    x, z = middle(o['plan']); far = math.hypot(x, z)
    if abs(x) < 93 and abs(z) < 92 or far > 340 or abs(area(o['plan'])) < 20: continue
    if o['kind'] == 'building' and any(q['levels'] and inside(o['plan'], *middle(q['plan'])) for q in parts): continue
    n = o['levels'] or R.choice([1, 5, 6, 6, 7]); n = min(n, 11)
    plan = o['plan']
    x0, x1, z0, z1 = min(a for a, _ in plan), max(a for a, _ in plan), min(b for _, b in plan), max(b for _, b in plan)
    if x0 < 92 and x1 > -92 and z0 < 91 and z1 > -91:
        # Reaches into what is modelled by hand: keep only the part outside.
        near = [L[1] for L in LOTS] + YARDS
        shared = sum(inside(plan, i + .5, j + .5) and any(inside(q, i + .5, j + .5) for q in near) for i in range(int(x0) - 1, int(x1) + 1) for j in range(int(z0) - 1, int(z1) + 1))
        if shared > 5:
            plan = ccw(plan)
            plan = clip(plan, 0, -1 if z > 0 else 1, -91) if abs(z) >= 92 else clip(plan, -1 if x > 0 else 1, 0, -92)
            if len(plan) < 3 or abs(area(plan)) < 12: continue
    BUILT.append(plan)
    blockish(plan, (GROUND + STOREY * (n - 1)) if n > 1 else 5, tone(R.choice(CREAMS + BRICKS[:1]), 6), tone(R.choice(['98705C', '8F6B58', 'B7AF9F', '9A9488']), 5)); done += 1

# Trees and cars of the neighbouring streets were set on an even grid: drop those inside a house.
for name in ('far trees', 'traffic'):
    SCENE[name]['items'] = [d for d in SCENE[name]['items'] if not any(inside(p, d['at'][0] / K, d['at'][2] / K) for p in BUILT)]

board = dict(id='Eixample', format=2, revision=1, units='m', axes='x-right y-up z-back left-handed', metre=K, detail=4, source='guessed', credit='Outlines and storeys (c) OpenStreetMap contributors, ODbL 1.0, https://www.openstreetmap.org/copyright', generator='Models/eixample.py',
             camera=dict(focus=scaled((1, 4, 12)), yaw=4, pitch=46, distance=num(205 * K), fov=20), structures=STRUCT, scenery=list(SCENE.values()))
out = os.path.join(HERE, '..', 'Assets', 'Game', 'Resources', 'Maps', 'Eixample.json')
json.dump(board, open(out, 'w', encoding='utf-8'), separators=(',', ':'))
# The bones of each house, packed, in a file of their own: read only when the house is damaged.
den = os.path.join(HERE, '..', 'Assets', 'Game', 'Resources', 'Frames', 'Eixample'); os.makedirs(den, exist_ok=True); packed = 0
for sid, f in FRAMES.items():
    raw = gzip.compress(json.dumps(f, separators=(',', ':')).encode(), 9, mtime=0); packed += len(raw)
    with open(os.path.join(den, sid + '.bytes'), 'wb') as h: h.write(raw)
print('frames', len(FRAMES), 'pieces', sum(len(f['parts']) for f in FRAMES.values()), 'joints', sum(len(f['bonds']) for f in FRAMES.values()), 'MB', round(packed / 1e6, 2))
print('structures', len(STRUCT), 'parts', sum(len(s['parts']) for s in STRUCT), 'beyond', done, 'MB', round(os.path.getsize(out) / 1e6, 2))
