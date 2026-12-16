"""Draws the character art of the six grannies. Run from the repo root: python3 Docs~/characters/art.py

Writes the overlay atlas (one sprite per character and body sprite), the signs, their .meta, and the
menu portraits. One pixel here is one art pixel: two pixels of the 90 px body sprites. Coordinates are
those of the 45x45 art grid of a body sprite, from its top left. An add-on may reach outside that grid.
Where her head and hands are is measured in each body sprite, so the add-ons follow the pose.
"""
from pathlib import Path
import hashlib
from PIL import Image, ImageDraw

BODIES = 'Assets/Sprites/grandma/grandma %s %s HD.psd'
PITCH = 'Assets/Resources/Art/Crossing/Pitch.png'
ATLAS = Path('Assets/Resources/Art/Characters/Overlays.png')
PORTRAITS = Path('Assets/WebGLTemplates/GrannyOnline/Grannies.png')
WHO = ['Shoshana', 'Zelda', 'Rosa', 'Pnina', 'Mazal', 'Tzipora']  # the order of GrannyCharacter
COLORS = ['purple', 'yellow']
POSES = ['idle01', 'idle02', 'throw', 0, 1, 2, 3, 4, 5]
N, M = 45, 14  # art pixels in a body sprite, room around it for add-ons
PPU = 10       # the bodies have 20 pixels per unit and two pixels per art pixel
INK = (0, 0, 0, 255)


def body_name(color, pose):
    """What Unity calls the sprite: the file name of a single sprite, the slice name in Pitch.png."""
    return f'{color}_throw_{pose}' if isinstance(pose, int) else f'grandma {color} {pose} HD'


def body(color, pose):
    """The body sprite, 90x90."""
    if isinstance(pose, int):
        x, y = pose * 90, COLORS.index(color) * 90
        return Image.open(PITCH).convert('RGBA').crop((x, y, x + 90, y + 90))
    return Image.open(BODIES % (color, pose)).convert('RGBA')


class Pose:
    """One body sprite, and how far its head and hands are from those of purple idle01."""

    def __init__(self, color, pose):
        self.color = color
        self.art = body(color, pose).resize((N, N), 0)
        lens = self.find(lambda p: p == (181, 222, 255, 255), (12, 10, 36, 26))
        back = self.find(self.is_skin, (0, 28, 14, 40))
        self.head = lens[0] - 22, lens[1] - 17
        self.back = back[0] - 6, back[1] - 32
        low = self.find(self.is_skin, (32, 30, 45, 40))
        high = self.find(self.is_skin, (32, 14, 40, 30)) if lens[0] == 20 else None
        self.throwing = lens[0] == 20  # her head is further back only while she throws
        hand = high or low
        self.front = (hand[0] - 34, hand[1] - 19) if self.throwing else (hand[0] - 33, hand[1] - 33)

    @staticmethod
    def is_skin(p):
        return p[:3] in ((255, 239, 210), (254, 233, 196), (225, 192, 150))

    def find(self, test, area):
        hit = [(x, y) for y in range(area[1], area[3]) for x in range(area[0], area[2]) if test(self.art.getpixel((x, y)))]
        return (min(x for x, _ in hit), min(y for _, y in hit)) if hit else None

    @property
    def dress(self):
        return self.art.getpixel((15, 39))

    @property
    def skin(self):
        """Her light and shaded skin colours."""
        return (self.art.getpixel((self.back[0] + 7, self.back[1] + 33)), (225, 192, 150, 255))


class Draw:
    """Draws in art coordinates, shifted by the place the add-on follows."""

    def __init__(self, image, at=(0, 0)):
        self.image, self.at = image, at
        self.pen = ImageDraw.Draw(image)

    def r(self, x0, y0, x1, y1, c):
        x, y = self.at[0] + M, self.at[1] + M
        self.pen.rectangle((x0 + x, y0 + y, x1 + x, y1 + y), fill=c)

    def box(self, x0, y0, x1, y1, c, hi=None, lo=None):
        self.r(x0 + 1, y0, x1 - 1, y1, INK)
        self.r(x0, y0 + 1, x1, y1 - 1, INK)
        self.r(x0 + 1, y0 + 1, x1 - 1, y1 - 1, c)
        if hi: self.r(x0 + 1, y0 + 1, x1 - 1, y0 + 1, hi)
        if lo: self.r(x0 + 1, y1 - 1, x1 - 1, y1 - 1, lo)

    def clear(self, x0, y0, x1, y1):
        self.r(x0, y0, x1, y1, (0, 0, 0, 0))

    def outline(self, ink=INK):
        """A one pixel line around everything drawn so far, with open corners like the bodies have."""
        im, px = self.image, self.image.copy().load()
        w, h = im.size
        for y in range(h):
            for x in range(w):
                if px[x, y][3] == 0 and any(0 <= a < w and 0 <= b < h and px[a, b][3] for a, b in
                                            ((x - 1, y), (x + 1, y), (x, y - 1), (x, y + 1))):
                    im.putpixel((x, y), ink)


