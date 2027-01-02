# Part of barcelona.py: where everything stands, and the landmarks. Not run on its own.

# ================================================================ ground and water
TABLE, SEA = -3.0, -1.0
scene('table', 'box', (0, TABLE - .5, 0), (900, 1, 900), 'EDE6D6', solid=True)
scene('sea', 'box', (-21, (SEA + TABLE) / 2, -49), (166, SEA - TABLE, 46), '3E93C6', 'water', solid=True)
scene('sea', 'box', (-85, (SEA + TABLE) / 2, 0), (38, SEA - TABLE, 52), '3E93C6', 'water', solid=True)
ROAD = 'BDB9AF'
def land(x0, x1, z0, z1, color=ROAD, mat='plaster', top=0):
    scene('land', 'box', ((x0 + x1) / 2, (top + TABLE) / 2, (z0 + z1) / 2), (x1 - x0, top - TABLE, z1 - z0), color, mat, solid=True)
land(-66, 90, -27, 71); land(90, 112, 12, 70); land(-66, -40, -42, -27); land(-40, -14, -33, -27)
# white lines down the long avenues
for z in (25.5, 40.5, 55.5): scene('marks', 'box', (-1, .02, z), (.9, .02, .12), 'F6F1E6', n=[33, 1], du=(2.2, 0, 0))
for x in (13.5, 28.5, 43.5, 58.5): scene('marks', 'box', (x, .02, 13), (.12, .02, .9), 'F6F1E6', n=[26, 1], du=(0, 0, 2.2))

# ================================================================ Eixample
k = 0
for x in (6, 21, 36, 51, 66):
    for z in (18, 33, 48, 63):
        if (x, z) == (51, 33): continue
        k += 1
        block(f'eixample-{k}', x, z, floors=R.choice([4, 4, 5]), yard=R.choice(['trees', 'trees', 'trees', 'hall']))

# ================================================================ Sagrada Familia
STONE = 'DDBB88'
scene('pavement', 'box', (51, .05, 33), (14, .1, 14), 'E4DAC6', 'paving', solid=True)
b = Build('sagrada', 'Sagrada Família', 51, 33, 0, .1)
def pane(p, x, z, out, y, w, h, color='6C8FA6'):
    """A tall pointed window with its gable."""
    a = math.radians(out); nx, nz = math.cos(a), math.sin(a); yaw = math.degrees(math.atan2(-nx, -nz))
    p.add('box', (x + nx * .03, y + h / 2, z + nz * .03), (w, h, .08), color, 'glass', yaw)
    p.add('taper', (x + nx * .03, y + h + w * .5, z + nz * .03), (w, w, .08), color, 'glass', yaw, top=(0, 1))
    p.add('taper', (x + nx * .01, y + h + w * .75, z + nz * .01), (w * 1.7, w * 1.5, .1), 'E2C593', 'stone', yaw, top=(0, 1))
    for s in (-1, 1): p.add('box', (x + nx * .05 + math.cos(math.radians(yaw)) * s * w * .62, y + h / 2, z + nz * .05 - math.sin(math.radians(yaw)) * s * w * .62), (w * .18, h, .14), 'E2C593', None, yaw)
b.part('nave/low', (0, 0, .5), (6.4, 4, 11.6), STONE, 'stone')
for s in (-1, 1):
    for i in range(6): pane(b.map['nave/low'], s * 3.2, -4.6 + i * 1.85, 0 if s > 0 else 180, .7, .8, 2)
p = b.part('nave/high', (0, 4, .5), (4.4, 3.4, 11.2), 'E5C798', 'stone', on='nave/low')
for s in (-1, 1):
    for i in range(6): pane(p, s * 2.2, -4.6 + i * 1.85, 0 if s > 0 else 180, .5, .7, 1.6)
b.part('nave/roof', (0, 7.4, .5), (4.8, 2, 11.5), 'C9A273', 'tile', on='nave/high', role='roof', top=(.05, 1))
for s in (-1, 1):
    b.part(f'aisle/{s}', (s * 2.75, 4, .5), (.9, 1.1, 11.2), 'C9A273', 'tile', on='nave/low', role='roof', top=(.1, 1))
    for i in range(7):   # flying buttresses with pinnacles
        p = b.part(f'buttress/{s}/{i}', (s * 3.55, 0, -5 + i * 1.85), (.7, 5.2, .42), 'E8CC9E', 'stone', top=(.55, .8))
        p.add('taper', (-s * .1, 5.9, 0), (.5, 1.5, .5), 'E0C08C', 'stone', sides=6, top=(.05, .05)); p.add('ball', (-s * .1, 6.7, 0), (.26, .3, .26), R.choice(['C94F36', 'DDA63A', '7E9A45']))
p = b.part('transept', (0, 0, 1.6), (12, 6.4, 3.4), 'E0BF8D', 'stone')
for s in (-1, 1):
    for dx in (4.2,): pane(p, s * dx, -1.7, -90, 1.2, .9, 2.8); pane(p, s * dx, 1.7, 90, 1.2, .9, 2.8)
b.part('transept/roof', (0, 6.4, 1.6), (12.2, 1.8, 3.6), 'C9A273', 'tile', on='transept', role='roof', top=(1, .05))
def porch(pid, x, z, out, w=5.6):
    """The carved front between the towers: three deep pointed doors under steep gables."""
    a = math.radians(out); nx, nz = math.cos(a), math.sin(a); yaw = math.degrees(math.atan2(-nx, -nz)); ax, az = math.cos(math.radians(yaw)), -math.sin(math.radians(yaw))
    p = b.part(pid, (x, 0, z), (w, 4.4, 1.5), 'E6C896', 'stone', turn=yaw)
    for dx, s in ((-1.85, .8), (0, 1.15), (1.85, .8)):
        for j, c in enumerate(('E3C896', 'B98D58', '5A4230')):
            q = s * (1 - j * .24); f = -.76 - j * .03
            p.add('box', (dx, 1.1 * q, f), (1.5 * q, 2.2 * q, .1), c, 'stone' if j < 2 else None)
            p.add('taper', (dx, 2.2 * q + .75 * q, f), (1.5 * q, 1.5 * q, .1), c, 'stone' if j < 2 else None, top=(0, 1))
        p.add('taper', (dx, 4.4 + .9 * s, -.35), (1.7 * s, 1.9 * s, .5), 'DDBB86', 'stone', top=(.02, .6)); p.add('ball', (dx, 4.4 + 1.95 * s, -.35), (.25, .3, .25), 'DDA63A')
        for g in range(5): p.add('ball', (dx + R.uniform(-.5, .5), R.uniform(3.2, 4.2), -.78), (.22, .3, .16), 'E9D2A4')
porch('front/south', 0, -6.3, -90); porch('front/west', -6.4, 1.6, 180); porch('front/east', 6.4, 1.6, 0)
n = 0
for (px, pz), hs in {(0, -5.6): None, (-5.7, 1.6): None, (5.7, 1.6): None}.items():
    for q, h in ((-2.45, 17), (-.85, 20), (.85, 20), (2.45, 17)):
        x, z = (q, pz) if px == 0 else (px, pz + q)
        n += 1; spire(b, f'tower/{n}', x, z, .8, h + R.uniform(-.4, .4), 'EBCF9F', tip=R.choice(['DDA63A', 'C94F36', 'E6E0CC']))
for i, (x, z) in enumerate(((-1.5, .2), (1.5, .2), (-1.5, 3), (1.5, 3))):
    spire(b, f'gospel/{i}', x, z, .75, 15, 'F0D8AE', on='nave/high', y=7.4, segs=4, tip='F2E8D0')
spire(b, 'mary', 0, 5.4, 1.1, 13, 'F0D8AE', on='nave/high', y=7.4, segs=4, tip='9CC3D8')
spire(b, 'jesus', 0, 1.6, 1.25, 20, 'EED6AC', on='nave/high', y=7.4, segs=5, tip='F2E8D0', cross=True)
p = b.part('apse', (0, 0, 6.9), (5.6, 5.4, 3.4), 'DDBB88', 'stone', sides=8, beside=['nave/low']);
for i in range(8):
    a = 360 * (i + 1) / 8; pane(p, math.cos(math.radians(a)) * 2.55, math.sin(math.radians(a)) * 1.56, a, .8, .6, 2.2)
