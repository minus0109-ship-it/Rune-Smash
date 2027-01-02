"""Models the city of Barcelona as a miniature board and writes it as a format 2 map.

Run from the repository root: python Models/barcelona.py
Output: Assets/Game/Resources/Maps/Barcelona.json. Needs only Python.

One unit is a metre of the game. Blocks are about a ninth of their true width, landmarks are
drawn larger than life so they read from above. x runs north-east, z north-west; the opening
camera looks from the south, as tourist maps of the city do.
"""
import json, math, os, random, sys

R = random.Random(1882)
STRUCT, SCENE = [], {}

def r3(v): return [round(float(x), 3) + 0.0 for x in v]
def col(c, amount=6):
    """A little variation, so that a row of houses is not one colour. Steps keep the file small."""
    k = R.randint(-2, 2) * amount
    return '%02X%02X%02X' % tuple(max(0, min(255, int(c[i:i + 2], 16) + k)) for i in (0, 2, 4))

def item(shape, at, size, color, mat=None, turn=None, **kw):
    d = dict(shape=shape, at=r3(at), size=r3(size), color=color)
    if mat: d['material'] = mat
    if turn is not None:
        t = r3(turn if isinstance(turn, (list, tuple)) else (0, turn, 0))
        if any(t): d['turn'] = t
    for k, v in kw.items():
        if v is None: continue
        d[k] = v if k in ('sides', 'n', 'cells') else r3(v)
    return d

def scene(group, *a, solid=False, **kw):
    g = SCENE.setdefault(group, dict(id=group, solid=solid, items=[]))
    g['items'].append(item(*a, **kw))

# ---------------------------------------------------------------- structures

class Part:
    def __init__(s, owner, pid, h): s.owner, s.id, s.h, s.d = owner, pid, h, None
    def add(s, shape, at, size, color, mat=None, turn=None, **kw):
        """A fitting. y is measured from the underside of the part."""
        s.d.setdefault('fittings', []).append(item(shape, (at[0], at[1] - s.h / 2, at[2]), size, color, mat, turn, **kw))
        return s

class Build:
    def __init__(s, sid, name, x, z, turn=0, y=0):
        s.d = dict(id=sid, name=name, crafted=True, at=r3((x, y, z)), parts=[], bonds=[])
        if turn: s.d['turn'] = r3((0, turn, 0))
        s.map = {}; STRUCT.append(s.d)
    def part(s, pid, at, size, color, mat='plaster', on=None, role='wall', shape=None, turn=0, kind='mortar', beside=(), **kw):
        """at is the middle of the underside."""
        x, y, z = at
        tapered = any(k in kw for k in ('sides', 'plan', 'top', 'shift'))
        d = item(shape or ('taper' if tapered else 'box'), (x, y + size[1] / 2, z), size, color, mat, turn, **kw)
        d['id'] = pid; d['role'] = role
        assert pid not in s.map, (s.d['id'], pid)
        p = Part(s, pid, size[1]); p.d = d; s.map[pid] = p; s.d['parts'].append(d)
        if on is None: d['anchored'] = True
        for o in ([on] if isinstance(on, str) else on or []): s.bond(o, pid, (x, y, z), kind)
        for o in beside: s.bond(o, pid, (x, y + size[1] / 2, z), 'corner')
        return p
    def bond(s, a, b, at, kind='mortar'):
        assert a in s.map and b in s.map, (s.d['id'], a, b)
        s.d['bonds'].append(dict(id=a + '~' + b, a=a, b=b, at=r3(at), kind=kind))

GLASS, DARK = '4B6472', '4A4038'

