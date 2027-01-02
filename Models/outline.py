"""Plans and pieces shared by the photographic boards. Lengths go in as real metres, and out as game units."""
import math

K = .4   # game units to one real metre
def num(v): return round(float(v), 3) + 0.0
def scaled(v): return [num(x * K) for x in v]

def item(shape, at, size, color, mat=None, yaw=0, turn=None, **kw):
    d = dict(shape=shape, at=scaled(at), size=scaled(size), color=color)
    if mat: d['material'] = mat
    t = turn or (0, yaw, 0)
    if any(abs(x) > 1e-6 for x in t): d['turn'] = [num(x) for x in t]
    for k, v in kw.items():
        if v is None: continue
        d[k] = v if k in ('sides', 'n', 'cells') else [num(x) for x in v] if k == 'top' else scaled(v)
    return d


def area(p): return sum(a[0] * b[1] - b[0] * a[1] for a, b in zip(p, p[1:] + p[:1])) / 2
def ccw(p): return p if area(p) > 0 else p[::-1]
def middle(p): return (min(x for x, _ in p) + max(x for x, _ in p)) / 2, (min(z for _, z in p) + max(z for _, z in p)) / 2
def inside(p, x, z):
    hit = False
    for (ax, az), (bx, bz) in zip(p, p[1:] + p[:1]):
        if (az > z) != (bz > z) and x < ax + (z - az) / (bz - az) * (bx - ax): hit = not hit
    return hit
def clip(p, nx, nz, d):
    """The side of a convex outline where nx*x + nz*z <= d."""
    out = []
    for a, b in zip(p, p[1:] + p[:1]):
        da, db = nx * a[0] + nz * a[1] - d, nx * b[0] + nz * b[1] - d
        if da <= 0: out.append(a)
        if (da < 0) != (db < 0) and abs(da - db) > 1e-9:
            t = da / (da - db); out.append((a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t))
    return [q for i, q in enumerate(out) if math.dist(q, out[i - 1]) > .02]
def shrink(p, by):
    """A convex outline moved in by a distance."""
    q = ccw(p)
    for a, b in list(zip(q, q[1:] + q[:1])):
        l = math.dist(a, b); nx, nz = (b[1] - a[1]) / l, (a[0] - b[0]) / l
        q = clip(q, nx, nz, nx * a[0] + nz * a[1] - by)
    return q
def box(x0, x1, z0, z1): return [(x0, z0), (x1, z0), (x1, z1), (x0, z1)]

def ears(p):
    """Triangles of a simple outline."""
    idx, out = list(range(len(p))), []
    def cross(a, b, c): return (b[0] - a[0]) * (c[1] - a[1]) - (b[1] - a[1]) * (c[0] - a[0])
    guard = 0
    while len(idx) > 3 and guard < 4000:
        for i in range(len(idx)):
            guard += 1; a, b, c = idx[i - 1], idx[i], idx[(i + 1) % len(idx)]
            if cross(p[a], p[b], p[c]) <= 1e-9: continue
            if any(cross(p[a], p[b], p[q]) >= 0 and cross(p[b], p[c], p[q]) >= 0 and cross(p[c], p[a], p[q]) >= 0 for q in idx if q not in (a, b, c)): continue
            out += [a, b, c]; idx.pop(i); break
        else: idx.pop(0)
    return out + idx
