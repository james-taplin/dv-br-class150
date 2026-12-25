"""Check small things players see: fuel points on the tanks, cab controls seated in their panels, no daylight at the cab corners.

Usage: details.py BUNDLE OUT.json
"""
import json
import sys
from pathlib import Path

import numpy as np
import UnityPy
from UnityPy.helpers.MeshHelper import MeshHandler

from inside import matrix

# The game's fuel point: 58 mm deep about its centre, 192 mm across, opening along its own up axis.
CAP_HALF, CAP_RADIUS = .029, .096
DESK, STRIP, CORRIDOR, START = 2.0425, 10.0200, .4220, 1.2555
# Control: which way it is measured, where its origin must be. Round pivots turn about the origin, so that lies in the panel's face.
MOUNTS = {'C_Throttle': (1, DESK), 'C_Dynamic brake': (1, DESK), 'C_Bell': (1, DESK), 'C_Electrics': (0, CORRIDOR), 'C_Starter fuse': (0, CORRIDOR),
          'C_Reverser': (1, 2.011174), 'C_Train brake': (1, 2.040282), 'C_Aux independent brake': (1, 2.042826), 'C_Horn': (1, 2.0363),
          'C_Sander': (1, 2.034802), 'C_Wipers': (1, 2.034802), 'C_Cab light': (2, STRIP+.0077), 'C_Headlights front': (2, STRIP+.0077),
          'C_Headlights rear': (2, STRIP+.0077), 'C_Engine start': (0, START+.0040), 'C_Engine stop': (0, START+.0022), 'C_Aux brake cutout': (0, .4180)}


def first_front(tris, start, ways):
    """Distance along each way to the nearest face that shows its front, else infinity."""
    a, e1, e2 = tris[:, 0], tris[:, 1]-tris[:, 0], tris[:, 2]-tris[:, 0]
    normal, s = np.cross(e1, e2), start-a
    q, best = np.cross(s, e1), np.full(len(ways), np.inf)
    top = (e2*q).sum(1)
    for i, way in enumerate(ways):
        p = np.cross(way, e2)
        det = (e1*p).sum(1)
        with np.errstate(all='ignore'):
            u, v, t = (s*p).sum(1)/det, (q@way)/det, top/det
            hit = (np.abs(det) > 1e-13) & (normal@way < 0) & (u >= -1e-6) & (v >= -1e-6) & (u+v <= 1.000001) & (t > 1e-4)
        if hit.any():
            best[i] = t[hit].min()
    return best