def face(p, x, z, out, width, y, floors=1, rise=.85, pitch=.92, w=.4, h=.56, trim='F4E6C8', shutter=None, balcony=0, rail='3E3B38', arch=False, plain=False):
    """Rows of windows on a wall. out is the direction the wall faces, in degrees from +x to +z."""
    a = math.radians(out); nx, nz = math.cos(a), math.sin(a)
    yaw = math.degrees(math.atan2(-nx, -nz)); t = math.radians(yaw)
    ax, az = math.cos(t), -math.sin(t)
    n = max(1, int(width / pitch)); gap = width / n
    def row(shape, along, up, off, size, color, mat=None, **kw):
        s0 = along - (n - 1) / 2 * gap
        p.add(shape, (x + ax * s0 + nx * off, y + up, z + az * s0 + nz * off), size, color, mat, yaw,
              n=[n, floors], du=(ax * gap, 0, az * gap), dv=(0, rise, 0), **kw)
    mid = rise * .5
    row('box', 0, mid, .0, (w, h, .05), GLASS, 'glass')
    if arch: row('cylinder', 0, mid + h / 2, .0, (w, .05, w), GLASS, 'glass', sides=10) if False else None
    if plain: return
    row('box', 0, mid + h / 2 + .04, .02, (w + .14, .07, .12), trim)
    row('box', 0, mid - h / 2 - .03, .02, (w + .14, .05, .14), trim)
    if shutter:
        for k in (-1, 1): row('box', k * (w / 2 + .07), mid, .02, (.12, h, .05), shutter, 'wood')
    if balcony:
        row('box', 0, mid - h / 2 - .05, .12, (w + .3, .05, .28), trim)
        row('box', 0, mid - h / 2 + .09, .25, (w + .3, .03, .03), rail)
        for k in (-1, -.33, .33, 1): row('box', k * (w / 2 + .13), mid - h / 2 + .03, .25, (.025, .14, .025), rail)

def shops(p, x, z, out, width, colors=('A8442F', '2F6B62', 'C98B2B', '3E5E86')):
    a = math.radians(out); nx, nz = math.cos(a), math.sin(a)
    yaw = math.degrees(math.atan2(-nx, -nz)); t = math.radians(yaw); ax, az = math.cos(t), -math.sin(t)
    n = max(1, int(width / 1.25)); gap = width / n
    for i in range(n):
        s = (i - (n - 1) / 2) * gap
        p.add('box', (x + ax * s, .45, z + az * s), (gap * .72, .76, .05), '36434A', 'glass', yaw)
        if R.random() < .6:
            p.add('taper', (x + ax * s + nx * .16, .88, z + az * s + nz * .16), (gap * .8, .12, .34), R.choice(colors), 'cloth', yaw, top=(1, .3), shift=(0, .11))

WALLS = ['E9CF9E', 'E4C18D', 'F0DDB6', 'DDB57E', 'EBD3AE', 'E2C7A0', 'F2E2C4']
ROOFS = ['C97A52', 'D18A5F', 'BE6F4B', 'CF8158']
SHUT = ['5B7B62', '7A5A3C', '4F6F80', None, None]