b.part('apse/roof', (0, 5.4, 6.9), (5.8, 2.6, 3.6), 'C9A273', 'tile', on='apse', role='roof', sides=8, top=(.1, .1))
for i in range(24):
    a = i * math.pi / 12; q = 6.6 / max(abs(math.cos(a)), abs(math.sin(a)))
    if i % 6: tree(51 + q * math.cos(a), 33 + q * math.sin(a), .6)
for _ in range(30): person(51 + R.uniform(-4, 4), 33 - R.uniform(8, 9.6) + 2.4, .1)

# ================================================================ Casa Batllo and its row
scene('pavement', 'box', (-7.5, .05, 51), (9.5, .1, 23), 'E4DAC6', 'paving', solid=True)
b = Build('batllo', 'Casa Batlló', -7.5, 47, 0, .1)
BL = 'B9CBC4'; W, D = 7.2, 6.6
p = b.part('ground', (0, 0, 0), (W, 1.7, D), 'E8DCC0', 'stone')
fronts = ((0, -D / 2, -90, W), (-W / 2, 0, 180, D))
def along(px, pz, out):
    a = math.radians(out); yaw = math.degrees(math.atan2(-math.cos(a), -math.sin(a))); t = math.radians(yaw)
    return lambda s, off: (px + math.cos(t) * s + math.cos(a) * off, pz - math.sin(t) * s + math.sin(a) * off), yaw
for px, pz, out, wd in fronts:
    at, yaw = along(px, pz, out)
    for i in range(4):     # bone-like arches
        x, z = at((i - 1.5) * wd / 4.2, .03); p.add('ball', (x, .72, z), (1.25, 1.7, .25), '3E4A50', 'glass', yaw)
    for i in range(5):
        x, z = at((i - 2) * wd / 4.2, .14); p.add('taper', (x, .8, z), (.3, 1.6, .3), 'F1E7CF', sides=7, top=(.6, .6)); p.add('ball', (x, 1.55, z), (.6, .4, .4), 'F1E7CF')
prev = 'ground'; y = 1.7
for i, h in enumerate((1.5, 1.35, 1.35, 1.35)):
    p = b.part(f'floor{i}', (0, y, 0), (W - .1, h, D - .1), ['C6D2C0', BL, 'AFC4C4', 'A6BEC6'][i], on=prev)
    for px, pz, out, wd in fronts + ((0, D / 2, 90, W), (W / 2, 0, 0, D)):
        at, yaw = along(px, pz, out); m = 4
        for j in range(m):
            x, z = at((j - (m - 1) / 2) * wd / m * .94, 0); p.add('box', (x, h * .55, z), (.8, h * .62, .08), '40545E', 'glass', yaw)
            if (px, pz, out, wd) not in fronts: continue
            if i == 0: x, z = at((j - 1.5) * wd / m * .94, .1); p.add('ball', (x, h * .5, z), (1.2, 1.3, .3), '52666C', 'glass', yaw); p.add('ball', (x, h * .02, z), (1.5, .35, .6), 'F1E7CF', None, yaw)
            else:          # mask balconies
                x, z = at((j - 1.5) * wd / m * .94, .17); p.add('ball', (x, h * .3, z), (1.0, .55, .62), 'F4ECD8', None, yaw)
                for e in (-.2, .2): xx, zz = at((j - 1.5) * wd / m * .94 + e, .46); p.add('ball', (xx, h * .32, zz), (.22, .2, .1), '4A4038', None, yaw)
        for _ in range(34):   # broken-tile mosaic
            x, z = at(R.uniform(-.47, .47) * wd, -.02); p.add('ball', (x, R.uniform(.05, h - .05), z), (.2, .2, .1), R.choice(['5E93B0', '7FB08A', 'D9A24A', 'C77B55', '8C7FB0', 'E9E2C8']), None, yaw)
    y += h; prev = f'floor{i}'
TILE = ['3F87A8', '4C9AA6', '5AA88F', 'D08A3C', 'C9693A', '3A76A0']
for i, x in enumerate((-2.55, -.85, .85, 2.55)):   # the dragon's back
    c = TILE[i]; rise = (1.5, 2.1, 2.0, 1.4)[i]
    p = b.part(f'dragon/{i}', (x, y, 0), (1.72, rise, D + .2), c, 'tile', on=prev, role='roof', top=(.94, .22))
    for j in range(5): p.add('ball', (0, rise * .98, (j - 2) * .3), (1.5, .5, .5), R.choice(['E0A040', '6FB59C', 'D2703E', '4A90B5']))
    for j in range(26):
        s = R.choice((-1, 1)); t = R.uniform(.05, .9); z = s * (D / 2 + .1) * (1 - .78 * t); p.add('ball', (R.uniform(-.7, .7), rise * t, z), (.3, .2, .3), R.choice(TILE))
p = b.part('turret', (-W / 2 + .7, y, -D / 2 + .7), (1.5, 2.6, 1.5), 'EFE4C8', on=prev, role='trim', sides=10, top=(.8, .8))
p.add('ball', (0, 2.9, 0), (1.5, 1.5, 1.5), 'E9DDBE'); p.add('taper', (0, 4.0, 0), (.6, 1.1, .6), 'E9DDBE', sides=8, top=(.3, .3))
p.add('box', (0, 4.9, 0), (.22, .9, .22), 'FBF6E6'); p.add('box', (0, 4.95, 0), (.85, .22, .22), 'FBF6E6'); p.add('box', (0, 4.95, 0), (.22, .22, .85), 'FBF6E6')
for s, x in enumerate((1.2, 2.2)): b.map['dragon/3'].add('taper', (x - 2.2, 1.9, 1.3), (.45, 1.3, .45), ['5AA88F', 'D08A3C'][s], sides=6, top=(.7, .7))
house('amatller', -7.7, 54.6, 6.6, 6.4, 5, wall='E3B98C', roof='hip', name='Casa Amatller', balcony=1)
house('passeig-1', -7.6, 60.2, 6.4, 3.8, 6, wall='EFDDB8', balcony=1)
house('passeig-2', -14.6, 49, 3.8, 6, 4, wall='E8CDA0', roof='hip')
house('passeig-3', -15, 57, 4.4, 7, 3, turn=90)
for z in range(38, 64, 3): tree(-1.9, z, .75)

# ================================================================ Placa de Catalunya
CX, CZ = -18, 25
scene('pavement', 'taper', (CX, .05, CZ), (19, .1, 19), 'E6DCCA', 'paving', sides=32, solid=True)
for rr, c in ((15, 'D8B79A'), (13.6, 'EFE7D8'), (8.4, 'CF9F84'), (7.2, 'EFE7D8')): scene('paint', 'cylinder', (CX, .1 + (16 - rr) * .004, CZ), (rr, .02, rr), c, 'paving', sides=32)
for i in range(16):
    a = i * math.pi / 8; scene('paint', 'taper', (CX + math.cos(a) * 5.2, .16, CZ + math.sin(a) * 5.2), (3, .02, .7), 'D8B79A' if i % 2 else 'C88E70', 'paving', -math.degrees(a), top=(1, 1))
for i in range(4):
    a = i * math.pi / 2 + math.pi / 4; x, z = CX + math.cos(a) * 8, CZ + math.sin(a) * 8
    scene('lawns', 'cylinder', (x, .16, z), (3.4, .12, 3.4), '86A552', 'grass', sides=14)
    for j in range(5): tree(x + R.uniform(-1.2, 1.2), z + R.uniform(-1.2, 1.2), .75)
