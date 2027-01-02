"""The Sagrada Familia as a photographic board: python Models/sagrada.py

Everything is in metres of the real place, with the middle of the tower of Jesus at 0, 0. x runs to the
Nativity side (Carrer de la Marina), z to the apse (Carrer de Provenca). Places of the towers, the streets,
the parks and the neighbours come from OpenStreetMap. Heights are the published ones. What lies between is
simplified to a module of 7.5 m, after the plan of the church.

What is written for each of the nine buildings that make up the church:
  the frame   ring panels of towers, columns with their branches, vaults, walls: each with its weight and joints
  the look    a few convex lumps in the same places, wearing the same windows and ribs, until the first damage
"""
import gzip, json, math, os, random, zlib
from outline import K, num, scaled, item, area, ccw, middle, inside, clip, shrink, box, ears

HERE = os.path.dirname(os.path.abspath(__file__))
R = random.Random(1882)
WORKS, SCENE = [], {}
STONE, OLD, PALE, NEW, GREY = 'CDBE9F', 'A99473', 'CBBB9B', 'D8CDB3', 'B9B3A6'
FRUIT = ['D9822B', 'B8322A', '6E8F3A', '7A4A86', 'E0B23C', 'C95A3A']

def tone(c, k=4):
    d = R.randint(-2, 2) * k
    return '%02X%02X%02X' % tuple(max(0, min(255, int(c[i:i + 2], 16) + d)) for i in (0, 2, 4))
def scene(group, *a, solid=False, flat=False, **kw):
    SCENE.setdefault(group, dict(id=group, solid=solid, flat=flat, items=[]))['items'].append(item(*a, **kw))
def ring(cx, cz, r, n, off=0): return [(cx + r * math.cos(math.tau * i / n + off), cz + r * math.sin(math.tau * i / n + off)) for i in range(n)]
def r4(v): return [round(float(x), 4) + 0.0 for x in v]

class Work:
    """One of the buildings: its frame and its look."""
    def __init__(s, sid, name, x, z):
        s.sid, s.name, s.x, s.z = sid, name, x, z; s.P, s.B, s.L, s.by, s.lb = [], [], [], {}, []
        WORKS.append(s)
    def solid(s, pid, plan, y0, y1, color, mat, about=None, scale=1, shift=(0, 0), sink=None):
        """A prism over a plan. The top can be drawn in about a point, and moved."""
        plan = ccw(plan); x, z = middle(plan); cx, cz = about or (x, z); sx, sz = scale if isinstance(scale, tuple) else (scale, scale)
        sh = ((x - cx) * (sx - 1) + shift[0], (z - cz) * (sz - 1) + shift[1])
        w = max(a for a, _ in plan) - min(a for a, _ in plan); l = max(b for _, b in plan) - min(b for _, b in plan)
        bent = abs(sx - 1) > 1e-6 or abs(sz - 1) > 1e-6 or abs(sh[0]) > 1e-6 or abs(sh[1]) > 1e-6
        d = item('taper', (x - s.x, (y0 + y1) / 2, z - s.z), (w, y1 - y0, l), color, mat, plan=[v for a, b in plan for v in (a - x, b - z)],
                 top=(sx, sz) if bent else None, shift=sh if bent else None)
        d['id'] = pid; d['fittings'] = []
        d['_v'] = abs(area(plan)) * (y1 - y0) * (1 + (sx + sz) / 2 + sx * sz) / 3
        return d
    def part(s, pid, plan, y0, y1, color, mat, role, full=1, lump=None, foot=False, face=None, **kw):
        """full: share of the block that is really stone."""
        assert pid not in s.by, pid
        d = s.solid(pid, plan, y0, y1, color, mat, **kw)
        d.update(role=role, weight=round(d.pop('_v') * 24 * full, 2), _l=lump)
        if face: d['face'] = r4(face)
        if foot: d['anchored'] = True
        s.P.append(d); s.by[pid] = d; return d
    def lump(s, pid, plan, y0, y1, color, mat, on=None, at=None, **kw):
        d = s.solid(pid, plan, y0, y1, color, mat, **kw); d.pop('_v'); d['role'] = 'wall'
        if on is None: d['anchored'] = True
        else:
            x, z = at or middle(plan); s.lb.append(dict(id=on + '~' + pid, a=on, b=pid, at=scaled((x - s.x, y0, z - s.z)), kind='mortar'))
        s.L.append(d); s.by['L:' + pid] = d; return d
    def fit(s, d, shape, at, *a, inner=False, **kw):
        """Something to look at on a part, and on the lump that stands for it until the first damage."""
        for o in (d, None if inner or not d.get('_l') else s.by['L:' + d['_l']]):
            if o is None: continue
            o['fittings'].append(item(shape, (at[0] - s.x - o['at'][0] / K, at[1] - o['at'][1] / K, at[2] - s.z - o['at'][2] / K), *a, **kw))
    def bond(s, a, b, at, wide, deep, kind, solid=1.):
        s.B.append(dict(id='%d' % len(s.B), a=a['id'], b=b['id'], at=scaled((at[0] - s.x, at[1], at[2] - s.z)), kind=kind, wide=scaled(wide), deep=scaled(deep), solid=round(solid, 3)))

# ------------------------------------------------------------ towers

def at_height(prof, y):
    for (y0, r0), (y1, r1) in zip(prof, prof[1:]):
        if y <= y1: return r0 + (r1 - r0) * max(0, y - y0) / (y1 - y0)
    return prof[-1][1]

def tower(s, tid, cx, cz, prof, cuts, N, P, thick, kind, color, deco, seat=None, full=.8, role='tower', lump=None, tint=None, joint=.7, lumps=2):
    """Rings of panels that stand on each other. prof: height and radius. cuts: heights of the rings' edges.
    seat: the piece that carries a panel of the lowest ring, asked with a place; none means the ground.
    lump: what the look of the lowest stretch stands on."""
    n = N // P; off = -math.pi / P; made = []; last = None; da = math.tau / P
    for i, (y0, y1) in enumerate(zip(cuts, cuts[1:])):
        r0, r1 = at_height(prof, y0), at_height(prof, y1); t = thick(y0); row = []
        c = tint(y0) if tint else color
        if i % lumps == 0:
            j = min(i + lumps, len(cuts) - 1); rj = at_height(prof, cuts[j]); name = '%s:%d' % (tid, i)
            s.lump(name, ring(cx, cz, r0, N, off), y0, cuts[j], c, 'ashlar', on=last or lump, at=(cx, cz), about=(cx, cz), scale=rj / r0); last = name
        for p in range(P):
            a0 = off + p * da; outer = [(cx + r0 * math.cos(a0 + k * da / n), cz + r0 * math.sin(a0 + k * da / n)) for k in range(n + 1)]
            inner = [(cx + (r0 - t) * math.cos(a), cz + (r0 - t) * math.sin(a)) for a in (a0 + da, a0)]
            m = a0 + da / 2; f = (math.cos(m), math.sin(m))
            d = s.part('%s/%d/%d' % (tid, i, p), outer + inner, y0, y1, tone(c, 2), 'ashlar', role, full, last, foot=i == 0 and seat is None, face=(f[0], 0, f[1]), about=(cx, cz), scale=r1 / r0)
            mid = (r0 * (1 + math.cos(da / 2 / n if n > 1 else da / 2)) / 2 - t / 2) * (.95 if n > 1 else .98)
            chord = 2 * (r0 - t / 2) * math.sin(da / 2)
            below = made[-1][p] if made else seat(cx + mid * f[0], cz + mid * f[1]) if seat else None
            if below: s.bond(below, d, (cx + mid * f[0], y0, cz + mid * f[1]), (-f[1] * chord, 0, f[0] * chord), (f[0] * t, 0, f[1] * t), kind if made else 'cast', joint)
            row.append(d)
            deco(s, d, i, p, [a0 + k * da / n for k in range(n + 1)], y0, y1, r0, r1, c)
        h = y1 - y0; rm = (r0 + r1) / 2 - t / 2
        for p in range(P):
            a = off + (p + 1) * da; f = (math.cos(a), math.sin(a))
            s.bond(row[p], row[(p + 1) % P], (cx + rm * f[0], (y0 + y1) / 2, cz + rm * f[1]), (0, h, 0), (f[0] * t, 0, f[1] * t), kind, joint * .9)
        made.append(row)
    return made, last

def finial(s, tid, cx, cz, top, lump, y, pieces, t=.5):
    """Solid pieces on the last ring. pieces: height, radius below, radius above, sides, colour, material."""
    under = None
    for i, (h, r0, r1, n, color, mat) in enumerate(pieces):
        nm = '%s:top%d' % (tid, i); plan = ring(cx, cz, r0, n, math.pi / n)
        s.lump(nm, plan, y, y + h, color, mat, on=lump, at=(cx, cz), scale=max(.02, r1 / r0)); lump = nm
        d = s.part('%s/top/%d' % (tid, i), plan, y, y + h, color, mat, 'tower', .6, nm, scale=max(.02, r1 / r0))
        if under: s.bond(under, d, (cx, y, cz), (min(r0, was) * 1.7, 0, 0), (0, 0, min(r0, was) * 1.7), 'cast', .7)
        else:
            P = len(top)
            for p, q in enumerate(top):
                a = math.tau * p / P; rr = min(r0 * .85, wide_of(q, s, cx, cz)); f = (math.cos(a), math.sin(a)); w = 2 * rr * math.sin(math.pi / P)
                s.bond(q, d, (cx + rr * f[0], y, cz + rr * f[1]), (-f[1] * w, 0, f[0] * w), (f[0] * t, 0, f[1] * t), 'cast', .7)
        under, was = d, r1; y += h
    return under, y, lump
def wide_of(q, s, cx, cz):
    x, z = q['at'][0] / K + s.x + q.get('shift', (0, 0))[0] / K, q['at'][2] / K + s.z + q.get('shift', (0, 0))[-1] / K
    return math.hypot(x - cx, z - cz)

def lean(r0, r1, h, N): return math.degrees(math.atan2((r0 - r1) * math.cos(math.pi / N), h))
def facet(s, a, b, cx, cz, r, N):
    """Middle of a facet between two corners, its yaw and its width."""
    m = (a + b) / 2; q = r * math.cos(math.pi / N); return cx + q * math.cos(m), cz + q * math.sin(m), math.degrees(math.atan2(math.cos(m), math.sin(m))), 2 * r * math.sin(math.pi / N)

def bells(cx, cz, N, old, start):
    """Ribs all the way up, and between them the slanted stone louvres that let out the sound of the bells."""
    def deco(s, d, i, p, A, y0, y1, r0, r1, c):
        h = y1 - y0; tilt = lean(r0, r1, h, N); L = h / math.cos(math.radians(tilt))
        for a in A[:-1]:
            rm = (r0 + r1) / 2; f = (math.cos(a), math.sin(a)); w = .2 + .07 * r0
            s.fit(d, 'box', (cx + (rm + .1) * f[0], (y0 + y1) / 2, cz + (rm + .1) * f[1]), (w, L + .05, .62), tone(c, 3), 'ashlar', turn=(-tilt, math.degrees(math.atan2(f[0], f[1])), 0))
        for a, b in zip(A, A[1:]):
            x, z, yaw, w = facet(s, a, b, cx, cz, r0, N); xt, zt, _, _ = facet(s, a, b, cx, cz, r1, N)
            def on(t, out=.03): return x + (xt - x) * t + math.sin(math.radians(yaw)) * out, y0 + h * t, z + (zt - z) * t + math.cos(math.radians(yaw)) * out
            if y0 >= start:
                s.fit(d, 'pane', on(.02), (max(.5, w - .36), h * .95, 1), c, None, turn=(-tilt, yaw, 0), sides=8)
            elif y0 > 8 and (i + int(a * 9)) % 3 == 0: s.fit(d, 'pane', on(.3), (.9, 3.2, 1), c, None, turn=(-tilt, yaw, 0), sides=9)
            if old and y0 < start: 
                for _ in range(3):
                    t = R.random(); q = on(t, R.uniform(.05, .3)); k = R.uniform(.6, 1.5); s.fit(d, 'ball', (q[0] + R.uniform(-.6, .6), q[1], q[2] + R.uniform(-.6, .6)), (k, k * R.uniform(.7, 1.6), k), tone(c, 6), 'ashlar')
            if i % 2: s.fit(d, 'box', on(.985, .08), (w * .98, .2, .36), tone(c, 3), 'ashlar', yaw)
    return deco

