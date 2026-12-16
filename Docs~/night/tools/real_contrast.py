"""Contrast of every car on a real frame (1920 x 1080 canvas): paint against the road within 1 unit, as in boards.py.
Cars are found per lane by sliding the sprite's paint mask over the pixels of that hue."""
import sys
from nightmock import *
import matplotlib.colors as mc
HUES = dict(blue=(205, 225, .6), green=(150, 190, .5), pink=(270, 335, .18), yellow=(36, 58, .5))
def find(a):
    hsv = mc.rgb_to_hsv(a); hue = hsv[..., 0] * 360; found = []
    for lane, x in enumerate(LANES):
        for c, (lo, hi, smin) in HUES.items():
            s = car_sprite(c); s = s[::-1] if DIRS[lane] > 0 else s
            paint = (s[..., 3] > .9) & (np.abs(s[..., :3] - BODY[c]).max(-1) < .02); px = int(round((x + 48) * P - 90))
            m = ((hue > lo) & (hue < hi) & (hsv[..., 1] > smin) & (hsv[..., 2] > .4))[:, px:px + 180]
            pad = np.pad(m, ((180, 180), (0, 0))).astype(np.float32); n = pad.shape[0]
            f = np.fft.irfft(np.fft.rfft(pad, 2 * n, 0) * np.conj(np.fft.rfft(paint.astype(np.float32), 2 * n, 0)), axis=0).sum(1)[:n - 180] / paint.sum()
            for _ in range(3):
                i = int(f.argmax())
                if f[i] < .9: break
                y = 27 - (i - 180 + 90) / P; f[max(0, i - 170):i + 170] = 0
                if abs(y) < 24: found.append((c, lane, y))
    return found
def cars(path):
    a = np.asarray(Image.open(path).convert('RGB')).astype(np.float32) / 255; st = State(find(a), []); g = a.copy(); g[lum(a) > .3] = np.nan      # people and things lying on the road are not road
    v = [car_contrast(a, st, i, g) for i in range(len(st.cars))]
    for (c, l, y), (m, w) in zip(st.cars, v): print('  %-7s lane %d y %5.1f  %.2f  (brightest tenth %.2f)' % (c, l, y, m, w))
    if v: print(path.split('/')[-1], len(v), 'cars, lowest %.2f' % min(m for m, _ in v))
    return st, v
if __name__ == '__main__':
    for f in sys.argv[1:]: cars(f)