b = Build('fountain', 'Fountain of Plaça de Catalunya', CX, CZ, 0, .1)
p = b.part('basin', (0, 0, 0), (4.6, .5, 4.6), 'D9CBB0', 'stone', sides=20); p.add('cylinder', (0, .5, 0), (4.1, .04, 4.1), '5FB7C4', 'water', sides=20)
p = b.part('bowl', (0, .5, 0), (.7, 1.0, .7), 'D9CBB0', 'stone', on='basin', sides=10, top=(.7, .7)); p.add('taper', (0, 1.0, 0), (1.0, .3, 1.0), 'D9CBB0', 'stone', sides=14, top=(2, 2)); p.add('cylinder', (0, 1.17, 0), (1.8, .03, 1.8), '5FB7C4', 'water', sides=14)
p.add('taper', (0, 1.7, 0), (.35, 1.1, .35), 'DFF1F4', 'glass', sides=7, top=(.2, .2))
for i in range(10): a = i * math.pi / 5; b.map['basin'].add('taper', (math.cos(a) * 1.5, .95, math.sin(a) * 1.5), (.13, .9, .13), 'DFF1F4', 'glass', sides=5, top=(.2, .2))
for _ in range(70):
    a, q = R.uniform(0, 6.28), R.uniform(2.8, 9); person(CX + math.cos(a) * q, CZ + math.sin(a) * q, .15)
# around the square
b, h, prev = house('bank', -33, 29, 7, 6.4, 5, wall='E6CDA2', roof='flat', name='Domed bank', balcony=1)
p = b.part('drum', (-1, h + .2, -1), (4.2, 1.1, 4.2), 'EBD9B6', 'stone', on='roof', sides=12); p.add('taper', (0, 1.05, 0), (4.5, .14, 4.5), 'F4E8CE', sides=12)
for i in range(12): a = 2 * math.pi * (i + 1) / 12; p.add('box', (math.cos(a) * 2.03, .5, math.sin(a) * 2.03), (.08, .6, .45), GLASS, 'glass', -math.degrees(a))
p = b.part('dome/low', (-1, h + 1.3, -1), (4.1, 1.1, 4.1), '5FA08A', 'metal', on='drum', role='roof', sides=12, top=(.8, .8)); q = b.part('dome/high', (-1, h + 2.4, -1), (3.3, .9, 3.3), '5FA08A', 'metal', on='dome/low', role='roof', sides=12, top=(.3, .3)); q.add('taper', (0, 1.3, 0), (.5, .9, .5), 'E9D9B4', sides=8, top=(.5, .5)); q.add('ball', (0, 1.85, 0), (.3, .4, .3), 'DDA63A')
house('telefonica', -32.6, 21.6, 6.4, 5.4, 7, wall='E9D6B2', roof='flat', name='Telephone house')
house('corte', -20, 40.5, 15, 6.4, 4, wall='EAD9B8', roof='flat', name='Department store', shutter=None)
house('catalunya-1', -31, 39, 5.4, 7.5, 5, wall='E3C08C', roof='hip', balcony=1)
house('catalunya-2', -28.4, 47.5, 9, 5.6, 4, wall='F0DDB6'); house('catalunya-3', -38.6, 38, 6, 5.4, 4, wall='DDB57E')
house('catalunya-4', -23, 55, 6, 8, 3, turn=90, wall='E9CF9E'); house('catalunya-5', -42, 25, 5.6, 8, 4, wall='E4C18D', roof='hip')
for z in range(34, 56, 3): tree(-10.9 - (z > 46) * 1, z, .8) if z < 45 else None
for x in range(-45, -24, 3): tree(x, 34.3, .75)

# ================================================================ La Rambla: from the square down to the sea
RX0, RZ0, RX1, RZ1 = -9, 13, -52, -30
RL = math.hypot(RX1 - RX0, RZ1 - RZ0); ux, uz = (RX1 - RX0) / RL, (RZ1 - RZ0) / RL; RT = -math.degrees(math.atan2(uz, ux))
def ram(t, s): return RX0 + ux * t - uz * s, RZ0 + uz * t + ux * s
mx, mz = ram(RL / 2, 0)
scene('pavement', 'box', (mx, .05, mz), (RL, .1, 5.4), 'E9DDCB', 'paving', RT, solid=True)
scene('paint', 'box', (*ram(RL / 2, 0)[:1], .11, ram(RL / 2, 0)[1]), (RL - 1, .02, 1.7), 'DDBFA4', 'paving', RT)
i = 0; t = 1.5
while t < RL - 1:
    for s in (-2.3, 2.3, -5.3, 5.3): tree(*ram(t, s), .95 if abs(s) < 3 else .7)
    if i % 2: 
        x, z = ram(t + .9, R.choice((-1.3, 1.3))); scene('stalls', 'box', (x, .55, z), (1.1, .9, .8), R.choice(['3F7A5C', '8C3B32', 'D0A040']), 'wood', RT); scene('stalls', 'taper', (x, 1.15, z), (1.5, .35, 1.2), R.choice(['F2E8D2', 'C9543E', 'E2B04A']), None, RT, top=(.6, .3))
    i += 1; t += 1.9
for _ in range(190): person(*ram(R.uniform(0, RL), R.gauss(0, .9)), .12)
for _ in range(14):      # cars and taxis on both sides
    s = R.choice((-4.1, 4.1)); x, z = ram(R.uniform(2, RL - 2), s); c = R.choice(['E4B531', '2F3338', 'F0EEE8', 'A83A32', '3D638C'])
    scene('cars', 'box', (x, .24, z), (1.05, .26, .5), c, 'metal', RT); scene('cars', 'taper', (x, .46, z), (.62, .2, .46), '33424C', 'glass', RT, top=(.75, .85))
for _ in range(60):
    if R.random() < .5: x, z, t0 = R.uniform(0, 72), R.choice((25.5, 40.5, 55.5)) + R.choice((-.45, .45)), 0
    else: x, z, t0 = R.choice((13.5, 28.5, 43.5, 58.5)) + R.choice((-.45, .45)), R.uniform(12, 69), 90
    c = R.choice(['E4B531', '2F3338', 'F0EEE8', 'A83A32', '3D638C', '8C9298'])
    scene('cars', 'box', (x, .24, z), (1.05, .26, .5), c, 'metal', t0); scene('cars', 'taper', (x, .46, z), (.62, .2, .46), '33424C', 'glass', t0, top=(.75, .85))

# ================================================================ finding room between what already stands
def outlines():
    for s in STRUCT:
        a = math.radians(-s.get('turn', [0, 0, 0])[1]); c, n = math.cos(a), math.sin(a)
        for p in s['parts']:
            if not p.get('anchored'): continue
            px, pz = p['at'][0], p['at'][2]; t = a - math.radians(p.get('turn', [0, 0, 0])[1])
            yield s['at'][0] + px * c - pz * n, s['at'][2] + px * n + pz * c, p['size'][0] / 2, p['size'][2] / 2, t
def room(x, z, q):
    """Whether a square of half width q about the point is clear of every wall."""
    for a, c, hx, hz, t in outlines():
        u, v = x - a, z - c; m, n = math.cos(t), math.sin(t)
        if abs(u * m + v * n) < hx + q and abs(-u * n + v * m) < hz + q: return False
    return True
def rambla(x, z): return abs((x - RX0) * -uz + (z - RZ0) * ux)

# ================================================================ Eixample, left of the square
for i, (x, z, w, l) in enumerate(((-56, 22.4, 12, 9), (-57.5, 35, 12, 12), (-57.5, 49.5, 12, 12), (-57.5, 63.8, 12, 12), (-43, 50, 12, 12), (-43, 64, 12, 12), (-28.3, 64.3, 12, 11.4))):
    block(f'esquerra-{i + 1}', x, z, w, l, floors=R.choice([3, 4, 4]))
block('dreta-1', -11.3, 67, 11, 7, 2.6, 1.3, 4, yard='none')

# ================================================================ Gothic quarter
GOTH = ['DDB988', 'E4C598', 'D3AC7A', 'E9CFA6', 'D9B382']
b = Build('cathedral', 'Barcelona Cathedral', -45, 5, 45, 0)
p = b.part('nave/low', (0, 0, 1), (7, 3.6, 11), 'C79D69', 'stone')
for s in (-1, 1):
    for i in range(5): pane(p, s * 3.5, -4 + i * 2, 0 if s > 0 else 180, .7, .7, 1.6, '56707E')
p = b.part('nave/high', (0, 3.6, 1), (4.2, 2.8, 10.6), 'D0A773', 'stone', on='nave/low')
for s in (-1, 1):
    for i in range(5): pane(p, s * 2.1, -4 + i * 2, 0 if s > 0 else 180, .4, .6, 1.1, '56707E')
