"""Check the [internal area] of both cars in an exported bundle: whole length, cab, every seat and the walkable floor.

Usage: inside.py BUNDLE OUT.json
"""
import json
import sys
from pathlib import Path

import numpy as np
import UnityPy

MIDDLE = 10.69565       # coupling plane from the car centre
LIFT = .20              # other mods test a point this far above the feet


def matrix(t):
    p, q, s = t['m_LocalPosition'], t['m_LocalRotation'], t['m_LocalScale']
    x, y, z, w = (q[k] for k in 'xyzw')
    r = np.array([[1-2*(y*y+z*z), 2*(x*y-z*w), 2*(x*z+y*w)], [2*(x*y+z*w), 1-2*(x*x+z*z), 2*(y*z-x*w)], [2*(x*z-y*w), 2*(y*z+x*w), 1-2*(x*x+y*y)]])
    m = np.eye(4)
    m[:3, :3] = r*[s['x'], s['y'], s['z']]
    m[:3, 3] = p['x'], p['y'], p['z']
    return m


def main():
    env = UnityPy.load(sys.argv[1])
    trees = {o.path_id: (o.type.name, o.read_typetree()) for o in env.objects if o.type.name in ('GameObject', 'Transform', 'BoxCollider')}
    name = {i: t['m_Name'] for i, (k, t) in trees.items() if k == 'GameObject'}
    nodes = {i: t for i, (k, t) in trees.items() if k == 'Transform'}
    title = lambda i: name[nodes[i]['m_GameObject']['m_PathID']]
    boxes = {}
    for k, t in trees.values():
        if k == 'BoxCollider':
            boxes.setdefault(t['m_GameObject']['m_PathID'], []).append(t)
    errors, cars = [], {}
    for car in 'ab':
        fail = lambda text: errors.append('car '+car+': '+text)
        root = [i for i in nodes if not nodes[i]['m_Father']['m_PathID'] and title(i) == 'dvrt_class150_%s_template' % car]
        if len(root) != 1:
            fail('main prefab not found')
            continue
        children = [c['m_PathID'] for c in nodes[root[0]]['m_Children']]
        areas = [c for c in children if title(c) == '[internal area]']
        own = boxes.get(nodes[areas[0]]['m_GameObject']['m_PathID'], []) if areas else []
        if len(areas) != 1 or len(own) != 1:
            fail('needs one [internal area] with one box directly under the car')
            continue
        size, centre = (np.array([own[0][k][a] for a in 'xyz']) for k in ('m_Size', 'm_Center'))
        back = np.linalg.inv(matrix(nodes[areas[0]]))
        holds = lambda p: bool((np.abs((back@[*p, 1])[:3]-centre) < size/2).all())
        if not own[0]['m_IsTrigger']:
            fail('the box is solid')
        cab = [c for c in children if title(c) == '[cab]']
        at = matrix(nodes[cab[0]])[:3, 3]
        up = np.array([0, LIFT, 0])
        if not holds(at+up):
            fail('the cab marker is outside')
        # the floor all along the car, to the middle of the gangway at both ends
        for z in np.append(np.arange(-10.69, 10.69, .05), [-MIDDLE, MIDDLE]):
            for x in (-1.3, -.4, 0, .4, 1.3):
                if not holds([x, at[1]+LIFT, z]):
                    fail('the floor at x %.1f z %.2f is outside' % (x, z))
        # nobody on the track or the roof counts as inside
        for p in ([0, .2, 0], [0, 4.1, 0], [1.6, 1.5, 0], [0, 1.5, 11]):
            if holds(p):
                fail('%s should be outside' % p)
        people = json.loads((Path(__file__).resolve().parents[1]/('passengers/dvrt_class150_%s.json' % car)).read_text(encoding='utf-8-sig'))
        places = [s['localPosition'] for s in people['seats']]
        for p in places:
            if not holds(np.array(p)+up):
                fail('the seat at %s is outside' % p)
        cars[car] = dict(size=size.round(3).tolist(), cab=at.round(3).tolist(), seats=len(places))
    Path(sys.argv[2]).write_text(json.dumps(dict(result='FAIL' if errors else 'PASS', errors=errors, cars=cars), indent=2)+'\n')
    print('FAIL' if errors else 'PASS', cars)
    print('\n'.join(errors))
    return bool(errors)


if __name__ == '__main__':
    sys.exit(main())
