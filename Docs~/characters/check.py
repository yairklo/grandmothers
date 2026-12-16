"""Checks the character art the way Unity draws it. Run from the repo root: python3 Docs~/characters/check.py

Everything comes from the .meta files (pixels per unit, rect, pivot), not from art.py: each overlay is put on
its body sprite at the same transform, plain and with flipX, and then compared with the art. Writes poses.png.
"""
from pathlib import Path
import re
import sys
import numpy as np
from PIL import Image, ImageDraw

sys.dont_write_bytecode = True
import art

SCALE = 20  # screen pixels per world unit for the comparison: one per pixel of the body sprites
SPAN = 160  # 8 world units, the transform in the middle


def sprites(path, meta_path=None):
    """name -> (pixels, pivot in pixels from the bottom left, pixels per unit), as Unity's importer reads them."""
    meta = Path(str(path) + '.meta').read_text()
    number = lambda key: int(re.search(rf'^  {key}: (-?\d+)', meta, re.M)[1])
    image = np.array(Image.open(path).convert('RGBA'))
    h, ppu = image.shape[0], number('spritePixelsToUnits')
    assert number('filterMode') == 0 if re.search(r'^  filterMode', meta, re.M) else 'filterMode: 0' in meta
    assert max(image.shape[:2]) <= number('maxTextureSize'), path

    def pivot(alignment, x, y):
        assert alignment in (0, 9), path  # the middle, or a custom point
        return (0.5, 0.5) if alignment == 0 else (x, y)

    if number('spriteMode') == 1:
        x, y = map(float, re.search(r'^  spritePivot: {x: (.+), y: (.+)}', meta, re.M).groups())
        x, y = pivot(number('alignment'), x, y)
        return {Path(path).name.rsplit('.', 1)[0]: (image, (x * image.shape[1], y * h), ppu)}
    found = {}
    for part in re.findall(r'    - serializedVersion: 2\n      name: .+?weights: \[\]', meta, re.S):
        get = lambda key: float(re.search(rf'^ +{key}: (-?[\d.]+)$', part, re.M)[1])
        name = re.search('name: (.+)', part)[1]
        x, y, w, ht = (int(get(k)) for k in ('x', 'y', 'width', 'height'))
        assert 0 <= x and x + w <= image.shape[1] and 0 <= y and y + ht <= h, name
        px, py = pivot(int(get('alignment')), *map(float, re.search(r' pivot: {x: (.+), y: (.+)}', part).groups()))
        found[name] = image[h - y - ht:h - y, x:x + w], (px * w, py * ht), ppu
    return found


def draw(sprite, flip, scale=SCALE, span=SPAN):
    """What a camera sees of a SpriteRenderer at the origin: the sprite's pixel under the middle of each screen pixel."""
    pixels, (px, py), ppu = sprite
    middle = (np.arange(span) + 0.5 - span / 2) / scale
    col = np.floor((-middle if flip else middle) * ppu + px + 1e-6).astype(int)
    row = np.floor(pixels.shape[0] - (-middle * ppu + py) + 1e-6).astype(int)
    out = np.zeros((span, span, 4), np.uint8)
    good = np.ix_((row >= 0) & (row < pixels.shape[0]), (col >= 0) & (col < pixels.shape[1]))
    out[good] = pixels[np.ix_(row[(row >= 0) & (row < pixels.shape[0])], col[(col >= 0) & (col < pixels.shape[1])])]
    return Image.fromarray(out)