b.part('nave/roof', (0, 6.4, 1), (4.5, 1.5, 10.9), 'B8623C', 'tile', on='nave/high', role='roof', top=(.05, 1))
for s in (-1, 1):
    for i in range(6):
        p = b.part(f'buttress/{s}/{i}', (s * 3.75, 0, -4.2 + i * 2.05), (.7, 4.3, .45), 'D6B07A', 'stone', top=(.6, .8)); p.add('taper', (0, 4.9, 0), (.42, 1.3, .42), 'DDBB86', 'stone', sides=6, top=(.05, .05))
p = b.part('front', (0, 0, -5.3), (7.4, 6.2, 1.8), 'D8B580', 'stone')
for j, c in enumerate(('E6CC9C', 'B98D58', '4E3A2A')):
    q = 1 - j * .2; p.add('box', (0, 1.3 * q, -.92 - j * .03), (2 * q, 2.6 * q, .1), c); p.add('taper', (0, 2.6 * q + .9 * q, -.92 - j * .03), (2 * q, 1.8 * q, .1), c, top=(0, 1))
p.add('cylinder', (0, 5.1, -.93), (1.5, .1, 1.5), '5C86A0', 'glass', (90, 0, 0), sides=14); p.add('taper', (0, 7.1, -.3), (3.6, 2.4, .8), 'DDBB86', 'stone', top=(.02, .7))
for s in (-1, 1): pane(p, s * 2.5, -.9, -90, 1.4, .7, 2, '56707E'); spire(b, f'bell/{s}', s * 3.3, -5.3, .8, 12.5, 'D2A974', segs=4, sides=8, tip='C9A25A')
spire(b, 'lantern', 0, -5.3, 1.0, 9.5, 'D8B27B', on='front', y=6.2, segs=4, sides=8, cross=True, tip='DDA63A')
for s in (-1, 1): spire(b, f'rear/{s}', s * 3.1, 5.6, .75, 10, 'C99F6A', segs=3, sides=8, tip='C9A25A')
def old_tower(sid, x, z, w, h, tint='B8623C', turn=0, battlement=False):
    b = Build(sid, 'Old tower', x, z, turn); c = col(R.choice(GOTH), 4); n = max(2, int(h / 2.6)); q = h / n; prev = None
    for i in range(n):
        p = b.part(f't{i}', (0, i * q, 0), (w, q, w), c, 'stone', on=prev); prev = f't{i}'
        for o, px, pz in ((0, w / 2, 0), (180, -w / 2, 0), (90, 0, w / 2), (-90, 0, -w / 2)): face(p, px, pz, o, w, q * .15, 1, q * .7, pitch=w * .6, w=.3, h=.8)
        p.add('box', (0, q - .05, 0), (w + .14, .12, w + .14), 'E3C79A')
    if battlement:
        for i in range(4):
            for o in (-1, 1): p.add('box', ((i - 1.5) * w / 3.4, q + .17, o * w / 2), (w * .16, .35, .2), 'E3C79A', 'stone'); p.add('box', (o * w / 2, q + .17, (i - 1.5) * w / 3.4), (.2, .35, w * .16), 'E3C79A', 'stone')
    else:
        p = b.part('roof', (0, h, 0), (w + .3, w * 1.1, w + .3), tint, 'tile', on=prev, role='roof', top=(.03, .03)); p.add('ball', (0, w * 1.12, 0), (.2, .35, .2), 'DDA63A')
taken = []
def free(x, z, q): return room(x, z, q * .82)
for i, (x, z, w, h, t) in enumerate(((-62.5, 13.5, 3, 9, 0), (-62.5, -14, 3, 8.4, 1), (-36, 15, 2.6, 8.6, 0), (-58.6, -2.6, 2.6, 9.5, 1), (-28, 13.6, 2.4, 7.6, 0), (-52, -17.6, 2.5, 7.4, 0))):
    old_tower(f'goth-tower-{i}', x, z, w, h, battlement=bool(t)); pass
n = 0
for gx in range(13):
    for gz in range(10):
        x, z = -62.6 + gx * 3.9, -22 + gz * 4.1
        if x > -21 or z > 16.5: continue
        side = ((x - RX0) * -uz + (z - RZ0) * ux)   # distance from the middle of the Rambla
        if abs(side) < 7.9 or z < x + 22 or not free(x, z, 1.95): continue
        n += 1; w, d = R.uniform(3.2, 3.75), R.uniform(3.2, 3.85); turn = R.choice((0, 90))
        house(f'goth-{n}', x, z, w if not turn else d, d if not turn else w, R.choice((3, 3, 4, 4, 5)), turn, R.choice(GOTH), R.choice(('gable', 'gable', 'hip', 'flat')), R.choice(ROOFS + ['B8623C']), name='Old town house', stone=True)
        if R.random() < .12: tree(x + 2.1, z + 2.1, .6)
for _ in range(50): person(*(lambda a, q: (-45 - 7 + math.cos(a) * q, 5 - 7 + math.sin(a) * q))(R.uniform(0, 6.28), R.uniform(0, 2.6)))

# ================================================================ Raval and the lower town
block('raval-1', 4, -1, 15, 11, 3.4, 1.4, 4, wall='E7C894'); block('raval-2', 22, 0, 16, 13, 3.6, 1.6, 4, wall='EBD3AE', yard='hall'); block('raval-3', 38.5, 0, 12, 13, 3.4, 1.6, 4, wall='E2BE88')
block('raval-4', 22.5, -15, 15, 10.5, 3.2, 1.4, 3, wall='F0DDB6'); block('raval-5', 6, -14.5, 12, 10, 3.1, 1.4, 4, wall='DDB57E')
block('raval-6', -10.6, -8.3, 11, 8.6, 3, 1.3, 4, 45, wall='E9CF9E', yard='none')
house('raval-7', 37, -14.5, 7, 9, 5, wall='E4C18D', roof='hip', balcony=1); house('raval-8', 44, -14, 4.6, 8, 4, wall='F2E2C4', balcony=1)
# the long rounded house by the sea
b = Build('maritime', 'Rounded house by the harbour', -25.5, -20, 45); f = .95
for i in range(3):
    y = i * 2 * f; on = None if not i else [f'body/{i-1}']
    p = b.part(f'body/{i}', (1.6, y, 0), (11, 2 * f, 5), 'E6B98A', on=on)
    for pz, o in ((2.5, 90), (-2.5, -90)): face(p, 0, pz, o, 11, 0, 2, f, balcony=1)
    face(p, 5.5, 0, 0, 5, 0, 2, f)
    q = b.part(f'bow/{i}', (-3.9, y, 0), (5, 2 * f, 5), '9CC4DA', 'glass', on=None if not i else f'bow/{i-1}', sides=16, beside=[f'body/{i}'])
    for j in range(2): q.add('taper', (0, j * f + .1, 0), (5.14, .16, 5.14), 'F2EAD6', sides=16)
    for j in range(12): a = math.radians(100 + j * 15); q.add('box', (math.cos(a) * 2.46, f, math.sin(a) * 2.46), (.09, 2 * f, .09), 'F2EAD6')
b.part('roof', (1.6, 6 * f, 0), (11.2, .9, 5.2), 'C97A52', 'tile', on='body/2', role='roof', top=(.96, .1)); b.part('cap', (-3.9, 6 * f, 0), (5.5, 1.0, 5.5), 'D9D2C2', on='bow/2', role='roof', sides=16, top=(.7, .7))

# ================================================================ Columbus and the harbour
b = Build('columbus', 'Columbus Monument', -57, -35)
scene('pavement', 'cylinder', (-57, .05, -35), (11, .1, 11), 'E6DCCA', 'paving', sides=28, solid=True)
for i, (q, h) in enumerate(((5.4, .35), (4.6, .35), (3.8, .35))): b.part(f'step/{i}', (0, .1 + i * .35, 0), (q, h, q), 'CDB48C', 'stone', on=None if not i else f'step/{i-1}', sides=16)
p = b.part('plinth', (0, 1.15, 0), (2.9, 1.9, 2.9), 'BFA074', 'stone', on='step/2', sides=8, top=(.8, .8))
for i in range(8):
    a = math.pi * 2 * (i + 1) / 8; p.add('box', (math.cos(a) * 1.25, .9, math.sin(a) * 1.25), (.1, 1, .6), '7D6446', None, -math.degrees(a)); p.add('ball', (math.cos(a + .39) * 1.45, .55, math.sin(a + .39) * 1.45), (.4, .8, .4), '6B5A44')
