#!/usr/bin/env python3
"""Prototype Doom map geometry conversion for Doomrender."""
import math
import struct
import sys
from collections import Counter, defaultdict
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
WAD = ROOT / "Assets" / "DOOM2.WAD"
SCALE = 1 / 32


def s16(b, o):
    return struct.unpack_from("<h", b, o)[0]


def u16(b, o):
    return struct.unpack_from("<H", b, o)[0]


def load_wad(path):
    data = path.read_bytes()
    ident = data[:4]
    n, off = struct.unpack_from("<II", data, 4)
    lumps = []
    for i in range(n):
        pos, size, name = struct.unpack_from("<II8s", data, off + i * 16)
        lumps.append((name.split(b"\0", 1)[0].decode("ascii", "replace"), pos, size))
    return data, ident, lumps


def map_lumps(lumps, mapname):
    idx = next(i for i, l in enumerate(lumps) if l[0] == mapname)
    ml = {}
    for name, pos, size in lumps[idx + 1 :]:
        if name.startswith("MAP") and len(name) == 5:
            break
        ml[name] = (pos, size)
    return ml


def lump(data, ml, key):
    p, s = ml[key]
    return data[p : p + s]


def parse_map(data, lumps, mapname):
    ml = map_lumps(lumps, mapname)
    vb = lump(data, ml, "VERTEXES")
    verts = [(s16(vb, i * 4), s16(vb, i * 4 + 2)) for i in range(len(vb) // 4)]
    sd = lump(data, ml, "SIDEDEFS")
    sides = []
    for i in range(len(sd) // 30):
        o = i * 30
        sides.append(
            {
                "x": s16(sd, o),
                "y": s16(sd, o + 2),
                "up": sd[o + 4 : o + 12].split(b"\0")[0].decode("ascii", "replace"),
                "lo": sd[o + 12 : o + 20].split(b"\0")[0].decode("ascii", "replace"),
                "mid": sd[o + 20 : o + 28].split(b"\0")[0].decode("ascii", "replace"),
                "sec": s16(sd, o + 28),
            }
        )
    se = lump(data, ml, "SECTORS")
    sectors = []
    for i in range(len(se) // 26):
        o = i * 26
        sectors.append(
            {
                "floor": s16(se, o),
                "ceil": s16(se, o + 2),
                "ft": se[o + 4 : o + 12].split(b"\0")[0].decode("ascii", "replace"),
                "ct": se[o + 12 : o + 20].split(b"\0")[0].decode("ascii", "replace"),
                "light": min(255, u16(se, o + 20)),
                "spec": u16(se, o + 22),
                "tag": u16(se, o + 24),
            }
        )
    ld = lump(data, ml, "LINEDEFS")
    lines = []
    for i in range(len(ld) // 14):
        o = i * 14
        front = s16(ld, o + 10)
        back = s16(ld, o + 12)
        lines.append(
            {
                "a": u16(ld, o),
                "b": u16(ld, o + 2),
                "flags": u16(ld, o + 4),
                "special": u16(ld, o + 6),
                "tag": u16(ld, o + 8),
                "front": front,
                "back": back,
                "fs": sides[front]["sec"] if front >= 0 else None,
                "bs": sides[back]["sec"] if back >= 0 else None,
            }
        )
    things = []
    th = lump(data, ml, "THINGS")
    for i in range(len(th) // 10):
        o = i * 10
        things.append((s16(th, o), s16(th, o + 2), u16(th, o + 4), u16(th, o + 6), u16(th, o + 8)))
    return verts, lines, sides, sectors, things


def cross(ax, ay, bx, by, cx, cy):
    return (bx - ax) * (cy - ay) - (by - ay) * (cx - ax)


def on_seg(px, py, ax, ay, bx, by):
    if cross(ax, ay, bx, by, px, py) != 0:
        return False
    return (px - ax) * (px - bx) + (py - ay) * (py - by) < 0


def merge_and_split(verts, lines):
    key = {}
    remap = []
    newv = []
    for p in verts:
        if p not in key:
            key[p] = len(newv)
            newv.append(p)
        remap.append(key[p])
    segs = []
    for ln in lines:
        a, b = remap[ln["a"]], remap[ln["b"]]
        if a != b:
            segs.append((a, b, ln["fs"], ln["bs"], ln))
    verts = newv
    splits = 0
    changed = True
    while changed:
        changed = False
        out = []
        for a, b, fs, bs, ln in segs:
            ax, ay = verts[a]
            bx, by = verts[b]
            hits = []
            for vi, (x, y) in enumerate(verts):
                if vi in (a, b):
                    continue
                if on_seg(x, y, ax, ay, bx, by):
                    hits.append(((x - ax) ** 2 + (y - ay) ** 2, vi))
            if not hits:
                out.append((a, b, fs, bs, ln))
                continue
            hits.sort()
            chain = [a] + [vi for _, vi in hits] + [b]
            for u, v in zip(chain, chain[1:]):
                if u != v:
                    out.append((u, v, fs, bs, ln))
            splits += len(hits)
            changed = True
        segs = out
    uniq = {}
    dups = 0
    for a, b, fs, bs, ln in segs:
        k = (min(a, b), max(a, b))
        if k in uniq:
            dups += 1
            continue
        uniq[k] = (a, b, fs, bs, ln)
    return verts, list(uniq.values()), splits, dups


def extract_cycles(verts, segs):
    hes = []
    for a, b, fs, bs, ln in segs:
        hes.append((a, b, fs, bs, ln, True))
        hes.append((b, a, bs, fs, ln, False))
    outgo = defaultdict(list)
    for i, (a, b, r, l, ln, fwd) in enumerate(hes):
        ang = math.atan2(verts[b][1] - verts[a][1], verts[b][0] - verts[a][0])
        outgo[a].append((ang, i))
    for v in outgo:
        outgo[v].sort()
    index_at = {}
    for v, lst in outgo.items():
        for k, (_, i) in enumerate(lst):
            index_at[i] = k
    unused = set(range(len(hes)))
    cycles = []
    while unused:
        start = min(unused)
        i = start
        loop = []
        guard = 0
        while i in unused and guard < 100000:
            unused.remove(i)
            a, b, r, l, ln, fwd = hes[i]
            loop.append(i)
            twin = i ^ 1
            lst = outgo[b]
            k = index_at[twin]
            i = lst[(k + 1) % len(lst)][1]
            guard += 1
        if len(loop) >= 3:
            cycles.append(loop)
    return hes, cycles


def cycle_pts(hes, loop):
    return [hes[i][0] for i in loop]


def signed_area(verts, pts):
    a = 0
    for i, u in enumerate(pts):
        v = pts[(i + 1) % len(pts)]
        a += verts[u][0] * verts[v][1] - verts[v][0] * verts[u][1]
    return a / 2


def pip(verts, pts, p):
    x, y = p
    inside = False
    n = len(pts)
    for i in range(n):
        x1, y1 = verts[pts[i]]
        x2, y2 = verts[pts[(i + 1) % n]]
        if (y1 > y) != (y2 > y) and x < (x2 - x1) * (y - y1) / (y2 - y1) + x1:
            inside = not inside
    return inside


def cycle_sample(verts, pts):
    ring = orient(verts, pts, True)
    for i, u in enumerate(ring):
        v = ring[(i + 1) % len(ring)]
        a = verts[u]
        b = verts[v]
        mx, my = (a[0] + b[0]) / 2, (a[1] + b[1]) / 2
        dx, dy = b[0] - a[0], b[1] - a[1]
        nx, ny = -dy, dx
        length = math.hypot(nx, ny) or 1
        for dist in (0.25, 1.0, 4.0):
            sample = (mx + dist * nx / length, my + dist * ny / length)
            if pip(verts, ring, sample):
                return sample
    cx = sum(verts[v][0] for v in ring) / len(ring)
    cy = sum(verts[v][1] for v in ring) / len(ring)
    return (cx, cy)


def assign_cycle(hes, loop):
    rights = [hes[i][2] for i in loop if hes[i][2] is not None]
    if not rights:
        return None
    return Counter(rights).most_common(1)[0][0]


def contains_cycle(verts, outer, inner):
    # inner is inside outer if a sample of inner is inside outer and they don't share all verts
    sample = cycle_sample(verts, inner)
    return pip(verts, outer, sample)


def build_faces(verts, hes, cycles):
    faces = []
    for loop in cycles:
        pts = cycle_pts(hes, loop)
        if len(set(pts)) < 3:
            continue
        sec = assign_cycle(hes, loop)
        if sec is None:
            continue
        area = signed_area(verts, pts)
        # Bounded faces from this walker are clockwise (negative area).
        if area >= 0:
            continue
        faces.append({"pts": pts, "sec": sec, "area": area, "loop": loop})
    # containment: child inside parent
    n = len(faces)
    parent = [-1] * n
    for i in range(n):
        best = -1
        best_area = None
        for j in range(n):
            if i == j:
                continue
            if contains_cycle(verts, faces[j]["pts"], faces[i]["pts"]):
                ar = abs(faces[j]["area"])
                if best < 0 or ar < best_area:
                    best = j
                    best_area = ar
        parent[i] = best
    children = defaultdict(list)
    for i, p in enumerate(parent):
        if p >= 0:
            children[p].append(i)
    return faces, parent, children


def orient(verts, pts, ccw=True):
    area = signed_area(verts, pts)
    if ccw and area < 0 or (not ccw and area > 0):
        return list(reversed(pts))
    return list(pts)


def point_in_tri(p, a, b, c):
    c1 = cross(a[0], a[1], b[0], b[1], p[0], p[1])
    c2 = cross(b[0], b[1], c[0], c[1], p[0], p[1])
    c3 = cross(c[0], c[1], a[0], a[1], p[0], p[1])
    return c1 >= 0 and c2 >= 0 and c3 >= 0


def segments_cross(a, b, c, d):
    if a == c or a == d or b == c or b == d:
        return False
    o1 = cross(a[0], a[1], b[0], b[1], c[0], c[1])
    o2 = cross(a[0], a[1], b[0], b[1], d[0], d[1])
    o3 = cross(c[0], c[1], d[0], d[1], a[0], a[1])
    o4 = cross(c[0], c[1], d[0], d[1], b[0], b[1])
    return o1 * o2 < 0 and o3 * o4 < 0


def bridge_holes(verts, outer, holes):
    outer = orient(verts, outer, True)
    holes = [orient(verts, h, False) for h in holes]
    poly = outer[:]
    remaining = sorted(holes, key=lambda h: -max(verts[v][0] for v in h))
    for hole in remaining:
        hi = max(range(len(hole)), key=lambda i: (verts[hole[i]][0], -verts[hole[i]][1]))
        hv = hole[hi]
        hx, hy = verts[hv]
        # Closest intersection of a +X ray with the current polygon.
        best = None
        n = len(poly)
        for i in range(n):
            a, b = poly[i], poly[(i + 1) % n]
            ax, ay = verts[a]
            bx, by = verts[b]
            if (ay > hy) == (by > hy):
                continue
            x = ax + (hy - ay) * (bx - ax) / (by - ay)
            if x < hx - 1e-9:
                continue
            if best is None or x < best[0]:
                best = (x, a, b, i)
        if best is None:
            raise RuntimeError(f"no bridge for hole {hv}")
        _, a, b, i = best
        # Candidate vertex: the endpoint closer to the ray hit, then nearby reflex verts.
        cand = a if verts[a][0] >= verts[b][0] else b
        mx, my = best[0], hy
        triangle = [(hx, hy), (mx, my), verts[cand]]
        best_ang = None
        for v in set(poly):
            if v in (hv, cand):
                continue
            px, py = verts[v]
            if px < hx:
                continue
            if not point_in_tri((px, py), triangle[0], triangle[1], triangle[2]):
                continue
            ang = abs(math.atan2(py - hy, px - hx))
            if best_ang is None or ang < best_ang:
                best_ang = ang
                cand = v
        # Ensure the bridge does not cross polygon edges.
        if any(
            segments_cross(verts[hv], verts[cand], verts[poly[k]], verts[poly[(k + 1) % len(poly)]])
            for k in range(len(poly))
        ):
            found = None
            for v in sorted(set(poly), key=lambda v: (verts[v][0] - hx) ** 2 + (verts[v][1] - hy) ** 2):
                if v == hv:
                    continue
                if any(
                    segments_cross(verts[hv], verts[v], verts[poly[k]], verts[poly[(k + 1) % len(poly)]])
                    for k in range(len(poly))
                ):
                    continue
                mid = ((hx + verts[v][0]) / 2, (hy + verts[v][1]) / 2)
                if pip(verts, poly, mid):
                    found = v
                    break
            if found is None:
                raise RuntimeError(f"no bridge for hole {hv}")
            cand = found
        oi = poly.index(cand)
        hseq = hole[hi:] + hole[:hi] + [hv]
        poly = poly[: oi + 1] + hseq + [cand] + poly[oi + 1 :]
    return poly


def earclip(verts, poly):
    pts = poly[:]
    clean = []
    for p in pts:
        if not clean or clean[-1] != p:
            clean.append(p)
    if len(clean) > 1 and clean[0] == clean[-1]:
        clean.pop()
    pts = clean
    tris = []
    guard = 0
    while len(pts) > 3 and guard < 20000:
        guard += 1
        n = len(pts)
        clipped = False
        for i in range(n):
            a, b, c = pts[(i - 1) % n], pts[i], pts[(i + 1) % n]
            if verts[a] == verts[b] or verts[b] == verts[c] or verts[a] == verts[c]:
                pts.pop(i)
                clipped = True
                break
            ax, ay = verts[a]
            bx, by = verts[b]
            cx, cy = verts[c]
            turn = cross(ax, ay, bx, by, cx, cy)
            if turn < 0:
                continue
            if turn == 0:
                pts.pop(i)
                clipped = True
                break
            ear = True
            for p in pts:
                if verts[p] in (verts[a], verts[b], verts[c]):
                    continue
                if point_in_tri(verts[p], verts[a], verts[b], verts[c]):
                    ear = False
                    break
            if not ear:
                continue
            if len({a, b, c}) == 3:
                tris.append((a, b, c))
            pts.pop(i)
            clipped = True
            break
        if not clipped:
            # Last resort: clip a convex corner even if the ear test is noisy.
            for i in range(n):
                a, b, c = pts[(i - 1) % n], pts[i], pts[(i + 1) % n]
                if len({a, b, c}) < 3:
                    continue
                if cross(verts[a][0], verts[a][1], verts[b][0], verts[b][1], verts[c][0], verts[c][1]) > 0:
                    tris.append((a, b, c))
                    pts.pop(i)
                    clipped = True
                    break
        if not clipped:
            raise RuntimeError(f"earclip stuck {pts}")
    if len(pts) == 3 and len(set(pts)) == 3:
        tris.append(tuple(pts))
    return tris


def merge_tris(verts, tris):
    pieces = [list(t) for t in tris]
    changed = True
    while changed:
        changed = False
        edge_owner = {}
        for i, loop in enumerate(pieces):
            for k, a in enumerate(loop):
                b = loop[(k + 1) % len(loop)]
                edge_owner.setdefault((min(a, b), max(a, b)), []).append(i)
        merged = [False] * len(pieces)
        new_pieces = []
        for edge, owners in edge_owner.items():
            if len(owners) != 2:
                continue
            i, j = owners
            if merged[i] or merged[j]:
                continue
            a, b = edge
            # merge loops
            def walk(loop, start, end):
                # from start to end along loop, excluding end
                if start not in loop:
                    return None
                k = loop.index(start)
                out = []
                for _ in range(len(loop)):
                    out.append(loop[k])
                    k = (k + 1) % len(loop)
                    if loop[k] == end:
                        break
                return out
            # union: i from a to b the long way? remove shared edge
            li, lj = pieces[i], pieces[j]
            # orient both so shared edge is opposite
            def has_dir(loop, u, v):
                for k, x in enumerate(loop):
                    if x == u and loop[(k + 1) % len(loop)] == v:
                        return True
                return False
            if has_dir(li, a, b) and has_dir(lj, b, a):
                left, right = li, lj
                u, v = a, b
            elif has_dir(li, b, a) and has_dir(lj, a, b):
                left, right = li, lj
                u, v = b, a
            else:
                continue
            # left: ... u -> v ...
            # union = left path v -> u plus right path u -> v, skipping shared
            p1 = walk(left, v, u)
            p2 = walk(right, u, v)
            if not p1 or not p2:
                continue
            union = p1 + p2
            if len(union) != len(set(union)):
                continue
            if abs(signed_area(verts, union)) < 1:
                continue
            # reject if union self-intersects
            if self_intersects(verts, union):
                continue
            merged[i] = merged[j] = True
            new_pieces.append(union)
            changed = True
        for i, loop in enumerate(pieces):
            if not merged[i]:
                new_pieces.append(loop)
        pieces = new_pieces
    return pieces


def self_intersects(verts, loop):
    n = len(loop)
    def cross2(a, b, c):
        return (b[0] - a[0]) * (c[1] - a[1]) - (b[1] - a[1]) * (c[0] - a[0])
    def inter(a, b, c, d):
        if a in (c, d) or b in (c, d):
            return False
        pa, pb, pc, pd = verts[a], verts[b], verts[c], verts[d]
        return cross2(pa, pb, pc) * cross2(pa, pb, pd) < 0 and cross2(pc, pd, pa) * cross2(pc, pd, pb) < 0
    for i in range(n):
        for j in range(i + 1, n):
            a, b = loop[i], loop[(i + 1) % n]
            c, d = loop[j], loop[(j + 1) % n]
            if inter(a, b, c, d):
                return True
    return False


def diagonal_ok(verts, outer, holes, a, b):
    if a == b:
        return False
    pa, pb = verts[a], verts[b]
    mid = ((pa[0] + pb[0]) / 2, (pa[1] + pb[1]) / 2)
    if not pip(verts, orient(verts, outer, True), mid):
        return False
    if any(pip(verts, orient(verts, h, True), mid) for h in holes):
        return False
    rings = [outer] + holes
    for ring in rings:
        for i, u in enumerate(ring):
            v = ring[(i + 1) % len(ring)]
            if segments_cross(pa, pb, verts[u], verts[v]):
                return False
            # Reject a diagonal that overlaps an existing edge interior.
            if {a, b} != {u, v} and (
                on_seg(pa[0], pa[1], verts[u][0], verts[u][1], verts[v][0], verts[v][1])
                or on_seg(pb[0], pb[1], verts[u][0], verts[u][1], verts[v][0], verts[v][1])
            ):
                return False
    return True


def path(loop, start, end):
    i = loop.index(start)
    out = [start]
    while loop[i] != end:
        i = (i + 1) % len(loop)
        out.append(loop[i])
        if len(out) > len(loop) + 1:
            raise RuntimeError("path overflow")
    return out


def split_with_cuts(outer, hole, o1, o2, h1, h2):
    outer = list(outer)
    hole = list(hole)
    return [
        (
            path(outer, o1, o2) + path(hole, h2, h1),
            path(outer, o2, o1) + path(hole, h1, h2),
        ),
        (
            path(outer, o1, o2) + path(hole, h1, h2),
            path(outer, o2, o1) + path(hole, h2, h1),
        ),
    ]


def clean_loop(loop):
    out = []
    for v in loop:
        if not out or out[-1] != v:
            out.append(v)
    if len(out) > 1 and out[0] == out[-1]:
        out.pop()
    return out


def simple_piece(verts, loop, holes):
    loop = clean_loop(loop)
    if len(loop) < 3 or len(loop) != len(set(loop)):
        return False
    if abs(signed_area(verts, loop)) < 1:
        return False
    if self_intersects(verts, loop):
        return False
    sample = cycle_sample(verts, loop)
    if not pip(verts, orient(verts, loop, True), sample):
        return False
    return True


class Node:
    __slots__ = ("i", "x", "y", "prev", "next", "steiner")

    def __init__(self, i, x, y):
        self.i = i
        self.x = x
        self.y = y
        self.prev = None
        self.next = None
        self.steiner = False


def linked_ring(verts, loop, clockwise):
    pts = orient(verts, loop, not clockwise)
    # orient(..., True) is CCW. For holes we want CW, so clockwise=True means reverse CCW.
    if clockwise:
        pts = orient(verts, loop, False)
    else:
        pts = orient(verts, loop, True)
    last = None
    start = None
    for i in pts:
        node = Node(i, verts[i][0], verts[i][1])
        if last:
            last.next = node
            node.prev = last
        else:
            start = node
        last = node
    last.next = start
    start.prev = last
    return start


def signed_area_nodes(start):
    area = 0
    node = start
    while True:
        area += node.x * node.next.y - node.next.x * node.y
        node = node.next
        if node is start:
            break
    return area


def point_in_triangle(ax, ay, bx, by, cx, cy, px, py):
    return (
        (cx - px) * (ay - py) - (ax - px) * (cy - py) >= 0
        and (ax - px) * (by - py) - (bx - px) * (ay - py) >= 0
        and (bx - px) * (cy - py) - (cx - px) * (by - py) >= 0
    )


def area_nodes(p, q, r):
    return (q.y - p.y) * (r.x - q.x) - (q.x - p.x) * (r.y - q.y)


def equals(a, b):
    return a.x == b.x and a.y == b.y


def intersects_nodes(p1, q1, p2, q2):
    o1 = area_nodes(p1, q1, p2)
    o2 = area_nodes(p1, q1, q2)
    o3 = area_nodes(p2, q2, p1)
    o4 = area_nodes(p2, q2, q1)
    if o1 == 0 and on_seg(p2.x, p2.y, p1.x, p1.y, q1.x, q1.y):
        return True
    if o2 == 0 and on_seg(q2.x, q2.y, p1.x, p1.y, q1.x, q1.y):
        return True
    if o3 == 0 and on_seg(p1.x, p1.y, p2.x, p2.y, q2.x, q2.y):
        return True
    if o4 == 0 and on_seg(q1.x, q1.y, p2.x, p2.y, q2.x, q2.y):
        return True
    return (o1 > 0) != (o2 > 0) and (o3 > 0) != (o4 > 0)


def locally_inside(a, b):
    if area_nodes(a.prev, a, a.next) < 0:
        return area_nodes(a, b, a.next) >= 0 and area_nodes(a, a.prev, b) >= 0
    return area_nodes(a, b, a.prev) < 0 or area_nodes(a, a.next, b) < 0


def middle_inside(a, b):
    p = a
    inside = False
    px = (a.x + b.x) / 2
    py = (a.y + b.y) / 2
    while True:
        if ((p.y > py) != (p.next.y > py)) and p.next.y != p.y and (
            px < (p.next.x - p.x) * (py - p.y) / (p.next.y - p.y) + p.x
        ):
            inside = not inside
        p = p.next
        if p is a:
            break
    return inside


def intersects_polygon(a, b):
    p = a
    while True:
        if (
            p.i != a.i
            and p.next.i != a.i
            and p.i != b.i
            and p.next.i != b.i
            and intersects_nodes(p, p.next, a, b)
        ):
            return True
        p = p.next
        if p is a:
            break
    return False


def sector_contains_sector(m, p):
    return area_nodes(m.prev, m, p.prev) < 0 and area_nodes(p.next, m, m.next) < 0


def split_polygon(a, b):
    a2 = Node(a.i, a.x, a.y)
    b2 = Node(b.i, b.x, b.y)
    an = a.next
    bp = b.prev
    a.next = b
    b.prev = a
    a2.next = an
    an.prev = a2
    b2.next = a2
    a2.prev = b2
    bp.next = b2
    b2.prev = bp
    return b2


def get_leftmost(start):
    node = start
    leftmost = start
    while True:
        if node.x < leftmost.x or (node.x == leftmost.x and node.y < leftmost.y):
            leftmost = node
        node = node.next
        if node is start:
            break
    return leftmost


def find_hole_bridge(hole, outer):
    p = outer
    hx, hy = hole.x, hole.y
    qx = float("-inf")
    m = None
    while True:
        if hy <= p.y and hy >= p.next.y and p.next.y != p.y:
            x = p.x + (hy - p.y) * (p.next.x - p.x) / (p.next.y - p.y)
            if hx >= x > qx:
                qx = x
                m = p if p.x < p.next.x else p.next
        p = p.next
        if p is outer:
            break
    if m is None:
        return None
    if hole.x == m.x and hole.y == m.y:
        return m
    stop = m
    mx, my = m.x, m.y
    tan_min = float("inf")
    p = m
    while True:
        if (
            hx >= p.x >= mx
            and hx != p.x
            and point_in_triangle(hx if hy < my else qx, hy, mx, my, qx if hy < my else hx, hy, p.x, p.y)
        ):
            tan = abs(hy - p.y) / (hx - p.x)
            if locally_inside(p, hole) and (
                tan < tan_min or (tan == tan_min and (p.x > m.x or (p.x == m.x and sector_contains_sector(m, p))))
            ):
                m = p
                tan_min = tan
        p = p.next
        if p is stop:
            break
    return m


def bridge_hits_holes(hole, bridge, holes):
    a = hole
    b = bridge
    for other in holes:
        p = other
        while True:
            if intersects_nodes(a, b, p, p.next) and not (
                equals(a, p) or equals(a, p.next) or equals(b, p) or equals(b, p.next)
            ):
                return True
            p = p.next
            if p is other:
                break
    return False


def visible_bridge(hole, outer, holes):
    best = None
    best_d = None
    p = outer
    while True:
        if not bridge_hits_holes(hole, p, holes) and locally_inside(p, hole) and not intersects_polygon(hole, p):
            d = (p.x - hole.x) ** 2 + (p.y - hole.y) ** 2
            if best is None or d < best_d:
                best = p
                best_d = d
        p = p.next
        if p is outer:
            break
    return best


def eliminate_hole(hole, outer, holes):
    bridge = find_hole_bridge(hole, outer)
    if bridge is None or bridge_hits_holes(hole, bridge, holes) or intersects_polygon(hole, bridge):
        bridge = visible_bridge(hole, outer, holes)
    if bridge is None:
        raise RuntimeError(f"no bridge for hole {hole.i}")
    split_polygon(bridge, hole)
    return outer


def eliminate_holes(outer, holes):
    queue = []
    for hole in holes:
        left = get_leftmost(hole)
        queue.append((left, hole))
    queue.sort(key=lambda item: item[0].x, reverse=True)
    remaining = [hole for _, hole in queue]
    for left, hole in queue:
        remaining = [h for h in remaining if h is not hole]
        outer = eliminate_hole(left, outer, remaining)
    return outer


def is_ear(ear):
    a, b, c = ear.prev, ear, ear.next
    if area_nodes(a, b, c) >= 0:
        return False
    p = ear.next.next
    while p is not ear.prev:
        if (
            point_in_triangle(a.x, a.y, b.x, b.y, c.x, c.y, p.x, p.y)
            and area_nodes(p.prev, p, p.next) >= 0
        ):
            return False
        p = p.next
    return True


def earcut_linked(ear, triangles):
    if ear is None:
        return
    stop = ear
    guard = 0
    while ear.prev is not ear.next and guard < 100000:
        guard += 1
        prev, nxt = ear.prev, ear.next
        if is_ear(ear):
            triangles.append((prev.i, ear.i, nxt.i))
            prev.next = nxt
            nxt.prev = prev
            ear = nxt.next
            stop = nxt.next
            continue
        ear = nxt
        if ear is stop:
            # Cure local self-intersections by clipping anyway if possible.
            cured = False
            p = ear
            while True:
                if p.i != p.next.i and intersects_nodes(p.prev, p, p.next, p.next.next):
                    triangles.append((p.prev.i, p.i, p.next.i))
                    p.next.next.prev = p
                    p.next = p.next.next
                    cured = True
                    break
                p = p.next
                if p is ear:
                    break
            if not cured:
                raise RuntimeError("earcut stuck")
            stop = ear


def triangulate_holes(verts, outer, holes):
    outer_node = linked_ring(verts, outer, clockwise=False)
    hole_nodes = [linked_ring(verts, h, clockwise=True) for h in holes]
    if hole_nodes:
        outer_node = eliminate_holes(outer_node, hole_nodes)
    triangles = []
    earcut_linked(outer_node, triangles)
    kept = []
    for a, b, c in triangles:
        if len({a, b, c}) < 3:
            continue
        if abs(signed_area(verts, [a, b, c])) < 1:
            continue
        kept.append((a, b, c))
    if not kept:
        raise RuntimeError("empty triangulation")
    return kept


def decompose(verts, outer, holes):
    outer = orient(verts, outer, True)
    holes = [orient(verts, h, False) for h in holes]
    if not holes:
        return [outer]
    tris = triangulate_holes(verts, outer, holes)
    merged = merge_tris(verts, tris)
    if pieces_ok(verts, merged, holes):
        return merged
    pieces = [list(t) for t in tris]
    if pieces_ok(verts, pieces, holes):
        return pieces
    raise RuntimeError("triangulation overlap")


def pieces_ok(verts, pieces, holes):
    samples = [cycle_sample(verts, p) for p in pieces]
    for i, p in enumerate(pieces):
        if not simple_piece(verts, p, []):
            return False
        for hole in holes:
            if pip(verts, orient(verts, p, True), cycle_sample(verts, hole)):
                return False
        for j in range(i + 1, len(pieces)):
            if pip(verts, orient(verts, p, True), samples[j]) or pip(verts, orient(verts, pieces[j], True), samples[i]):
                return False
    return True


def hole_outlines(verts, faces, child_ids):
    if not child_ids:
        return []
    parent = {c: c for c in child_ids}

    def find(x):
        while parent[x] != x:
            parent[x] = parent[parent[x]]
            x = parent[x]
        return x

    vert_owner = {}
    for c in child_ids:
        for v in faces[c]["pts"]:
            if v in vert_owner:
                parent[find(c)] = find(vert_owner[v])
            else:
                vert_owner[v] = c
    groups = {}
    for c in child_ids:
        groups.setdefault(find(c), []).append(c)
    outlines = []
    for members in groups.values():
        if len(members) == 1:
            outlines.append(faces[members[0]]["pts"])
            continue
        counts = Counter()
        directed = {}
        for c in members:
            pts = faces[c]["pts"]
            for i, a in enumerate(pts):
                b = pts[(i + 1) % len(pts)]
                key = (min(a, b), max(a, b))
                counts[key] += 1
                directed[key] = (a, b)
        border = [directed[e] for e, n in counts.items() if n == 1]
        loops = walk_edges(border, verts)
        if not loops:
            raise RuntimeError("hole union failed")
        # The outer contour is the loop with largest absolute area.
        outlines.append(max(loops, key=lambda loop: abs(signed_area(verts, loop))))
    return outlines


def walk_edges(edges, verts):
    adj = defaultdict(list)
    for i, (a, b) in enumerate(edges):
        adj[a].append(i)
        adj[b].append(i)
    unused = set(range(len(edges)))
    loops = []
    while unused:
        start = min(unused)
        a, b = edges[start]
        unused.remove(start)
        loop = [a]
        prev, cur = a, b
        guard = 0
        while cur != loop[0] and guard < 10000:
            loop.append(cur)
            incoming = math.atan2(verts[cur][1] - verts[prev][1], verts[cur][0] - verts[prev][0])
            best = None
            best_turn = None
            for i in adj[cur]:
                if i not in unused:
                    continue
                u, v = edges[i]
                nxt = v if u == cur else u
                outgoing = math.atan2(verts[nxt][1] - verts[cur][1], verts[nxt][0] - verts[cur][0])
                turn = (outgoing - incoming) % (2 * math.pi)
                if best is None or turn < best_turn:
                    best = (i, nxt)
                    best_turn = turn
            if best is None:
                break
            unused.remove(best[0])
            prev, cur = cur, best[1]
            guard += 1
        if cur == loop[0] and len(loop) >= 3:
            loops.append(loop)
    return loops


def convert(data, lumps, mapname):
    verts, lines, sides, sectors, things = parse_map(data, lumps, mapname)
    verts, segs, splits, dups = merge_and_split(verts, lines)
    hes, cycles = extract_cycles(verts, segs)
    faces, parent, children = build_faces(verts, hes, cycles)
    notes = Counter()
    notes["splits"] = splits
    notes["dups"] = dups
    notes["faces"] = len(faces)
    out_loops = []  # (sec, loop)
    used = set()
    for i, face in enumerate(faces):
        if parent[i] >= 0:
            # emitted as a hole of an ancestor; still emit this face as its own sector
            pass
        holes = hole_outlines(verts, faces, children[i])
        try:
            pieces = decompose(verts, face["pts"], holes)
        except Exception as e:
            notes["fail"] += 1
            notes[f"fail:{e}"] += 1
            continue
        if holes:
            notes["holed"] += 1
            notes["pieces"] += len(pieces)
        for piece in pieces:
            if len(piece) < 3 or len(piece) != len(set(piece)):
                notes["badpiece"] += 1
                continue
            out_loops.append((face["sec"], piece))
        used.add(face["sec"])
    missing = [s for s in range(len(sectors)) if s not in used]
    notes["missing"] = len(missing)
    notes["out"] = len(out_loops)
    notes["closed"] = sum(1 for s in sectors if s["ceil"] <= s["floor"])
    notes["things"] = len(things)
    notes["specials"] = sum(1 for s in sectors if s["spec"])
    notes["linespec"] = sum(1 for ln in lines if ln["special"])
    notes["sky"] = sum(1 for s in sectors if s["ct"] == "F_SKY1")
    return {
        "verts": verts,
        "sectors": sectors,
        "loops": out_loops,
        "notes": notes,
        "missing_ids": missing,
        "things": things,
        "lines": lines,
    }


def validate_like(result):
    verts = result["verts"]
    loops = result["loops"]
    sectors = result["sectors"]
    errors = []
    if len(verts) > 4096:
        errors.append("too many verts")
    if len(loops) > 1024:
        errors.append(f"too many sectors {len(loops)}")
    edges = Counter()
    used = {}
    interiors = []
    scaled = [(x * SCALE, y * SCALE) for x, y in verts]
    for sec, loop in loops:
        if len(loop) < 3 or len(loop) != len(set(loop)):
            errors.append("bad loop")
            continue
        if len(loop) > 1024:
            errors.append("loop too long")
        floor = sectors[sec]["floor"] * SCALE
        ceil = sectors[sec]["ceil"] * SCALE
        if sectors[sec]["ceil"] <= sectors[sec]["floor"]:
            ceil = floor + SCALE
        if not (floor < ceil):
            errors.append("height")
        for v in loop:
            p = scaled[v]
            if p in used and used[p] != v:
                errors.append("share")
            used[p] = v
        for i, a in enumerate(loop):
            b = loop[(i + 1) % len(loop)]
            e = (min(a, b), max(a, b))
            edges[e] += 1
            if edges[e] > 2:
                errors.append("edge>2")
        # overlap via sample
        sample = cycle_sample(verts, loop)
        interiors.append((sec, loop, sample))
    # crossings
    elist = list(edges)
    for i, (a, b) in enumerate(elist):
        for c, d in elist[i + 1 :]:
            if len({a, b, c, d}) < 4:
                continue
            pa, pb, pc, pd = verts[a], verts[b], verts[c], verts[d]
            def cr(p, q, r):
                return (q[0] - p[0]) * (r[1] - p[1]) - (q[1] - p[1]) * (r[0] - p[0])
            if cr(pa, pb, pc) * cr(pa, pb, pd) < 0 and cr(pc, pd, pa) * cr(pc, pd, pb) < 0:
                errors.append("cross")
                break
        if errors and errors[-1] == "cross":
            break
    for i, (s1, l1, p1) in enumerate(interiors):
        for s2, l2, p2 in interiors[i + 1 :]:
            if pip(verts, orient(verts, l1, True), p2) or pip(verts, orient(verts, l2, True), p1):
                errors.append("overlap")
                return errors
    return errors


def main():
    wad = Path(sys.argv[1]) if len(sys.argv) > 1 else WAD
    data, ident, lumps = load_wad(wad)
    print("wad", ident, "maps", sum(1 for n, _, _ in lumps if n.startswith("MAP") and len(n) == 5))
    for i in range(1, 33):
        name = f"MAP{i:02d}"
        try:
            result = convert(data, lumps, name)
            errors = validate_like(result)
            n = result["notes"]
            print(
                f"{name} out {n['out']:4} faces {n['faces']:3} holed {n['holed']:2} "
                f"fail {n['fail']:2} missing {n['missing']} closed {n['closed']:2} "
                f"errors {errors[:4]} missids {result['missing_ids']}"
            )
        except Exception as e:
            print(name, "EXC", type(e).__name__, e)


if __name__ == "__main__":
    main()