def gems(cx, cz, N, rows, every=1, edge=.35):
    """Folded stone panels with three-cornered windows, as on the central towers."""
    def deco(s, d, i, p, A, y0, y1, r0, r1, c):
        h = y1 - y0; tilt = lean(r0, r1, h, N); L = h / math.cos(math.radians(tilt))
        for a in A[:-1]:
            rm = (r0 + r1) / 2; f = (math.cos(a), math.sin(a))
            s.fit(d, 'box', (cx + (rm + .05) * f[0], (y0 + y1) / 2, cz + (rm + .05) * f[1]), (edge + .03 * r0, L + .05, .7), tone(c, 2), 'ashlar', turn=(-tilt, math.degrees(math.atan2(f[0], f[1])), 0))
        for a, b in zip(A, A[1:]):
            x, z, yaw, w = facet(s, a, b, cx, cz, r0, N); xt, zt, _, wt = facet(s, a, b, cx, cz, r1, N)
            for k in range(rows):
                t = (k + .1) / rows; q = (x + (xt - x) * t + math.sin(math.radians(yaw)) * .04, y0 + h * t, z + (zt - z) * t + math.cos(math.radians(yaw)) * .04)
                s.fit(d, 'pane', q, (max(.6, (w + (wt - w) * t) * .74), h / rows * .8, 1), c, None, turn=(-tilt, yaw, 0), sides=10)
            s.fit(d, 'box', (xt + math.sin(math.radians(yaw)) * .02, y1 - .14, zt + math.cos(math.radians(yaw)) * .02), (wt, .28, .4), tone(c, 2), 'ashlar', yaw)
    return deco

def apostle(s, tid, cx, cz, H, r, kind, color, old):
    """One of the bell towers: 12 ribs, and a pinnacle of coloured glass mosaic."""
    top = H - 23; prof = [(0, r), (30, r * .99), (52, r * .92), (66, r * .8), (top, r * .5)]; n = round(top / 6.2)
    made, last = tower(s, tid, cx, cz, prof, [top * i / n for i in range(n + 1)], 12, 6, lambda y: .95 if y < 30 else .75 if y < 52 else .6, kind, color, bells(cx, cz, 12, old, 36), full=.72)
    a, b = ('B98A3A', 'C9A24A') if old else ('C7B994', 'D2A544')
    d, y, _ = finial(s, tid, cx, cz, made[-1], last, top, [(6.5, r * .5, r * .36, 12, tone(color), 'ashlar'), (6, r * .36, r * .2, 6, a, 'mosaic'), (4.5, r * .2, r * .3, 6, b, 'mosaic'), (3, r * .36, r * .3, 6, 'B5452F' if old else 'C9B27A', 'mosaic'), (3, r * .12, r * .05, 6, 'E3DCC6', 'ashlar')])
    for i in range(5):   # windows of the pinnacle's foot, and its white globes
        q = math.tau * i / 5; p = s.by[tid + '/top/0']; s.fit(p, 'pane', (cx + r * .46 * math.cos(q), top + 1, cz + r * .46 * math.sin(q)), (.7, 3.6, 1), color, None, math.degrees(math.atan2(math.cos(q), math.sin(q))), sides=8)
    for h, rr, k, n_ in ((12.4, .42, .8, 6), (17.2, .42, 1.1, 8), (20, .46, .7, 8)):
        p = s.by['%s/top/%d' % (tid, 1 if h < 12.5 else 3)]
        for i in range(n_):
            q = math.tau * (i + .5) / n_; s.fit(p, 'ball', (cx + r * rr * math.cos(q), top + h, cz + r * rr * math.sin(q)), (k,) * 3, 'F0EBDC', 'ashlar')
    s.fit(s.by[tid + '/top/4'], 'ball', (cx, H, cz), (.9,) * 3, 'F0EBDC', 'ashlar')
    return made

# ------------------------------------------------------------ halls with branching columns

def octo(x, z, r): return ring(x, z, r, 8, math.pi / 8)
def column(s, cid, x, z, ys, rs, foot=True, color='B7A78C', mat='ashlar'):
    """A stack of drums. Gives the top one."""
    last = None
    for i, (y0, y1) in enumerate(zip(ys, ys[1:])):
        d = s.part('%s/%d' % (cid, i), octo(x, z, rs[i]), y0, y1, tone(color), mat, 'column', 1, foot=foot and i == 0, scale=rs[i + 1] / rs[i])
        if last: w = rs[i] * 1.75; s.bond(last, d, (x, y0, z), (w, 0, 0), (0, 0, w), 'cast')
        last = d
    return last
def branch(s, bid, x, z, y0, y1, to, tile, r, node, parts=1, start=.5):
    """A bough from a knot of a column up to the vault it carries."""
    dx, dz = to[0] - x, to[1] - z; l = math.hypot(dx, dz) or 1; k = min(1, start / l); px, pz = x + dx * k, z + dz * k; last = node
    for i in range(parts):
        a, b = i / parts, (i + 1) / parts; q0, q1 = (px + (to[0] - px) * a, pz + (to[1] - pz) * a), (px + (to[0] - px) * b, pz + (to[1] - pz) * b); ra, rb = r * (1 - .25 * a), r * (1 - .25 * b)
        h0, h1 = y0 + (y1 - y0) * a, y0 + (y1 - y0) * b
        d = s.part('%s/%d' % (bid, i), octo(*q0, ra), h0, h1, tone('C4B598'), 'ashlar', 'column', 1, scale=rb / ra, shift=(q1[0] - q0[0], q1[1] - q0[1]))
        s.bond(last, d, (q0[0], h0, q0[1]), (ra * 1.75, 0, 0), (0, 0, ra * 1.75), 'cast'); last = d
    s.bond(last, tile, (to[0], y1, to[1]), (rb * 1.9, 0, 0), (0, 0, rb * 1.9), 'cast')

def grid(s, tiles, kind='cast', solid=.5):
    """Joins slabs of one level where their edges meet. tiles: name of cell to (piece, x0, x1, z0, z1, y0, y1)."""
    T = list(tiles)
    for i, (d, x0, x1, z0, z1, y0, y1) in enumerate(T):
        for (e, u0, u1, w0, w1, _, _) in T[i + 1:]:
            lx, lz = min(x1, u1) - max(x0, u0), min(z1, w1) - max(z0, w0); ym = (y0 + y1) / 2
            if abs(lx) < .05 and lz > .5: s.bond(d, e, (max(x0, u0), ym, (max(z0, w0) + min(z1, w1)) / 2), (0, 0, lz), (0, y1 - y0, 0), kind, solid)
            elif abs(lz) < .05 and lx > .5: s.bond(d, e, ((max(x0, u0) + min(x1, u1)) / 2, ym, max(z0, w0)), (lx, 0, 0), (0, y1 - y0, 0), kind, solid)