p = b.part('base', (0, 3.05, 0), (1.7, 1.2, 1.7), 'B5946A', 'stone', on='plinth', sides=8, top=(.75, .75)); prev = 'base'
for i in range(3):
    p = b.part(f'shaft/{i}', (0, 4.25 + i * 2.4, 0), (.95 - i * .06, 2.4, .95 - i * .06), '8C6E4C', 'stone', on=prev, sides=12, top=(.93, .93)); prev = f'shaft/{i}'; p.add('taper', (0, 2.3, 0), (1.05 - i * .06, .14, 1.05 - i * .06), 'B5946A', sides=12)
p = b.part('capital', (0, 11.45, 0), (.9, .7, .9), 'A98A5E', 'stone', on=prev, sides=12, top=(1.7, 1.7)); p.add('cylinder', (0, .95, 0), (1.1, .5, 1.1), 'C9A566', 'metal', sides=12); p.add('ball', (0, 1.5, 0), (.9, .8, .9), 'C9A566', 'metal')
p.add('taper', (0, 2.45, 0), (.5, 1.4, .42), '5E5345', sides=7, top=(.7, .7)); p.add('ball', (0, 3.25, 0), (.34, .4, .34), '5E5345'); p.add('box', (-.35, 2.9, -.35), (.8, .13, .13), '5E5345', None, -45 + 180)
for i in range(18): a = i * math.pi / 9; person(-57 + math.cos(a) * R.uniform(3.2, 5), -35 + math.sin(a) * R.uniform(3.2, 5), .1)
for i in range(10): a = i * math.pi / 5 + .2; palm(-57 + math.cos(a) * 6.3, -35 + math.sin(a) * 6.3, .85) if -42 < -35 + math.sin(a) * 6.3 else None
# quays and pontoons
def quay(x0, x1, z0, z1, top=-.25): scene('quays', 'box', ((x0 + x1) / 2, (top + TABLE) / 2, (z0 + z1) / 2), (x1 - x0, top - TABLE, z1 - z0), 'D5CAB6', 'paving', solid=True)
quay(-70, -66, -42, 26)
for z in (20, 12, 4, -4, -12):
    scene('quays', 'box', (-78, -.72, z), (16, .2, 1), 'B89468', 'wood', solid=True)
    for i in range(6):
        for s in (-1, 1):
            if R.random() < .88: boat(-72.4 - i * 2.5, z + s * 2.1, 90 * s, R.uniform(.72, 1.05), sail=R.random() < .25)
for z in range(-24, 26, 4): palm(-67.9, z + 1, .95, -.25)
# Port Vell: a pier with its long hall and round end
quay(-96, -70, -44.5, -29.5); scene('quays', 'cylinder', (-94, (-.25 + TABLE) / 2, -37), (15, -.25 - TABLE, 15), 'D5CAB6', 'paving', sides=24, solid=True)
b = Build('portvell', 'Port Vell hall', -82, -40.6, 0, -.25)
for i in range(4):
    x = -8.4 + i * 5.6
    p = b.part(f'hall/{i}', (x, 0, 0), (5.6, 2.9, 4.6), 'E8BE6E', beside=[f'hall/{i-1}'] if i else [])
    for o, pz in ((-90, -2.3), (90, 2.3)):
        for j in range(3):
            dx = (j - 1) * 1.8; s = 1 if pz > 0 else -1
            p.add('box', (dx, .95, pz), (1.1, 1.6, .08), '3F5A68', 'glass'); p.add('cylinder', (dx, 1.75, pz), (1.1, .08, 1.1), '3F5A68', 'glass', (90, 0, 0), sides=14)
            p.add('box', (dx + .9, 1.4, pz + s * .05), (.22, 2.8, .16), 'F6EBD2')
        p.add('box', (0, 2.75, pz + (.06 if pz > 0 else -.06)), (5.6, .18, .18), 'F6EBD2')
    p = b.part(f'roof/{i}', (x, 2.9, 0), (5.6, 1.1, 5), 'CF7443', 'tile', on=f'hall/{i}', role='roof', top=(1, .12)); p.add('box', (0, 1.1, 0), (4.2, .35, .9), 'DCE6EA', 'glass')
p = b.part('tower', (11.6, 0, 0), (2.4, 5.4, 2.8), 'EFD093', beside=['hall/3'], on=None); face(p, 0, -1.4, -90, 2.4, .4, 4, 1.15, w=.5, h=.7); face(p, 1.2, 0, 0, 2.8, .4, 4, 1.15, w=.5, h=.7); b.part('tower/roof', (11.6, 5.4, 0), (2.8, 1.3, 3.2), '4E7FA8', 'tile', on='tower', role='roof', top=(.05, .05))
b = Build('aquarium', 'Round pavilion', -95, -36.5, 0, -.25)
p = b.part('drum', (0, 0, 0), (7, 1.9, 7), 'BFD9E4', 'glass', sides=18)
for i in range(18): a = math.pi * 2 * i / 18 + .17; p.add('box', (math.cos(a) * 3.48, .95, math.sin(a) * 3.48), (.14, 1.9, .14), 'F6F2E6')
p = b.part('deck', (0, 1.9, 0), (7.8, .35, 7.8), 'F6F2E6', on='drum', role='roof', sides=18); b.part('dome', (0, 2.25, 0), (4.6, 1.1, 4.6), 'A9CBDA', 'glass', on='deck', role='roof', sides=14, top=(.4, .4))
for x in range(-89, -71, 3): palm(x, -31.6, .9, -.25)
scene('boats', 'box', (-84, -1, -34.6), (.01, .01, .01), 'FFFFFF'); boat(-82, -27, 0, 2.3); boat(-89, -47.6, 180, 1.9); boat(-76, -47.4, 0, 1.6)
for _ in range(45): person(R.uniform(-90, -71), R.uniform(-37.6, -32.4), -.25)

# ================================================================ beach, promenade, rocks
SAND = 'EFD093'
scene('beach', 'taper', (15, -.64, -31.5), (56, 1.23, 15), SAND, 'sand', solid=True, top=(.99, .62), shift=(0, 2.7))
scene('beach', 'box', (15, SEA + .015, -39.2), (55.6, .03, 3.2), '6FBAD6', 'water'); scene('beach', 'box', (15, SEA + .03, -38.1), (55.6, .03, .4), 'F4FAF6')
for _ in range(46):
    x, z = R.uniform(-11, 40), R.uniform(-33.5, -28.6); y = -.03
    c = R.choice(['D2503C', 'E9B23A', '3C84B0', 'F4F0E4', '5A9C74'])
    scene('beach things', 'box', (x, y + .5, z), (.05, 1, .05), 'F4F0E4'); scene('beach things', 'taper', (x, y + 1.05, z), (1.25, .3, 1.25), c, 'cloth', sides=8, top=(.08, .08)); scene('beach things', 'box', (x + .7, y + .1, z), (.42, .05, .95), R.choice(['F4F0E4', 'E9B23A', '5AA0C0']), None, R.randint(-20, 20))
for _ in range(130): z = R.uniform(-36, -28); person(R.uniform(-12, 42), z, -.03 if z > -33.5 else -.03 + (z + 33.5) * .223)
scene('pavement', 'box', (17, .05, -25), (64, .1, 3), 'E9DDCB', 'paving', solid=True)
for x in range(-13, 48, 4): palm(x, -25.8, 1.05); scene('lamps', 'box', (x + 2, .9, -24), (.07, 1.8, .07), '3E3B38'); scene('lamps', 'ball', (x + 2, 1.85, -24), (.26, .26, .26), 'FFF3CC')
for _ in range(60): person(R.uniform(-14, 48), R.uniform(-26.2, -23.8), .1)
def rocks(x0, z0, x1, z1, n, w=1.1):
    for i in range(n):
        t = (i + R.random()) / n; s = R.uniform(.7, 1.5); scene('rocks', 'taper', (x0 + (x1 - x0) * t + R.uniform(-w, w), SEA + .1 + R.uniform(0, .5), z0 + (z1 - z0) * t + R.uniform(-w, w)), (s, s * .8, s * .9), R.choice(['B9AC96', 'A89B86', 'C7BBA6']), 'stone', (R.randint(-25, 25), R.randint(0, 180), R.randint(-25, 25)), sides=6, top=(.6, .6))
