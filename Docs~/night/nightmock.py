"""Offline mock-up of Granny Crossing's night, from the game's own sprites and scene layout.
World: 96 x 54 units, camera at (0,0); the WebGL canvas is always 1920 x 1080, so 1 unit = 20 px and an art pixel = 2 px.
Light map: 480 x 270, one texel = 0.2 units = the size of the checkerboard in the river banks and bridge.
All maths is in gamma space with plain multiply/add, exactly what the Unity shaders will do."""
import json, math, os
import numpy as np
from PIL import Image

OUT = os.path.dirname(os.path.abspath(__file__)) + '/'            # scene.json lives next to this file
REPO = os.environ.get('GRANNY_REPO', '/home/claude/gc/agents/night-design/')
W, H, P = 1920, 1080, 20
LW, LH = 480, 270
CARS = 'blue green pink yellow'.split()
LANES = [-36.8, -25.5, -20.4, -15.2, -10.1, 10.1, 15.2, 20.3, 25.6, 37.0]
DIRS = [1, -1, -1, 1, 1, -1, -1, 1, 1, -1]
ROAD = np.array([109, 110, 114]) / 255.
WINDOW = np.array([181, 222, 255]) / 255.
LAMPY = np.array([252, 249, 27]) / 255.

def C(*rgb): return np.array(rgb, float) / 255.
def hexc(h): return np.array([int(h[i:i + 2], 16) for i in (1, 3, 5)], float) / 255.
def lerp(a, b, t): return a + (b - a) * t
def smooth(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)

_cache = {}
def sprite(path, scale=1):
    k = (path, scale)
    if k not in _cache:
        im = Image.open(path if path.startswith('/') else REPO + path).convert('RGBA')
        if scale != 1: im = im.resize((int(im.width * scale), int(im.height * scale)), Image.BILINEAR if scale == 2 else Image.NEAREST)
        _cache[k] = np.asarray(im).astype(np.float32) / 255
    return _cache[k]

def car_sprite(c): return sprite('Assets/Prefabs/Resources/Sprites/cars/car %s HD.psd' % c)
def restyle(sheet, x, y, w, h, scale=1.0):
    k = (sheet, x, y, w, h, scale)
    if k not in _cache:
        im = Image.open(REPO + 'Assets/Resources/Art/Restyle/' + sheet).convert('RGBA').crop((x, y, x + w, y + h))
        if scale != 1: im = im.resize((int(round(w * scale)), int(round(h * scale))), Image.NEAREST)
        _cache[k] = np.asarray(im).astype(np.float32) / 255
    return _cache[k]

def place(spr, x, y):
    """Clip a centred sprite to the canvas: returns (slice of canvas, part of the sprite) or None."""
    h, w = spr.shape[:2]
    px, py = int(round((x + 48) * P - w / 2)), int(round((27 - y) * P - h / 2))
    x0, y0, x1, y1 = max(0, px), max(0, py), min(W, px + w), min(H, py + h)
    if x0 >= x1 or y0 >= y1: return None
    return (slice(y0, y1), slice(x0, x1)), (slice(y0 - py, y1 - py), slice(x0 - px, x1 - px))

def blend(img, spr, x, y, alpha=1.0):
    r = place(spr, x, y)
    if r is None: return
    s = spr[r[1]]; a = s[..., 3:4] * alpha
    img[r[0]] = img[r[0]] * (1 - a) + s[..., :3] * a

def add(img, spr, x, y, k=1.0):
    r = place(spr, x, y)
    if r is None: return
    s = spr[r[1]]; img[r[0]] += s[..., :3] * s[..., 3:4] * k

# ---------------------------------------------------------------- the scene
SCENE = json.load(open(OUT + 'scene.json'))
def build_ground(river=1):
    img = np.empty((H, W, 3), np.float32); img[:] = C(141, 199, 63)
    flags, bushes, rail = [], [], None
    for o in sorted(SCENE, key=lambda o: (o['order'], o['idx'])):
        if not o['sprite'] or o['parent'] in ('Players', 'LeftGrandma', 'RightGrandma'): continue
        p = o['sprite'].replace('river01', 'river0%d' % river)
        s = sprite(p)
        if o['sx'] != 1: s = sprite(p, o['sx'])
        if 'flag' in p: flags.append((s, o['x'], o['y']))
        elif 'bush' in p: bushes.append((s, o['x'], o['y']))
        elif 'rail' in p: rail = (s, o['x'], o['y'])
        else: blend(img, s, o['x'], o['y'])
    return img, flags, bushes, rail
GROUND = {r: build_ground(r) for r in (1, 2)}

# ---------------------------------------------------------------- pixel art made for the night
def ascii_art(rows, pal, px=2):
    a = np.zeros((len(rows), len(rows[0]), 4), np.float32)
    for j, r in enumerate(rows):
        for i, ch in enumerate(r):
            if ch in pal: a[j, i, :3] = pal[ch]; a[j, i, 3] = 1
    return a.repeat(px, 0).repeat(px, 1)

LAMP_ROWS = ['......K......', '.....KMK.....', '...KKMMMKK...', '..KMMMMMMMK..', '.KMMMMMMMMMK.', '.KKKKKKKKKKK.',
             '..KOYYYYYOK..', '..KYYWWWYYK..', '..KYWWWWWYK..', '..KYWWWWWYK..', '..KYYWWWYYK..', '..KOYYYYYOK..', '..KKKKKKKKK..',
             '....KMMMK....', '.....KMK.....'] + ['.....KMK.....'] * 22 + ['....KMMMK....', '....KMMMK....', '...KMMMMMK...', '...KKKKKKK...']