def block(sid, x, z, w=12, l=12, d=3.1, c=2.0, floors=4, turn=0, wall=None, roof=None, yard='trees'):
    """A Cerda block: a ring of houses with cut corners round a courtyard."""
    b = Build(sid, 'Eixample block', x, z, turn)
    g, f, rh = 1.05, .85, .85
    wall = wall or R.choice(WALLS); roof = roof or R.choice(ROOFS)
    halves = [(floors // 2, 'mid'), (floors - floors // 2, 'top')]
    sides = []  # name, centre, size, outward direction
    for nm, cx, cz, sx, sz, out in (('n', 0, l / 2 - d / 2, w - 2 * d, d, 90), ('s', 0, -l / 2 + d / 2, w - 2 * d, d, -90),
                                    ('e', w / 2 - d / 2, 0, d, l - 2 * d, 0), ('w', -w / 2 + d / 2, 0, d, l - 2 * d, 180)):
        sides.append(nm)
        span = sx if nm in 'ns' else sz
        cw = col(wall, 5); ca = R.choice(SHUT); rf = col(roof, 5)
        ox, oz = math.cos(math.radians(out)) * d / 2, math.sin(math.radians(out)) * d / 2
        p = b.part(nm + '/ground', (cx, .1, cz), (sx, g, sz), col('D9BE94', 4), 'stone')
        shops(p, ox, oz, out, span)
        y, prev = .1 + g, nm + '/ground'
        for count, tag in halves:
            p = b.part(nm + '/' + tag, (cx, y, cz), (sx, count * f, sz), cw, on=prev)
            face(p, ox, oz, out, span, 0, count, f, balcony=1, shutter=ca)
            face(p, -ox, -oz, out + 180, span, 0, count, f, plain=True)
            p.add('box', (0, .02, 0), (sx + (.12 if nm in 'ns' else .16), .07, sz + .16), 'F3E5C7')
            y += count * f; prev = nm + '/' + tag
        p.add('box', (0, count * f - .05, 0), (sx, .12, sz + .3) if nm in 'ns' else (sx + .3, .12, sz), 'F6EAD0')
        # The ridge runs on into the corners, so the roofs meet in a mitre.
        top = ((sx + d) / sx, .06) if nm in 'ns' else (.06, (sz + d) / sz)
        p = b.part(nm + '/roof', (cx, y, cz), (sx, rh, sz + .3) if nm in 'ns' else (sx + .3, rh, sz), rf, 'tile', on=prev, role='roof', top=top)
        for k in (-.3, .05, .33):
            q = (k * sx, 0) if nm in 'ns' else (0, k * sz)
            p.add('box', (q[0] + .3, rh * .8, q[1] + .3), (.26, .7, .26), 'C9A57A', 'stone')
            p.add('box', (q[0] + .3, rh * .8 + .38, q[1] + .3), (.34, .07, .34), 'A65B3B')
    for nm, kx, kz, near in (('ne', 1, 1, 'ne'), ('nw', -1, 1, 'nw'), ('se', 1, -1, 'se'), ('sw', -1, -1, 'sw')):
        cx, cz = kx * (w / 2 - d / 2), kz * (l / 2 - d / 2); e = d / 2
        plan = [(-e, -e), (e, -e), (e, e - c), (e - c, e), (-e, e)]
        flat = [v for px, pz in plan for v in (px * kx, pz * kz)]
        out = math.degrees(math.atan2(kz, kx)); cut = c * math.sqrt(2); m = (e - c / 2)
        cw = col(wall, 5); ca = R.choice(SHUT); rf = col(roof, 5)
        def skin(p, count, low):
            for px, pz, o, wd in ((m * kx, m * kz, out, cut), (e * kx, -c / 2 * kz, 0 if kx > 0 else 180, d - c), (-c / 2 * kx, e * kz, 90 if kz > 0 else -90, d - c)):
                if low: shops(p, px, pz, o, wd)
                else: face(p, px, pz, o, wd, 0, count, f, balcony=1, shutter=ca)
        p = b.part(nm + '/ground', (cx, .1, cz), (d, g, d), col('D9BE94', 4), 'stone', plan=flat); skin(p, 1, True)
        y, prev = .1 + g, nm + '/ground'
        for count, tag in halves:
            p = b.part(nm + '/' + tag, (cx, y, cz), (d, count * f, d), cw, on=prev, plan=flat, beside=[near[0] + '/' + tag, near[1] + '/' + tag])
            skin(p, count, False)
            p.add('taper', (0, .02, 0), (d, .07, d), 'F3E5C7', plan=[v * 1.05 for v in flat])
            y += count * f; prev = nm + '/' + tag
        p.add('taper', (0, count * f - .05, 0), (d, .12, d), 'F6EAD0', plan=[v * 1.09 for v in flat])
        b.part(nm + '/roof', (cx, y, cz), (d, rh, d), rf, 'tile', on=prev, role='roof', plan=[v * 1.08 for v in flat], top=(.04, .04))
    a = math.radians(-turn)
    def at(px, pz): return x + px * math.cos(a) - pz * math.sin(a), z + px * math.sin(a) + pz * math.cos(a)
    scene('pavement', 'taper', (x, .05, z), (w + 1.5, .1, l + 1.5), 'E4DAC6', 'paving', turn, solid=True,
          plan=[v for px, pz in octo(w / 2 + .75, l / 2 + .75, c + .2) for v in (px, pz)])
    iw, il = w - 2 * d, l - 2 * d
    if yard == 'trees':
        scene('lawns', 'box', (x, .12, z), (iw - .5, .06, il - .5), '86A552', 'grass', turn)
        for _ in range(5): tree(*at(R.uniform(-.34, .34) * iw, R.uniform(-.34, .34) * il), .75)
    elif yard == 'hall':
        h = b.part('yard/hall', (0, .1, 0), (iw * .62, 1.3, il * .62), 'DCC6A2'); b.part('yard/roof', (0, 1.4, 0), (iw * .68, .5, il * .68), 'B9B4A8', 'metal', on='yard/hall', role='roof', top=(1, .1))
    n = 4
    for i in range(n):
        for s in (-1, 1):
            o = (i - (n - 1) / 2) * (w - 3) / (n - 1)
            tree(*at(o, s * (l / 2 + .5)), .62); tree(*at(s * (w / 2 + .5), o), .62)

def octo(a, b, c): return [(-a + c, -b), (a - c, -b), (a, -b + c), (a, b - c), (a - c, b), (-a + c, b), (-a, b - c), (-a, -b + c)]

def house(sid, x, z, w, d, floors, turn=0, wall=None, roof='gable', tint=None, name='House', y=0, stone=False, balcony=0, shutter='any'):
    b = Build(sid, name, x, z, turn, y)
    wall = wall or R.choice(WALLS); tint = tint or R.choice(ROOFS); f = .85
    if shutter == 'any': shutter = R.choice(SHUT)
    lo = max(1, floors // 2); prev = None; h = 0
    for count, tag in ((lo, 'low'), (floors - lo, 'high')):
        if not count: continue
        p = b.part(tag, (0, h, 0), (w, count * f, d), col(wall, 4), 'stone' if stone else 'plaster', on=prev)
        for px, pz, o, wd in ((w / 2, 0, 0, d), (-w / 2, 0, 180, d), (0, d / 2, 90, w), (0, -d / 2, -90, w)):
            face(p, px, pz, o, wd, 0, count, f, pitch=1.0, balcony=balcony, shutter=shutter)
        h += count * f; prev = tag
    p.add('box', (0, count * f - .04, 0), (w + .22, .11, d + .22), 'F0E0C0')
    if roof == 'gable':
        p = b.part('roof', (0, h, 0), (w + .3, .28 * d, d + .35), col(tint, 4), 'tile', on=prev, role='roof', top=(1, .03))
        p.add('box', (w * .25, .24 * d, d * .12), (.28, .7, .28), 'C9A57A', 'stone')
    elif roof == 'hip':
        k = min(w, d); b.part('roof', (0, h, 0), (w + .3, .27 * k, d + .3), col(tint, 4), 'tile', on=prev, role='roof', top=((w - k * .95) / w, (d - k * .95) / d))
    else:
        p = b.part('roof', (0, h, 0), (w + .1, .2, d + .1), 'D8C8A8', on=prev, role='roof')
        for s in (-1, 1):
            p.add('box', (0, .32, s * d / 2), (w + .1, .3, .1), 'F0E0C0'); p.add('box', (s * w / 2, .32, 0), (.1, .3, d + .1), 'F0E0C0')
        p.add('box', (w * .15, .55, -d * .1), (w * .3, .7, d * .3), 'E2D2B4')
    return b, h, prev

def spire(b, pid, x, z, rad, h, color, on=None, y=0, tip='D8A33A', segs=5, sides=10, rows=3, slit='8A6B45', mat='stone', share=.84, cross=False):
    """A tower that narrows as a parabola, with rows of slits, and a finial."""
    prof = [1, .97, .9, .78, .6, .36]; sh = h * share / segs; prev = on
    prof = [prof[0] + 0] + [1 - .64 * ((i + 1) / segs) ** 2.2 for i in range(segs)]
    for i in range(segs):
        r0, r1 = rad * prof[i], rad * prof[i + 1]
        p = b.part(f'{pid}/{i}', (x, y + i * sh, z), (2 * r0, sh, 2 * r0), col(color, 4), mat, on=prev, sides=sides, top=(r1 / r0,) * 2)
        mid = (r0 + r1) / 2 * math.cos(math.pi / sides)
        for k in range(sides):
            a = 2 * math.pi * (k + 1) / sides
            lean = (r0 - r1) * math.cos(math.pi / sides)
            n = rows; st = sh / n
            for j in range(n):
                rr = r0 * math.cos(math.pi / sides) + (r1 - r0) * math.cos(math.pi / sides) * ((j + .5) / n)
                p.add('box', (math.cos(a) * rr, (j + .5) * st, math.sin(a) * rr), (.07, st * .5, rad * .22 * (r0 + r1) / 2 / rad * .8), slit, None, -math.degrees(a))
        p.add('taper', (0, sh - .04, 0), (2 * r1 + .12, .1, 2 * r1 + .12), 'E3C79A', sides=sides)
        prev = f'{pid}/{i}'
    r1 = rad * prof[-1]; left = h * (1 - share)
    p = b.part(f'{pid}/tip', (x, y + h * share, z), (2 * r1 * .8, left, 2 * r1 * .8), col(color, 4), mat, on=prev, role='trim', sides=8, top=(.15, .15))
    p.add('ball', (0, left * .62, 0), (r1 * .95, r1 * .95, r1 * .95), tip)
    p.add('ball', (0, left, 0), (r1 * .7, r1 * 1.0, r1 * .7), 'B8452E' if not cross else 'F2E8D0')
    if cross:
        c = left + r1 * 1.2
        p.add('box', (0, c, 0), (r1 * .4, r1 * 2.6, r1 * .4), 'F6F0DC'); p.add('box', (0, c + r1 * .3, 0), (r1 * 1.9, r1 * .4, r1 * .4), 'F6F0DC'); p.add('box', (0, c + r1 * .3, 0), (r1 * .4, r1 * .4, r1 * 1.9), 'F6F0DC')
    return prev

# ---------------------------------------------------------------- planting and people

LEAF = ['5E8F3B', '6E9E43', '4E7D33', '7DAA4C', '58893A']
def tree(x, z, s=1.0, y=0):
    c = R.choice(LEAF); s *= R.uniform(.85, 1.2); g = f'trees {int((x + 120) // 60)}{int((z + 90) // 60)}'
    scene(g, 'taper', (x, y + .45 * s, z), (.18 * s, .9 * s, .18 * s), '7A5A3A', 'wood', sides=5, top=(.7, .7))
    scene(g, 'ball', (x, y + 1.35 * s, z), (1.35 * s, 1.35 * s, 1.35 * s), c, 'leaf', R.randint(0, 90))
    scene(g, 'ball', (x + R.uniform(-.3, .3) * s, y + 1.85 * s, z + R.uniform(-.3, .3) * s), (.95 * s, .9 * s, .95 * s), R.choice(LEAF), 'leaf', R.randint(0, 90))
def bush(x, z, s=1.0, y=0):
    g = f'trees {int((x + 120) // 60)}{int((z + 90) // 60)}'
    scene(g, 'ball', (x, y + .3 * s, z), (1.1 * s, .85 * s, 1.1 * s), R.choice(LEAF), 'leaf', R.randint(0, 90))
def palm(x, z, s=1.0, y=0):
    h = R.uniform(2.3, 3.0) * s
    scene('palms', 'taper', (x, y + h / 2, z), (.24 * s, h, .24 * s), '9A7A52', 'wood', sides=6, top=(.6, .6))
    o = R.uniform(0, 50)
    for k in range(8):
        a = math.radians(o + k * 45)
        scene('palms', 'taper', (x + math.cos(a) * .55 * s, y + h - .02, z + math.sin(a) * .55 * s), (1.25 * s, .07, .3 * s), R.choice(['4F8A3C', '5F9A45', '447A35']), 'leaf', (0, -math.degrees(a), -24), top=(.9, .2))
    scene('palms', 'ball', (x, y + h + .05, z), (.45 * s, .4 * s, .45 * s), '5F9A45', 'leaf')
SHIRT = ['C0463A', '3C6C9C', 'E3B23C', 'F4F0E6', '4C8260', '7C5A8C', '2F3A48']
def person(x, z, y=0):
    scene('people', 'taper', (x, y + .17, z), (.14, .34, .1), R.choice(SHIRT), None, R.randint(0, 180), top=(.7, .8))
    scene('people', 'box', (x, y + .4, z), (.1, .11, .1), 'D9A77F')
def boat(x, z, turn, s=1.0, sail=False, y=-.9):
    a = math.radians(-turn); hull = R.choice(['F6F3EA', 'EDE6D6', 'F6F3EA', '35506B'])
    def at(u, v): return x + u * math.cos(a) - v * math.sin(a), z + u * math.sin(a) + v * math.cos(a)
    L, W = 2.6 * s, .9 * s
    plan = [-L * .5, -W * .38, L * .2, -W * .5, L * .55, 0, L * .2, W * .5, -L * .5, W * .38]
    scene('boats', 'taper', (x, y + .2 * s, z), (L, .46 * s, W), hull, None, (180, turn, 0), plan=plan, top=(.86, .75))
    scene('boats', 'taper', (x, y + .44 * s, z), (L, .04, W), 'B98B58', 'wood', turn, plan=[v * .9 * (1 if i % 2 else 1) for i, v in enumerate([plan[0], -plan[1], plan[2], -plan[3], plan[4], 0, plan[6], -plan[7], plan[8], -plan[9]])])
    if sail:
        m = at(.1 * s, 0); scene('boats', 'box', (m[0], y + 2.1 * s, m[1]), (.07, 3.4 * s, .07), '8A6A46')
        q = at(-.5 * s, 0); scene('boats', 'taper', (q[0], y + 2.15 * s, q[1]), (1.1 * s, 2.9 * s, .05), 'FBF8EE', 'cloth', turn, top=(.03, 1), shift=(.55 * s, 0))
        q = at(.62 * s, 0); scene('boats', 'taper', (q[0], y + 1.85 * s, q[1]), (.9 * s, 2.3 * s, .05), 'F1ECDC', 'cloth', turn, top=(.03, 1), shift=(-.42 * s, 0))
    else:
        q = at(-.15 * s, 0); scene('boats', 'taper', (q[0], y + .68 * s, q[1]), (1.2 * s, .48 * s, .6 * s), 'FBF8F0', None, turn, top=(.75, .8))
        scene('boats', 'box', (q[0], y + .7 * s, q[1]), (1.12 * s, .16 * s, .59 * s), '3F5666', 'glass', turn)
        if R.random() < .5: scene('boats', 'box', (q[0], y + 1.5 * s, q[1]), (.04, 1.5 * s, .04), '8D8D8D')

exec(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'barcelona_places.py'), encoding='utf-8').read())

doc = dict(format=2, id='barcelona', revision=1, units='m', axes='x-right y-up z-back left-handed', source='user',
           generator='Models/barcelona.py 1', camera=dict(focus=[-3, 0, 5], yaw=45, pitch=42, distance=245, fov=36), structures=STRUCT, scenery=list(SCENE.values()))

# ---- checks: every part that stands on another must touch it, and ids must be unique
ids = [s['id'] for s in STRUCT]; assert len(ids) == len(set(ids)), 'structure ids repeat'
for s in STRUCT:
    parts = {p['id']: p for p in s['parts']}
    for b in s['bonds']:
        if b['kind'] != 'mortar': continue
        a, c = parts[b['a']], parts[b['b']]
        gap = c['at'][1] - c['size'][1] / 2 - a['at'][1] - a['size'][1] / 2
        if gap > .06: print('floats', s['id'], b['id'], round(gap, 2))
out = sys.argv[1] if len(sys.argv) > 1 else 'Assets/Game/Resources/Maps/Barcelona.json'
with open(out, 'w', encoding='utf-8', newline='\n') as f: json.dump(doc, f, separators=(',', ':'))
print('structures', len(STRUCT), 'parts', sum(len(s['parts']) for s in STRUCT), 'scenery', sum(len(g['items']) for g in SCENE.values()), 'MB', round(os.path.getsize(out) / 1e6, 2))