rocks(-66, -43, -40, -43, 60); rocks(-39.5, -42, -39.5, -33, 24); rocks(-39, -34, -13, -34, 60)
for i in range(7): palm(-37 + i * 3.6, -30.5, 1)
# ================================================================ W hotel on its spit
quay(36, 60, -62, -44, 0); land(42, 60, -44, -27, 'D9CEBA'); quay(18, 37, -47.5, -45.3, -.35)
rocks(36, -62.6, 60, -62.6, 46); rocks(35.4, -62, 35.4, -48, 30); rocks(18, -48, 36, -48, 34, .6); rocks(41.3, -44, 41.3, -36, 16, .5)
b = Build('whotel', 'W Barcelona', 48, -53.5, 45)
p = b.part('podium', (1, 0, 0), (15, 1.9, 7.4), 'E3E6E4'); face(p, 0, -3.7, -90, 15, .2, 1, 1.6, pitch=1.3, w=1, h=1.1, plain=True); face(p, -7.5, 0, 180, 7.4, .2, 1, 1.6, pitch=1.3, w=1, h=1.1, plain=True)
p.add('box', (0, 1.9, 0), (15.2, .14, 7.6), 'F8F8F4')
H, W0, N = 19, 11.5, 9; prev = 'podium'
def sail(t): return W0 * (1 - .74 * t ** 2.3)
for i in range(N):
    w0, w1 = sail(i / N), sail((i + 1) / N); q = H / N
    p = b.part(f'sail/{i}', (-W0 / 2 + w0 / 2 + 1, 1.9 + i * q, .4), (w0, q, 4.4), ['3E86B8', '4690C0', '3A7EB0'][i % 3], 'glass', on=prev, top=(w1 / w0, 1), shift=(-(w0 - w1) / 2, 0)); prev = f'sail/{i}'
    for j in range(2):
        y = (j + .5) * q / 2 + .2; w = w0 + (w1 - w0) * y / q
        p.add('box', (-(w0 - w) / 2, y, 0), (w + .04, .07, 4.5), 'DCEBF2')
    m = int(w1 / .8)
    for z in (-2.2, 2.2): p.add('box', (-w0 / 2 + .4, q / 2, z), (.05, q, .06), 'BFD9E6', n=[m, 1], du=(.8, 0, 0))
    p.add('box', (-w0 / 2, q / 2, 0), (.24, q, 4.7), 'F4F6F4')
    p.add('taper', (w0 / 2 - .05, q / 2, 0), (.35, q, 4.7), 'F4F6F4', top=(1, 1), shift=(-(w0 - w1), 0))
p = b.part('crown', (-W0 / 2 + 1 + sail(1) / 2 - .1, 1.9 + H, .4), (sail(1) * .86, .8, 4), 'F4F6F4', on=prev, role='roof', top=(.7, 1), shift=(-.3, 0)); p.add('box', (0, .5, -2.05), (.9, .4, .06), 'D2503C')
p = b.part('annex', (-6.4, 1.9, -1.2), (2.2, 3.4, 3.6), '5FA3C6', 'glass', on='podium')
for j in range(4): p.add('box', (0, .4 + j * .85, 0), (2.28, .1, 3.68), 'F4F6F4')
for i in range(6): palm(57.5, -60 + i * 3.1, .95); palm(44 + i * 2.6, -29.5, .95)
for x, z, t in ((-50, -58, 20), (-22, -46, 60), (2, -52, -30), (22, -60, 40), (-36, -66, 10), (14, -44.5, 80)): boat(x, z, t, R.uniform(1.3, 1.7), sail=True, y=SEA + .1)

# ================================================================ Park Guell
GX, GZ = 67, -7
scene('park', 'box', (GX + 1, .1, GZ), (41, .2, 32), '7F9F4C', 'grass', solid=True)
scene('park', 'box', (GX + 1, .12, GZ - 15.6), (41.4, .8, .5), 'CDB48C', 'stone')
def gate(sid, x, z, turn, tall):
    b = Build(sid, 'Park Güell gatehouse', x, z, turn, .2)
    p = b.part('low', (0, 0, 0), (4.8, 1.9, 3.8), 'B98A5A', 'stone', sides=12)
    q = b.part('high', (0, 1.9, 0), (4.5, 1.3, 3.5), 'C39A68', 'stone', on='low', sides=12)
    for i in range(12):
        a = math.pi * 2 * (i + 1) / 12
        if i % 2: p.add('box', (math.cos(a) * 2.32, .95, math.sin(a) * 1.84), (.12, .9, .6), 'F2E8D0', None, -math.degrees(a)); p.add('box', (math.cos(a) * 2.37, .95, math.sin(a) * 1.88), (.1, .7, .42), '43525A', 'glass', -math.degrees(a)); q.add('ball', (math.cos(a) * 2.1, .7, math.sin(a) * 1.66), (.5, .75, .5), 'F2E8D0')
    q.add('taper', (0, 1.3, 0), (5.4, .35, 4.4), 'F4ECDA', sides=12)
    r = b.part('roof/low', (0, 3.2, 0), (5, 1.0, 4), 'C98A5C', 'tile', on='high', role='roof', sides=12, top=(.72, .72)); r2 = b.part('roof/high', (0, 4.2, 0), (3.5, .9, 2.8), 'EADCC4', on='roof/low', role='roof', sides=12, top=(.35, .35))
    for i in range(40):
        a = R.uniform(0, 6.28); t = R.random(); s = 1 - .28 * t; r.add('ball', (math.cos(a) * 2.45 * s, t, math.sin(a) * 1.95 * s), (.36, .2, .36), R.choice(['F2E8D0', 'B45A3A', '5E93B0', 'D9A24A']))
    r2.add('ball', (0, 1.0, 0), (1.0, .9, 1.0), 'B45A3A'); 
    if tall:
        prev = 'high'
        for i in range(4):
            w = 1.35 - i * .18; t = b.part(f'mast/{i}', (1.5, 3.2 + i * 1.5, .6), (w, 1.5, w), 'E8EEF0' if i % 2 else '5E93B0', on=prev, role='trim', sides=10, top=((w - .18) / w,) * 2); prev = f'mast/{i}'
            for j in range(18): a = R.uniform(0, 6.28); t.add('box', (math.cos(a) * w * .46, R.uniform(.1, 1.4), math.sin(a) * w * .46), (.1, .22, .22), '5E93B0' if i % 2 else 'F4F6F4', None, -math.degrees(a))
        t.add('ball', (0, 1.75, 0), (.8, .7, .8), 'F4F6F4'); t.add('box', (0, 2.5, 0), (.16, 1.0, .16), 'F4F6F4'); t.add('box', (0, 2.6, 0), (.75, .16, .16), 'F4F6F4'); t.add('box', (0, 2.6, 0), (.16, .16, .75), 'F4F6F4')
    return b
gate('guell-gate-a', GX - 12, GZ - 9.5, 20, True); gate('guell-gate-b', GX - 2, GZ - 11.5, -15, False)
# the terrace on its columns, with the long winding bench
b = Build('guell-terrace', 'Park Güell terrace', GX - 1, GZ + 3, 0, .2)
for i in range(6):
    for j in range(3):
        p = b.part(f'column/{i}/{j}', (-7.5 + i * 3, 0, -3.2 + j * 3.2), (.85, 2.5, .85), 'EFE6D0', 'stone', sides=10, top=(.86, .86)); p.add('taper', (0, 2.38, 0), (.9, .24, .9), 'F6EFDE', sides=10, top=(1.35, 1.35)); p.add('taper', (0, .4, 0), (.92, .8, .92), 'F8F4EA', sides=10)