def hall(s, to, yaws, n, q, aisles, color, end=False):
    """Nave or transept: a middle aisle 45 m high between lower ones of 30 m. Every 3.75 m of vault stands on
    its own bough. to: place of (along, across). yaws: direction of along, and of across."""
    W = 7.5 + 7.5 * aisles; U = 2 * n * q; yu, yv = yaws
    def rect(u0, u1, v0, v1): a, b = to(u0, v0), to(u1, v1); return box(min(a[0], b[0]), max(a[0], b[0]), min(a[1], b[1]), max(a[1], b[1]))
    def vec(u, v): a, b = to(0, 0), to(u, v); return b[0] - a[0], b[1] - a[1]
    def V3(u, v): x, z = vec(u, v); return (x, 0, z)
    s.lump('aisles', rect(0, U + (.9 if end else 0), -W - .9, W + .9), 0, 31, color, 'ashlar')
    s.lump('middle', rect(0, U + (.9 if end else 0), -8.7, 8.7), 31, 46.5, color, 'ashlar', on='aisles')
    along = abs(vec(1, 0)[0]) > .5
    s.lump('gable', rect(0, U, -9.3, 9.3), 46.5, 55, 'BCA98A', 'ashlar', on='middle', scale=(1, .03) if along else (.03, 1))
    T = {}
    def tile(k, i, v0, v1, y0, y1, c, mat):
        p = rect(i * q, (i + 1) * q, v0, v1); d = s.part('%s/%d' % (k, i), p, y0, y1, c, mat, 'slab', .8)
        T[k, i] = (d, min(a for a, _ in p), max(a for a, _ in p), min(b for _, b in p), max(b for _, b in p), y0, y1); return d
    rowsv = [(7.5, 8.1, 11.25), (11.25, 11.25, 15)] + ([(15, 15, 18.75), (18.75, 18.75, 22.5)] if aisles == 2 else [])
    for i in range(2 * n):
        for g in (-1, 1):
            tile('hv%d' % (g * 1), i, *sorted((0, g * 3.75)), 45, 45.7, 'C9BDA3', 'ashlar'); tile('hv%d' % (g * 2), i, *sorted((g * 3.75, g * 8.1)), 45, 45.7, 'C9BDA3', 'ashlar')
            for j, (_, a, b) in enumerate(rowsv): tile('av%d' % (g * (j + 1)), i, *sorted((g * a, g * b)), 30, 30.7, '9C8F7C', 'ashlar')
    grid(s, [t for k, t in T.items() if k[0][0] == 'h'], solid=.12); grid(s, [t for k, t in T.items() if k[0][0] == 'a'], solid=.12)
    for b in s.B:   # the vault arches across the middle aisle; along it the bays hardly hold on to each other
        if b['a'][:2] == b['b'][:2] == 'hv' and b['a'].split('/')[1] == b['b'].split('/')[1]: b['solid'] = .32
    for j in range(n):
        u = (2 * j + 1) * q
        for g in (-1, 1):
            x, z = to(u, g * 7.5); c = 'c%s%d' % ('ab'[g > 0], j)
            nd = column(s, c + 'l', x, z, [0, 11, 22, 24], [.8, .72, .68, 1.05], color='A98F7C')
            up = column(s, c + 'u', x, z, [24, 34, 36], [.56, .5, .85], foot=False, color='B9AA90'); s.bond(nd, s.by[c + 'u/0'], (x, 24, z), (.95, 0, 0), (0, 0, .95), 'cast')
            for e in (0, 1):
                i = 2 * j + e; uu = (i + .5) * q
                branch(s, '%sx%d' % (c, e), x, z, 24, 30, to(uu, g * 9.5), T['av%d' % g, i][0], .36, nd, start=.75)
                branch(s, '%sy%d' % (c, e), x, z, 36, 45, to(uu, g * 5.7), T['hv%d' % (g * 2), i][0], .36, up); branch(s, '%sz%d' % (c, e), x, z, 36, 45, to(uu, g * 2.2), T['hv%d' % g, i][0], .34, up)
            if aisles == 2:
                x, z = to(u, g * 15); nd = column(s, c + 'o', x, z, [0, 10, 19, 21], [.62, .56, .52, .85], color='9F9788')
                for e in (0, 1):
                    i = 2 * j + e
                    for m, v in ((2, 13.2), (3, 16.8)): branch(s, '%so%d%d' % (c, m, e), x, z, 21, 30, to((i + .5) * q, g * v), T['av%d' % (g * m), i][0], .33, nd)
    # Outer walls by bays, the middle aisle's high walls by half bays, and the two sides of its roof.
    for g in (-1, 1):
        yaw = yv if g > 0 else yv + 180; last = {}; f = V3(0, g); nm = 'wo%d' % g
        def front(u, v): return to(u, g * v)
        for lv in range(3):
            for j in range(n):
                u0, u1 = 2 * j * q, 2 * (j + 1) * q; um = (u0 + u1) / 2; y0, y1 = (0, 10, 20, 31)[lv:lv + 2]
                d = s.part('%s/%d/%d' % (nm, lv, j), rect(u0, u1, *sorted((g * W, g * (W + .9)))), y0, y1, tone(color, 2), 'ashlar', 'tower', .7, 'aisles', foot=lv == 0, face=f)
                m = front(um, W + .45)
                if lv: s.bond(last[j], d, (m[0], y0, m[1]), V3(u1 - u0, 0), V3(0, .9), 'ashlar', .7)
                if j: e = front(u0, W + .45); s.bond(left, d, (e[0], (y0 + y1) / 2, e[1]), (0, y1 - y0, 0), V3(0, .9), 'ashlar', .7)
                left = last[j] = d
                # Buttress, windows, and on top a gable with a basket of fruit.
                b = front(u0 + .55, W + 1.5); s.fit(d, 'box', (b[0], (y0 + y1) / 2, b[1]), (1.1, y1 - y0, 1.5), tone(color), 'ashlar', yaw)
                for off, w in (((-1.35, 2.2), (1.55, 2.2)) if lv < 2 else ((.1, 4.6),)):
                    p = front(um + off + .5, W + .93); s.fit(d, 'pane', (p[0], y0 + (2.2 if lv == 0 else .9), p[1]), (w, 6.8 if lv == 0 else 8.1 if lv == 1 else 8.8, 1), color, None, yaw, sides=9)
                    s.fit(d, 'pane', tuple((front(um + off + .5, W - .03)[0], y0 + 1.2, front(um + off + .5, W - .03)[1])), (w, 7.6, 1), 'CFC6B4', None, yaw + 180, sides=9, inner=True)
                if lv == 2:
                    p = front(um + .3, W + .5); s.fit(d, 'taper', (p[0], 33.9, p[1]), (6.3, 5.8, .9), tone(color), 'ashlar', yaw, top=(.05, 1))
                    p = front(um + .3, W + .97); s.fit(d, 'pane', (p[0], 31.3, p[1]), (1.9, 3, 1), color, None, yaw, sides=9)
                    p = front(um + .3, W + .5); s.fit(d, 'cylinder', (p[0], 37.4, p[1]), (1.3, 1.4, 1.3), 'E2D8BE', 'ashlar', sides=8); col = R.choice(FRUIT)
                    for _ in range(9): s.fit(d, 'ball', (p[0] + R.uniform(-.6, .6), 38.4 + R.uniform(0, 1.5), p[1] + R.uniform(-.6, .6)), (R.uniform(.7, 1.1),) * 3, col, 'mosaic')
                    for e in (0, 1):
                        t = T['av%d' % (g * 2 * aisles), 2 * j + e][0]; p = front((2 * j + e + .5) * q, W); s.bond(d, t, (p[0], 30.35, p[1]), V3(q, 0), (0, .7, 0), 'cast', .4)
        rows = {}
        for lv in range(2):
            for i in range(2 * n):
                y0, y1 = ((30.7, 38.4), (38.4, 46.5))[lv]; m = front((i + .5) * q, 8.4)
                d = s.part('wm%d/%d/%d' % (g, lv, i), rect(i * q, (i + 1) * q, *sorted((g * 8.1, g * 8.7))), y0, y1, tone(color, 2), 'ashlar', 'tower', .65, 'middle', face=f)
                s.bond(rows[0, i] if lv else T['av%d' % g, i][0], d, (m[0], y0, m[1]), V3(q, 0), V3(0, .6), 'cast', .6); rows[lv, i] = d
                if i: e = front(i * q, 8.4); s.bond(rows[lv, i - 1], d, (e[0], (y0 + y1) / 2, e[1]), (0, y1 - y0, 0), V3(0, .6), 'cast', .5)
                if lv: p = front((i + .5) * q, 8.1); s.bond(d, T['hv%d' % (g * 2), i][0], (p[0], 45.35, p[1]), V3(q, 0), (0, .7, 0), 'cast', .5)
                p = front((i + .5) * q, 8.73); s.fit(d, 'pane', (p[0], y0 + .5, p[1]), (q * .68, y1 - y0 - 1.1, 1), color, None, yaw, sides=9)
                b = front(i * q, 8.9); s.fit(d, 'box', (b[0], (y0 + y1) / 2, b[1]), (.5, y1 - y0, .7), tone(color), 'ashlar', yaw)
                if lv: p = front((i + .5) * q, 8.9); s.fit(d, 'taper', (p[0], 48, p[1]), (q * .9, 3, .8), tone(color), 'ashlar', yaw, top=(.05, 1)); s.fit(d, 'ball', (p[0], 50, p[1]), (.9, 1.3, .9), R.choice(['E8E0CC', 'D9A83A', 'B8322A']), 'mosaic')
        for i in range(2 * n):
            p = rect(i * q, (i + 1) * q, *sorted((g * 8.6, g * 7.9))); sh = vec(0, -g * 7.9)
            d = s.part('ro%d/%d' % (g, i), p, 46.5, 55, tone('BCA98A', 2), 'ashlar', 'slab', .8, 'gable', shift=sh); m = front((i + .5) * q, 8.3)
            s.bond(rows[1, i], d, (m[0], 46.5, m[1]), V3(q, 0), V3(0, .6), 'cast', .6)
            if i: e = front(i * q, 4.5); s.bond(s.by['ro%d/%d' % (g, i - 1)], d, (e[0], 50.75, e[1]), (vec(0, g * 7.6)[0], -8.5, vec(0, g * 7.6)[1]), (V3(0, .5)), 'cast', .4)
            if g > 0 and i % 2: e = to(i * q, 0); s.fit(d, 'taper', (e[0], 57, e[1]), (2.6, 6, 2.6), tone(STONE), 'ashlar', top=(.1, .1)); s.fit(d, 'ball', (e[0], 60.3, e[1]), (.9,) * 3, 'E8E0CC', 'mosaic')
            if g > 0: e = to((i + .5) * q, .6); s.bond(s.by['ro-1/%d' % i], d, (to((i + .5) * q, 0)[0], 54.75, to((i + .5) * q, 0)[1]), V3(q, 0), (0, .8, 0), 'cast', .6)
    if not end: return T
    # The side of the Glory facade is still a bare wall of concrete, waiting for the front that will hide it.
    last = {}
    for v0, v1, tops in [(-22.5, -15.6, 3), (-15.6, -8.7, 3), (-8.7, -2.9, 5), (-2.9, 2.9, 5), (2.9, 8.7, 5), (8.7, 15.6, 3), (15.6, 22.5, 3)]:
        for lv in range(tops):
            y0, y1 = (0, 10, 20, 30.7, 38.4, 46.5)[lv:lv + 2]; vm = (v0 + v1) / 2; c = tone(GREY, 3)
            d = s.part('wg/%d/%d' % (lv, round(vm)), rect(U, U + .9, v0, v1), y0, y1, c, 'concrete', 'core', .85, 'aisles' if y0 < 30 else 'middle', foot=lv == 0, face=V3(1, 0)); m = to(U + .45, vm)
            if lv: s.bond(last[v0, lv - 1], d, (m[0], y0, m[1]), V3(0, v1 - v0), V3(.9, 0), 'cast', .6)
            for (a, l), o in list(last.items()):
                if l == lv and a != v0 and abs(edge[a] - v0) < .01: e = to(U + .45, v0); s.bond(o, d, (e[0], (y0 + y1) / 2, e[1]), (0, y1 - y0, 0), V3(.9, 0), 'cast', .5)
            last[v0, lv] = d
            try: edge[v0] = v1
            except NameError: edge = {v0: v1}
            for k, t in T.items():   # the vaults' last edge is let into it
                if k[1] != 2 * n - 1: continue
                a, b = sorted((to(0, v0)[0], to(0, v1)[0])); lo, hi = max(a, t[1]), min(b, t[2])
                if hi - lo > .8 and y0 <= t[5] < y1: e = to(U, 0); s.bond(d, t[0], ((lo + hi) / 2, (t[5] + t[6]) / 2 - .3, e[1]), V3(0, hi - lo), (0, .7, 0), 'cast', 1)
            p = to(U + .93, vm); w = v1 - v0
            s.fit(d, 'pane', (p[0], y0 + 1, p[1]), (w * .5, y1 - y0 - 2.4, 1), '8F8A80', None, yu, sides=5 if lv < 1 else 9); s.fit(d, 'box', (p[0], y1 - .25, p[1]), (w, .5, .7), 'A8A296', 'concrete', yu)
            if R.random() < .5: s.fit(d, 'box', (p[0] + R.uniform(-1, 1), y0 + 4, p[1]), (1.1, 1.6, 1.3), '8C6A4A', 'metal', yu)
    # The triangle under the roof, in two halves.
    tip = (.03, 1) if not along else (1, .03); top = to(U + .45, 0); halves = []
    s.lump('gable end', rect(U, U + .9, -8.7, 8.7), 46.5, 55, GREY, 'concrete', on='middle', scale=tip)
    for g in (-1, 1):
        d = s.part('ge/%d' % g, rect(U, U + .9, *sorted((0, g * 8.7))), 46.5, 55, tone(GREY, 3), 'concrete', 'core', .85, 'gable end', face=V3(1, 0), about=top, scale=tip); halves.append(d)
        for v0, v1 in (-8.7, -2.9), (-2.9, 2.9), (2.9, 8.7):
            lo, hi = max(v0, min(0, g * 8.7)), min(v1, max(0, g * 8.7))
            if hi - lo > .2: m = to(U + .45, (lo + hi) / 2); s.bond(last[v0, 4], d, (m[0], 46.5, m[1]), V3(0, hi - lo), V3(.9, 0), 'cast', .6)
        e = to(U, g * 4.1); s.bond(s.by['ro%d/%d' % (g, 2 * n - 1)], d, (e[0], 50.75, e[1]), (vec(0, g * 7.6)[0], -8.5, vec(0, g * 7.6)[1]), V3(0, .5), 'cast', .4)
    s.bond(halves[0], halves[1], (top[0], 50, top[1]), (0, 7, 0), V3(.9, 0), 'cast', .5)

# ------------------------------------------------------------ the buildings

nave = Work('nave', 'Nau', 0, -35)
hall(nave, lambda u, v: (v, -17.5 - u), (180, 90), 5, 3.75, 2, STONE, end=True)
east = Work('transept-east', 'Transsepte del Naixement', 23.7, 0)
hall(east, lambda u, v: (17.5 + u, v), (90, 0), 2, 3.1, 1, OLD if False else STONE)
west = Work('transept-west', 'Transsepte de la Passio', -23.7, 0)
hall(west, lambda u, v: (-17.5 - u, v), (-90, 0), 2, 3.1, 1, STONE)

def deck(s, tid, xs, zs, y0, y1, full=.38):
    """A thick ribbed slab in squares, for towers to stand on. Gives the piece under a place."""
    T = []
    for i, (x0, x1) in enumerate(zip(xs, xs[1:])):
        for j, (z0, z1) in enumerate(zip(zs, zs[1:])): T.append((s.part('%s/%d/%d' % (tid, i, j), box(x0, x1, z0, z1), y0, y1, tone('BFB49C', 2), 'concrete', 'slab', full), x0, x1, z0, z1, y0, y1))
    grid(s, T, solid=.6)
    def under(x, z): return min(T, key=lambda t: max(0, t[1] - x, x - t[2]) + max(0, t[3] - z, z - t[4]))[0]
    return under
