"""Check the gangway tunnels in an exported bundle: every end of both cars, every coupling, both sides of the walls.

Usage: tunnels.py BUNDLE OUT.json
"""
import json
import sys
from pathlib import Path

import numpy as np
import UnityPy
from UnityPy.helpers.MeshHelper import MeshHandler

MIDDLE, SILL, FLOOR = 10.69565, 10.32, 1.375       # coupling plane and furthest door sill from the car centre, plate height
ONLY_HIDE, ATTACH, HALF_MEET = 1000, 1, 2


def front_faces(tris, start, way):
    """Does the first face met from start along way show its front?"""
    a, e1, e2 = tris[:, 0], tris[:, 1]-tris[:, 0], tris[:, 2]-tris[:, 0]
    p = np.cross(way, e2)
    det = (e1*p).sum(1)
    with np.errstate(all='ignore'):
        s = start-a
        u, q = (s*p).sum(1)/det, np.cross(s, e1)
        v, t = (q@way)/det, (e2*q).sum(1)/det
    hit = (np.abs(det) > 1e-12) & (u >= -1e-5) & (v >= -1e-5) & (u+v <= 1.00001) & (t > 0)
    if not hit.any():
        return False
    k = np.where(hit, t, np.inf).argmin()
    return np.cross(e1[k], e2[k])@way < 0


def check_mesh(name, mesh, fail):
    handler = MeshHandler(mesh)
    handler.process()
    points = np.asarray([tuple(p)[:3] for p in handler.m_Vertices], float)
    slots = [points[np.asarray(t, int).reshape(-1, 3)] for t in handler.get_triangles()]
    if len(slots) != 2:
        return fail(name+' needs bellows and plate')
    # UnityPy leaves x as stored, so faces keep Unity's clockwise front.
    everything = np.concatenate(slots)
    for z in (10.51, 10.56, 10.61, 10.66, 10.69):
        for angle in np.radians(np.arange(1, 360, 3)):
            way = np.array([np.cos(angle), np.sin(angle), 0])
            middle = np.array([0, 2.4, z])
            if not front_faces(everything, middle, way):
                return fail(name+' cannot be seen from inside at z %.2f' % z)
            if not front_faces(everything, middle+way*4, -way):
                return fail(name+' cannot be seen from outside at z %.2f' % z)
    for z in np.arange(SILL, MIDDLE+.002, .01):
        for x in np.arange(-.40, .401, .1):
            start, down = np.array([x, 2.4, z]), np.array([0, -1., 0])
            top = slots[1][(slots[1][:, :, 1] > FLOOR-.0005).all(1)]
            if not front_faces(top, start, down):
                return fail(name+' has no floor at x %.1f z %.2f' % (x, z))


def main():
    env = UnityPy.load(sys.argv[1])
    objects = {o.path_id: o for o in env.objects}
    trees = {i: o.read_typetree() for i, o in objects.items() if o.type.name in ('GameObject', 'Transform', 'MonoBehaviour', 'MonoScript', 'SkinnedMeshRenderer')}
    kind = {i: objects[i].type.name for i in trees}
    script = {i: trees[t['m_Script']['m_PathID']]['m_ClassName'] for i, t in trees.items() if kind[i] == 'MonoBehaviour' and t['m_Script']['m_PathID'] in trees}
    transform = {t['m_GameObject']['m_PathID']: i for i, t in trees.items() if kind[i] == 'Transform'}
    errors, cars, meshes = [], {}, {}

    def path(tid):
        names = []
        while tid:
            names.append(trees[trees[tid]['m_GameObject']['m_PathID']]['m_Name'])
            tid = trees[tid]['m_Father']['m_PathID']
        return '/'.join(reversed(names))

    for car in 'ab':
        root = 'dvrt_class150_%s_template' % car

        def fail(text):
            errors.append('car '+car+': '+text)

        def mine(i):
            return path(transform[trees[i]['m_GameObject']['m_PathID']]).startswith(root+'/')
        tags = sorted(trees[i]['Tag'] for i in script if script[i] == 'CoupledAttachmentTag' and mine(i))
        if tags != ['dvrt_class150_tunnel_front', 'dvrt_class150_tunnel_rear']:
            fail('tunnel tags are '+str(tags))
        links = [trees[i] for i in script if script[i] == 'CoupledAttachment' and mine(i)]
        found = sorted((l['Direction'], l['OtherDirection'], l['Mode'], l['HideWhenUncoupled']) for l in links)
        wanted = sorted((d, o, m, h) for d in (0, 1) for o in (0, 1) for m, h in ((ONLY_HIDE, 1), (ATTACH, 0), (HALF_MEET, 1)))
        if [tuple(map(int, f)) for f in found] != wanted:
            fail('couplings are not complete: '+str(found))
        for l in links:
            if l['ConnectionTag'] != 'dvrt_class150_tunnel_'+('rear' if l['OtherDirection'] else 'front'):
                fail('a coupling looks for '+l['ConnectionTag'])
        skins = [trees[i] for i in trees if kind[i] == 'SkinnedMeshRenderer' and mine(i)]
        if len(skins) != 4:
            fail('%d tunnel halves, expected 4' % len(skins))
        for s in skins:
            if len(s['m_Bones']) != 2 or not s['m_Enabled']:
                fail('a tunnel half is not ready to bend')
            meshes[s['m_Mesh']['m_PathID']] = objects[s['m_Mesh']['m_PathID']]
        cars[car] = dict(tags=tags, couplings=len(links), halves=len(skins))
    for o in meshes.values():
        mesh = o.read()
        check_mesh(mesh.m_Name, mesh, errors.append)
    Path(sys.argv[2]).write_text(json.dumps(dict(result='FAIL' if errors else 'PASS', errors=errors, cars=cars, meshes=len(meshes)), indent=2)+'\n')
    print('FAIL' if errors else 'PASS', cars)
    print('\n'.join(errors))
    return bool(errors)


if __name__ == '__main__':
    sys.exit(main())