for i in range(3):
    b.part(f'deck/{i}', (-6 + i * 6, 2.5, 0), (6, .6, 8.4), 'D9C49C', 'stone', on=[f'column/{k}/{j}' for k in (2 * i, 2 * i + 1) for j in range(3)], beside=[f'deck/{i-1}'] if i else [])
    p = b.map[f'deck/{i}']; p.add('box', (0, .62, 0), (5.9, .05, 8.2), 'E6CFA0', 'sand'); p.add('box', (0, .1, -4.2), (6, .3, .3), 'F2E8D0')
    for j in range(20):
        x = -2.85 + j * .3; z = -3.9 + .32 * math.sin((x + i * 6) * 2.1); p.add('ball', (x, .88, z), (.46, .6, .4), R.choice(['4C8FB0', 'E0A83C', 'C65A3C', '6DAA78', 'F2ECDC', '3A6FA0']))
        if j % 7 == 0: person(GX - 7 + i * 6 + x, GZ + 3 + R.uniform(-2, 3), 3.4)
b = Build('guell-stairs', 'Dragon stairway', GX - 1, GZ - 4, 0, .2); prev = None
for i in range(7):
    p = b.part(f'step/{i}', (0, i * .33 if 0 else 0, -2.2 + i * .62), (4.6, .33 * (i + 1), .62), 'E9DEC6', 'stone', beside=[f'step/{i-1}'] if i else [])
    for s in (-1, 1): p.add('box', (s * 2.3, .33 * (i + 1) + .2, 0), (.35, .7, .62), 'F4EEDF'); p.add('box', (s * 2.3, .33 * (i + 1) + .58, 0), (.42, .1, .62), R.choice(['4C8FB0', 'E0A83C', 'C65A3C']))
for i in range(6): b.map['step/3'].add('ball', (.12 * math.sin(i), 1.62 + i * .06, -.8 + i * .3), (.42 - abs(i - 2.5) * .06, .34, .4), ['4C8FB0', 'E0A83C', '6DAA78'][i % 3])
# viaduct and house above
b = Build('guell-viaduct', 'Viaduct', GX + 11, GZ + 10.5, 0, .2)
for i in range(6): b.part(f'pier/{i}', (-7.5 + i * 3, 0, 0), (1.1, 2.3, 1.5), 'A98258', 'stone', top=(.7, 1))
for i in range(5):
    p = b.part(f'span/{i}', (-6 + i * 3, 2.3, 0), (3, .7, 1.9), 'B99264', 'stone', on=[f'pier/{i}', f'pier/{i+1}'], beside=[f'span/{i-1}'] if i else [])
    for s in (-1, 1): p.add('box', (0, .85, s * .9), (3, .35, .14), 'C9A577', 'stone'); p.add('taper', (0, -.3, s * .5), (2.6, .6, .4), '9A7650', 'stone', (180, 0, 0), top=(.5, 1)) if 0 else None
    bush(GX + 11 - 6 + i * 3, GZ + 10.5, .5, 3.2)
b, h, prev = house('gaudi-house', GX + 14, GZ - 3, 4, 3.6, 3, wall='E8B8A0', roof='hip', tint='7FA06A', name='Gaudí house', y=.2); p = b.part('spike', (1.2, h, -1), (1.1, 2.2, 1.1), 'E8B8A0', on=prev, role='trim', sides=8, top=(.8, .8)); p.add('taper', (0, 3, 0), (1.1, 1.7, 1.1), 'B45A3A', 'tile', sides=8, top=(.05, .05))
for a0, a1, pts in ((0, 0, [(-19, -12), (-12, -13.4), (-4, -14), (-1, -7.5)]), (0, 0, [(-17, 5), (-12, 9), (-3, 11), (4, 8.5), (12, 6), (19, 7)]), (0, 0, [(3, -7), (9, -8), (14, -6.6), (19, -9)])):
    for (x0, z0), (x1, z1) in zip(pts, pts[1:]):
        L = math.hypot(x1 - x0, z1 - z0); scene('paths', 'box', (GX + (x0 + x1) / 2, .22, GZ + (z0 + z1) / 2), (L + 1, .04, 1.5), 'E6CFA0', 'sand', -math.degrees(math.atan2(z1 - z0, x1 - x0)))
def park_free(x, z):
    u, v = x - GX, z - GZ
    return not (-11.5 < u < 9.5 and -2.5 < v < 8.5) and math.hypot(u + 12, v + 9.5) > 3.6 and math.hypot(u + 2, v + 11.5) > 3.6 and not (-4.5 < u < 2.6 and -8 < v < 1) and not (1 < u < 20.5 and 9 < v < 12.2) and math.hypot(u - 14, v + 3) > 3.4
n = 0
while n < 190:
    x, z = GX + R.uniform(-18.8, 20.6), GZ + R.uniform(-15, 15.2)
    if park_free(x, z): n += 1; tree(x, z, R.uniform(.8, 1.35), .2) if R.random() < .8 else bush(x, z, 1.2, .2)
for _ in range(40): person(GX + R.uniform(-9, 7), GZ + R.uniform(0, 6), 3.4) if _ % 2 else person(GX + R.uniform(-3, 1), GZ + R.uniform(-9.5, -7.5), .2)

# ================================================================ Tibidabo
TX0, TX1, TZ0, TZ1 = 75, 112, 12, 70; NX, NZ = 26, 40
def hill(x, z):
    u, v = (x - TX0) / (TX1 - TX0), (z - TZ0) / (TZ1 - TZ0)
    if not (0 <= u <= 1 and 0 <= v <= 1): return 0
    e = lambda t: max(0, min(1, t)) ** 2 * (3 - 2 * max(0, min(1, t)))
    rise = e(u / .55) * e(v / .4) * e((1.16 - v) / .4) * e((1.35 - u) / .5)
    y = .05 + 13.5 * rise * (.86 + .14 * math.sin(x * .31) * math.cos(z * .27)) + .5 * rise * math.sin(x * .9 + z * .7)
    for a, c, q, level in PADS:      # level ground round every building
        t = (math.hypot(x - a, z - c) - q * 1.3) / 3.2
        if t < 1: y = level + (y - level) * e(t)
    return y
PADS = []
for a, c, q in ((99, 36, 3.4), (94, 50, 1.8), (106, 49, 2), (88, 41, 1.5), (104, 25, 1.9), (92, 61, 1.5), (86, 30, 1.5), (84, 52, 1.5), (96, 27, 1.5), (88, 59, 1.5)):
    PADS.append((a, c, q, hill(a, c)))
scene('hill', 'field', ((TX0 + TX1) / 2, 0, (TZ0 + TZ1) / 2), (TX1 - TX0, -TABLE, TZ1 - TZ0), '76984A', 'grass', solid=True, cells=[NX, NZ],
      heights=[hill(TX0 + (TX1 - TX0) * i / NX, TZ0 + (TZ1 - TZ0) * j / NZ) for j in range(NZ + 1) for i in range(NX + 1)])
spots = []
def on_hill(x, z, q):
    """Level ground cut into the hill for a building; returns its height."""
    y = hill(x, z) + .25; spots.append((x, z, q + .9))
    scene('terraces', 'taper', (x, y - .6, z), (2 * q + 1.4, 1.3, 2 * q + 1.4), 'CDB48C', 'stone', solid=True, sides=12, top=(.9, .9)); return y + .05
x, z = 99, 36; y = on_hill(x, z, 3.4); b = Build('sagrat-cor', 'Temple of the Sacred Heart', x, z, 45, y)
p = b.part('crypt', (0, 0, 0), (6.2, 2, 6.2), 'B58E62', 'stone')
for o, px, pz in ((-90, 0, -3.1), (180, -3.1, 0), (90, 0, 3.1), (0, 3.1, 0)):
    for s in (-1.9, 0, 1.9): pane(p, px + (s if px == 0 else 0), pz + (s if pz == 0 else 0), o, .2, .8, .8, '4E5E68')