def curtain(s, under, runs, y0, y1, tiers, color, lump, wid, skip=lambda *a: False, sort=9):
    """Walls hung from the edge of a deck. runs: fixed axis, its place, outward sign, ends of the panels."""
    for ax, at, sg, ends in runs:
        prev = {}
        for k, (a0, a1) in enumerate(zip(ends, ends[1:])):
            m = (a0 + a1) / 2; up = None
            for t in range(len(tiers) - 1):   # from the top down
                h1, h0 = tiers[t], tiers[t + 1]
                if skip(m, h0): prev.pop(t, None); continue
                lo, hi = sorted((at, at - sg * .5)); plan = box(lo, hi, a0, a1) if ax == 'x' else box(a0, a1, lo, hi)
                c = (at - sg * .25, m) if ax == 'x' else (m, at - sg * .25); out = (sg, 0, 0) if ax == 'x' else (0, 0, sg); run = (0, 0, a1 - a0) if ax == 'x' else (a1 - a0, 0, 0); dp = (.5, 0, 0) if ax == 'x' else (0, 0, .5)
                d = s.part('%s/%s%d/%d/%d' % (wid, ax, sg, t, k), plan, h0, h1, tone(color, 2), 'ashlar', 'tower', .6, lump, foot=h0 == 0, face=out)
                s.bond(up or under(*c), d, (c[0], h1, c[1]), run, dp, 'cast', .7); up = d
                if t in prev: e = (c[0], a0) if ax == 'x' else (a0, c[1]); s.bond(prev[t], d, (e[0], (h0 + h1) / 2, e[1]), (0, h1 - h0, 0), dp, 'cast', .7)
                prev[t] = d
                yaw = (90 if sg > 0 else -90) if ax == 'x' else (0 if sg > 0 else 180); q = (at + sg * .03, m) if ax == 'x' else (m, at + sg * .03)
                s.fit(d, 'pane', (q[0], h0 + .8, q[1]), ((a1 - a0) * .62, h1 - h0 - 1.7, 1), color, None, yaw, sides=sort)
                b = (at + sg * .2, a0) if ax == 'x' else (a0, at + sg * .2); s.fit(d, 'box', (b[0], (h0 + h1) / 2, b[1]), (.7, h1 - h0, .8), tone(color), 'ashlar', yaw)

# The crossing: sixteen columns, a deck 56 m up, and five towers on it.
cross = Work('crossing', 'Torre de Jesus i els Evangelistes', 0, 0)
G = [-17.5 + 5 * i for i in range(8)]
cross.lump('base', box(-17.5, 17.5, -17.5, 17.5), 0, 56, STONE, 'ashlar'); cross.lump('deck', box(-17.5, 17.5, -17.5, 17.5), 56, 58.5, tone(STONE), 'ashlar', on='base')
under = deck(cross, 'deck', G, G, 56, 58.5)
for d in cross.P: d['_l'] = 'deck'
for i in range(7):
    for g in (-1, 1):
        for p, at, yaw in ((under(g * 15, G[i] + 2.5), (g * 17.6, 58.1, G[i] + 2.5), 90 * g), (under(G[i] + 2.5, g * 15), (G[i] + 2.5, 58.1, g * 17.6), 0 if g > 0 else 180)):
            cross.fit(p, 'box', at, (5, 1, .8), tone(STONE), 'ashlar', yaw); cross.fit(p, 'taper', (at[0], 60.3, at[2]), (4, 3.6, .7), tone(STONE), 'ashlar', yaw, top=(.05, 1))
for gx in (-1, 1):
    for gz in (-1, 1):
        for a, b, r, goals in ((7.5, 7.5, 1.15, [(5, 5), (10, 5), (5, 10), (10, 10), (0, 5), (5, 0)]), (7.5, 14.5, .85, [(5, 15), (10, 15), (0, 15)]), (14.5, 7.5, .85, [(15, 5), (15, 10), (15, 0)]), (14.5, 14.5, .85, [(15, 15)])):
            x, z = gx * a, gz * b; cid = 'k%d_%d' % (int(x), int(z)); nd = column(cross, cid, x, z, [0, 14, 27, 30], [r, r * .92, r * .86, r * 1.3], color='8C5F52' if r > 1 else '8F8C86', mat='ashlar')
            for g, (u, v) in enumerate(goals):
                if u == 0 and gx < 0 or v == 0 and gz < 0: continue
                to = (gx * u, gz * v); branch(cross, '%sb%d' % (cid, g), x, z, 30, 56, (x + (to[0] - x) * .92, z + (to[1] - z) * .92), under(*to), r * .5, nd, parts=2, start=r * .6)
for (x, z) in ((0, 0),):   # the middle square hangs between its neighbours
    pass
curtain(cross, under, [(ax, g * 17.5, g, [-17.5 if ax == 'x' else -17, -12.5, -7.5, -2.5, 2.5, 7.5, 12.5, 17.5 if ax == 'x' else 17]) for ax in 'xz' for g in (-1, 1)], 30, 56, [56, 46.5, 38, 30.5, 15, 0], STONE, 'base', 'wall',
        skip=lambda m, h0: abs(m) < 7.5 and h0 < 46 or abs(m) < 12.6 and h0 < 30)
J = [(58.5, 10.3), (92, 10.25), (110, 10), (120, 9.4), (130, 8.6), (140, 7.3), (150, 5.7), (155, 4.5)]
cuts = [58.5 + 96.5 * i / 13 for i in range(14)]
jesus, last = tower(cross, 'jesus', 0, 0, J, cuts, 12, 12, lambda y: .55 if y < 110 else .45, 'cast', NEW, gems(0, 0, 12, 2), seat=under, lump='deck', full=.75, role='core')
d, y, last = finial(cross, 'jesus', 0, 0, jesus[-1], last, 155, [(2.5, 4.3, 2.6, 12, 'E4DCC6', 'ashlar'), (3.5, 1.9, 1.5, 8, 'EFEAE0', 'mosaic'), (4.7, 1.3, 1.5, 4, 'F3F1EA', 'mosaic'), (6.8, 1.5, 1.7, 4, 'F3F1EA', 'mosaic')])
hub = cross.by['jesus/top/2']
for i, (dx, dz) in enumerate(((1, 0), (-1, 0), (0, 1), (0, -1))):   # the four arms of the cross, 13.5 m from end to end
    p = [(dx * a - dz * b, dz * a + dx * b) for a, b in ((1.05, -1.2), (6.75, -1.5), (6.75, 1.5), (1.05, 1.2))]
    nm = 'arm%d' % i; cross.lump(nm, p, 163.6, 166.4, 'F3F1EA', 'mosaic', on='jesus:top2', at=(dx, dz)); a = cross.part('jesus/arm/%d' % i, p, 163.6, 166.4, 'F3F1EA', 'mosaic', 'core', .4, nm)
    cross.bond(hub, a, (dx * 1.05, 165, dz * 1.05), (-dz * 2.3, 0, dx * 2.3), (0, 2.4, 0), 'cast', .9)
    yaw = math.degrees(math.atan2(dx, dz))
E4 = [(58.5, 5.85), (80, 5.7), (96, 5.1), (108, 4.1), (118, 2.9)]
for tid, gx, gz, beast in (('lluc', 1, 1, 'ox'), ('marc', -1, 1, 'lion'), ('mateu', -1, -1, 'man'), ('joan', 1, -1, 'eagle')):
    x, z = gx * 11.55, gz * 11.55
    made, last = tower(cross, tid, x, z, E4, [58.5 + 59.5 * i / 8 for i in range(9)], 12, 6, lambda y: .45, 'cast', NEW, gems(x, z, 12, 2, edge=.25), seat=under, lump='deck', full=.75, role='core')
    d, y, _ = finial(cross, tid, x, z, made[-1], last, 118, [(5, 2.75, 1.8, 12, 'E6DFCC', 'ashlar'), (4, 1.5, 2, 6, 'F0ECE0', 'mosaic'), (4.6, 1.7, .9, 6, 'F4F1E8', 'mosaic'), (3.4, .6, .2, 6, 'F4F1E8', 'mosaic')])
    p = cross.by[tid + '/top/2']   # its winged figure, in white
    for e in (-1, 1):
        for f in range(4): cross.fit(p, 'taper', (x + e * (1.9 + .35 * f) * .7, 128.6 - f * .7, z - e * (1.9 + .35 * f) * .7), (2.6 - .3 * f, 2.4, .35), 'F4F1E8', 'mosaic', 45 if True else 0, top=(.5, 1))
    cross.fit(p, 'ball', (x + gx * .8, 130.4, z + gz * .8), (1.9, 2, 1.9), 'F4F1E8', 'mosaic')

# The apse: a ring of chapels, a choir, and the tower of the Virgin with its star.
apse = Work('apse', 'Absis i Torre de la Mare de Deu', 0, 30)
C = (0, 24); RO, RI, KN = 20.5, 12.6, 10
pts = [(RO + .9, 17.5)] + [(C[0] + (RO + .9) * math.cos(math.pi * i / KN), C[1] + (RO + .9) * math.sin(math.pi * i / KN)) for i in range(KN + 1)] + [(-RO - .9, 17.5)]
apse.lump('chapels', pts, 0, 31, STONE, 'ashlar'); apse.lump('choir', box(-10, 10, 17.5, 37.5), 31, 52.5, STONE, 'ashlar', on='chapels')
ud = deck(apse, 'deck', [-10, -5, 0, 5, 10], [17.5, 22.5, 27.5, 32.5, 37.5], 50, 52.5, .36)
for d in apse.P: d['_l'] = 'choir'
for gx in (-1, 1):
    for cz in (22.5, 32.5):
        nd = column(apse, 'k%d_%d' % (gx, int(cz)), gx * 5, cz, [0, 13, 25, 28], [1.05, .97, .9, 1.35], color='8C5F52')
        for g, (u, v) in enumerate(((2.5, -2.5), (2.5, 2.5), (-2.5, -2.5), (-2.5, 2.5))): branch(apse, 'k%d_%db%d' % (gx, int(cz), g), gx * 5, cz, 28, 50, (gx * 5 + u * .92, cz + v * .92), ud(gx * 5 + u, cz + v), .52, nd, parts=2, start=.6)