LAMP_PAL = {'K': C(20, 20, 28), 'M': C(78, 79, 100), 'O': C(241, 175, 80), 'Y': C(255, 214, 120), 'W': C(255, 246, 214)}
LAMP = ascii_art(LAMP_ROWS, LAMP_PAL)
LAMP_OFF = ascii_art(LAMP_ROWS, dict(LAMP_PAL, O=C(120, 150, 170), Y=C(150, 180, 200), W=C(181, 222, 255)))
LAMP_H = len(LAMP_ROWS) * .1          # 4.1 units tall
LAMP_HEAD = LAMP_H - .95              # the flame above the foot

def disc_art(r, shade, craters=()):
    n = int(r * 10); a = np.zeros((2 * n + 1, 2 * n + 1, 4), np.float32)
    yy, xx = np.mgrid[-n:n + 1, -n:n + 1]
    m = xx ** 2 + yy ** 2 <= (n + .2) ** 2
    a[m, :3] = shade[0]; a[m, 3] = 1
    e = m & ((xx + n * .34) ** 2 + (yy + n * .28) ** 2 > (n * 1.02) ** 2); a[e, :3] = shade[1]
    for cx, cy, cr in craters: a[m & ((xx - cx * n) ** 2 + (yy - cy * n) ** 2 <= (cr * n) ** 2), :3] = shade[1]
    return a
MOON = disc_art(1.7, (C(226, 236, 255), C(170, 194, 240)), ((-.35, -.1, .22), (.2, .42, .18), (.25, -.4, .13)))
SUN = disc_art(1.8, (C(255, 224, 120), C(255, 178, 92)))

RIVER_X, RIVER_HALF = -.7, 3.5
BRIDGE_Y = (-5.2, 2.7)
def reflection(img, disc, y, k, colour, time, length=9., seed=3):
    """The moon or the sun in the water: rows of art pixels that sway, and a broken glitter path below and above."""
    if k <= .01: return
    n = disc.shape[0]
    for j in range(n):
        wy = y + (n / 2 - j) * .1
        if BRIDGE_Y[0] < wy < BRIDGE_Y[1]: continue
        edge = abs(n / 2 - j) / (n / 2)
        if edge > .72 and j % 4 == int(time * 2) % 4: continue           # water closes over the rim first
        sway = round((.3 + 2.2 * edge ** 2) * math.sin(wy * 2.6 + time * 2.3)) * .1
        row = disc[j:j + 1].repeat(2, 0).repeat(2, 1)
        blend(img, row, RIVER_X + sway, wy, k)
    rng = np.random.RandomState(seed)
    for i in range(int(length * 2 * 7)):
        dy = (rng.rand() * 2 - 1) * length; ph = rng.rand() * 6.28; w = rng.rand(); sx = rng.rand() * 2 - 1
        if abs(dy) < 2.1: continue
        wy = round((y + dy) / .2) * .2
        if BRIDGE_Y[0] < wy < BRIDGE_Y[1]: continue
        f = 1 - abs(dy) / length
        tw = math.sin(time * 2.1 + ph)
        if tw < .1: continue
        cells = 1 + int(w * 3 * (.4 + f))
        x = round((RIVER_X + sx * (.5 + 1.2 * f)) / .2) * .2
        d = np.ones((4 if False else 2, cells * 4, 4), np.float32); d[..., :3] = colour
        blend(img, d, x, wy, k * (.35 + .55 * f))

