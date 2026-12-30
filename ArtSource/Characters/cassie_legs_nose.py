# cassie_legs_nose.py -- Rara Day 262
# Rounds Cassie's legs (four sides to eight, no thinner than they were), slims her
# nose and gives it an underside, on Cassie_Mesh in Cassie_Blockout.blend.
# Assets/Scratch/Cassie_D136.fbx was exported from the result, so run this once
# before the next export or the old legs and nose return.
#
# HOW: open Cassie_Blockout.blend, Object Mode, Scripting tab, open this file, Run.
# Run it a second time and it stops without changing anything.
#
# Touches the mesh only: no bones, no rolls, no modifiers, no existing weights. New
# points copy the weights of the corner they came from. Existing points keep their
# numbers; the new ones go on the end. Vert cap: 248 -> 279.

import bpy
import bmesh

# --- legs -------------------------------------------------------------------
# Her left leg's rings from hip to foot, each: outer back, outer front, inner
# front, inner back. The first and last stay as they are. On the rest each corner
# becomes two points, `cut` of the way along the sides either way (0.2929 = an even
# eight sides), then the ring grows `fuller` times about its middle: a corner cut
# off is thickness lost, and her thighs have to stay as thick as they were.
RINGS = [                               # cut, fuller
    ((5, 4, 18, 22), None, 1.0),        # hip
    ((125, 126, 127, 124), 0.15, 1.08),
    ((108, 110, 111, 109), 0.15, 1.17), # thigh
    ((240, 241, 242, 243), 0.22, 1.18),
    ((25, 24, 26, 27), 0.18, 1.12),     # knee
    ((247, 245, 244, 246), 0.25, 1.08),
    ((171, 170, 169, 168), 0.2929, 1.0),    # hem
    ((173, 175, 174, 172), 0.2929, 1.0),
    ((29, 28, 30, 31), None, 1.0),      # foot
]

# --- nose -------------------------------------------------------------------
# Half-widths from the middle of her face, in metres. It was 0.018 on top and its
# sides ran out to 0.0435, halfway across her cheeks. Under the tip it ran on down
# to her mouth in one slope; now it goes back to her face there, so it has an
# underside and she has an upper lip.
# row: (middle, edge of the nose, cheek), new edge x, where its side meets the
# cheek (x, y), and where the middle and edge go (y, z) if they move
NOSE = [
    ((222, 233, 219), 0.0060, (0.0125, -0.1163), None),             # between her eyes
    ((95, 232, 62), 0.0080, (0.0165, -0.1125), None),               # tip
    ((230, 234, 226), 0.0085, (0.0165, -0.1105), (-0.1165, 1.5190)),    # under it
]
LIP_MID, LIP, LIP_CORNER = 96, 238, 66

# --- guards -----------------------------------------------------------------
SPOT = {5: (0.1286, 0.1198, 0.9075), 25: (0.1019, 0.0457, 0.4690),
        168: (0.0197, 0.0531, 0.1149), 233: (0.0180, -0.1163, 1.5620)}


def main():
    obj = bpy.data.objects.get("Cassie_Mesh")
    if obj is None:
        raise RuntimeError("No Cassie_Mesh here. Open Cassie_Blockout.blend first.")
    if obj.mode != 'OBJECT':
        raise RuntimeError("Switch to Object Mode first (Tab).")
    me = obj.data
    if len(me.vertices) == 279:
        raise RuntimeError("Already done: this mesh has the rounded legs and the slim nose.")
    if len(me.vertices) != 248:
        raise RuntimeError("Expected 248 verts, got %d: edited since Day 139. Nothing changed." % len(me.vertices))
    for i, want in SPOT.items():
        co = me.vertices[i].co
        if max(abs(co[k] - want[k]) for k in range(3)) > 1e-3:
            raise RuntimeError("Vert %d has moved. Nothing changed." % i)

    bm = bmesh.new()
    bm.from_mesh(me)
    bm.verts.ensure_lookup_table()
    uv = bm.loops.layers.uv.active
    round_legs(bm, uv)
    slim_nose(bm, uv)
    bm.normal_update()
    bm.to_mesh(me)
    bm.free()
    me.update()
    print("cassie_legs_nose: %d verts, %d faces" % (len(me.vertices), len(me.polygons)))


def loop_uv(face, vert, uv):
    for l in face.loops:
        if l.vert == vert:
            return l[uv].uv.copy()


def new_face(bm, uv, like, points):
    """points: (vert, uv) going round. Material and flat shading come from `like`."""
    f = bm.faces.new([p[0] for p in points], like)
    for l, p in zip(f.loops, points):
        l[uv].uv = p[1]
    f.normal_update()
    if f.normal.dot(like.normal) < 0:
        f.normal_flip()
    return f


