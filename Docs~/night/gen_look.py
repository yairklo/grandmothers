"""Prints the key table of NightLook.cs from nightmock.py."""
from nightmock import *
FIELDS = [('GroundW','ground_w',3),('GroundE','ground_e',3),('ActorW','actor_w',3),('ActorE','actor_e',3),('Haze','haze',3),('Shadow','shadow',3),('ShadowTint','shadow_tint',3),('Lift','lift',3),('Bush','bush',3),('Rim','rim',3),('Water',None,3),('Glint','sun_glint',3),('Night','night',1),('LampsUp','lamps_up',1),('Window','window_k',1),('Lamp','lamp_k',1),('RimK','rim_k',1),('Contact','contact',1),('Moon','moon_k',1),('Sun','sun_k',1),('MoonY','moon_y',1),('SunY','sun_y',1)]
NAMES = ['Day','Day','Golden hour','Rose','Dusk','Night','Night','Before dawn','Dawn','Day','Day']
def num(x):
    s = ('%.3f' % x).rstrip('0').rstrip('.')
    if s in ('-0', ''): s = '0'
    return s.replace('0.', '.', 1) + 'f' if '.' in s and abs(x) < 1 else s + 'f' if '.' in s else s
def table():
    rows = []
    for (t, k), name in zip(KEYS, NAMES):
        lines, cur = [], ''
        for _, key_, c in FIELDS:
            v = np.asarray(k['water'] * k['water_k'] if key_ is None else k[key_], float).reshape(-1)
            o = ', '.join(num(x) for x in v)
            if len(cur) + len(o) > 100: lines.append(cur.strip()); cur = ''
            cur += o + ', '
        lines.append(cur.strip().rstrip(','))
        rows.append('            new[] { // %.2f %s\n                %s\n            }' % (t, name, '\n                '.join(lines)))
    return ',\n'.join(rows)
if __name__ == '__main__': print(table())