def main():
    env = UnityPy.load(sys.argv[1])
    objects = {o.path_id: o for o in env.objects}
    trees = {i: o.read_typetree() for i, o in objects.items() if o.type.name in ('GameObject', 'Transform', 'MeshFilter', 'MeshRenderer')}
    kind = {i: objects[i].type.name for i in trees}
    owner = {i: t['m_GameObject']['m_PathID'] for i, t in trees.items() if kind[i] != 'GameObject'}
    name = {i: trees[g]['m_Name'] for i, g in owner.items() if kind[i] == 'Transform'}
    place = {owner[i]: i for i in name}
    drawn = {owner[i] for i in trees if kind[i] == 'MeshRenderer' and trees[i]['m_Enabled']}
    mesh = {owner[i]: trees[i]['m_Mesh']['m_PathID'] for i in trees if kind[i] == 'MeshFilter'}

    def below(i):
        yield i
        for c in trees[i]['m_Children']:
            yield from below(c['m_PathID'])

    def world(i):
        m = np.eye(4)
        while i in trees:
            m, i = matrix(trees[i])@m, trees[i]['m_Father']['m_PathID']
        return m
    errors, cars = [], {}
    for car in 'ab':
        fail = lambda text: errors.append('car '+car+': '+text)
        root = {k: next(i for i in name if name[i] == 'dvrt_class150_%s_%s' % (car, k) and not trees[i]['m_Father']['m_PathID']) for k in ('template', 'interior')}
        cab = next(i for i in below(root['interior']) if name[i] == 'DriverCab')
        frame = np.linalg.inv(world(cab))           # cab at +z, driver on the right, in both cars
        parts = []
        for i in below(root['template']):
            g = owner[i]
            if not name[i].startswith('LOD0_') or 'Rain' in name[i] or g not in drawn or mesh.get(g) not in objects:
                continue
            handler = MeshHandler(objects[mesh[g]].read())
            handler.process()
            if not handler.m_Vertices:
                continue
            points = np.asarray([tuple(p)[:3] for p in handler.m_Vertices], float)
            m = frame@world(i)
            points = points@m[:3, :3].T+m[:3, 3]
            parts += [points[np.asarray(t, int).reshape(-1, 3)] for t in handler.get_triangles() if len(t)]
        tris = np.concatenate(parts)

        caps = []
        low = tris[(tris[:, :, 1].min(1) < 1.0) & (np.abs(tris[:, :, 2]-4.05).min(1) < 1.0)]
        for i in below(root['template']):
            if name[i] != '[fuel de2]':
                continue
            m = frame@world(i)
            at, out, side = m[:3, 3], m[:3, 1], np.sign(m[0, 3])
            caps.append(side)
            if out[0]*side < .999:
                fail('a fuel point does not open outward')
            foot = at-out*CAP_HALF
            for angle in np.radians(np.arange(0, 360, 30)):
                edge = foot+CAP_RADIUS*(m[:3, 0]*np.cos(angle)+m[:3, 2]*np.sin(angle))
                gap = .5-first_front(low, edge+out*.5, [-out])[0]
                if not 0 <= gap <= .010:
                    fail('a fuel point stands %.0f mm off the tank' % (-gap*1000))
                    break
        if sorted(caps) != [-1, 1]:
            fail('needs one fuel point on each side')

        seen = {}
        for i in below(cab):
            if name[i] in MOUNTS and trees[i]['m_Father']['m_PathID'] == cab:
                axis, want = MOUNTS[name[i]]
                seen[name[i]] = round(float((frame@world(i))[axis, 3]), 4)
                if abs(seen[name[i]]-want) > .0003:
                    fail('%s is %.1f mm from its seat' % (name[i], abs(seen[name[i]]-want)*1000))
        if set(seen) != set(MOUNTS):
            fail('controls missing: '+str(sorted(set(MOUNTS)-set(seen))))

        near = tris[(tris[:, :, 2].max(1) > 8.9) & (tris[:, :, 1].max(1) > 2.2)]
        corner = [[s*x, y, 10.16] for s in (-1, 1) for x in np.arange(1.200, 1.2601, .004) for y in np.arange(3.19, 3.30, .004)]
        slit = [[x, y, 10.165] for x in np.arange(-.36, .361, .03) for y in np.arange(3.462, 3.505, .004)]
        light = 0
        for eye, targets in (((.85, 2.65, 9.2), corner), ((1.1, 2.3, 9.6), corner), ((-.85, 2.65, 9.2), corner), ((-1.1, 2.3, 9.6), corner), ((0, 2.4, 10.0), slit), ((0, 2.75, 9.4), slit)):
            eye = np.array(eye)
            ways = np.array([t for t in targets if t[0]*eye[0] >= 0])-eye
            light += int(np.isinf(first_front(near, eye, ways/np.linalg.norm(ways, axis=1)[:, None])).sum())
        if light:
            fail('daylight shows at the cab corners or ceiling, %d sight lines' % light)
        cars[car] = dict(fuel_points=len(caps), controls=seen, daylight=light)
    Path(sys.argv[2]).write_text(json.dumps(dict(result='FAIL' if errors else 'PASS', errors=errors, cars=cars), indent=2)+'\n')
    print('FAIL' if errors else 'PASS')
    print('\n'.join(errors))
    return bool(errors)


if __name__ == '__main__':
    sys.exit(main())