def cane(image, p):
    """The tip stays on the ground and the grip goes with her hand, so she leans on it."""
    wood, light, dark = '#a0622d', '#cf9152', '#7a4520'
    lean, x = p.back[0] - (p.color == 'yellow' and not p.throwing), (p.color == 'yellow' and not p.throwing)
    d = Draw(image, (x + lean, 0))
    d.r(1, 26, 7, 27, wood); d.r(1, 28, 1, 29, wood); d.r(2, 26, 6, 26, light)
    for y in range(28, 44):  # the shaft bends from the grip to the tip in single steps
        done = min(abs(lean), max(0, (y - 34) * (abs(lean) + 1) // 10)) * (-1 if lean > 0 else 1)
        d.r(6 + done, y, 7 + done, y, wood); d.r(6 + done, y, 6 + done, y, light)
    d.outline()
    tip = Draw(image, (x, 0)); tip.r(5, 44, 8, 44, INK); tip.r(6, 43, 7, 43, dark)
    d = Draw(image, p.back)
    d.clear(5, 31, 10, 36)  # her own hand shows in front of the shaft


def shades(image, p):
    d = Draw(image, p.head)
    d.r(15, 17, 20, 17, INK)
    for x in (21, 27):
        d.r(x - 1, 15, x + 5, 20, INK)
        d.r(x, 16, x + 4, 19, '#1f1d3a')
        d.r(x + 1, 16, x + 1, 17, '#ff5fb0'); d.r(x + 2, 16, x + 2, 16, '#ffb3dc')
    d.r(20, 15, 32, 15, '#ff5fb0')


def bag(image, p):
    main, hi, lo = ('#ffef13', '#fff98a', '#efc50f') if p.color == 'purple' else ('#b0a7da', '#d6d0f2', '#8f86bd')
    skin, shade = p.skin
    # The same bag and grip both times. She throws with a longer arm, which keeps the sleeve clear of the bag.
    # While she waits the bag rests on the ground, and its handle gives way when her head comes down.
    d = Draw(image, p.front if p.throwing else (p.front[0], 0))
    nod = 0 if p.throwing else p.head[1]
    x, y, hand = (33, 21, 36) if p.throwing else (18, 31, 33)
    if p.throwing:
        d.box(33, 18, 39, 23, p.dress)
        d.r(33, 22, 35, 23, p.dress)  # open towards her sleeve
        d.r(32, 20, 32, 21, INK)
    d.r(x + 6, y - 5 + nod, x + 17, y - 4 + nod, INK)
    d.r(x + 6, y - 4 + nod, x + 8, y + 1, INK); d.r(x + 15, y - 4 + nod, x + 17, y + 1, INK)
    sheen = '#7a749c'  # or the handle would be lost against a dark road
    d.r(x + 7, y - 5 + nod, x + 16, y - 5 + nod, sheen); d.r(x + 7, y - 4 + nod, x + 7, y, sheen); d.r(x + 16, y - 4 + nod, x + 16, y, sheen)
    d.box(x, y, x + 22, y + 13, main, hi, lo)
    d.r(x + 1, y + 5, x + 21, y + 5, INK)
    d.r(x + 9, y + 3, x + 13, y + 7, INK); d.r(x + 10, y + 4, x + 12, y + 6, '#ffffff')
    d.r(x + 2, y + 9, x + 20, y + 9, lo)
    d.box(hand, y - 3, hand + 5, y + 2, skin, lo=shade)


def helmet(image, p):
    main, hi, lo = '#e23b3b', '#ff8a7a', '#a82020'
    d = Draw(image, p.head)
    rows = [(19, 29), (17, 31), (15, 33), (14, 34), (13, 35), (13, 35), (12, 35), (12, 35)]
    d.r(19, 4, 29, 4, INK)
    for k, (a, b) in enumerate(rows): d.r(a - 1, 5 + k, b + 1, 5 + k, INK)
    for k, (a, b) in enumerate(rows):
        d.r(a, 5 + k, b, 5 + k, main)
        if k > 3: d.r(a, 5 + k, a + 3, 5 + k, lo)
    d.r(23, 5, 25, 12, '#ffffff'); d.r(28, 6, 30, 7, hi)
    d.r(11, 13, 38, 15, INK); d.r(12, 14, 37, 14, lo)
    d.r(17, 16, 17, 25, INK); d.r(18, 25, 22, 26, INK)


def rollers(image, p):
    main, hi, lo = '#ff86c2', '#ffc4e2', '#d94f93'
    d = Draw(image, p.head)
    for x, y in ((8, 9), (10, 1), (19, 3), (27, 7)):
        d.box(x, y, x + 8, y + 6, main, hi, lo)
        for k in (2, 4, 6): d.r(x + k, y + 2, x + k, y + 4, lo)


ADD = dict(Zelda=cane, Rosa=shades, Pnina=bag, Mazal=helmet, Tzipora=rollers)


def overlay(who, color, pose):
    """The add-on on a canvas with M free art pixels around the body's grid. None for Shoshana."""
    if who not in ADD: return None
    image = Image.new('RGBA', (N + 2 * M,) * 2)
    ADD[who](image, Pose(color, pose))
    return image


def portraits():
    """Six columns by two rows of 48x48: purple looks right, yellow looks left."""
    sheet = Image.new('RGBA', (48 * 6, 48 * 2))
    for row, (color, pose) in enumerate((('purple', 'idle01'), ('yellow', 'idle02'))):
        for col, who in enumerate(WHO):
            full = Image.new('RGBA', (N + 2 * M,) * 2)
            art = body(color, pose).resize((N, N), 0)
            art.putalpha(art.getchannel('A').point(lambda a: 255 if a > 127 else 0))
            full.paste(art, (M, M))
            add = overlay(who, color, pose)
            if add: full.alpha_composite(add)
            left = M - 3 + (color == 'yellow')  # the yellow sprite stands one art pixel further
            cell = full.crop((left, M - 2, left + 48, M + 46))
            box = full.getbbox()
            assert box[0] >= left and box[1] >= M - 2 and box[2] <= left + 48 and box[3] <= M + 46, (who, color, box)
            if row: cell = cell.transpose(Image.Transpose.FLIP_LEFT_RIGHT)
            sheet.paste(cell, (col * 48, row * 48))
    return sheet


# Each sign is one or more layers, drawn back to front at (x, y).
SIGNS = dict(
    Zelda=[(0, 0, """
.LLLL.
LWWWWW
LW..LW
DD..LW
....LW
....LW
....LW
....LW
....LW
....LW
....LW
....LW
....DD
"""), (6, 1, """
....YYY
...YYY.
..YYY..
.YYYYYY
....YY.
...YY..
..YY...
..Y....
""")],
    Pnina=[(0, 0, """
..yyyy..
..y..y..
yyyyyyyy
YYYYYYYY
KKKwwKKK
YYYwwYYY
YYYYYYYY
oooooooo
"""), (7, 3, """
..pppp..
..p..p..
pppppppp
PPPPPPPP
KKKwwKKK
PPPwwPPP
PPPPPPPP
qqqqqqqq
""")],
    Mazal=[(0, 0, """
.....RwwRRR....
...RRRwwRRhhR..
..RRRRwwRRRhhR.
.rRRRRwwRRRRRR.
.rRRRRwwRRRRRR.
.rrRRRwwRRRRRR.
.rrRRRwwRRRRRR.
KKKKKKKKKKKKKKK
hhhhhhhhhhhhhhh
""")])
SIGN_COLORS = dict(
    W='#c07a35', L='#f0b264', D='#8a4f20',  # wood
    Y='#ffe71c', y='#fff9a0', o='#efb50f', P='#b0a7da', p='#dcd6f6', q='#8378b8',  # bags in both teams' colours
    R='#ee4040', h='#ffa394', r='#b82626', w='#ffffff', K='#17132b')


def sign(who):
    """Her power is ready: the thing itself, outlined dark with a pale rim, on no disc or star."""
    image = Image.new('RGBA', (40, 40))
    for left, top, rows in SIGNS[who]:
        layer = Image.new('RGBA', image.size)
        for y, row in enumerate(rows.split()):
            for x, c in enumerate(row):
                if c != '.': layer.putpixel((left + x + 2, top + y + 2), tuple(bytes.fromhex(SIGN_COLORS[c][1:])) + (255,))
        Draw(layer).outline((23, 19, 43, 255))
        image.alpha_composite(layer)
    Draw(image).outline((255, 250, 225, 255))
    return image.crop(image.getbbox())


def slices():
    """Every overlay: (name, cropped art, pivot in its art pixels from the bottom left)."""
    out = []
    for who in ADD:
        for color in COLORS:
            for pose in POSES:
                full = overlay(who, color, pose)
                x0, y0, x1, y1 = full.getbbox()
                middle = M + N / 2  # where the body sprite's own pivot is
                out.append((f'{who} {body_name(color, pose)}', full.crop((x0, y0, x1, y1)), (middle - x0, y1 - middle)))
    for who in SIGNS:
        s = sign(who)
        out.append((f'{who} sign', s, (s.width / 2, s.height / 2)))
    return out


def atlas(parts, width=128, gap=2):
    """Packs the sprites in rows. Poses with the same art share one place, each with its own pivot."""
    unique = {}
    for _, art, _ in parts: unique.setdefault((art.size, art.tobytes()), art)
    places, x, y, row = {}, gap, gap, 0
    for key, art in sorted(unique.items(), key=lambda i: (-i[1].height, -i[1].width)):
        if x + art.width + gap > width: x, y, row = gap, y + row + gap, 0
        places[key] = (x, y)
        x, row = x + art.width + gap, max(row, art.height)
    sheet = Image.new('RGBA', (width, -(-(y + row + gap) // 4) * 4))
    for key, art in unique.items(): sheet.paste(art, places[key])
    return sheet, [(name, *places[(art.size, art.tobytes())], *art.size, pivot) for name, art, pivot in parts]


def guid(path):
    return hashlib.md5(('granny characters ' + path.name).encode()).hexdigest()


def atlas_meta(height, rects):
    """Cues.png.meta with our sprites, our scale and our guid."""
    meta = Path('Assets/Resources/Art/Crossing/Cues.png.meta').read_text()
    head, rest = meta.split('    sprites:\n')
    tail = '    outline: []\n' + rest.split('\n    outline: []\n')[1].split('    nameFileIdTable:\n')[0]
    end = rest[rest.index('  spritePackingTag:'):]
    lines = head.split('\n')
    lines[1] = 'guid: ' + guid(ATLAS)
    head = '\n'.join(lines).replace('spritePixelsToUnits: 20', f'spritePixelsToUnits: {PPU}')
    assert f'spritePixelsToUnits: {PPU}' in head and 'filterMode: 0' in head and 'textureCompression: 1' not in head
    body, names = '', ''
    for i, (name, x, y, w, h, (px, py)) in enumerate(rects):
        number = 21300000 + 2 * i
        names += f'      {name}: {number}\n'
        body += f"""    - serializedVersion: 2
      name: {name}
      rect:
        serializedVersion: 2
        x: {x}
        y: {height - y - h}
        width: {w}
        height: {h}
      alignment: 9
      pivot: {{x: {px / w:.9g}, y: {py / h:.9g}}}
      border: {{x: 0, y: 0, z: 0, w: 0}}
      outline: []
      physicsShape: []
      tessellationDetail: 0
      bones: []
      spriteID: {hashlib.md5(name.encode()).hexdigest()}
      internalID: {number}
      vertices: []
      indices:
      edges: []
      weights: []
"""
    return head + '    sprites:\n' + body + tail + '    nameFileIdTable:\n' + names + end


def save(image, path):
    path.parent.mkdir(parents=True, exist_ok=True)
    image.save(path, optimize=True)


def main():
    save(portraits(), PORTRAITS)
    cards = Path(str(PORTRAITS.with_name('Cards.png')) + '.meta').read_text()
    Path(str(PORTRAITS) + '.meta').write_text(cards.replace('69458c24cc894545964f6750db5b2181', guid(PORTRAITS)))

    sheet, rects = atlas(slices())
    save(sheet, ATLAS)
    Path(str(ATLAS) + '.meta').write_text(atlas_meta(sheet.height, rects))
    folder = Path('Assets/Resources/Art/Crossing.meta').read_text().split('\n')
    folder[1] = 'guid: ' + guid(ATLAS.parent)
    Path(str(ATLAS.parent) + '.meta').write_text('\n'.join(folder))


if __name__ == '__main__':
    main()