p = b.part('nave', (0, 2, 0), (4.2, 3.2, 4.2), 'E6DCC8', 'stone', on='crypt')
for o, px, pz in ((-90, 0, -2.1), (180, -2.1, 0), (90, 0, 2.1), (0, 2.1, 0)): pane(p, px, pz, o, .5, 1, 1.5)
for i, (sx, sz) in enumerate(((-1, -1), (1, -1), (-1, 1), (1, 1))): spire(b, f'corner/{i}', sx * 2, sz * 2, .5, 5.6, 'E9E0CE', on='crypt', y=2, segs=2, sides=8, rows=2, slit='6B6256')
p = b.part('tower', (0, 5.2, 0), (2.6, 2.6, 2.6), 'EDE5D4', 'stone', on='nave', sides=8, top=(.8, .8)); q = b.part('tower/top', (0, 7.8, 0), (2.1, 1.7, 2.1), 'EDE5D4', 'stone', on='tower', sides=8, top=(.4, .4)); q.add('taper', (0, 2.3, 0), (.5, 1.3, .45), 'B98F4A', 'metal', sides=7, top=(.7, .7)); q.add('ball', (0, 3.1, 0), (.34, .4, .34), 'B98F4A', 'metal'); q.add('box', (0, 2.7, 0), (1.7, .16, .16), 'B98F4A', 'metal')
x, z = 94, 50; y = on_hill(x, z, 1.8); b = Build('collserola', 'Collserola Tower', x, z, 0, y); prev = None
for i in range(4): p = b.part(f'mast/{i}', (0, i * 3, 0), (1.1 - i * .12, 3, 1.1 - i * .12), 'D9D6CE', 'metal', on=prev, sides=10, top=(.9, .9)); prev = f'mast/{i}'
p = b.part('pod', (0, 12, 0), (3.6, 3.2, 3.6), '8FA2AE', 'glass', on=prev, sides=6)
for i in range(6): p.add('taper', (0, .1 + i * .6, 0), (4, .14, 4), 'EDEBE4', sides=6)
prev = 'pod'
for i in range(3): w = .62 - i * .16; p = b.part(f'needle/{i}', (0, 15.2 + i * 2.5, 0), (w, 2.5, w), 'C8503C' if i % 2 else 'F0EEE8', 'metal', on=prev, role='trim', sides=8, top=(.8, .8)); prev = f'needle/{i}'
for i in range(3):
    a = math.radians(i * 120 + 30); L = 11.5; b.map['mast/1'].add('box', (math.cos(a) * 1.95, 1.2, math.sin(a) * 1.95), (.05, 9.6, .05), '8A8F92', None, (0, -math.degrees(a), 22))
x, z = 106, 49; y = on_hill(x, z, 2); b = Build('wheel', 'Tibidabo wheel', x, z, 45, y)
p = b.part('base', (0, 0, 0), (3, .5, 1.8), 'D2503C'); p = b.part('legs', (0, .5, 0), (1.9, 3.3, 1.3), '3C6C9C', 'metal', on='base', top=(.15, .6)); w = b.part('hub', (0, 3.8, 0), (.5, .5, 1.5), 'E9B23A', 'metal', on='legs', role='trim')
for i in range(16):
    a = i * math.pi / 8; c = R.choice(['D2503C', 'E9B23A', '3C84B0', 'F4F0E4', '5A9C74'])
    for s in (-.4, .4): w.add('box', (math.cos(a) * 3, .25 + math.sin(a) * 3, s), (.1, 1.22, .1), 'F4F0E4', 'metal', (0, 0, math.degrees(a))); w.add('box', (math.cos(a) * 1.5, .25 + math.sin(a) * 1.5, s), (3, .06, .06), 'C9CDD0', 'metal', (0, 0, math.degrees(a)))
    if i % 2 == 0: w.add('box', (math.cos(a) * 3, -.05 + math.sin(a) * 3, 0), (.55, .55, .6), c)
x, z = 88, 41; y = on_hill(x, z, 1.5); b = Build('watertower', 'Water tower', x, z, 0, y); prev = None
for i in range(3): p = b.part(f'shaft/{i}', (0, i * 1.9, 0), (1.9 - i * .15, 1.9, 1.9 - i * .15), 'B9764C', 'stone', on=prev, sides=10, top=(.92, .92)); face(p, 0, -.92 + i * .08, -90, .8, .5, 1, .9, w=.25, h=.6); prev = f'shaft/{i}'
p = b.part('room', (0, 5.7, 0), (2.4, 1.2, 2.4), 'EADCC0', on=prev, sides=10); [p.add('box', (math.cos(a) * 1.14, .6, math.sin(a) * 1.14), (.08, .6, .4), GLASS, 'glass', -math.degrees(a)) for a in [math.pi * 2 * (i + 1) / 10 for i in range(10)]]; b.part('roof', (0, 6.9, 0), (2.8, 1.5, 2.8), '8C4A34', 'tile', on='room', role='roof', sides=10, top=(.05, .05))
x, z = 104, 25; y = on_hill(x, z, 1.9); b = Build('fabra', 'Fabra Observatory', x, z, 45, y); p = b.part('body', (0, 0, 0), (4.4, 1.9, 3), 'F0E4C8'); [face(p, 0, s * 1.5, 90 * s, 4.4, .2, 1, 1.5) for s in (-1, 1)]; p = b.part('drum', (-1, 1.9, 0), (2.2, .8, 2.2), 'F0E4C8', on='body', sides=12); b.part('dome', (-1, 2.7, 0), (2.2, .9, 2.2), 'C9D3D6', 'metal', on='drum', role='roof', sides=12, top=(.5, .5))
x, z = 92, 61; y = on_hill(x, z, 1.5); b = Build('lookout', 'Lattice mast', x, z, 0, y); p = b.part('foot', (0, 0, 0), (2, .5, 2), 'CFC7B6', 'stone'); prev = 'foot'
for i in range(3):
    w = 1.3 - i * .35; p = b.part(f'lattice/{i}', (0, .5 + i * 2.3, 0), (w * .5, 2.3, w * .5), 'A9523E', 'metal', on=prev, role='trim', top=(.7, .7)); prev = f'lattice/{i}'
    for s in (-1, 1):
        for u in (-1, 1): p.add('box', (s * w * .5, 1.15, u * w * .5), (.1, 2.3, .1), 'C8503C', 'metal', (0, 0, s * 4))
        for j in range(3): p.add('box', (0, .4 + j * .75, s * w * .5), (w, .07, .07), 'F0EEE8'); p.add('box', (s * w * .5, .4 + j * .75, 0), (.07, .07, w), 'F0EEE8')
p.add('box', (0, 3.2, 0), (.07, 2, .07), 'F0EEE8')
for i, (x, z) in enumerate(((86, 30), (84, 52), (96, 27), (88, 59))): y = on_hill(x, z, 1.5); house(f'villa-{i}', x, z, 2.9, 2.6, 2, R.choice((0, 45)), name='Hill villa', y=y, roof='hip')
n = 0
while n < 430:
    x, z = R.uniform(TX0 + .8, TX1 - .6), R.uniform(TZ0 + .6, TZ1 - .6)
    if all(math.hypot(x - a, z - c) > q for a, c, q in spots): n += 1; tree(x, z, R.uniform(.85, 1.35), hill(x, z) - .1) if R.random() < .85 else bush(x, z, 1.4, hill(x, z))

# ================================================================ the gaps: small houses, squares and trees
n = 0
for _ in range(2600):
    x, z = (R.uniform(-64, -3), R.uniform(15, 69.5)) if R.random() < .5 else (R.uniform(-36, 48), R.uniform(-22.5, 11.5))
    if rambla(x, z) < 8.2 or math.hypot(x - CX, z - CZ) < 12 or z > x + 22 and z < 16: continue
    if x > 41.5 and z > -3 or -3.2 < x < 0 and z > 14: continue
    if not room(x, z, 2.55) or n >= 40: continue
    n += 1; w, d = R.uniform(3.2, 3.9), R.uniform(3.2, 3.9)
    house(f'infill-{n}', x, z, w, d, R.choice((2, 3, 3, 4)), 45 if rambla(x, z) < 20 and z < 14 else 0, roof=R.choice(('gable', 'hip', 'hip', 'flat')))
n = 0
for _ in range(4000):
    x, z = R.uniform(-64.5, 48), R.uniform(-26, 70)
    if n >= 230: break
    if rambla(x, z) < 6.5 or math.hypot(x - CX, z - CZ) < 10.5 or z < -22 and x > -15 or x > -1 and z > 9.5: continue
    if room(x, z, 1.1) and math.hypot(x + 57, z + 35) > 7: n += 1; tree(x, z, R.uniform(.65, .95))
