"""Draws directions.png, final-board.png, cycle.gif and prints the measured numbers.  python3 boards.py [measure|boards|gif]"""
import sys
from nightmock import *
from PIL import ImageDraw, ImageFont, features
F = lambda n, b=True: ImageFont.truetype('/usr/share/fonts/truetype/dejavu/DejaVuSans%s.ttf' % ('-Bold' if b else ''), n)
def heb(s):
    if features.check('raqm'): return s
    import re
    return re.sub(r'[0-9A-Za-z:.%]+', lambda m: m.group(0)[::-1], s)[::-1].translate(str.maketrans('()', ')('))
def pil(img, size): return Image.fromarray((np.clip(img, 0, 1) * 255 + .5).astype(np.uint8)).resize(size, Image.BOX if W % size[0] == 0 else Image.BILINEAR, reducing_gap=None)
INK, SUB, BG = (244, 240, 255), (176, 170, 205), (17, 16, 30)
def title(d, xr, y, big, small=None):
    d.text((xr, y), heb(big), font=F(26), fill=INK, anchor='ra')
    if small: d.text((xr, y + 34), heb(small), font=F(17, False), fill=SUB, anchor='ra')
def store(im, name): im.save(OUT + name, optimize=True); print(name, im.size, os.path.getsize(OUT + name) // 1024, 'KB')
TIMES = [(.05, 'יום', 'בדיוק המשחק המקורי, בלי שום שינוי'), (.22, 'שעת זהב', 'צללים ארוכים, השמש משתקפת בנהר'), (.31, 'דמדומים', 'ורוד וסגול, הפנסים נדלקים אחד אחד'),
         (.50, 'לילה עמוק', 'האיים חמים, הכביש קר, ירח בנהר'), (.87, 'זריחה', 'אור אפרסק ממזרח, הפנסים כבים')]
def boards():
    a, g = 960, 30
    im = Image.new('RGB', (a * 2 + g * 3, 100 + 3 * (540 + 90)), BG); d = ImageDraw.Draw(im)
    title(d, im.width - g, 24, 'לילה ב-Granny Crossing: שלושה כיוונים')
    items = [(today(HERO), 'היום', 'שכבה כחולה אחידה, אלומות שמסתירות מכוניות'), (render(MOONLIT, HERO, 1.), '1. אור ירח', 'שקט וקריא, אבל קר, והאיים לא מסמנים שבטוח שם'),
             (render(FINAL, HERO, 1.), '2. פנסי רחוב וירח (נבחר)', 'אי בטוח הוא חם, כביש מסוכן הוא קר'), (render(NOIR, HERO, 1.), '3. ניאון אחרי הגשם', 'מרשים בתמונה, אבל זר לציור המקורי ועמוס')]
    for i, (p, b, s) in enumerate(items):
        x, y = g + (1 - i % 2) * (a + g), 90 + i // 2 * 640
        im.paste(pil(p, (960, 540)), (x, y)); title(d, x + a, y + 548, b, s)
    store(im.crop((0, 0, im.width, 90 + 2 * 640)), 'directions.png')
    im = Image.new('RGB', (a * 2 + g * 3, 90 + 3 * 640), BG); d = ImageDraw.Draw(im)
    title(d, im.width - g, 24, 'הכיוון הנבחר לאורך היממה')
    for i, (t, b, s) in enumerate(TIMES):
        x, y = g + (1 - i % 2) * (a + g), 90 + i // 2 * 640
        im.paste(pil(render(at(t), HERO, 1.), (960, 540)), (x, y)); title(d, x + a, y + 548, b, s)
    x, y = g, 90 + 2 * 640
    ph = pil(render(at(.5), STRESS, 1.), (588, 331)); px, py = x + (a - 844) // 2, y + 75
    d.rectangle((px, py, px + 844, py + 390), fill=(0, 0, 0)); im.paste(ph, (px + 128, py + 30))
    title(d, x + a, y + 548, 'טלפון 844x390, גודל אמיתי', 'מקרה עומס: 16 מכוניות ו-8 סבתות')
    store(im, 'final-board.png')
    im = Image.new('RGB', (a * 2 + g * 3, 90 + 640), BG); d = ImageDraw.Draw(im)
    title(d, im.width - g, 24, 'לילה עמוק: לפני ואחרי')
    for i, (p, b, s) in enumerate([(today(HERO), 'היום', 'מכונית כחולה מול הכביש: 1.2 עד 1.6'), (render(at(.5), HERO, 1.), 'החדש', 'מכונית כחולה מול הכביש: 2.2 ומעלה')]):
        x = g + (1 - i) * (a + g); im.paste(pil(p, (960, 540)), (x, 90)); title(d, x + a, 638, b, s)
    store(im, 'before-after.png')
    store(pil(render(at(.5), HERO, 1.), (1920, 1080)), 'deep-night-1920.png')
def measure():
    for t in (0, .22, .29, .35, .42, .5, .74, .80, .87):
        L = at(t); row = []
        for c in CARS:
            st = State([(c, 6, 10)], []); a1 = car_contrast(render(L, st, 1.), st, 0)
            st = State([(c, 4, 6), ('pink', 4, -5.6), ('pink', 3, 0)], []); b1 = car_contrast(render(L, st, 1.), st, 0)
            row.append('%s %.2f/%.2f' % (c, a1[0], b1[0]))
        print('t=%.2f  alone/tailgated  ' % t, '  '.join(row))
    img = render(at(.5), STRESS, 1.); v = [car_contrast(img, STRESS, i) for i in range(16)]
    print('stress, deep night: lowest mean %.2f, lowest against the brightest tenth of nearby road %.2f' % (min(a for a, b in v), min(b for a, b in v)))
    tod = today(STRESS); gt = LAST['ground'].copy(); v = [car_contrast(tod, STRESS, i, gt) for i in range(16)]; print('today:', ' '.join('%s %.2f' % (STRESS.cars[i][0], v[i][0]) for i in range(16)))
    # grannies, flags, bridge, pickups and throws against the ground right around them
    img, q, light = render(at(.5), STRESS, 1., 1, True); gr = LAST['ground']
    def near(x, y, r): s = (slice(int((27 - y - r) * P), int((27 - y + r) * P)), slice(max(0, int((x + 48 - r) * P)), int((x + 48 + r) * P))); return s
    def obj(name, spr, x, y, colour):
        rr = place(spr, x, y); part = spr[rr[1]]; m = (part[..., 3] > .9) & (np.abs(part[..., :3] - colour).max(-1) < .03)
        print('  %-14s %.2f' % (name, contrast(lum(img[rr[0]][m]).mean(), lum(gr[near(x, y, 3)].reshape(-1, 3)).mean())))
    g0 = sprite('Assets/Sprites/grandma/grandma purple idle01 HD.psd'); g1 = sprite('Assets/Sprites/grandma/grandma yellow idle01 HD.psd')[:, ::-1]
    obj('purple granny', g0, -45.4, -8.8, C(177, 169, 219)); obj('yellow granny', g1, 45.5, -9.4, C(252, 249, 27))
    for s, x, y in GROUND[1][1]: obj('flag', s, x, y, C(252, 233, 27) if x < 0 else C(209, 200, 255))
    obj('pickup disc', sprite('Assets/Resources/Art/Restyle/pickup_base.png', 1.6), 20.2, -11.5, C(254, 236, 207))
    b = lum(gr[near(-.45, -1.6, 2)].reshape(-1, 3)).mean(); w = lum(gr[near(-.7, -14, 2)].reshape(-1, 3)).mean(); print('  bridge / river %.2f' % contrast(b, w))
def gif(n=72):
    fr = []
    for f in range(n):
        t = f / n; cars = []
        for i, (c, lane, y) in enumerate(HERO.cars): v = 2 if lane in (0, 9) else 3; cars.append((c, lane, (y + 33 + DIRS[lane] * v * 66 * t) % 66 - 33))
        fr.append(pil(render(at(t), State(cars, HERO.grannies, [], HERO.pickups), f * .25, 1 + f // 4 % 2), (640, 360)))
    import imageio.v2 as iio; iio.mimsave(OUT + 'cycle.mp4', [np.asarray(x) for x in fr], fps=9, quality=8, macro_block_size=8)
    fr = [x.resize((480, 270), Image.BOX) for x in fr]
    pal = Image.new('RGB', (480 * 3, 270 * 3)); [pal.paste(fr[int(k * n / 9)], (k % 3 * 480, k // 3 * 270)) for k in range(9)]; pal = pal.quantize(96)
    fr = [x.quantize(palette=pal, dither=0) for x in fr]; fr[0].save(OUT + 'cycle.gif', save_all=True, append_images=fr[1:], duration=110, loop=0, optimize=True); print('cycle.gif', os.path.getsize(OUT + 'cycle.gif') // 1024, 'KB')
if __name__ == '__main__':
    for w in sys.argv[1:] or ['measure', 'boards', 'gif']: globals()[w]()