curtain(apse, ud, [('x', 10, 1, [17.5, 22.5, 27.5, 32.5, 37.5]), ('x', -10, -1, [17.5, 22.5, 27.5, 32.5, 37.5]), ('z', 37.5, 1, [-9.5, -5, 0, 5, 9.5])], 31, 50, [50, 40.5, 31], STONE, 'choir', 'wall')
angs = [None] + [math.pi * i / KN for i in range(KN)] + [None]
prevw, prevt = {}, None
for k in range(KN + 2):
    if k in (0, KN + 1):
        g = 1 if k == 0 else -1; q = lambda r, e: (g * r, (17.5, 24)[e]); e0, e1 = (0, 1) if k == 0 else (1, 0); nrm = (g, 0)
    else:
        a0, a1 = math.pi * (k - 1) / KN, math.pi * k / KN; q = lambda r, e: (C[0] + r * math.cos((a0, a1)[e]), C[1] + r * math.sin((a0, a1)[e])); e0, e1 = 0, 1; nrm = (math.cos((a0 + a1) / 2), math.sin((a0 + a1) / 2))
    P0, P1, I0, I1, N0, N1 = q(RO + .9, e0), q(RO + .9, e1), q(RO, e0), q(RO, e1), q(RI, e0), q(RI, e1); mid = lambda a, b: ((a[0] + b[0]) / 2, (a[1] + b[1]) / 2)
    yaw = math.degrees(math.atan2(*nrm)); w = math.dist(P0, P1); tx = ((P1[0] - P0[0]) / w, (P1[1] - P0[1]) / w); low = None
    t = apse.part('ring/%d' % k, [N0, I0, I1, N1], 30, 30.8, tone('9C8F7C'), 'ashlar', 'slab', .8, 'chapels')
    for lv in range(3):
        y0, y1 = (0, 10, 20, 31)[lv:lv + 2]; m = mid(mid(P0, P1), mid(I0, I1))
        d = apse.part('wo/%d/%d' % (lv, k), [I0, P0, P1, I1], y0, y1, tone(STONE, 2), 'ashlar', 'tower', .7, 'chapels', foot=lv == 0, face=(nrm[0], 0, nrm[1]))
        if low: apse.bond(low, d, (m[0], y0, m[1]), (tx[0] * w, 0, tx[1] * w), (nrm[0] * .9, 0, nrm[1] * .9), 'ashlar', .7)
        if lv in prevw: e = mid(P0, I0); l = math.hypot(*(e[0] - C[0], e[1] - C[1])); apse.bond(prevw[lv], d, (e[0], (y0 + y1) / 2, e[1]), (0, y1 - y0, 0), (nrm[0] * .9, 0, nrm[1] * .9), 'ashlar', .7)
        prevw[lv] = low = d; o = mid(P0, P1); o = (o[0] + nrm[0] * .03, o[1] + nrm[1] * .03)
        apse.fit(d, 'pane', (o[0], y0 + 1.4, o[1]), (w * .42, y1 - y0 - 2.4, 1), STONE, None, yaw, sides=9); apse.fit(d, 'box', (P0[0] + nrm[0] * .4, (y0 + y1) / 2, P0[1] + nrm[1] * .4), (1, y1 - y0, 1.7), tone(STONE), 'ashlar', yaw)
    o = mid(P0, P1); apse.fit(d, 'taper', (o[0] - nrm[0] * .5, 34, o[1] - nrm[1] * .5), (w * .9, 6, .9), tone(STONE), 'ashlar', yaw, top=(.05, 1))
    apse.fit(d, 'taper', (P0[0], 36.5, P0[1]), (1.3, 11, 1.3), tone('BBAA87'), 'ashlar', yaw, top=(.15, .15))   # pinnacles shaped like ears of wild grasses
    for j in range(7): apse.fit(d, 'ball', (P0[0] + R.uniform(-.25, .25), 40.5 + j * .7, P0[1] + R.uniform(-.25, .25)), (1.25 - j * .1, 1.1, 1.25 - j * .1), tone('A9A06A', 5), 'ashlar')
    m = mid(I0, I1); wi = math.dist(I0, I1); apse.bond(d, t, (m[0], 30.4, m[1]), (tx[0] * wi, 0, tx[1] * wi), (0, .8, 0), 'cast', .5)
    if prevt: e = mid(N0, I0); f = ((I0[0] - N0[0]), (I0[1] - N0[1])); apse.bond(prevt, t, (e[0], 30.4, e[1]), (f[0], 0, f[1]), (0, .8, 0), 'cast', .5)
    prevt = t; n = mid(N0, N1); cx, cz = n[0] + nrm[0] * .9, n[1] + nrm[1] * .9
    top = column(apse, 'kr%d' % k, cx, cz, [0, 14, 27, 30], [.55, .5, .46, .95], color='9F9788'); apse.bond(top, t, (cx, 30, cz), (1.5, 0, 0), (0, 0, 1.5), 'cast')
for g in (-1, 1):   # between the round of the chapels and the straight walls of the choir
    edge_ = [(RI, 17.5), (RI, 24)] + [(C[0] + RI * math.cos(math.pi * i / KN), C[1] + RI * math.sin(math.pi * i / KN)) for i in (1, 2)]; was_ = None
    for i, ((xa, za), (xb, zb)) in enumerate(zip(edge_, edge_[1:])):
        k = i if g > 0 else KN + 1 - i; d = apse.part('strip%d/%d' % (g, i), [(g * 10, za), (g * xa, za), (g * xb, zb), (g * 10, zb)], 30, 30.8, tone('9C8F7C'), 'ashlar', 'slab', .8, 'chapels')
        apse.bond(apse.by['ring/%d' % k], d, (g * (xa + xb) / 2, 30.4, (za + zb) / 2), (g * (xb - xa), 0, zb - za), (0, .8, 0), 'cast', .5)
        if was_: apse.bond(was_, d, (g * (10 + xa) / 2, 30.4, za), (xa - 10, 0, 0), (0, .8, 0), 'cast', .5)
        was_ = d
Mz = 26.6
made, last = tower(apse, 'maria', 0, Mz, [(52.5, 8.7), (74, 8.1), (92, 6.9), (106, 5.3), (118, 3.3)], [52.5 + 65.5 * i / 9 for i in range(10)], 12, 12, lambda y: .5, 'cast', NEW, gems(0, Mz, 12, 2), seat=ud, lump='choir', full=.75, role='core')
d, y, _ = finial(apse, 'maria', 0, Mz, made[-1], last, 118, [(6, 3.1, 1.9, 12, 'C9D6DE', 'mosaic'), (5, 1.6, .9, 6, 'AFC4D2', 'mosaic'), (3.56, .6, .5, 6, 'E8ECEC', 'mosaic'), (3, 1.5, 1.5, 8, 'FBF6DC', 'lamp' if False else 'mosaic')])
star = apse.by['maria/top/3']; sy = 134.06
for v in [(1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, 0, 1), (0, 0, -1)] + [(a * .58, b * .58, c * .58) for a in (-1, 1) for b in (-1, 1) for c in (-1, 1)]:
    L = 3.75; yaw = math.degrees(math.atan2(v[0], v[2])); el = math.degrees(math.acos(max(-1, min(1, v[1])))); apse.fit(star, 'taper', (v[0] * L / 2, sy + v[1] * L * .55, Mz + v[2] * L / 2), (1.5, L, 1.5), 'FBF6DC', 'mosaic', turn=(el, yaw, 0), top=(.04, .04))
for i in range(3):
    a = math.tau * i / 3 + .5; apse.fit(apse.by['maria/top/0'], 'taper', (2.3 * math.cos(a), 122, Mz + 2.3 * math.sin(a)), (.9, 9, .9), 'E8ECEC', 'mosaic', top=(.1, .1))

# The sacristy by the corner of Provenca and Sardenya: a dome over a round room.
sac = Work('sacristy', 'Sagristia', -30.5, 34)
made, last = tower(sac, 'dome', -30.5, 34, [(0, 8.2), (18, 8), (26, 6.9), (33, 4.6), (38, 1.7)], [0, 6, 12, 18, 22.5, 26.5, 30.5, 34.5, 38], 12, 6, lambda y: .7 if y < 18 else .5, 'ashlar', STONE, gems(-30.5, 34, 12, 1), full=.8)
finial(sac, 'dome', -30.5, 34, made[-1], last, 38, [(3, 1.5, 1.1, 8, 'E0D6BE', 'ashlar'), (3, .8, .15, 6, 'B8322A', 'mosaic')])

def nearest_panel(s, tid, made, cx, cz, y, tx, tz):
    """The panel of a tower that looks at a place."""
    row = min(made, key=lambda r: abs(r[0]['at'][1] / K - y)); return min(row, key=lambda d: math.dist((d['at'][0] / K + s.x, d['at'][2] / K + s.z), (tx, tz)))