def main():
    bodies = sprites(art.PITCH)
    for color in art.COLORS:
        for pose in art.POSES[:3]: bodies.update(sprites(art.BODIES % (color, pose)))
    overlays = sprites(art.ATLAS)
    guids = re.findall(r'^guid: (\w+)', '\n'.join(p.read_text(errors='ignore') for p in Path('Assets').rglob('*.meta')), re.M)
    assert len(guids) == len(set(guids)), 'two files share a guid'
    assert len(overlays) == 5 * 2 * 9 + 3 and max(abs(v - round(v)) for s in overlays.values() for v in (2 * s[1][0], 2 * s[1][1])) < 1e-5

    sheet_art = {}
    for color in art.COLORS:
        for pose in art.POSES:
            name = art.body_name(color, pose)
            plain = draw(bodies[name], False)
            grid = art.Pose(color, pose)
            for who in art.WHO:
                over = overlays.get(f'{who} {name}')
                assert (over is None) == (who == 'Shoshana')
                for flip in (False, True):
                    seen = draw(bodies[name], flip)
                    if over: seen.alpha_composite(draw(over, flip))
                    # The art as it was drawn: the body in the middle, two screen pixels to an art pixel.
                    want = Image.new('RGBA', (SPAN, SPAN)); want.paste(art.body(color, pose), (35, 35))
                    add = art.overlay(who, color, pose)
                    if add:
                        add = add.resize((add.width * 2,) * 2, 0); corner = 35 - 2 * art.M
                        want.alpha_composite(add, (corner, corner))
                    if flip: want = want.transpose(Image.Transpose.FLIP_LEFT_RIGHT)
                    assert seen.tobytes() == want.tobytes(), (who, name, flip)
                    sheet_art[who, color, pose, flip] = seen
                # The add-ons hide what they replace, in every pose.
                if over:
                    a, b = np.array(draw(over, False)), np.array(plain)
                    covered = a[..., 3] == 255
                    lens = (b[..., :3] == (181, 222, 255)).all(-1) & (b[..., 3] == 255)
                    if who == 'Rosa': assert covered[lens].all(), name
                    elif who in ('Zelda', 'Tzipora', 'Mazal'): assert not covered[lens].any(), (who, name)
                    if who == 'Pnina':
                        small = [(252, 249, 27), (252, 233, 27)] if color == 'purple' else [(177, 169, 219), (148, 141, 187)]
                        near = np.zeros((SPAN, SPAN), bool)
                        x, y = grid.front
                        x, y = (x + 33, y + 23) if grid.throwing else (x + 23, y + 35)
                        near[35 + 2 * y:35 + 2 * (y + 7), 35 + 2 * x:35 + 2 * (x + 12)] = True
                        bag = near & (b[..., 3] == 255) & np.any([(b[..., :3] == c).all(-1) for c in small], 0)
                        assert bag.sum() > 100 and covered[bag].all(), (name, bag.sum(), covered[bag].sum())
    print('%d overlays line up with their bodies, plain and flipped' % (len(overlays) - 3))
    for path in (art.ATLAS, art.PORTRAITS): print(path, Image.open(path).size, path.stat().st_size, 'bytes')
    preview(sheet_art, overlays)


def night(image):
    """About what NightActor.shader does to a granny in deep night: mostly her own light."""
    a = np.array(image).astype(float)
    a[..., :3] *= np.array((0.98, 0.95, 1.0)) * 0.8 + np.array((0.36, 0.42, 0.72)) * 0.2
    return Image.fromarray(a.clip(0, 255).astype(np.uint8))


def preview(seen, overlays):
    """Every pose on grass, road and night: purple as she is, yellow mirrored, as in the game. Below, real sizes and the signs."""
    cell, high, gap = 124, 112, 16
    side = cell * len(art.POSES)
    grounds = [('#9bcf52', False), ('#6b6c6f', False), ('#151b34', True)]
    strip = 212
    sheet = Image.new('RGB', (side * 2 + gap, 15 * high + strip), '#22252b')
    for col, color in enumerate(art.COLORS):
        for row in range(15):
            (back, dark), who = grounds[row // 5], list(art.ADD)[row % 5]
            x, y = col * (side + gap), row * high
            sheet.paste(back, (x, y, x + side, y + high))
            for j, pose in enumerate(art.POSES):
                im = seen[who, color, pose, color == 'yellow']
                if dark: im = night(im)
                left = 24 if color == 'purple' else SPAN - 24 - cell
                im = im.crop((left, 24, left + cell, 24 + high))
                sheet.paste(im, (x + j * cell, y), im)
    wide = (side * 2 + gap) // 3
    for n, (back, dark) in enumerate(grounds):
        x, y = n * wide, 15 * high
        sheet.paste(back, (x, y, x + wide + gap, y + strip))
        # The game shows 54 units of height: 20, 12 and 8 pixels per unit are screens 1080, 648 and 432 px high.
        for per_unit, top in ((20, 4), (12, 108), (8, 170)):
            size = SPAN * per_unit // 20
            at = x + 4
            for who in art.WHO:
                im = seen[who, 'purple' if len(who) % 2 else 'yellow', 'idle01', len(who) % 2 == 0]
                if dark: im = night(im)
                im = im.resize((size, size), Image.Resampling.BOX).crop((size // 8, size // 5, size * 7 // 8, size * 4 // 5))
                sheet.paste(im, (at, y + top), im)
                if f'{who} sign' in overlays:
                    s = Image.fromarray(overlays[f'{who} sign'][0])
                    s = s.resize((s.width * per_unit // 10, s.height * per_unit // 10), Image.Resampling.BOX)
                    sheet.paste(s, (at + im.width - s.width // 2, y + top), s)
                at += im.width + (6 if per_unit > 12 else 14)
    sheet.save(Path(__file__).with_name('poses.png'), optimize=True)


if __name__ == '__main__':
    main()
