"""Check the per-compartment cabin dry volumes in an exported bundle.

For each car: seven CabinDryVolumeProxy boxes with one DrySubVolume each,
DH4 distance/inside fade, .06 outside fade, valid Dry-mode decal JSON, no old
single "Interior dry volume", boxes inside the body shell (x <= 1.40, top <=
3.95) and continuous overlap along the interior from end wall to end wall.
"""
import json
import sys
from pathlib import Path

import numpy as np
import UnityPy

bundle, out = Path(sys.argv[1]), Path(sys.argv[2])
env = UnityPy.load(str(bundle))
T, GO, MB = {}, {}, {}
script = {}
for o in env.objects:
    n = o.type.name
    if n == 'Transform':
        T[o.path_id] = o.read_typetree()
    elif n == 'GameObject':
        GO[o.path_id] = o.read_typetree()
    elif n == 'MonoScript':
        script[o.path_id] = o.read_typetree()['m_ClassName']
for o in env.objects:
    if o.type.name == 'MonoBehaviour':
        d = o.read_typetree()
        MB.setdefault(d['m_GameObject']['m_PathID'], []).append((script.get(d['m_Script']['m_PathID']), d, o.path_id))
tr_of = {t['m_GameObject']['m_PathID']: k for k, t in T.items()}


def q2m(q):
    x, y, z, w = q['x'], q['y'], q['z'], q['w']
    return np.array([[1-2*(y*y+z*z), 2*(x*y-z*w), 2*(x*z+y*w)], [2*(x*y+z*w), 1-2*(x*x+z*z), 2*(y*z-x*w)],
                     [2*(x*z-y*w), 2*(y*z+x*w), 1-2*(x*x+y*y)]])


def world(tid):
    t = T[tid]
    M = np.eye(4)
    s = t['m_LocalScale']
    p = t['m_LocalPosition']
    M[:3, :3] = q2m(t['m_LocalRotation'])*np.array([s['x'], s['y'], s['z']])
    M[:3, 3] = [p['x'], p['y'], p['z']]
    par = t['m_Father']['m_PathID']
    return world(par) @ M if par in T else M


def path(tid):
    names = []
    while tid in T:
        names.append(GO[T[tid]['m_GameObject']['m_PathID']]['m_Name'])
        tid = T[tid]['m_Father']['m_PathID']
    return '/'.join(reversed(names))


report = {'bundle': str(bundle), 'cars': {}}
ok = True
for car in ('a', 'b'):
    root = f'dvrt_class150_{car}_template'
    vols = []
    for go, comps in MB.items():
        if go not in tr_of:
            continue
        tid = tr_of[go]
        p = path(tid)
        if not p.startswith(root + '/'):
            continue
        if 'Interior dry volume' in p.split('/'):
            ok = False
            report.setdefault('errors', []).append(car + ': old single dry volume still present')
        names = [c[0] for c in comps]
        if 'CabinDryVolumeProxy' not in names:
            continue
        cabin = next(c[1] for c in comps if c[0] == 'CabinDryVolumeProxy')
        decal = next(c[1] for c in comps if c[0] == 'WetDecalProxy')
        M = world(tid)
        lo = M[:3, 3]-np.abs(M[:3, :3]).sum(1)/2
        hi = M[:3, 3]+np.abs(M[:3, :3]).sum(1)/2
        subs = cabin['subVolumes']
        sub_ok = len(subs) == 1
        sub_json = None
        if sub_ok:
            sub_go = next(go2 for go2, cs in MB.items() for c in cs if c[2] == subs[0]['m_PathID'])
            sub_json = json.loads(next(c[1] for c in MB[sub_go] if c[0] == 'WetDecalProxy')['_json'])
        dj = json.loads(decal['_json'])
        checks = {
            'distance': abs(cabin['distance']-.1) < 1e-6,
            'inside': abs(cabin['edgeFadeOffInside']-.03) < 1e-6,
            'outside': abs(cabin['edgeFadeOffOutside']-.06) < 1e-6,
            'dry_mode': dj.get('_mode') == 'Dry' and dj.get('_saturation') == 1 and dj.get('_shape') == 'Cube',
            'sub_volume': sub_ok and sub_json.get('_mode') == 'Dry',
            'inside_shell': bool(hi[0] <= 1.4001 and lo[0] >= -1.4001 and hi[1] <= 3.9501 and lo[1] <= 1.30),
        }
        ok = ok and all(checks.values())
        vols.append(dict(path=p, z=[round(lo[2], 3), round(hi[2], 3)], y=[round(lo[1], 3), round(hi[1], 3)],
                         x=[round(lo[0], 3), round(hi[0], 3)], checks=checks))
    vols.sort(key=lambda v: v['z'][0])
    gaps = [(a['z'][1], b['z'][0]) for a, b in zip(vols, vols[1:]) if b['z'][0] > a['z'][1]-.15]
    span = [vols[0]['z'][0], vols[-1]['z'][1]] if vols else None
    car_ok = bool(len(vols) == 7 and not gaps and span[0] <= -10.2 and span[1] >= 10.2)
    ok = ok and car_ok
    report['cars'][car] = dict(count=len(vols), span=span, overlaps_under_15cm=gaps, volumes=vols, ok=car_ok)
report['validation'] = 'PASS' if ok else 'FAIL'
out.mkdir(parents=True, exist_ok=True)
(out/'dry-volumes.json').write_text(json.dumps(report, indent=2))
print(json.dumps({k: (v if k != 'cars' else {c: {x: y for x, y in d.items() if x != 'volumes'} for c, d in v.items()})
                  for k, v in report.items()}, indent=2))
sys.exit(0 if ok else 1)