def facade(sid, name, g, x0, zi, zo, hi, ho, r, kind, color, old):
    s = Work(sid, name, x0 + g * 2, 0); Tw = {}
    names = (('bernabe', 'simo', 'judes', 'maties'), ('felip', 'tomas', 'bartomeu', 'jaume'))[g < 0]
    for nm, z, h in zip(names, (-zo, -zi, zi, zo), (ho, hi, hi, ho)): Tw[nm] = (apostle(s, nm, x0, z, h, r, kind, color, old), z)
    def link(a, b, za, zb, wide, lvls):
        for y in lvls:
            m = (za + zb) / 2; p, q = nearest_panel(s, a, Tw[a][0], x0, za, y, x0, m), nearest_panel(s, b, Tw[b][0], x0, zb, y, x0, m); y = p['at'][1] / K
            s.bond(p, q, (x0, y, m), (0, 2.5, 0), (1.6, 0, 0), kind, .8)
    link(names[0], names[1], -zo, -zi, 1, (16, 28, 40)); link(names[2], names[3], zi, zo, 1, (16, 28, 40))
    # The wall between the inner towers, with the great window over the door.
    zw = zi - r; rows = {}
    for lv in range(6):
        y0, y1 = lv * 8, lv * 8 + 8
        for e in (-1, 1):
            d = s.part('wf/%d/%d' % (lv, e), box(x0 - .6, x0 + .6, *sorted((0, e * zw))), y0, y1, tone(color), 'ashlar', 'tower', .6, 'front%d' % (lv // 3), foot=lv == 0, face=(g, 0, 0)) if 'L:front%d' % (lv // 3) in s.by or s.lump('front%d' % (lv // 3), box(x0 - .6, x0 + .6, -zw, zw), lv // 3 * 24, lv // 3 * 24 + 24, color, 'ashlar', on='front0' if lv >= 3 else None) and False else None
            if d is None: d = s.part('wf/%d/%d' % (lv, e), box(x0 - .6, x0 + .6, *sorted((0, e * zw))), y0, y1, tone(color), 'ashlar', 'tower', .6, 'front%d' % (lv // 3), foot=lv == 0, face=(g, 0, 0))
            rows[lv, e] = d; zm = e * zw / 2
            if lv: s.bond(rows[lv - 1, e], d, (x0, y0, zm), (0, 0, zw), (1.2, 0, 0), kind, .7)
            if e > 0: s.bond(rows[lv, -1], d, (x0, y0 + 4, 0), (0, 8, 0), (1.2, 0, 0), kind, 1)
            nm = names[2] if e > 0 else names[1]; p = nearest_panel(s, nm, Tw[nm][0], x0, e * zi, y0 + 4, x0, e * zw); s.bond(p, d, (x0, y0 + 4, e * zw), (0, 5, 0), (1, 0, 0), kind, .6)
            if lv >= 2: s.fit(d, 'pane', (x0 + g * .63, y0 + .6, zm), (zw * .66, 6.9, 1), color, None, 90 * g, sides=9)
    # A bridge between the inner towers.
    yb = 60 if g < 0 else 57
    s.lump('bridge', box(x0 - 1, x0 + 1, -zi + r * .8, zi - r * .8), yb, yb + 1.4, color, 'ashlar', on=next(l['id'] for l in s.L if l['id'].startswith(names[1]) and abs(l['at'][1] / K - yb) < l['size'][1] / K / 2 + .1), at=(x0, -zi + r * .8))
    br = s.part('bridge', box(x0 - 1, x0 + 1, -zi + r * .8, zi - r * .8), yb, yb + 1.4, tone(color), 'ashlar', 'slab', .8, 'bridge')
    for nm, e in ((names[1], -1), (names[2], 1)): p = nearest_panel(s, nm, Tw[nm][0], x0, e * zi, yb, x0, 0); s.bond(p, br, (x0, yb + .7, e * (zi - r * .85)), (2, 0, 0), (0, 1.4, 0), 'cast', .8)
    return s, Tw, names

def saints(s, d, x, y, z, g, n, w, c, big=1.5):
    for i in range(n):   # a robed figure of stone
        h, v, c_, yaw = R.uniform(1.7, 2.4), z + (i - (n - 1) / 2) * w, tone(c, 5), R.uniform(0, 90)
        s.fit(d, 'taper', (x, y + h / 2, v), (.75, h, .6), c_, 'ashlar', yaw, top=(.55, .5)); s.fit(d, 'ball', (x + g * .05, y + h + .18, v), (.38, .46, .38), c_, 'ashlar')

# The Nativity facade: three deep porches, encrusted with figures, under a green cypress.
nat, NT, nn = facade('nativity', 'Facana del Naixement', 1, 34, 7.6, 15.1, 107, 98.5, 3.5, 'ashlar', OLD, True)
def crust(s, d, x0, x1, y0, y1, z0, z1, n, c):
    """Figures, leaves and dripping stone, as rough lumps over a face that looks along x."""
    for i in range(int(n * 2.2)):
        k = R.uniform(.3, .95); q = (R.uniform(x0, x1), R.uniform(y0, y1), R.uniform(z0, z1)); dye = tone(R.choice([c, c, 'B7A382', '8A7659']), 6)
        if i % 3 == 0: s.fit(d, 'taper', q, (k * .8, k * R.uniform(2, 4), k * .8), dye, 'ashlar', turn=(180, R.uniform(0, 90), 0), top=(.15, .15))
        elif i % 3 == 1: s.fit(d, 'ball', q, (k, k * R.uniform(1, 2.4), k), dye, 'ashlar')
        else: s.fit(d, 'box', q, (k * .7, k * R.uniform(.8, 2.6), k * .7), dye, 'ashlar', turn=(R.uniform(-20, 20), R.uniform(0, 90), R.uniform(-20, 20)))
DX0, DX1 = 37.8, 43.2
def block(s, pid, x0, x1, z0, z1, y0, y1, c, lump, base, kind='ashlar', foot=False, about=None, scale=1, role='tower', mat='ashlar', full=.8):
    d = s.part(pid, box(x0, x1, z0, z1), y0, y1, tone(c), mat, role, full, lump, foot=foot, about=about, scale=scale)
    for o, lo, hi in base:
        a, b = max(lo, z0), min(hi, z1)
        if b - a > .2: s.bond(o, d, ((x0 + x1) / 2, y0, (a + b) / 2), (0, 0, b - a), (x1 - x0, 0, 0), kind, .8)
    return d
piers = []
for i, (a, b) in enumerate(((-18.6, -15.4), (-8, -4.2), (4.2, 8), (15.4, 18.6))):
    nat.lump('pier%d' % i, box(DX0, DX1, a, b), 0, 13, OLD, 'ashlar'); low = []
    for lv in range(2):
        d = block(nat, 'pier/%d/%d' % (lv, i), DX0, DX1, a, b, lv * 6.5, lv * 6.5 + 6.5, OLD, 'pier%d' % i, low, foot=lv == 0); low = [(d, a, b)]; crust(nat, d, DX1, DX1 + .4, lv * 6.5 + .6, lv * 6.5 + 6.5, a, b, 9, OLD)
        saints(nat, d, DX1 + .7, 5.5 * lv + 3.2, (a + b) / 2, 1, 2, 1.3, 'B7A382')
    piers.append(low[0])
nat.lump('porch', box(DX0, DX1, -18.6, 18.6), 13, 18, OLD, 'ashlar', on='pier1', at=(40, -6)); arch = []
nat.lb.append(dict(id='pier2~porch', a='pier2', b='porch', at=scaled((40.5 - nat.x, 13, 6)), kind='mortar'))
for i, (a, b) in enumerate(((-18.6, -12), (-12, -6.1), (-6.1, -1.6), (-1.6, 1.6), (1.6, 6.1), (6.1, 12), (12, 18.6))):
    d = block(nat, 'arch/%d' % i, DX0, DX1, a, b, 13, 18, OLD, 'porch', piers, kind='cast'); crust(nat, d, DX1, DX1 + .6, 13, 18, a, b, 16, OLD); crust(nat, d, DX0 + 1, DX1, 12, 13.2, a, b, 6, OLD)
    if arch: nat.bond(arch[-1][0], d, (40.5, 15.5, a), (5.4, 0, 0), (0, 5, 0), 'cast', .7)
    arch.append((d, a, b))
def gable(cid, zc, half, y, tiers, top, depth):
    """A steep gable in tiers, each of two halves that lean on each other."""
    base = arch; h = (top - y) / tiers; last = 'porch'
    for t in range(tiers):
        w0, w1 = half * (1 - t / tiers) ** .8 + .5, half * (1 - (t + 1) / tiers) ** .8 + .5; x1 = DX0 + depth * (1 - .5 * t / tiers); y0 = y + h * t; nm = '%s%d' % (cid, t); row = []
        nat.lump(nm, box(DX0, x1, zc - w0, zc + w0), y0, y0 + h, OLD, 'ashlar', on=last, at=(DX0 + 1.5, zc), about=(DX0, zc), scale=(.9, w1 / w0)); last = nm
        for e in (-1, 1):
            a, b = sorted((zc, zc + e * w0)); d = block(nat, '%s/%d/%d' % (cid, t, e), DX0, x1, a, b, y0, y0 + h, OLD, nm, base, about=(DX0, zc), scale=(.9, w1 / w0)); row.append((d, a, b)); crust(nat, d, x1 - .5, x1 + .2, y0, y0 + h * .9, a + .5, b - .5 if b - a > 1.2 else b, int(6 + 3 * w0), OLD)
            saints(nat, d, x1 + .4, y0 + h * .3, (a + b) / 2, 1, max(1, int(w0 / 2)), 1.4, 'BBA988')
        nat.bond(row[0][0], row[1][0], ((DX0 + x1) / 2, y0 + h / 2, zc), (0, h, 0), (x1 - DX0, 0, 0), 'ashlar', .7); base = row
        if t < tiers - 1 and t % 2 == 0: nat.fit(row[1][0], 'pane', (x1 + .05, y0 + .4, zc), (1.6, h * .8, 1), OLD, None, 90, sides=9)
    return base, last
gable('hope', -12, 4.9, 18, 4, 33, 4.6); gable('faith', 12, 4.9, 18, 4, 33, 4.6); base, last = gable('charity', 0, 6.4, 18, 7, 46, 5.2)
for z, w in ((-11.7, 5.6), (0, 6.6), (11.7, 5.6)):   # the doors, deep in the porches
    i = 0 if z < 0 else 2 if z > 0 else 1; half = 4.2 if z == 0 else 3.7; nm = 'door%d' % i
    nat.lump(nm, box(DX0, DX0 + .5, z - half, z + half), 0, 13, OLD, 'ashlar'); d = nat.part('door/%d' % i, box(DX0, DX0 + .5, z - half, z + half), 0, 13, tone(OLD), 'ashlar', 'tower', .5, nm, foot=True, face=(1, 0, 0))
    for e in (0, 1):
        nat.bond(nat.by['pier/0/%d' % (i + e)], d, (DX0 + .25, 3.25, z + half * (2 * e - 1)), (0, 6.5, 0), (.5, 0, 0), 'ashlar', .6)
    nat.fit(d, 'pane', (DX0 + .54, .1, z), (w, 11.4, 1), '4E5B3C', None, 90, sides=9)
yc, under_ = 46, base
for i, (h, r0, r1, c) in enumerate(((3, .9, .8, OLD), (4.5, 1.9, 1.5, '3F6B45'), (4.5, 1.6, .9, '47754B'), (2.6, .5, .4, 'B8322A'))):
    cx = DX0 + 1.5; nm = 'cypress%d' % i; nat.lump(nm, octo(cx, 0, r0), yc, yc + h, c, 'mosaic' if i else 'ashlar', on=last, at=(cx, 0), scale=r1 / r0); last = nm
    d = nat.part('cypress/%d' % i, octo(cx, 0, r0), yc, yc + h, c, 'mosaic' if i else 'ashlar', 'tower', .8, nm, scale=r1 / r0)
    if i: nat.bond(prevc, d, (cx, yc, 0), (min(r0, was) * 1.7, 0, 0), (0, 0, min(r0, was) * 1.7), 'cast', .8)
    else:
        for o, a, b in base: nat.bond(o, d, (cx - .2, yc, (max(a, -.5) + min(b, .5)) / 2), (0, 0, .7), (1.4, 0, 0), 'cast', .8)
    if i in (1, 2):
        for _ in range(9): a = R.uniform(-1.4, 1.4); nat.fit(d, 'ball', (cx + math.cos(a) * r0 * .95, yc + R.uniform(.4, h - .4), math.sin(a) * r0 * .95), (.55, .4, .7), 'F4F2EA', 'mosaic')
    prevc, was = d, r1; yc += h

# The Passion facade: bare, with six leaning columns like bones, and a row of thin ones under a stone crown.
pas, PT, pn = facade('passion', 'Facana de la Passio', -1, -36.6, 7, 14.4, 112, 107, 3.55, 'cast', PALE, False)
X0, X1 = -40.3, -49
pas.lump('porch', box(X1, X0, -18, 18), 19, 20.8, PALE, 'ashlar', on='tomas:2' if 'L:tomas:2' in pas.by else pn[1] + ':2', at=(X0, -7)); roof = []
for i in range(6):
    a, b = -18 + 6 * i, -12 + 6 * i; d = pas.part('roof/%d' % i, box(X1, X0, a, b), 19, 20.8, tone(PALE, 2), 'ashlar', 'slab', .7, 'porch')
    if roof: pas.bond(roof[-1][0], d, ((X0 + X1) / 2, 19.9, a), (X0 - X1, 0, 0), (0, 1.8, 0), 'cast', .7)
    roof.append((d, a, b)); nm = min(pn, key=lambda t: abs(PT[t][1] - (a + b) / 2)); zc = PT[nm][1]; zt = max(a + .8, min(b - .8, zc))
    if abs(zt - zc) < 1.5: p = nearest_panel(pas, nm, PT[nm][0], -36.6, zc, 19.9, X0, zc); pas.bond(p, d, (X0 + .15, 19.9, zt), (0, 0, 2.4), (0, 1.8, 0), 'cast', .7)
    pas.fit(d, 'box', (X1 - .1, 19.9, (a + b) / 2), (6, 1.2, .5), tone(PALE), 'ashlar', -90)
for i, z in enumerate((-15, -9, -3, 3, 9, 15)):   # feet stand further out than heads
    xt, xf = X1 + 1.6, X1 - 2.6; last = None
    for j, (y0, y1, r0, r1) in enumerate(((0, 9.5, 1.05, .62), (9.5, 19, .62, 1))):
        a = xf + (xt - xf) * y0 / 19; b = xf + (xt - xf) * y1 / 19; nm = 'bone%d:%d' % (i, j); k = dict(scale=r1 / r0, shift=(b - a, 0))
        pas.lump(nm, octo(a, z, r0), y0, y1, PALE, 'ashlar', on='bone%d:0' % i if j else None, at=(a, z), **k); d = pas.part('bone/%d/%d' % (j, i), octo(a, z, r0), y0, y1, tone(PALE), 'ashlar', 'column', 1, nm, foot=j == 0, **k)
        if last: pas.bond(last, d, (a, y0, z), (1.1, 0, 0), (0, 0, 1.1), 'cast')
        last = d
    pas.bond(last, roof[i][0], (xt, 19, z), (1.7, 0, 0), (0, 0, 1.7), 'cast'); pas.lb.append(dict(id='bone%d~porch' % i, a='bone%d:1' % i, b='porch', at=scaled((xt - pas.x, 19, z)), kind='mortar'))
def crown_at(z): return 30.5 + 9.5 * (1 - abs(z) / 17) ** .85
beams = [(-17.2 + 4.3 * i, -12.9 + 4.3 * i) for i in range(8)]; prevb = None
for i, (a, b) in enumerate(beams):
    zc = (a + b) / 2; y = crown_at(zc); xa, xb = X1 + 1.2, X1 + 3.4; nm = 'crown%d' % i; c = tone(PALE)
    for e in (0, 1):
        z = a + 1.1 + 2.1 * e; cn = 'rib%d' % (2 * i + e); pas.lump(cn, octo(X1 + 2.3, z, .46), 20.8, y, c, 'ashlar', on='porch', at=(X1 + 2.3, z), scale=.8)
        o = pas.part('rib/%d' % (2 * i + e), octo(X1 + 2.3, z, .46), 20.8, y, c, 'ashlar', 'column', 1, cn, scale=.8); q = next(r for r in roof if r[1] - .01 <= z <= r[2] + .01)[0]; pas.bond(q, o, (X1 + 2.3, 20.8, z), (.8, 0, 0), (0, 0, .8), 'cast')
        if e == 0: pas.lump(nm, box(xa, xb, a, b), y, y + 2.9, c, 'ashlar', on=cn, at=(X1 + 2.3, z)); d = pas.part('crown/%d' % i, box(xa, xb, a, b), y, y + 2.9, c, 'ashlar', 'slab', .8, nm)
        pas.bond(o, d, (X1 + 2.3, y, z), (.65, 0, 0), (0, 0, .65), 'cast')
    if prevb: lo, hi = max(y, prevb[1]), min(y, prevb[1]) + 2.9; (hi - lo > .2) and pas.bond(prevb[0], d, (X1 + 2.3, (lo + hi) / 2, a), (2.2, 0, 0), (0, hi - lo, 0), 'cast', .8)
    prevb = (d, y); pas.fit(d, 'taper', (X1 + 2.3, y + 3.6, zc), (3.6, 1.6, 1.4), c, 'ashlar', -90, top=(.3, 1))
d = pas.by['crown/4']; pas.fit(d, 'box', (X1 + 2.3, 46.6, 0), (.5, 7, .5), 'E2DAC6', 'ashlar'); pas.fit(d, 'box', (X1 + 2.3, 48, 0), (.5, .5, 3.6), 'E2DAC6', 'ashlar')
for i, (z, n) in enumerate(((-12, 3), (-6, 4), (0, 5), (6, 4), (12, 3))): saints(pas, pas.by['roof/%d' % min(5, int((z + 18) / 6))], X1 + .9, 20.8, z, -1, n, 1, 'D5CBB6')
for e in (-1, 1): pas.fit(pas.by['wf/0/%d' % e], 'pane', (-37.24, .1, e * 1.5), (2.7, 7.4, 1), '6B5636', None, -90, sides=6)   # the middle door has two leaves, in the wall itself
for i, z in enumerate((-10.7, 10.7)):   # the side doors close the gap between two towers
    p = [(-39.5, z - 1.6), (-39.5, z + 1.6), (-39.9, z + 2.3), (-39.9, z - 2.3)]; nm = 'door%d' % i
    pas.lump(nm, p, 0, 11, PALE, 'ashlar'); d = pas.part('door/%d' % i, p, 0, 11, tone(PALE), 'ashlar', 'tower', .7, nm, foot=True, face=(-1, 0, 0))
    for t in pn[2 * i:2 * i + 2]:
        e = 1 if PT[t][1] > z else -1
        for y in (2.5, 8.5): q = nearest_panel(pas, t, PT[t][0], -36.6, PT[t][1], y, -39.7, z + e * 1.95); pas.bond(q, d, (-39.7, y, z + e * 1.95), (0, 4.5, 0), (.7, 0, e * .6), 'cast', .5)
    pas.fit(d, 'pane', (-39.94, .1, z), (3.2, 8.5, 1), '6B5636', None, -90, sides=6)
pas.fit(pas.by['bridge'], 'person', (-36.9, 61.4, 0), (.5, 1.7, .4), 'D9A83A', 'metal', -90)

# ------------------------------------------------------------ ground and streets

data = json.load(open(os.path.join(HERE, 'data', 'sagrada_familia.json'), encoding='utf-8'))['outlines']
def slab(group, plan, y0, y1, color, mat, **kw):
    x, z = middle(plan); w = max(a for a, _ in plan) - min(a for a, _ in plan); l = max(b for _, b in plan) - min(b for _, b in plan)
    scene(group, 'taper', (x, (y0 + y1) / 2, z), (w, y1 - y0, l), color, mat, plan=[v for a, b in plan for v in (a - x, b - z)], **kw)
def flat(group, plan, y, color, mat, **kw):
    """A thin sheet over any outline."""
    p = ccw(plan); x, z = middle(p); w = max(a for a, _ in p) - min(a for a, _ in p); l = max(b for _, b in p) - min(b for _, b in p)
    d = item('block', (x, 0, z), (w, y, l), color, mat, plan=[v for a, b in p for v in (a - x, b - z)]); d['cells'] = ears(p)
    SCENE.setdefault(group, dict(id=group, solid=kw.get('solid', False), flat=True, items=[]))['items'].append(d)
FAR = 1500
slab('road', box(-FAR, FAR, -FAR, FAR), -.6, 0, '5B5C5E', 'asphalt', solid=True, flat=True)
RX, RZ = [-343, -210, -77, 76, 209, 342], [-336, -203, -70, 63.5, 197, 330]   # middles of the streets
for i, (x0, x1) in enumerate(zip(RX, RX[1:])):
    for j, (z0, z1) in enumerate(zip(RZ, RZ[1:])):
        a, b, c, d = x0 + 5, x1 - 5, z0 + 5, z1 - 5; k = 17
        p = [(a + k, c), (b - k, c), (b, c + k), (b, d - k), (b - k, d), (a + k, d), (a, d - k), (a, c + k)]
        slab('paths', p, 0, .13, 'A9A49A', 'concrete', solid=True); slab('paths', shrink(p, .22), .13, .15, '98938A', 'paving')
def mark(x0, x1, z0, z1, c='D9D9D4', y=.012): scene('paint', 'box', ((x0 + x1) / 2, y, (z0 + z1) / 2), (x1 - x0, .01, z1 - z0), c, 'marking', flat=True)
for x in (-77, 76):
    for z in (-70, 63.5):
        for g in (-1, 1):
            u = -4.6
            while u < 4.6: mark(x + u, x + u + .5, z + g * 24 - 2, z + g * 24 + 2); mark(x + g * 24 - 2, x + g * 24 + 2, z + u, z + u + .5); u += 1
def dashes(along, at, lo, hi, on, off, w=.12, c='D9D9D4'):
    u = lo
    while u + on < hi:
        mark(at - w / 2, at + w / 2, u, u + on, c) if along == 'z' else mark(u, u + on, at - w / 2, at + w / 2, c); u += on + off
for x in (-77, 76):
    for l in (-1.7, 1.5): dashes('z', x + l, -40, 36, 2, 3.5); dashes('z', x + l, 92, 170, 2, 3.5); dashes('z', x + l, -176, -99, 2, 3.5)
for z in (-70, 63.5):
    for l in (-1.7, 1.5): dashes('x', z + l, -48, 47, 2, 3.5); dashes('x', z + l, 105, 180, 2, 3.5); dashes('x', z + l, -180, -106, 2, 3.5)

LEAF = ['8E9A4E', '7F9248', '97A057', '859A52', '738A44', '6A8246']
def tree(x, z, cards=70, big=1.):
    w = R.uniform(5, 7.4) * big; h = R.uniform(8.5, 12) * big
    scene('trees' if cards > 40 else 'far trees', 'tree', (x, .1, z), (w, h, w), R.choice(LEAF), sides=cards)
# The two squares: lawns, paths of earth, and the pond that the church looks into.
pond = next(o['plan'] for o in data if o['kind'] == 'water')
def clear(x, z, by=0): return not inside(pond, x, z) and all(math.dist((x, z), q) > by for q in pond)
for x0, x1, name in ((-203, -89, 'w'), (88, 203, 'e')):
    a, b, c, d = x0, x1, -57, 51; k = 13; p = [(a + k, c), (b - k, c), (b, c + k), (b, d - k), (b - k, d), (a + k, d), (a, d - k), (a, c + k)]
    slab('paths', p, .15, .17, 'B3A283', 'gravel', flat=True)
    for (u0, u1, v0, v1) in [(x0 + 6 + i * 26, x0 + 29 + i * 26, -50 + j * 33, -24 + j * 33) for i in range(4) for j in range(3)]:
        q = [(u0 + 5, v0), (u1 - 5, v0), (u1, v0 + 5), (u1, v1 - 5), (u1 - 5, v1), (u0 + 5, v1), (u0, v1 - 5), (u0, v0 + 5)]
        if name == 'w' or all(clear(*o, 3) for o in q + [middle(q)]): slab('paths', q, .17, .24, R.choice(['6C7F3E', '74853F', '63783A']), 'grass', flat=True)
    for _ in range(95 if name == 'w' else 90):
        x, z = R.uniform(x0 + 4, x1 - 4), R.uniform(-53, 47)
        if name == 'e' and (not clear(x, z, 5) or x < 148 and abs(z) < 30): continue
        if name == 'w' and x > -104 and abs(z) < 14: continue
        tree(x, z, 75, 1.1)
flat('pond', pond, .26, '9A8F7A', 'stone'); flat('pond', [(125 + (x - 125) * .965, z * .955) for x, z in pond], .3, '20312F', 'glass')
for _ in range(60):
    t = R.random() * len(pond); a, b = pond[int(t)], pond[(int(t) + 1) % len(pond)]; f = t % 1; x, z = a[0] + (b[0] - a[0]) * f, a[1] + (b[1] - a[1]) * f
    k = R.uniform(1, 2.2); scene('bushes', 'ball', (x * 1.0 + R.uniform(-.5, 1.5), .5, z), (k, k * .9, k), R.choice(['3F5A2C', '4F6B33', '31491F', '5C7539']), 'grass')
for x in (-84.5, -69.3, 68.5, 83.5):
    for i in range(14):
        z = -42 + i * 6.7
        if R.random() < .9 and z < 42: tree(x, z, 75, .85)
for z in (-77.3, -62.8, 56.2, 70.8):
    for i in range(14):
        x = -50 + i * 7.5
        if x < 52 and R.random() < .9: tree(x, z, 75, .85)
for x in RX:
    for z in range(-320, 321, 10):
        if min(abs(z - q) for q in RZ) < 24 or abs(x) < 90 and abs(z) < 60: continue
        for e in (-6.6, 6.6):
            if R.random() < .75: tree(x + e, z, 22)
for z in RZ:
    for x in range(-320, 321, 10):
        if min(abs(x - q) for q in RX) < 24 or abs(z) < 90 and abs(x) < 62: continue
        for e in (-6.6, 6.6):
            if R.random() < .75: tree(x, z + e, 22)

PAINTS = ['E8E9E8', 'DADCDC', 'F0F0EE', '1A1B1D', '26282B', '8E9295', 'A9ADAF', '5A5E62', '2B3A55', '7C1A18', '3F4A3C', '8A7A62', 'B8BCC0', '1F3A4F']
SORTS = {0: (1.78, 1.47, 4.05), 1: (1.82, 1.45, 4.6), 2: (1.86, 1.64, 4.4), 3: (1.98, 2.3, 5.3), 4: (1.82, 1.5, 4.65), 5: (2.55, 3.05, 12)}
def street(along, mid, ways):
    for lane, yaw in ways:
        u = -205 + R.uniform(0, 10)
        while u < 205:
            k = R.choices([0, 1, 2, 3, 4, 5], [26, 14, 26, 12, 22, 5])[0]; l = SORTS[k][2]
            x, z = (mid + lane, u) if along == 'z' else (u, mid + lane); cross_ = min(abs(u - q) for q in (RZ if along == 'z' else RX)) < 22
            if R.random() < (.25 if cross_ else .72): scene('traffic', 'car', (x + R.uniform(-.12, .12), .02, z), SORTS[k], 'B3121A' if k == 5 else R.choice(['F0F0EE', 'DADCDC', '3A5A78']) if k == 3 else R.choice(PAINTS), 'lacquer', yaw + R.uniform(-1.2, 1.2), sides=k)
            u += l + R.uniform(1.6, 10)
street('z', -77, ((-3.3, 0), (0, 0), (3.2, 0))); street('z', 76, ((-3.3, 180), (0, 180), (3.2, 180))); street('x', -70, ((-3.3, 90), (0, 90), (3.2, 90))); street('x', 63.5, ((-3.3, -90), (0, -90), (3.2, -90)))
COATS = ['2A2D33', '1E1F22', '5A4632', '7C2A26', '33506B', 'C9BBA0', '8A8F92', 'D8D4CC', '4A5A3C', 'B5863A', '394248', '9C4A3C', 'E3E3E0', '6A4A66', '4F87B5', 'D9B23A']
def crowd(n, x0, x1, z0, z1, y=.16):
    for _ in range(n):
        x, z = R.uniform(x0, x1), R.uniform(z0, z1); up = abs(z) < 19 and (45 < x < 49.5 or -56 < x < -50)   # on a terrace
        scene('people', 'person', (x, .46 if up else y, z), (.5, 1.7, .4), R.choice(COATS), 'cloth', R.uniform(0, 360))
crowd(110, 46, 68, -40, 45); crowd(90, -68, -52.5, -24, 40); crowd(60, 84, 97, -45, 45, .19); crowd(50, -100, -84, -45, 45, .19); crowd(40, -50, 50, -79, -76); crowd(30, -50, 50, 55, 57.5); crowd(30, -40, 40, -62.5, -59.5)
for x in (-83, 83):
    for z in (-36, -12, 12, 36): scene('posts', 'cylinder', (x, 4.2, z), (.16, 8.4, .16), '3A3E3E', 'metal', sides=8); scene('posts', 'box', (x - math.copysign(1.1, x), 8.3, z), (2.2, .12, .4), '4A4E4E', 'metal')
# Inside the railings: terraces, the cloister's low walls, the schools with their wavy roof.
slab('yard', box(-30, 32, -59.5, 50), .15, .5, 'B9AD97', 'paving', solid=True, flat=True); slab('yard', box(45, 49.5, -19, 19), .15, .45, 'B9AD97', 'stone', solid=True); slab('yard', box(-56, -50, -19, 19), .15, .45, 'C4B79E', 'stone', solid=True)
for z0, z1, x in ((-50, -20, 31), (20, 50, 31), (20, 24.5, -31.5), (-50, -20, -31.5)):
    n = max(1, round((z1 - z0) / 5)); l = (z1 - z0) / n
    for i in range(n):
        z = z0 + l * (i + .5); g = 1 if x > 0 else -1; scene('yard', 'box', (x, 4.3, z), (1, 7.6, l), tone(STONE), 'stone', solid=True); scene('yard', 'taper', (x, 9.9, z), (l, 3.6, .9), tone(STONE), 'stone', 90, top=(.05, 1)); scene('yard', 'pane', (x + g * .53, .8, z), (l * .6, 6.2, 1), STONE, None, 90 * g, sides=9)
for i in range(12):
    x = -20 + i * 5
    if x < 30: scene('yard', 'box', (x, 4.3, 50), (5, 7.6, 1), tone(STONE), 'stone', solid=True); scene('yard', 'taper', (x, 9.9, 50), (5, 3.6, .9), tone(STONE), 'stone', top=(.05, 1)); scene('yard', 'pane', (x, .8, 50.53), (3, 6.2, 1), STONE, sides=9)
def fence(x0, z0, x1, z1):
    l = math.dist((x0, z0), (x1, z1)); scene('yard', 'lace', ((x0 + x1) / 2, .15, (z0 + z1) / 2), (l, 1.5, 1), '8B908C', None, math.degrees(math.atan2(-(z1 - z0), x1 - x0)))
for a in ((51.5, -45, 51.5, 45), (-57.5, -24, -57.5, 30), (-48, -60.5, 48, -60.5), (-48, 53.5, 48, 53.5)): fence(*a)
def house(plan, h, color, roof):
    p = ccw([q for i, q in enumerate(plan) if math.dist(q, plan[i - 1]) > .3])
    if len(p) < 3: return
    x, z = middle(p); w = max(a for a, _ in p) - min(a for a, _ in p); l = max(b for _, b in p) - min(b for _, b in p)
    d = item('block', (x, 0, z), (w, h, l), color, 'backdrop', plan=[v for a, b in p for v in (a - x, b - z)]); d['cells'] = ears(p)
    g = SCENE.setdefault('beyond', dict(id='beyond', solid=True, flat=False, items=[])); g['items'].append(d)
    e = dict(d); e['at'] = scaled((x, h, z)); e['size'] = scaled((w, .25, l)); e['color'] = roof[0]; e['material'] = roof[1]; g['items'].append(e)
    near = math.hypot(x, z) < 190
    if near and h > 9:   # what stands on a roof, and balconies on the fronts that face the church
        q = shrink(box(x - w / 2, x + w / 2, z - l / 2, z + l / 2), 2)
        for _ in range(int(min(9, w * l / 70))):
            u, v = R.uniform(x - w / 2, x + w / 2), R.uniform(z - l / 2, z + l / 2)
            if inside(p, u, v) and inside(p, u + 2, v + 2) and inside(p, u - 2, v - 2): k = R.choice([(2.8, 2.7, 3.9, 'D6C8B0', 'plaster'), (1, .9, .6, 'C4C8C6', 'metal'), (1.4, 1.8, .8, 'C6B59A', 'render'), (2.2, .5, 1.6, '8D9A9C', 'metal')]); scene('roofs', 'box', (u, h + k[1] / 2, v), k[:3][0:1] + k[1:2] + k[2:3], k[3], k[4], R.choice((0, 90)))
        for a, b in zip(p, p[1:] + p[:1]):
            L = math.dist(a, b); nx, nz = (b[1] - a[1]) / (L or 1), (a[0] - b[0]) / (L or 1); m = ((a[0] + b[0]) / 2, (a[1] + b[1]) / 2)
            if L < 5 or nx * -m[0] + nz * -m[1] < 0 or any(inside(o, m[0] + nx * 1.5, m[1] + nz * 1.5) for o in PLANS): continue
            n = round(L / 2.9); fl = int((h - 4.4) / 3.4); tx, tz = (b[0] - a[0]) / L, (b[1] - a[1]) / L; gap = L / n; yaw = math.degrees(math.atan2(nx, nz))
            if n < 1 or fl < 1: continue
            iron = R.random() < .6; s0 = (a[0] + tx * gap / 2 + nx * .3, a[1] + tz * gap / 2 + nz * .3); rep = dict(n=[n, fl], du=(tx * gap, 0, tz * gap), dv=(0, 3.4, 0))
            scene('roofs', 'box', (s0[0], 4.45, s0[1]), (gap * .72, .13, .7), 'C9C0AE', 'stone', yaw, **rep); scene('roofs', 'lace', (s0[0] + nx * .32, 4.5, s0[1] + nz * .32), (gap * .72, 1, 1), '1C1D1F' if iron else 'B9B2A4', None, yaw, **rep)
            scene('roofs', 'box', (m[0] + nx * .1, h + .1, m[1] + nz * .1), (L, .5, .6), tone('CFC4AE'), 'stone', yaw)
CREAMS = ['D9CDB6', 'CFC0A4', 'E2DCCF', 'C4B69C', 'D5CABA', 'BFB3A0', 'D0B49C', 'C9C4B6', 'E4E0D6', 'C69F86', 'C7CBC8', 'A8694A', '9C5B42']
ROOFS = [('98705C', 'rasilla'), ('8F6B58', 'rasilla'), ('B7AF9F', 'gravel'), ('9A9488', 'gravel')]
parts = [o for o in data if o['kind'] == 'part']; PLANS = [o['plan'] for o in data if o['kind'] == 'building']; done = 0
for o in data:
    if o['kind'] not in ('building', 'part') or o.get('height'): continue
    p = o['plan']; x, z = middle(p); own = abs(x) < 68 and abs(z) < 62
    if math.hypot(x, z) > 360 or abs(area(p)) < 20 or abs(x) < 42 and abs(z) < 52: continue
    if o['kind'] == 'building' and any(q['levels'] and inside(p, *middle(q['plan'])) for q in parts if not q.get('height')) and not own: continue
    n = min(o['levels'] or (1 if own else R.choice([5, 6, 6, 7, 7])), 12)
    if own:
        house(p, 5.5 if len(p) > 20 else 4.5, 'B98A62' if len(p) > 20 else 'D8D2C4', ROOFS[0] if len(p) > 20 else ROOFS[2])
        continue
    house(p, 4.6 + 3.4 * (n - 1) if n > 1 else 5, tone(R.choice(CREAMS), 6), R.choice(ROOFS)); done += 1
SCENE['far trees']['items'] = [d for d in SCENE['far trees']['items'] if not any(inside(p, d['at'][0] / K, d['at'][2] / K) for p in PLANS)]

# The rest of the plain, as far as the lens reaches: invented blocks on the same grid, never seen sharp.
SCENE['plain'] = dict(id='plain', solid=False, flat=True, items=[])
M = 133.4
for i in range(-9, 9):
    for j in range(-9, 9):
        x, z = 76 + M * (i + .5), 63.5 + M * (j + .5)
        if max(abs(x), abs(z)) < 395 and math.hypot(x, z) < 430: continue
        for (u, v, w, l) in [(-38, 0, 24, 62), (38, 0, 24, 62), (0, -44, 62, 22), (0, 44, 62, 22)] + [(g * 40, e * 42, 21, 20) for g in (-1, 1) for e in (-1, 1)]:
            for k in range(2 if max(w, l) > 30 else 1):
                n = R.choice([5, 6, 6, 7, 7, 8]); h = 4.6 + 3.4 * (n - 1); half = max(w, l) / 2; o = (k - .5) * half if max(w, l) > 30 else 0
                p = (x + u + (o if w > l else 0), z + v + (o if l > w else 0)); sz = (half if w > l and half > 15 else w, half if l > w and half > 15 else l); roof = R.choice(ROOFS)
                scene('plain', 'box', (p[0], h / 2, p[1]), (sz[0] - .1, h, sz[1] - .1), tone(R.choice(CREAMS), 6), 'backdrop'); scene('plain', 'box', (p[0], h + .1, p[1]), (sz[0], .3, sz[1]), *roof)
        scene('plain', 'box', (x, .1, z), (112, .25, 112), 'A39D92', 'paving')

# ------------------------------------------------------------ check and write

ok = True
for s in WORKS:
    reach = {}
    for d in s.P:
        sh, tp = d.get('shift', (0, 0)), d.get('top', (1, 1)); reach[d['id']] = [d['size'][0] / 2 + abs(sh[0]), d['size'][1] / 2, d['size'][2] / 2 + abs(sh[1])]
    for b in s.B:
        for o in (b['a'], b['b']):
            far = [abs(b['at'][i] - s.by[o]['at'][i]) - reach[o][i] for i in range(3)]
            if max(far) > .2: ok = False; print('away', s.sid, b['a'], b['b'], [round(v / K, 2) for v in far])
    joined = set(d['id'] for d in s.P if d.get('anchored')); grew = True
    while grew:
        grew = False
        for b in s.B:
            if (b['a'] in joined) != (b['b'] in joined): joined |= {b['a'], b['b']}; grew = True
    loose = [d['id'] for d in s.P if d['id'] not in joined]
    if loose: ok = False; print('loose', s.sid, loose[:9])
def tidy(d, keep=()):
    d = {k: v for k, v in d.items() if k[0] != '_'}
    if not d.get('fittings'): d.pop('fittings', None)
    return d
den = os.path.join(HERE, '..', 'Assets', 'Game', 'Resources', 'Frames', 'Sagrada'); os.makedirs(den, exist_ok=True); STRUCT, packed = [], 0
for s in WORKS:
    raw = gzip.compress(json.dumps(dict(parts=[tidy(d) for d in s.P], bonds=s.B), separators=(',', ':')).encode(), 9, mtime=0); packed += len(raw)
    with open(os.path.join(den, s.sid + '.bytes'), 'wb') as h: h.write(raw)
    STRUCT.append(dict(id=s.sid, name=s.name, crafted=True, at=scaled((s.x, 0, s.z)), parts=[tidy(d) for d in s.L], bonds=s.lb, frame='Sagrada/' + s.sid))
    print('%-14s pieces %4d joints %5d lumps %3d fittings %5d weight %6.0f MN' % (s.sid, len(s.P), len(s.B), len(s.L), sum(len(d['fittings']) for d in s.L), sum(d['weight'] for d in s.P) / 1000))
board = dict(id='Sagrada', format=2, revision=1, units='m', axes='x-right y-up z-back left-handed', metre=K, detail=4, source='guessed', credit='Outlines, places of the towers and storeys (c) OpenStreetMap contributors, ODbL 1.0, https://www.openstreetmap.org/copyright', generator='Models/sagrada.py',
             camera=dict(focus=scaled((0, 70, 0)), yaw=-116, pitch=18, distance=num(625 * K), fov=20, sun=[43, -62]), structures=STRUCT, scenery=list(SCENE.values()))
out = os.path.join(HERE, '..', 'Assets', 'Game', 'Resources', 'Maps', 'Sagrada.json')
json.dump(board, open(out, 'w', encoding='utf-8'), separators=(',', ':'))
print('beyond', done, 'MB', round(os.path.getsize(out) / 1e6, 2), 'frames MB', round(packed / 1e6, 2), 'ok' if ok else 'FAULTS')