def round_legs(bm, uv):
    v = list(bm.verts)
    rings = [([v[i] for i in idx], cut) for idx, cut, _ in RINGS]
    old = [[c.co.copy() for c in ring] for ring, _ in rings]

    # Side faces and their UVs, before anything moves. side[k][i] runs from corner i
    # to corner i+1, between rings k and k+1.
    side = []
    for k in range(len(rings) - 1):
        row = []
        for i in range(4):
            want = {rings[k][0][i], rings[k][0][(i + 1) % 4], rings[k + 1][0][i], rings[k + 1][0][(i + 1) % 4]}
            f = next(f for f in rings[k][0][i].link_faces if set(f.verts) == want)
            row.append((f, {(kk, ii): loop_uv(f, rings[kk][0][ii % 4], uv) for kk in (k, k + 1) for ii in (i, i + 1)}))
        side.append(row)

    # Two points per corner: toward the corner before (the old point, moved) and
    # toward the one after (a new point with the same weights).
    before, after = [], []
    for (ring, cut), (_, _, fuller), co in zip(rings, RINGS, old):
        if cut is None:
            before.append(ring)
            after.append(ring)
            continue
        b, a = [], []
        for i in range(4):
            n = bm.verts.new(ring[i].co, ring[i])
            n.co = co[i].lerp(co[(i + 1) % 4], cut)
            a.append(n)
            b.append(ring[i])
        for i in range(4):
            ring[i].co = co[i].lerp(co[(i - 1) % 4], cut)
        mid = sum(co, co[0] * 0) / 4
        for p in b + a:
            p.co = mid + (p.co - mid) * fuller
        before.append(b)
        after.append(a)

    def on_next(k, i, kk):      # corner i's "after" point on side (k, i), at ring kk
        uvs = side[k][i][1]
        return uvs[(kk, i)].lerp(uvs[(kk, i + 1)], rings[kk][1] or 0.0)

    def on_prev(k, i, kk):      # corner i's "before" point on side (k, i - 1), at ring kk
        j = (i - 1) % 4
        uvs = side[k][j][1]
        return uvs[(kk, j + 1)].lerp(uvs[(kk, j)], rings[kk][1] or 0.0)

    gone = []
    for k in range(len(rings) - 1):
        for i in range(4):
            j = (i + 1) % 4
            f = side[k][i][0]
            new_face(bm, uv, f, [(after[k][i], on_next(k, i, k)), (before[k][j], on_prev(k, j, k)),
                                 (before[k + 1][j], on_prev(k, j, k + 1)), (after[k + 1][i], on_next(k, i, k + 1))])
            gone.append(f)

            # The new face where corner i was. On a UV seam it stays with the side before it.
            fp, uvs = side[k][(i - 1) % 4]
            split = (uvs[(k, (i - 1) % 4 + 1)] - side[k][i][1][(k, i)]).length > 1e-4
            def corner(kk):
                if split:
                    return uvs[(kk, (i - 1) % 4 + 1)]
                return on_next(k, i, kk)
            pts = [(before[k][i], on_prev(k, i, k)), (after[k][i], corner(k)),
                   (after[k + 1][i], corner(k + 1)), (before[k + 1][i], on_prev(k, i, k + 1))]
            pts = [p for n, p in enumerate(pts) if p[0] not in [q[0] for q in pts[:n]]]
            c = new_face(bm, uv, fp, pts)
            if split:
                e = bm.edges.get((after[k][i], after[k + 1][i]))
                if e is not None:
                    e.seam = True
    for f in gone:
        bm.faces.remove(f)
    for e in [e for e in bm.edges if not e.link_faces]:
        bm.edges.remove(e)

    # Outward: the winding came from the face each was copied from; square it up.
    for k in range(len(rings) - 1):
        mid = sum((c for c in old[k] + old[k + 1]), old[k][0] * 0) / 8
        for i in range(4):
            for a, b in ((before, after),):
                for f in a[k][i].link_faces:
                    if set(f.verts) <= {x[n][m] for x in (before, after) for n in (k, k + 1) for m in range(4)}:
                        f.normal_update()
                        if f.normal.dot(f.calc_center_median() - mid) < 0:
                            f.normal_flip()


def across(row, px):
    _, xe, xc, um, ue, uc = row
    return um.lerp(ue, px / xe) if px < xe else ue.lerp(uc, (px - xe) / (xc - xe))


def slim_nose(bm, uv):
    bm.verts.ensure_lookup_table()
    v = list(bm.verts)
    side, rows = [], []
    for (mid, edge, cheek), x, (sx, sy), to in NOSE:
        m, e, c = v[mid], v[edge], v[cheek]
        # Where a point sits on the painted face: across this row as it was, and part
        # of the way to the row above if it moves up.
        faces = {l.face for l in e.link_loops}
        um = next(l[uv].uv.copy() for l in m.link_loops if l.face in faces)
        ue = e.link_loops[0][uv].uv.copy()
        uc = next(l[uv].uv.copy() for l in c.link_loops if l.face in faces)
        rows.append((e.co.z, e.co.x, c.co.x, um, ue, uc))
        z = to[1] if to else e.co.z
        up = (z - rows[-1][0]) / (rows[-2][0] - rows[-1][0]) if to else 0.0

        def paint(px):
            here = across(rows[-1], px)
            return here.lerp(across(rows[-2], px), up) if to else here

        # A new point on the way to the cheek, where the side of the nose now ends.
        _, n = bmesh.utils.edge_split(bm.edges.get((e, c)), e, 0.5)
        n.co = (sx, sy, z)
        e.co.x = x
        moved = [(n, sx), (e, x)]
        if to:
            m.co.y = e.co.y = to[0]
            m.co.z = e.co.z = z
            moved.append((m, 0.0))
        for p, px in moved:
            for l in p.link_loops:
                l[uv].uv = paint(px)
        side.append((m, e, n, c))

    def split(a, b):
        f = next(f for f in a.link_faces if b in f.verts)
        bmesh.utils.face_split(f, a, b)

    split(side[0][2], side[1][2])                      # nose side | cheek, above the tip
    split(side[1][2], side[2][2])                      # and below it
    # Under her nose: the old edge ran from the corner of her mouth to the nose.
    lip, lip_corner, under, base = v[LIP], v[LIP_CORNER], side[2][1], side[2][2]
    e = bm.edges.get((lip_corner, under))
    bmesh.utils.face_join(list(e.link_faces), True)
    split(lip, under)
    split(lip, base)


main()