# ---------------------------------------------------------------- the light map
LX = (np.arange(LW) + .5) * .2 - 48
LY = 27 - (np.arange(LH) + .5) * .2
BAYER = np.array([[.2, .7], [.95, .45]])          # two checkerboards, like the river bank
DITHER = np.tile(BAYER, (LH // 2 + 1, LW // 2 + 1))[:LH, :LW]

HOT = np.array([1.1, .78, .22])                    # extra warm light in the first 3.5 units: which way it drives

class Light:
    def __init__(self): self.rgb = np.zeros((LH, LW, 3)); self.shadow = np.ones((LH, LW))
    def box(self, x0, x1, y0, y1):
        i0, i1 = np.searchsorted(LX, (x0, x1)); j0, j1 = np.searchsorted(-LY, (-y1, -y0))
        return slice(j0, j1), slice(i0, i1)
    def pool(self, x, y, rx, ry, colour, k):
        """Round light. rx, ry: radius where it reaches zero. Falloff (1 - r^2)^2."""
        s = self.box(x - rx, x + rx, y - ry, y + ry)
        r2 = ((LX[s[1]][None] - x) / rx) ** 2 + ((LY[s[0]][:, None] - y) / ry) ** 2
        self.rgb[s] += (np.clip(1 - r2, 0, 1) ** 2)[..., None] * np.asarray(colour) * k
    def beam(self, x, y, d, length, w0, w1, colour, k):
        """Headlights: w0, w1 half widths at the bumper and at the far end; d = +1 up, -1 down."""
        s = self.box(x - w1 - .5, x + w1 + .5, min(y, y + d * length), max(y, y + d * length))
        u = (LY[s[0]][:, None] - y) * d / length
        u = np.clip(u + .018 * (LX[s[1]][None] - x) ** 2 * u, 0, 1)          # a rounded far end
        along = (1 - u) ** 1.35 * smooth(0, .03, u)
        total = 0
        for lamp in (-1, 1):                              # one cone per lamp: apart at the bumper, one beam further out
            c = lamp * w0 * (1 - .75 * u); hw = .5 + (w1 - .9) * u ** .8
            total = total + np.clip(1 - ((LX[s[1]][None] - x - c) / hw) ** 2, 0, 1)
        self.rgb[s] += (np.minimum(total, 1.25) * along)[..., None] * (np.asarray(colour) * k + np.clip(1 - u * length / 3.5, 0, 1)[..., None] ** 1.5 * HOT)
    def capsule(self, ax, ay, bx, by, r, k, soft=.35):
        s = self.box(min(ax, bx) - r - soft, max(ax, bx) + r + soft, min(ay, by) - r - soft, max(ay, by) + r + soft)
        X = LX[s[1]][None]; Y = LY[s[0]][:, None]
        dx, dy = bx - ax, by - ay; q = np.clip(((X - ax) * dx + (Y - ay) * dy) / (dx * dx + dy * dy + 1e-6), 0, 1)
        dist = np.hypot(X - ax - q * dx, Y - ay - q * dy)
        self.shadow[s] = np.minimum(self.shadow[s], 1 - k * (1 - smooth(r - soft, r + soft, dist)))
    def rect(self, x0, x1, y0, y1, k, soft=.4):
        s = self.box(x0 - soft, x1 + soft, y0 - soft, y1 + soft)
        X = LX[s[1]][None]; Y = LY[s[0]][:, None]
        a = smooth(x0 - soft, x0 + soft, X) * (1 - smooth(x1 - soft, x1 + soft, X)) * smooth(y0 - soft, y0 + soft, Y) * (1 - smooth(y1 - soft, y1 + soft, Y))
        self.shadow[s] = np.minimum(self.shadow[s], 1 - k * a)
    def resolve(self, cap, levels):
        """Shoulder (never clips to white), then a few flat steps with a checkerboard between them."""
        v = self.rgb.max(-1); t = cap * (1 - np.exp(-v / cap))
        if levels:
            q = np.floor(t / cap * levels + DITHER) / levels * cap
        else: q = t
        return self.rgb * (q / np.maximum(v, 1e-6))[..., None]
def up(a): return a.repeat(4, 0).repeat(4, 1)

def lum(c):
    c = np.asarray(c, float); l = np.where(c <= .04045, c / 12.92, ((c + .055) / 1.055) ** 2.4)
    return l @ np.array([.2126, .7152, .0722])
def contrast(a, b):
    a, b = max(a, b), min(a, b); return (a + .05) / (b + .05)

# ---------------------------------------------------------------- what is on the board
class State:
    """cars: (colour, lane, y). grannies: (team 0/1, x, y, frame). shots: (name, x, y). pickups: (index in sheet, x, y)."""
    def __init__(self, cars, grannies, shots=(), pickups=()):
        self.cars, self.grannies, self.shots, self.pickups = cars, grannies, shots, pickups

HERO = State(
    cars=[('yellow', 0, 13), ('blue', 1, 15.5), ('green', 1, -13.5), ('pink', 2, 3.5), ('green', 3, 20.5), ('blue', 3, -19), ('pink', 4, -4.2),
          ('yellow', 5, 10.5), ('blue', 5, -13), ('pink', 6, 21), ('green', 6, -3), ('blue', 7, 12.5), ('yellow', 8, -18.5), ('pink', 9, 3.5), ('green', 4, 12)],
    grannies=[(0, -29.9, -3.2, 0), (1, 29.8, 3.0, 1)],
    shots=[('tishu', -20.5, -8.5), ('orange', 21.5, 5.5)],
    pickups=[(1, 20.2, -11.5), (0, -20.4, 12.5)])
STRESS = State(
    cars=HERO.cars + [('blue', 9, -19)],
    grannies=[(0, -45.4, -8.8, 0), (1, 45.5, -9.4, 0), (0, -29.9, -3.2, 1), (1, 29.8, 3, 1), (0, -6.2, -2, 0), (1, 6.0, -1.5, 0), (0, -29.9, 10, 0), (1, 29.8, -13, 0)],
    shots=[('tishu', -20.5, -8.5), ('orange', 21.5, 5.5), ('banana', -12.6, 18), ('teeth', 33, 4)], pickups=[(1, 20.2, -11.5), (0, -20.4, 12.5), (5, -12, -13), (3, 12.4, 2)])

LAMPS = [(-29.9, 14.2), (-29.9, -1.2), (-29.9, -18.6), (29.9, 19.0), (29.9, -6.2), (29.9, -21.0),
         (-6.5, 3.4), (5.6, 3.4), (-6.5, -15.5), (5.6, 17.5)]
GSPR = {0: ['grandma purple idle01', 'grandma purple throw'], 1: ['grandma yellow idle01', 'grandma yellow throw']}
TEAM = {0: C(196, 170, 255), 1: C(255, 186, 92)}
LANTERN_GLOW = disc_art(.3, (C(255, 246, 214), C(255, 214, 120)))

def lit(spr, mult, extra=None, look=None, car=False, flipped=False):
    """What the actor shader does to a sprite: rgb * light, then the painted lamps and windows glow on their own."""
    out = spr.copy(); rgb = spr[..., :3]
    m = np.asarray(mult) if extra is None else np.asarray(mult) + extra
    if car: rgb_ = rgb + rgb.max(-1, keepdims=True) * look['lift']
    else: rgb_ = rgb
    out[..., :3] = np.minimum(rgb_ * m, 1)
    if car:
        a = spr[..., 3] > .9
        win = a & (np.abs(rgb - WINDOW).max(-1) < .03); hi = a & (rgb.min(-1) > .97)
        k = look['window_k']
        out[win, :3] = lerp(out[win, :3], look['window'], k)
        out[hi, :3] = lerp(out[hi, :3], look.get('shine', look['window'] * .5 + .5), k)
        lampm = a & (np.abs(rgb - LAMPY).max(-1) < .03)
        front = np.zeros_like(a); half = a.shape[0] // 2
        if flipped: front[:half] = True                # the windscreen end is always the bottom of the texture
        else: front[half:] = True
        out[lampm & front, :3] = lerp(out[lampm & front, :3], C(255, 250, 214), look['lamp_k'])
        out[lampm & ~front, :3] = lerp(out[lampm & ~front, :3], C(255, 48, 40), look['lamp_k'])
        if look['rim_k'] > 0:
            # moonlight on the outline: black pixels whose neighbour towards the moon is empty
            al = spr[..., 3] > .5; dx, dy = look['rim_dir']
            sh = np.zeros_like(al); ys, xs = np.mgrid[0:al.shape[0], 0:al.shape[1]]
            yy = np.clip(ys - dy * 2, 0, al.shape[0] - 1); xx = np.clip(xs + dx * 2, 0, al.shape[1] - 1)
            rim = a & (rgb.max(-1) < .1) & ~al[yy, xx]
            out[rim, :3] = lerp(out[rim, :3], look['rim'], look['rim_k'])
    return out

def tail_art():
    a = np.zeros((6, 14, 4), np.float32); a[..., :3] = C(255, 56, 40); a[..., 3] = 1; a[2:4, 2:12, :3] = C(255, 150, 110); return a
TAIL = tail_art()

LAST = {}
def render(look, st, time=0., river=1, want=False):
    g, flags, bushes, rail = GROUND[river]
    nk = look['night']                       # 0..1: how far lamps, headlights and lanterns are on
    L = Light()
    # --- shadows
    sx, sy, sk = look['shadow']              # direction and length per unit of height, strength
    if sk > 0:
        for c, lane, y in st.cars:
            x = LANES[lane] - .46; L.capsule(x + sx * 1.1, y - 2.1 + sy, x + sx * 1.1, y + 2.1 + sy, 2.1, sk)
        for s, x, y in bushes: r = s.shape[0] / 2 / P * .85; L.capsule(x, y - .5, x + sx * 2.4, y - .5 + sy * 2.4, r * .8, sk)
        for t, x, y, f in st.grannies: L.capsule(x, y - 1.9, x + sx * 3.6, y - 1.9 + sy * 3.6, .85, sk)
        for s, x, y in flags: L.capsule(x - 1, y - 1.5, x - 1 + sx * 3.4, y - 1.5 + sy * 3.4, .22, sk)
    # dark pool under every car at night: it sits on the road and stands out from it
    if look.get('contact', 0) > 0:
        for c, lane, y in st.cars: x = LANES[lane]; L.rect(x - 2.75, x + 2.2, y - 4.5, y + 4.5, look['contact'], .5)
    # --- lights
    if look.get('water_k', 0) > 0:
        s = L.box(RIVER_X - 4.4, RIVER_X + 4.4, -27, 27)
        band = 1 - smooth(3.2, 4.2, np.abs(LX[s[1]] - RIVER_X)); L.rgb[s] += (band[None, :, None] * look['water'] * look['water_k'])
    if nk > 0:
        for i, (c, lane, y) in enumerate(st.cars):
            x, d = LANES[lane] - .46, DIRS[lane]
            L.beam(x, y + d * 4.0, d, look['beam_len'], 1.35, look['beam_w'], look['beam'], look['beam_k'] * nk)
            L.pool(x, y - d * 4.6, 2.9, 2.2, look['tail'], look['tail_k'] * nk)
        for i, (x, y) in enumerate(LAMPS):
            if look['lamp_pool_k'] <= 0: break
            L.pool(x, y + .3, look['lamp_rx'], look['lamp_ry'], look['lamp'], look['lamp_pool_k'] * nk)
        L.pool(-.45, -1.3, 6.6, 6., look['lamp'], look['bridge_k'] * nk)
        for s, x, y in flags:
            L.pool(x + .2, y, 4.2, 4.2, TEAM[0] if x > 0 else TEAM[1], look['flag_k'] * nk)
        for t, x, y, f in st.grannies:
            L.pool(x, y - .6, look['granny_r'], look['granny_r'] * .86, lerp(look['lamp'], TEAM[t], look['team_tint']), look['granny_k'] * nk)
        for i, x, y in st.pickups: L.pool(x, y, 4.2, 4.2, C(220, 230, 255), look['pickup_k'] * nk)
    ew = (LX + 48)[None, :, None] / 96
    amb = lerp(look['ground_w'], look['ground_e'], ew) * np.ones((LH, 1, 1))
    q = L.resolve(look['cap'], look['levels'])
    light = amb * lerp(look['shadow_tint'], np.ones(3), L.shadow[..., None]) + q
    img = np.minimum(g * up(light) + up(q) * look['air'], 1) + look['haze']
    LAST['ground'] = img.copy()
    # --- water
    if look['wet_k'] > 0: wet(img, look, st, time)
    if look['moon_k'] > 0: reflection(img, MOON, look['moon_y'], look['moon_k'], C(206, 224, 255), time)
    if look['sun_k'] > 0: reflection(img, SUN, look['sun_y'], look['sun_k'], look['sun_glint'], time, 20)
    if nk > 0 and look['lamp_pool_k'] > 0:
        for i, (x, y) in enumerate(LAMPS):
            if abs(x) > 10: continue
            side = -1 if x < RIVER_X else 1
            for j in range(11):
                wy = round((y - .6 - j * .4) / .2) * .2
                if BRIDGE_Y[0] < wy < BRIDGE_Y[1] or math.sin(time * 3 + j * 2.4 + i) < -.45: continue
                cells = [1, 2, 3, 3, 2, 3, 2, 2, 1, 2, 1][j]
                xx = round((RIVER_X + side * (2.6 - .25 * math.sin(j * 1.9 + time * 1.6))) / .2) * .2
                d = np.ones((2, cells * 4, 4)); d[..., :3] = look['lamp_water']
                blend(img, d, xx, wy, nk * .8 * (1 - j / 12))
    # --- bushes (static, drawn with the ground's light, a little brighter)
    def at(x, y, sample=q):
        j = int(np.clip((27 - y) / .2, 0, LH - 1)); i = int(np.clip((x + 48) / .2, 0, LW - 1)); return sample[j, i]
    def light_on(spr, x, y, base, k):
        r = place(spr, x, y)
        e = np.zeros(spr.shape[:2] + (3,), np.float32)
        if r is not None:
            js, is_ = r[0]; jj = np.arange(js.start, js.stop) // 4; ii = np.arange(is_.start, is_.stop) // 4
            e[r[1]] = q[np.ix_(jj, ii)] * k
        return base + e
    aw = lambda x: lerp(look['actor_w'], look['actor_e'], (x + 48) / 96)
    ag = lambda x: lerp(look['ground_w'], look['ground_e'], (x + 48) / 96)
    for s, x, y in bushes: blend(img, lit(s, light_on(s, x, y, lerp(ag(x), aw(x), .22) * look['bush'], .9)), x, y)
    for s, x, y in flags: blend(img, lit(s, np.minimum(aw(x) + .35 * nk, 1.15)), x, y)
    up_lamps = look['lamps_up']
    if up_lamps > 0:
        for i, (x, y) in enumerate(LAMPS):
            rise = np.clip(up_lamps * 1.6 - (i * 7 % 10) / 10 * .6, 0, 1)
            art = LAMP if nk > .25 else LAMP_OFF
            n = int(round(len(LAMP_ROWS) * rise)) * 2
            if n: blend(img, art[:n], x, y + n / 40)
    # --- cars
    for c, lane, y in st.cars:
        x = LANES[lane]; s = car_sprite(c); d = DIRS[lane]
        if d > 0: s = s[::-1]
        key = dict(look)
        blend(img, lit(s, light_on(s, x, y, aw(x), look['car_gets']), None, key, True, d > 0), x, y)
    # --- grannies, thrown items, pickups
    for t, x, y, f in st.grannies:
        s = sprite('Assets/Sprites/grandma/%s HD.psd' % GSPR[t][f])
        if t == 1: s = s[:, ::-1]
        blend(img, lit(s, lerp(aw(x), look['granny_light'], nk * .8)), x, y)
        arrow = sprite('Assets/Sprites/grandma/arrow %s HD.psd' % ('yellow' if t else 'purple'))
        blend(img, arrow if not t else arrow[:, ::-1], x + (3.4 if t == 0 else -3.4), y + .4)
    if rail: blend(img, lit(rail[0], light_on(rail[0], rail[1], rail[2], lerp(ag(0), aw(0), .5), 1)), rail[1], rail[2])
    for n, x, y in st.shots: blend(img, sprite('Assets/Prefabs/Resources/Sprites/bombs/%s HD.psd' % n, 2), x, y)
    for i, x, y in st.pickups:
        blend(img, sprite('Assets/Resources/Art/Restyle/pickup_base.png', 1.6), x, y)
        blend(img, restyle('pickups_sheet.png', i % 3 * 64, i // 3 * 64, 64, 64, 1.0), x, y)
    # --- air: lamp halo, moths, fireflies
    if nk > 0 and look['lamp_pool_k'] > 0:
        for i, (x, y) in enumerate(LAMPS):
            add(img, HALO, x, y + LAMP_HEAD - .2, look['halo_k'] * nk)
            if look['moths']:
                for m in range(2):
                    a = time * (2.2 + m) + i * 2 + m * 3
                    dot(img, x + math.cos(a) * 1.3, y + LAMP_HEAD + .2 + math.sin(a * 1.7) * .8, C(255, 244, 214), nk)
    if nk > 0 and look['fireflies']:
        rng = np.random.RandomState(11)
        for i in range(look['fireflies']):
            s, bx, by = bushes[i % len(bushes)]
            ph = rng.rand() * 6.28; x = bx + 2.6 * math.sin(time * .5 + ph) + rng.rand() * 2 - 1; y = by + 2 * math.sin(time * .37 + ph * 2)
            k = np.clip(math.sin(time * 1.3 + ph) * 1.6, 0, 1) * nk
            if k > 0: add(img, FLY, x, y, .5 * k); dot(img, x, y, C(222, 255, 140), k)
    img = np.clip(img, 0, 1)
    return (img, q, light) if want else img

def halo(r, col):
    n = int(r * 5); yy, xx = np.mgrid[-n:n + 1, -n:n + 1] / (n + .5); v = np.clip(1 - (xx ** 2 + yy ** 2), 0, 1) ** 2
    q = np.floor(v * 5 + np.tile(BAYER, (n + 1, n + 1))[:2 * n + 1, :2 * n + 1]) / 5
    a = np.zeros((2 * n + 1, 2 * n + 1, 4)); a[..., :3] = col; a[..., 3] = np.clip(q, 0, 1); return a.repeat(4, 0).repeat(4, 1)
HALO = halo(2.6, C(255, 190, 96)); FLY = halo(1.2, C(150, 220, 70))
def dot(img, x, y, c, k):
    d = np.ones((4, 4, 4)); d[..., :3] = c; blend(img, d, round(x * 5) / 5, round(y * 5) / 5, k)

def wet(img, look, st, time):
    """Direction 3: lights smeared downwards in a wet road."""
    rng = np.random.RandomState(5)
    def streak(x, y, col, n, k, w=.9):
        for i in range(n):
            f = i / n; yy = y - i * .4
            off = round(math.sin(i * 1.7 + x + time * 2) * 1.2) * .2
            ww = max(1, int((w * (1 - f * .5)) / .2))
            d = np.ones((4 if i % 3 else 8, ww * 4, 4)); d[..., :3] = col
            r = place(d, x + off, yy)
            if r: img[r[0]] += d[r[1]][..., :3] * k * (1 - f) ** 1.5
    for c, lane, y in st.cars:
        x, d = LANES[lane] - .46, DIRS[lane]
        for tx in (-1.45, 1.45):
            streak(x + tx, y - d * 4.2 - (0 if d > 0 else 0), C(255, 40, 60), 12 if d > 0 else 5, .42 * look['wet_k'], .8)
            streak(x + tx, y + d * 4.2, C(255, 225, 170), 14 if d < 0 else 6, .3 * look['wet_k'], .8)
    for x, y in LAMPS:
        streak(x, y, look['lamp'], 10, .0)

BASE = dict(night=0, shadow=(0, 0, 0), shadow_tint=C(120, 110, 170), contact=0, water=C(40, 90, 190), water_k=0, beam_len=10.5, beam_w=2.75, beam=C(255, 222, 160), beam_k=.5,
            tail=C(255, 40, 40), tail_k=.35, lamp=C(255, 176, 84), lamp_pool_k=.75, lamp_rx=5.2, lamp_ry=7.6, flag_k=.5, granny_r=5., granny_k=.45, team_tint=.5, pickup_k=.3,
            cap=.8, levels=7, haze=np.zeros(3), wet_k=0, moon_k=0, sun_k=0, moon_y=14., sun_y=14., sun_glint=C(255, 214, 120), bridge_k=.3, lift=np.zeros(3), air=.0, bush=np.ones(3), lamp_water=C(255, 190, 96), lamps_up=0, car_gets=.45, granny_light=np.array([.98, .95, 1.]),
            halo_k=.3, moths=0, fireflies=0, window=C(255, 206, 120), window_k=0, lamp_k=0, rim=C(150, 190, 255), rim_k=0, rim_dir=(-1, 1),
            ground_w=np.ones(3), ground_e=np.ones(3), actor_w=np.ones(3), actor_e=np.ones(3))
def look(**k): d = dict(BASE); d.update(k); return d
V = lambda *a: np.array(a, float)
DAY = look()
MOONLIT = look(night=1, ground_w=V(.30, .37, .56), ground_e=V(.30, .37, .56), actor_w=V(.72, .82, 1.02), actor_e=V(.72, .82, 1.02), lamp_pool_k=0, contact=.5, water_k=.28, water=C(90, 150, 230),
               beam=C(225, 232, 255), beam_k=.34, rim_k=.95, moon_k=1, window=C(130, 190, 235), window_k=.6, lamp_k=1, granny_k=.3, team_tint=.2, lamp=C(235, 225, 200), fireflies=9, shadow=(.5, -.35, .45), shadow_tint=V(.45, .45, .55))
LAMPLIT = look(night=1, ground_w=V(.24, .25, .47), ground_e=V(.24, .25, .47), actor_w=V(.74, .76, .98), actor_e=V(.74, .76, .98), contact=.5, water_k=.16, lamps_up=1, window_k=.92, lamp_k=1, rim_k=.8,
               moon_k=.9, moths=1, fireflies=7)
NOIR = look(night=1, ground_w=V(.27, .17, .47), ground_e=V(.17, .20, .50), actor_w=V(.86, .70, 1.), actor_e=V(.72, .76, 1.05), contact=.4, water_k=.25, water=C(160, 50, 190), lamp_pool_k=.6,
            lamp=C(255, 70, 170), lamps_up=0, beam=C(170, 240, 255), beam_k=.35, rim_k=1, rim=C(255, 110, 210), window=C(120, 240, 255), window_k=.85, lamp_k=1, wet_k=1, tail=C(255, 20, 90), tail_k=.5, halo_k=0)

def save(img, name, size=None):
    im = Image.fromarray((np.clip(img, 0, 1) * 255 + .5).astype(np.uint8))
    if size: im = im.resize(size, Image.BOX if size[0] * 2 == W else Image.BILINEAR if size[0] > W // 2 else Image.BOX)
    im.save(name); return im

# ---------------------------------------------------------------- the chosen look, deep night
FINAL = look(night=1, ground_w=V(.22, .23, .44), ground_e=V(.22, .23, .44), actor_w=V(.86, .78, 1.02), actor_e=V(.86, .78, 1.02), contact=.45,
             water_k=.16, lamps_up=1, window_k=.95, window=C(255, 196, 92), shine=C(255, 240, 190), lamp_k=1, rim_k=.85, rim=C(140, 176, 255), moon_k=1, moths=1, fireflies=8,
             lamp=C(255, 178, 104), lamp_pool_k=1.2, lamp_rx=5.0, lamp_ry=7.4, beam=C(255, 212, 116), beam_k=1.05, lift=V(.05, .10, .10), beam_len=12, beam_w=3.2, air=.2, car_gets=.6,
             granny_k=.6, granny_r=5.2, flag_k=.6, bridge_k=.55, cap=1.0, levels=8, bush=V(.95, 1.08, .9), halo_k=.35, tail_k=.5)

# ---------------------------------------------------------------- measuring (WCAG relative luminance, sRGB decoded)
def today(st, river=1):
    """Today's deep night, for comparison: the flat tint and the sprites of DayNightCycle.cs at darkness 0.62."""
    global LAMPS
    g = render(DAY, State(st.cars, [], [], []), river=river)
    LAST['day'] = g
    img = lerp(g, C(13, 20, 66), .62); LAST['ground'] = lerp(GROUND[river][0], C(13, 20, 66), .62)
    beam = restyle('effects_sheet.png', 0, 0, 128, 128); tail = restyle('effects_sheet.png', 256, 0, 128, 128); lan = restyle('effects_sheet.png', 128, 0, 128, 128)
    def scaled(a, s): im = Image.fromarray((a * 255).astype(np.uint8)); n = max(1, int(round(a.shape[0] * s))); return np.asarray(im.resize((n, n), 0)).astype(np.float32) / 255
    bs = 8 / (128 / 20 * 94 / 128); ts = 1 / (6.4 * 52 / 128); ls = 13 / (6.4 * 104 / 128)
    b, tl, ln = scaled(beam, bs), scaled(tail, ts), scaled(lan, ls)
    for c, lane, y in st.cars:
        d, x = DIRS[lane], LANES[lane]
        for fx in (-1.97, 1.02): blend(img, b if d > 0 else b[::-1], x + fx, y + d * (3.34 + 47 / 20 * bs), .55 * .85)
        for fx in (-1.775, .825): blend(img, tl, x + fx, y - d * 3.555, .9 * .85)
    for t, x, y, f in st.grannies: blend(img, ln, x, y, .38 * .85)
    for t, x, y, f in st.grannies:
        s = sprite('Assets/Sprites/grandma/%s HD.psd' % GSPR[t][f]); blend(img, s[:, ::-1] if t else s, x, y)
        a = sprite('Assets/Sprites/grandma/arrow %s HD.psd' % ('yellow' if t else 'purple')); blend(img, a, x + (3.4 if t == 0 else -3.4), y + .4)
    for n, x, y in st.shots: blend(img, sprite('Assets/Prefabs/Resources/Sprites/bombs/%s HD.psd' % n, 2), x, y)
    for i, x, y in st.pickups:
        blend(img, sprite('Assets/Resources/Art/Restyle/pickup_base.png', 1.6), x, y); blend(img, restyle('pickups_sheet.png', i % 3 * 64, i // 3 * 64, 64, 64, 1.0), x, y)
    return np.clip(img, 0, 1)

BODY = dict(blue=C(21, 118, 197), green=C(23, 148, 125), pink=C(250, 167, 233), yellow=C(241, 207, 16))
def car_contrast(img, st, index, ground=None):
    """(mean, worst): the car's paint against the road within 1 unit of it, and against the brightest tenth of that road."""
    c, lane, y = st.cars[index]; x, d = LANES[lane], DIRS[lane]
    s = car_sprite(c); s = s[::-1] if d > 0 else s
    r = place(s, x, y); part = s[r[1]]
    paint = (part[..., 3] > .9) & (np.abs(part[..., :3] - BODY[c]).max(-1) < .02)
    car = lum(img[r[0]][paint]).mean()
    other = np.zeros((H, W), bool)
    for c2, l2, y2 in st.cars:
        s2 = car_sprite(c2); s2 = s2[::-1] if DIRS[l2] > 0 else s2; q = place(s2, LANES[l2], y2)
        if q: other[q[0]] |= s2[q[1]][..., 3] > .1
    from scipy.ndimage import binary_dilation
    me = np.zeros((H, W), bool); me[r[0]] = part[..., 3] > .1
    ys, xs = np.where(me); box = (slice(max(0, ys.min() - 24), ys.max() + 24), slice(max(0, xs.min() - 24), xs.max() + 24))
    ring = np.zeros_like(me); ring[box] = binary_dilation(me[box], iterations=20)
    ring &= ~other & (np.abs(GROUND[1][0] - ROAD).max(-1) < .02)
    gl = lum((LAST['ground'] if ground is None else ground)[ring]); gl = gl[~np.isnan(gl)]
    return contrast(car, gl.mean()), contrast(car, np.sort(gl)[-max(1, len(gl) // 10):].mean())

# ---------------------------------------------------------------- the whole day: key looks over t, smoothstep in between
def key(**k): d = dict(FINAL); d.update(night=0, lamps_up=0, moon_k=0, sun_k=0, window_k=0, lamp_k=0, rim_k=0, contact=0, water_k=0, lift=np.zeros(3), haze=np.zeros(3),
                                        shadow=(0, 0, 0), shadow_tint=V(.60, .52, .80), bush=np.ones(3)); d.update(k); return d
K_DAY = key(ground_w=V(1, 1, 1), ground_e=V(1, 1, 1), actor_w=V(1, 1, 1), actor_e=V(1, 1, 1), shadow=(1.0, -.2, 0), sun_y=-5.)
K_DAY2 = dict(K_DAY, sun_y=8., shadow=(-1.0, -.2, 0))
K_GOLD = key(ground_w=V(1.13, .95, .90), ground_e=V(.98, .82, .92), actor_w=V(1.14, 1., .88), actor_e=V(1.02, .92, .95), haze=V(.035, .005, .01), shadow=(1.7, -.3, .8), shadow_tint=V(.62, .55, .86),
             sun_k=1, sun_y=-13., sun_glint=C(255, 216, 120))
K_ROSE = key(ground_w=V(.98, .73, .84), ground_e=V(.62, .50, .80), actor_w=V(1.1, .86, .88), actor_e=V(.96, .80, .98), haze=V(.05, .005, .04), shadow=(2.6, -.4, .55), shadow_tint=V(.56, .50, .86), night=.3, lamps_up=.75,
             sun_k=1, sun_y=-21., sun_glint=C(255, 150, 130), window_k=.6, lamp_k=.6, rim_k=.2, rim=C(255, 170, 160), contact=.2, lift=V(.04, .08, .08))
K_DUSK = key(ground_w=V(.56, .44, .68), ground_e=V(.32, .29, .56), actor_w=V(1.0, .80, .96), actor_e=V(.90, .78, 1.02), haze=V(.035, .0, .04), shadow=(2.8, -.4, 0), night=.75, lamps_up=1, sun_k=0, sun_y=-26., moon_y=24., sun_glint=C(255, 130, 140),
             window_k=.95, lamp_k=1, rim_k=.6, rim=C(240, 150, 200), contact=.35, lift=V(.04, .08, .08), water_k=.1, water=C(150, 60, 140))
K_NIGHT0 = dict(FINAL, moon_y=21., rim=FINAL['rim']); K_NIGHT1 = dict(FINAL, moon_y=-19.)
K_PRE = key(ground_w=V(.36, .38, .62), ground_e=V(.62, .48, .68), actor_w=V(.88, .82, 1.04), actor_e=V(1., .86, .98), haze=V(.02, .015, .045), night=.6, lamps_up=1, window_k=.8, lamp_k=1, rim_k=.6, rim=C(255, 170, 190),
            contact=.3, lift=V(.04, .09, .09), moon_k=0, moon_y=-22., sun_y=22., water_k=.1, water=C(90, 80, 170), shadow=(-2.6, -.4, 0), sun_glint=C(255, 180, 170))
K_DAWN = key(ground_w=V(.76, .74, .96), ground_e=V(1.10, .86, .84), actor_w=V(.94, .90, 1.04), actor_e=V(1.10, .96, .92), haze=V(.04, .025, .045), night=.12, lamps_up=.6, shadow=(-1.9, -.3, .6), shadow_tint=V(.62, .62, .92),
             sun_k=1, sun_y=15., sun_glint=C(255, 206, 170), window_k=.3, lamp_k=.3, lift=V(.03, .07, .07))
KEYS = [(0., K_DAY), (.13, K_DAY), (.22, K_GOLD), (.29, K_ROSE), (.35, K_DUSK), (.42, K_NIGHT0), (.74, K_NIGHT1), (.80, K_PRE), (.87, K_DAWN), (.95, K_DAY2), (1., K_DAY2)]
def at(t):
    t %= 1.
    for (t0, a), (t1, b) in zip(KEYS, KEYS[1:]):
        if t0 <= t <= t1:
            f = (t - t0) / (t1 - t0); s = f if a.get('moon_k', 0) == 1 == b.get('moon_k', 0) else f * f * (3 - 2 * f)
            out = {}
            for k in a:
                va, vb = a[k], b[k]
                if isinstance(va, tuple): out[k] = tuple(lerp(np.array(va, float), np.array(vb, float), s)) if k == 'shadow' else va
                elif isinstance(va, (np.ndarray, float, int)): out[k] = lerp(va, vb, s)
                else: out[k] = va
            out['levels'] = a['levels']; out['fireflies'] = int(FINAL['fireflies']); out['moths'] = 1
            return out
