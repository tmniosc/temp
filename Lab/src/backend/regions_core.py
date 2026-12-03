# -*- coding: utf-8 -*-
"""
Region splitting for Film Vision: from the golden picture to its regions, then the regions
grouped by how alike they look. Which kind a region is (Pad, Text, Trace...) is not needed
to find defects - fine traces are held to 1 px in any region - and the four rules that named
them are often wrong, so the groups are not named: they only show which regions look alike.

    1  ink       Otsu threshold; the side covering less of the picture is the ink
    2  merge     how the 8-connected pieces of ink become regions, X across and Y down:
                 fixed  as the lab (regions.build): dense ink (box blur fill >= 0.22)
                        grown by an X x Y ellipse = dense regions; the ink left over,
                        grown in the room they left = sparse (trace) regions. Under
                        10 px (dense) / 30 px (sparse) of ink is a speck and dropped
                 graph  neighbouring pieces join when their gaps gx, gy satisfy
                        (gx / (aX s))^2 + (gy / (aY s))^2 <= 1, s = the longer side of
                        the smaller piece; under 30 px of ink is dropped
                 none   no merge: every piece is a region; under 30 px of ink is dropped
                 dbscan DBSCAN on the pieces, the same score as graph with eps in place of
                        alpha: a piece with at least min_samples pieces (itself counted)
                        within eps is a core; cores within eps join, a piece within eps
                        of a core joins its nearest core, any other piece is a region of
                        its own; min_samples 1 is graph itself; under 30 px of ink is
                        dropped
    3  regions   each region is its own ink pixels (nothing drawn round them), with a
                 box, a convex hull for the UI to shade, and its ink / pieces / holes
    4  groups    every 8-connected piece of every region, none left out, through DINOv2-small
                 or -base (dino.py, optional) or the Fourier descriptor of its outline. Two
                 regions are
                 as alike as their pieces: each piece's best
                 match in the other region, only among pieces at most SIZE_RATIO apart in
                 size, averaged over the pieces weighted by their ink; the lower of the two
                 ways. Then on 1 - that, as many groups as there are kinds of region, nothing
                 named, by one of:
                 linkage  average linkage cut at the similarity asked for
                 hdbscan  HDBSCAN with a smallest group size: no threshold, the groups that
                          stay together longest; a region in none is a group of one
                 affinity Affinity Propagation: every region picks an exemplar among the
                          regions; the preference sets how readily a region is its own
"""
from __future__ import annotations

import time
from dataclasses import dataclass, field

import cv2
import numpy as np

DENSE_FILL = 0.22       # share of ink in the density window above which print counts as dense
MIN_INK_PX = 10         # a dense object with less ink is a speck
MIN_TRACE_INK_PX = 30   # a sparse piece holds at least this much ink
SIZE_RATIO = 2.0        # grouping: two pieces compare only when the longer side of one is at most this times the other's
FD_POINTS = 128         # Fourier descriptor: the outline resampled to this many points
FD_HARMONICS = 8        # Fourier descriptor: |c_2..c_9| and |c_-1..c_-8|, over |c_1|
FD_SIGMA = 0.4          # Fourier descriptor: similarity exp(-d^2 / 2 sigma^2) of the descriptor distance d


@dataclass
class Obj:
    id: int
    layer: str                   # "dense", "sparse" (fixed merge) or "graph"
    box: tuple                   # x, y, w, h in picture pixels
    ink: np.ndarray              # the object's own ink pixels (0 / 255), cut to box
    counts: dict = field(default_factory=dict)      # ink px, pieces, holes (shown in the UI)


# ======================= 1. INK =======================
def ink_mask(gray: np.ndarray) -> tuple[np.ndarray, int, bool]:
    """(ink mask, threshold, ink is dark). Print covers less of a film than the film does."""
    th, dark = cv2.threshold(gray, 0, 255, cv2.THRESH_BINARY_INV | cv2.THRESH_OTSU)
    ink_is_dark = cv2.countNonZero(dark) * 2 < gray.size
    _, ink = cv2.threshold(gray, th, 255, cv2.THRESH_BINARY_INV if ink_is_dark else cv2.THRESH_BINARY)
    return ink, int(round(th)), ink_is_dark


# ======================= 2. OBJECTS =======================
def zones(ink: np.ndarray, merge: int, merge_y: int | None = None) -> dict:
    """The dense zones and the sparse zones of regions.build, before they are cut into cells. `merge` is the
    growth across (x), `merge_y` along the height (y), the same when not given: the window and the growth are
    then a (2 merge + 1) x (2 merge_y + 1) box and ellipse instead of a square and a circle."""
    my = merge if merge_y is None else merge_y
    k = (2 * merge + 1, 2 * my + 1)                                    # (width, height)
    density = cv2.blur(ink, k)                                         # mean of 0/255 = local fill
    _, dense = cv2.threshold(density, DENSE_FILL * 255, 255, cv2.THRESH_BINARY)
    dense = cv2.bitwise_and(dense, ink)                                # dense INK, not the halo round it
    kernel = cv2.getStructuringElement(cv2.MORPH_ELLIPSE, k)
    dense_zones = cv2.dilate(dense, kernel)
    not_dense = cv2.bitwise_not(dense_zones)
    sparse = cv2.bitwise_and(ink, not_dense)
    sparse_zones = cv2.bitwise_and(cv2.dilate(sparse, kernel), not_dense)
    return {"dense_zones": dense_zones, "sparse": sparse, "sparse_zones": sparse_zones}


def objects(ink: np.ndarray, merge: int, z: dict | None = None, merge_y: int | None = None) -> list[Obj]:
    z = z if z is not None else zones(ink, merge, merge_y)
    found = []
    for layer, zone, layer_ink, min_ink in (("dense", z["dense_zones"], ink, MIN_INK_PX),
                                            ("sparse", z["sparse_zones"], z["sparse"], MIN_TRACE_INK_PX)):
        count, labels, stats, _ = cv2.connectedComponentsWithStats(zone, connectivity=8, ltype=cv2.CV_32S)
        for i in range(1, count):
            x, y, w, h = (int(v) for v in stats[i, :4])
            here = np.where((labels[y:y + h, x:x + w] == i) & (layer_ink[y:y + h, x:x + w] > 0), 255, 0).astype(np.uint8)
            px = int(cv2.countNonZero(here))
            if px < min_ink:
                continue
            # the box shrinks to the ink: the zone is the ink grown by `merge`, the object is its ink
            bx, by, bw, bh = cv2.boundingRect(here)
            here = here[by:by + bh, bx:bx + bw].copy()
            found.append(Obj(len(found), layer, (x + bx, y + by, bw, bh), here))
    return found


def no_merge(ink: np.ndarray, min_ink: int = MIN_TRACE_INK_PX) -> list[Obj]:
    """Every 8-connected piece of ink with at least min_ink px is a region of its own, nothing joined."""
    n, lab, stats, _ = cv2.connectedComponentsWithStats(ink, connectivity=8)
    found = []
    for i in range(1, n):
        x, y, w, h, area = (int(v) for v in stats[i])
        if area < min_ink:
            continue
        here = np.where(lab[y:y + h, x:x + w] == i, 255, 0).astype(np.uint8)
        found.append(Obj(len(found), "piece", (x, y, w, h), here))
    return found


def _join(n: int, a: np.ndarray, b: np.ndarray) -> np.ndarray:
    """Union-find over pieces 1..n joined at the pairs a[i] - b[i]: each piece's root (0 stays 0)."""
    parent = np.arange(n + 1)

    def root(i):
        while parent[i] != i:
            parent[i] = parent[parent[i]]
            i = parent[i]
        return i

    for x, y in zip(a, b):
        rx, ry = root(x), root(y)
        if rx != ry:
            parent[ry] = rx
    return np.array([root(i) for i in range(n + 1)])


def piece_graph(ink: np.ndarray, alpha: float, min_ink: int = MIN_TRACE_INK_PX,
                alpha_y: float | None = None, min_samples: int | None = None) -> tuple[list[Obj], dict]:
    """The other way to merge: join 8-connected PIECES of ink by the gap between them, the allowed gap scaled to
    the pieces' size, instead of growing all the ink by one fixed distance.

        pieces     8-connected components of the ink
        neighbours the background is split among the pieces by nearest ink (distance transform with labels);
                   two pieces whose parts touch are neighbours; where they meet, the nearest ink pixel of each
                   gives the GAP across (gx) and along the height (gy), in background pixels between them
        join       two neighbours belong together when (gx / (alpha s))^2 + (gy / (alpha_y s))^2 <= 1 at some
                   place where they meet, s = the longer side of the smaller piece's box: a letter 30 px tall
                   may sit 15 px from the next at alpha 0.5, a speck 3 px across only 1 px, so dust does not
                   stick to the print beside it; alpha_y (the same when not given) set lower than alpha joins
                   the letters of a line without joining the lines
        dbscan     with min_samples given, DBSCAN on the neighbours, alpha as eps: a piece with at least
                   min_samples - 1 neighbours scoring 1 or less is a core; cores join through such neighbours, a
                   piece that is not a core joins the core it scores least with, a piece with no core near
                   is a region of its own (noise); min_samples 1 makes every piece a core, as the rule above
        objects    the groups of joined pieces (a piece may join through a chain); a group with less ink than
                   `min_ink` is dropped (30 px, as the sparse layer: on LG panel 1 at alpha 0.5, 129 groups of
                   10 px and more, 46 of 30 px and more - the rest is dust)

    Returns the objects and, for the Merge view, the pieces' count and the edges of the minimum spanning tree of
    the neighbour graph: [x1, y1, x2, y2 (the two pieces' centres), kept (1 / 0), score]; score is the left
    side of the rule above, joined at 1 or less.
    """
    count, cc, stats, cent = cv2.connectedComponentsWithStats(ink, connectivity=8, ltype=cv2.CV_32S)
    n = count - 1
    if n <= 0:
        return [], {"pieces": 0, "edges": []}
    # every pixel belongs to the piece whose ink is nearest
    dist, lab = cv2.distanceTransformWithLabels(np.where(ink > 0, 0, 255).astype(np.uint8), cv2.DIST_L2, 5,
                                                labelType=cv2.DIST_LABEL_PIXEL)
    to_piece = np.zeros(int(lab.max()) + 1, np.int32)
    to_piece[lab[ink > 0]] = cc[ink > 0]                              # each ink pixel labels itself
    owner = to_piece[lab]

    # where the parts of two pieces meet (horizontally or vertically adjacent pixels of two owners), the nearest
    # ink pixel of each side gives the gap across and along; the smallest score per pair of pieces
    ay = alpha if alpha_y is None else alpha_y
    ys, xs = np.nonzero(ink)
    lx = np.zeros(int(lab.max()) + 1, np.int32)
    ly = np.zeros(int(lab.max()) + 1, np.int32)
    lx[lab[ys, xs]], ly[lab[ys, xs]] = xs, ys
    size = np.maximum(stats[:, cv2.CC_STAT_WIDTH], stats[:, cv2.CC_STAT_HEIGHT]).astype(np.float64)
    keys, scores = [], []
    for a, b, la, lb in ((owner[:, :-1], owner[:, 1:], lab[:, :-1], lab[:, 1:]),
                         (owner[:-1, :], owner[1:, :], lab[:-1, :], lab[1:, :])):
        meet = a != b
        A, B, LA, LB = a[meet], b[meet], la[meet], lb[meet]
        gx = np.maximum(0, np.abs(lx[LA] - lx[LB]) - 1).astype(np.float64)
        gy = np.maximum(0, np.abs(ly[LA] - ly[LB]) - 1).astype(np.float64)
        s = np.minimum(size[A], size[B])
        scores.append(np.sqrt((gx / (alpha * s)) ** 2 + (gy / (ay * s)) ** 2))
        keys.append(np.minimum(A, B).astype(np.int64) * (n + 1) + np.maximum(A, B).astype(np.int64))
    keys, scores = np.concatenate(keys), np.concatenate(scores)
    order = np.lexsort((scores, keys))
    keys, first = np.unique(keys[order], return_index=True)
    scores = scores[order][first]
    pa, pb = (keys // (n + 1)).astype(np.int32), (keys % (n + 1)).astype(np.int32)
    near = scores <= 1.0
    if min_samples is not None:                                       # DBSCAN: cores, their border, noise
        core = 1 + np.bincount(np.concatenate([pa[near], pb[near]]), minlength=n + 1) >= min_samples
        both = near & core[pa] & core[pb]
        ja, jb = list(pa[both]), list(pb[both])
        border = {}                                                    # a piece that is not a core: its nearest core
        for x, y, s in zip(pa[near], pb[near], scores[near]):
            for piece, other in ((x, y), (y, x)):
                if not core[piece] and core[other] and s < border.get(piece, (np.inf, 0))[0]:
                    border[piece] = (s, other)
        ja += list(border)
        jb += [other for _, other in border.values()]
        group = _join(n, np.array(ja, np.int64), np.array(jb, np.int64))
        kept = group[pa] == group[pb]
    else:
        kept = near
        group = _join(n, pa[kept], pb[kept])

    # the minimum spanning tree of the neighbour graph, only to draw: which joins were made, which were refused
    mst_parent = np.arange(n + 1)

    def mst_root(i):
        while mst_parent[i] != i:
            mst_parent[i] = mst_parent[mst_parent[i]]
            i = mst_parent[i]
        return i

    edges = []
    for i in np.argsort(scores, kind="stable"):
        ra, rb = mst_root(pa[i]), mst_root(pb[i])
        if ra == rb:
            continue
        mst_parent[rb] = ra
        (x1, y1), (x2, y2) = cent[pa[i]], cent[pb[i]]
        edges.append([round(float(x1), 1), round(float(y1), 1), round(float(x2), 1), round(float(y2), 1),
                      int(kept[i]), round(float(scores[i]), 3)])

    # objects: each group of pieces, its own ink only
    glab = group[cc]
    glab[cc == 0] = 0
    found = []
    for g in np.unique(group[1:]):
        members = np.nonzero(group[1:] == g)[0] + 1
        px = int(stats[members, cv2.CC_STAT_AREA].sum())
        if px < min_ink:
            continue
        x0 = int(stats[members, cv2.CC_STAT_LEFT].min())
        y0 = int(stats[members, cv2.CC_STAT_TOP].min())
        x1 = int((stats[members, cv2.CC_STAT_LEFT] + stats[members, cv2.CC_STAT_WIDTH]).max())
        y1 = int((stats[members, cv2.CC_STAT_TOP] + stats[members, cv2.CC_STAT_HEIGHT]).max())
        here = np.where(glab[y0:y1, x0:x1] == g, 255, 0).astype(np.uint8)
        found.append(Obj(len(found), "graph" if min_samples is None else "dbscan", (x0, y0, x1 - x0, y1 - y0), here))
    return found, {"pieces": n, "edges": edges}


# ======================= ENGINE =======================
def count(o: Obj) -> None:
    """What the UI shows of a region: its ink, pieces and holes."""
    pieces = cv2.connectedComponents(o.ink, connectivity=8)[0] - 1
    _, hierarchy = cv2.findContours(o.ink, cv2.RETR_CCOMP, cv2.CHAIN_APPROX_NONE)
    holes = 0 if hierarchy is None else int(sum(1 for hcy in hierarchy[0] if hcy[3] >= 0))
    o.counts = {"ink": int(cv2.countNonZero(o.ink)), "pieces": pieces, "holes": holes}


# ======================= 4. GROUPS =======================
def region_pieces(o: Obj, k: int) -> list[dict]:
    """Every 8-connected piece of region k, however small: its box in picture pixels, its ink and its own ink cut
    to the box. None is left out, so every piece weighs in by its ink."""
    n, lab, st, _ = cv2.connectedComponentsWithStats(o.ink, connectivity=8)
    out = []
    for i in range(1, n):
        x, y, w, h, area = (int(v) for v in st[i])
        crop = np.where(lab[y:y + h, x:x + w] == i, 255, 0).astype(np.uint8)
        out.append({"region": k, "box": (x + o.box[0], y + o.box[1], w, h), "ink": area, "crop": crop})
    return out


def piece_set_similarity(s: np.ndarray, sizes: np.ndarray, ink: np.ndarray, region: np.ndarray, n: int) -> np.ndarray:
    """How alike every pair of the n regions is from their pieces (s: the cosine similarity of every pair of pieces, with
    their sizes, ink and regions): each piece of a takes its best match among the pieces of b, only among pieces at
    most SIZE_RATIO apart in size (others count 0); the mean over a's pieces, weighted by their ink, is a -> b, and
    the similarity is the lower of a -> b and b -> a. A region of letters matches another letter by letter; a logo
    matches no letter, as no letter is near its size. Weighted by ink, a big trace with dots on it is mostly the
    trace; and with the lower way, a lone dot that finds itself among those dots does not make the two alike
    (the trace finds nothing in the dot). Regions with no pieces are 0 to all."""
    ratio = np.maximum(sizes[:, None], sizes[None, :]) / np.minimum(sizes[:, None], sizes[None, :])
    s = np.where(ratio <= SIZE_RATIO, s, 0.0)
    best = np.zeros((len(s), n))                                       # each piece's best match in each region
    has = np.bincount(region, minlength=n) > 0
    for b in np.flatnonzero(has):
        best[:, b] = s[:, region == b].max(axis=1)
    one_way = np.zeros((n, n))
    w = ink.astype(np.float64)
    for a in np.flatnonzero(has):
        mine = region == a
        one_way[a] = w[mine] @ best[mine] / w[mine].sum()
    return np.clip(np.minimum(one_way, one_way.T), 0.0, 1.0)


def fourier(crop: np.ndarray, points: int = FD_POINTS, h: int = FD_HARMONICS) -> np.ndarray:
    """Fourier descriptor of a piece's outer contour: |c_2..c_h+1| and |c_-1..c_-h|, each over |c_1|.

    The contour is read as complex numbers z = x + iy, resampled to `points` points evenly by arc length and
    turned to run counter-clockwise, so c_1 is the circle every closed curve starts from. Moving the piece changes
    only c_0 (left out), scaling multiplies every c_k by one factor (divided out by |c_1|), turning it or starting
    elsewhere multiplies c_k by a phase (the magnitude takes it out); a mirror image has the same magnitudes.
    Holes are not on the outer contour: a ring and a disc, an O and a dot, have the same descriptor."""
    contours, _ = cv2.findContours(crop, cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_NONE)
    c = max(contours, key=cv2.contourArea)[:, 0, :].astype(np.float64)
    if len(c) < 4:                                                     # a speck has no shape to speak of
        return np.zeros(2 * h)
    closed = np.vstack([c, c[:1]])
    s = np.concatenate([[0.0], np.cumsum(np.linalg.norm(np.diff(closed, axis=0), axis=1))])
    t = np.linspace(0, s[-1], points, endpoint=False)
    x, y = np.interp(t, s, closed[:, 0]), np.interp(t, s, closed[:, 1])
    if np.sum(x * np.roll(y, -1) - np.roll(x, -1) * y) < 0:          # signed area: one direction for all
        x, y = x[::-1], y[::-1]
    f = np.fft.fft(x + 1j * y) / points
    c1 = max(abs(f[1]), 1e-9)
    return np.concatenate([np.abs(f[2:2 + h]), np.abs(f[-1:-1 - h:-1])]) / c1


def fourier_similarity(fd: np.ndarray, sigma: float = FD_SIGMA) -> np.ndarray:
    """How alike every pair of pieces is by their Fourier descriptors, 0..1: exp(-d^2 / 2 sigma^2) of the Euclidean
    distance d between the descriptors, so it takes the place of DINOv2's cosine."""
    d2 = ((fd[:, None, :] - fd[None, :, :]) ** 2).sum(-1)
    return np.exp(-d2 / (2 * sigma ** 2))


def linkage(d: np.ndarray) -> list[tuple[float, list[int], list[int]]]:
    """Every merge of average linkage on the distance matrix `d`, closest first: (distance, members of one
    side, of the other). The distance between two groups is the mean distance between their members; when a
    and b merge, the distance from any group k is (na d(k,a) + nb d(k,b)) / (na + nb) (Lance-Williams), so one
    matrix is updated in place instead of averaging member pairs again at every step."""
    n = len(d)
    d = d.astype(np.float64).copy()
    np.fill_diagonal(d, np.inf)
    members = {i: [i] for i in range(n)}
    history = []
    for _ in range(n - 1):
        a, b = divmod(int(np.argmin(d)), n)
        if a > b:
            a, b = b, a                                                # a keeps the merged group
        na, nb = len(members[a]), len(members[b])
        history.append((float(d[a, b]), list(members[a]), list(members[b])))
        row = (na * d[a] + nb * d[b]) / (na + nb)
        d[a, :], d[:, a] = row, row
        d[a, a] = np.inf
        d[b, :], d[:, b] = np.inf, np.inf
        members[a] = members[a] + members.pop(b)
    return history


def cut(n: int, history, distance: float) -> list[list[int]]:
    """Replay the merges at or below `distance`; the groups biggest first."""
    owner = list(range(n))
    groups = {i: [i] for i in range(n)}
    for dist, a, b in history:
        if dist > distance:
            break
        ga, gb = owner[a[0]], owner[b[0]]
        groups[ga] += groups.pop(gb)
        for i in groups[ga]:
            owner[i] = ga
    return sorted(groups.values(), key=lambda g: (-len(g), min(g)))


def hdbscan(d: np.ndarray, min_size: int = 2) -> list[list[int]]:
    """HDBSCAN (Campello, Moulavi & Sander 2013) on the distance matrix `d`, `min_size` the smallest group and
    the neighbour count for the core distance, as scikit-learn's default (min_samples = min_cluster_size):

        core       each point's distance to its (min_size - 1)-th nearest other point
        reach      mutual reachability max(core a, core b, d(a, b)): a point in a thin spot is pushed away
        tree       single linkage on that (Prim's minimum spanning tree, edges joined shortest first)
        condense   read from the top, at lambda = 1 / distance: a split where both sides keep min_size points
                   is two new groups; a side smaller than that is points falling out of the group
        stability  a group's sum over its points of (lambda it leaves at - lambda the group was born at)
        select     from the bottom, a group is kept if it is more stable than its kept groups below together
                   (excess of mass); the whole set is never one group

    Returns the groups biggest first, every point in none (noise) as a group of one."""
    n = len(d)
    min_size = max(2, int(min_size))
    if n < 2 * min_size:                                               # no split can leave two groups
        return [[i] for i in range(n)]
    d = np.maximum(d.astype(np.float64), 0.0)
    np.fill_diagonal(d, 0.0)
    core = np.sort(d, axis=1)[:, min_size - 1]
    reach = np.maximum(np.maximum(core[:, None], core[None, :]), d)

    # Prim: the minimum spanning tree of reach
    done = np.zeros(n, bool)
    best, src = reach[0].copy(), np.zeros(n, int)
    done[0] = True
    edges = []
    for _ in range(n - 1):
        j = int(np.argmin(np.where(done, np.inf, best)))
        edges.append((float(best[j]), int(src[j]), j))
        done[j] = True
        closer = ~done & (reach[j] < best)
        best[closer], src[closer] = reach[j, closer], j
    return _hdbscan_tree(n, sorted(edges), min_size)


def _hdbscan_tree(n: int, edges: list, min_size: int) -> list[list[int]]:
    """The tree part of HDBSCAN: the n - 1 edges (distance, a, b) of a spanning tree, shortest first, into the
    groups kept (biggest first, every point in none a group of one)."""
    # single linkage: node n + i joins two nodes at edges[i]
    up, node_of = list(range(n)), list(range(n))                       # union-find, and each root's tree node

    def find(x):
        while up[x] != x:
            up[x] = up[up[x]]
            x = up[x]
        return x

    kids, size, height = {}, [1] * n, [0.0] * n
    for i, (dist, a, b) in enumerate(edges):
        ra, rb = find(a), find(b)
        na, nb, node = node_of[ra], node_of[rb], n + i
        kids[node] = (na, nb)
        size.append(size[na] + size[nb])
        height.append(dist)
        up[rb] = ra
        node_of[ra] = node

    def leaves(node):
        out, stack = [], [node]
        while stack:
            x = stack.pop()
            if x < n:
                out.append(x)
            else:
                stack.extend(kids[x])
        return out

    # condensed tree: groups numbered as they are born, parents before children
    lam = lambda dist: 1.0 / max(dist, 1e-3)
    birth, parent, gone = {0: 0.0}, {0: -1}, {0: []}                   # gone: (point, lambda it leaves at)
    stack = [(2 * n - 2, 0)]
    while stack:
        node, g = stack.pop()
        a, b = kids[node]
        level = lam(height[node])
        if size[a] >= min_size and size[b] >= min_size:               # a true split: two new groups
            for c in (a, b):
                new = len(birth)
                birth[new], parent[new], gone[new] = level, g, []
                stack.append((c, new))
            continue
        for c in (a, b):
            if size[c] >= min_size:
                stack.append((c, g))                                  # the group goes on, smaller
            else:
                gone[g].extend((x, level) for x in leaves(c))         # these fall out here
    children = {g: [c for c in birth if parent[c] == g] for g in birth}

    def members(g):
        out, stack = [], [g]
        while stack:
            x = stack.pop()
            out.extend(i for i, _ in gone[x])
            stack.extend(children[x])
        return out

    # stability: the points that fall out, and those that leave in a child group at the child's birth
    stability = {g: sum(l - birth[g] for _, l in gone[g])
                 + sum((birth[c] - birth[g]) * len(members(c)) for c in children[g]) for g in birth}

    keep = {}
    for g in sorted(birth, reverse=True):                             # children have higher numbers
        below = sum(stability[c] for c in children[g])
        if g == 0 or (children[g] and below > stability[g]):
            keep[g] = False
            stability[g] = max(below, stability[g])
        else:
            keep[g] = True
            stack = list(children[g])
            while stack:
                c = stack.pop()
                keep[c] = False
                stack.extend(children[c])
    groups = [sorted(members(g)) for g in birth if keep[g]]
    taken = {i for grp in groups for i in grp}
    groups += [[i] for i in range(n) if i not in taken]
    return sorted(groups, key=lambda grp: (-len(grp), min(grp)))


def affinity_propagation(s: np.ndarray, preference: float, damping: float = 0.9, max_iter: int = 1000,
                         stable: int = 50) -> tuple[list[list[int]], bool]:
    """Affinity Propagation (Frey & Dueck 2007) on the similarity matrix `s`: messages between the points until the
    exemplars stay the same `stable` rounds running.

        responsibility r(i, k)  how well k suits i as its exemplar, against i's best other choice
        availability   a(i, k)  how much backing k has from the others as an exemplar
        preference     s(k, k)  how readily k is an exemplar of its own: higher, more groups; a point joins an
                                exemplar about when it is more alike to it than this
        damping                 each round keeps this share of the last messages, so they do not swing

    Returns (groups biggest first, every point with the exemplar it is most alike to; converged)."""
    n = len(s)
    if n < 2:
        return [[i] for i in range(n)], True
    S = s.astype(np.float64).copy()
    np.fill_diagonal(S, preference)
    # equal similarities (the same print twice) can make two exemplars swap for ever: a tiny steady jitter
    S += 1e-9 * np.random.default_rng(0).standard_normal((n, n))
    R, A = np.zeros((n, n)), np.zeros((n, n))
    idx = np.arange(n)
    last, same, converged = None, 0, False
    for _ in range(max_iter):
        AS = A + S
        k = np.argmax(AS, axis=1)
        first = AS[idx, k]
        AS[idx, k] = -np.inf
        second = AS.max(axis=1)
        new = S - first[:, None]
        new[idx, k] = S[idx, k] - second
        R = damping * R + (1 - damping) * new
        Rp = np.maximum(R, 0)
        Rp[idx, idx] = R[idx, idx]
        new = Rp.sum(axis=0)[None, :] - Rp
        own = new[idx, idx].copy()
        new = np.minimum(new, 0)
        new[idx, idx] = own
        A = damping * A + (1 - damping) * new
        ex = (A[idx, idx] + R[idx, idx]) > 0
        same = same + 1 if last is not None and (ex == last).all() else 0
        last = ex
        if same >= stable and ex.any():
            converged = True
            break
    exemplars = np.flatnonzero(last)
    if len(exemplars) == 0:
        return [[i] for i in range(n)], converged
    label = exemplars[np.argmax(S[:, exemplars], axis=1)]
    label[exemplars] = exemplars
    groups = [np.flatnonzero(label == e).tolist() for e in exemplars]
    return sorted(groups, key=lambda grp: (-len(grp), min(grp))), converged


class Engine:
    """One picture split into regions; the embeddings for grouping are made on the first ask and kept."""

    def __init__(self, path: str, merge: int = 10, mode: str = "fixed", alpha: float = 0.5,
                 merge_y: int | None = None, alpha_y: float | None = None, eps: float = 0.5,
                 eps_y: float | None = None, min_samples: int = 3):
        t0 = time.perf_counter()
        gray = cv2.imdecode(np.fromfile(path, np.uint8), cv2.IMREAD_GRAYSCALE)   # fromfile: non-ASCII paths
        if gray is None:
            raise ValueError("cannot read an image from {}".format(path))
        self.path = path
        self.gray = gray
        self.merge = max(2, int(merge))
        self.merge_y = self.merge if merge_y is None else max(1, int(merge_y))
        self.mode, self.alpha = mode, float(alpha)
        self.alpha_y = self.alpha if alpha_y is None else float(alpha_y)
        self.eps = float(eps)
        self.eps_y = self.eps if eps_y is None else float(eps_y)
        self.min_samples = max(1, int(min_samples))
        self.ink, self.threshold, self.ink_is_dark = ink_mask(gray)
        if mode == "graph":                                             # pieces joined by a size-scaled gap
            self.zones = None
            self.objs, self.graph = piece_graph(self.ink, self.alpha, alpha_y=self.alpha_y)
        elif mode == "dbscan":                                          # pieces grouped by DBSCAN on the gaps
            self.zones = None
            self.objs, self.graph = piece_graph(self.ink, self.eps, alpha_y=self.eps_y, min_samples=self.min_samples)
        elif mode == "none":                                            # no merge: a region a piece
            self.zones, self.graph = None, None
            self.objs = no_merge(self.ink)
        else:                                                           # step 2.1 as the lab: grow by merge
            self.zones = zones(self.ink, self.merge, self.merge_y)
            self.objs, self.graph = objects(self.ink, self.merge, self.zones), None
        for o in self.objs:
            count(o)
        self.ms = (time.perf_counter() - t0) * 1000
        self._emb: dict[tuple, dict] = {}                                # by (turns, model): what grouping needs

    def embeddings(self, turns: int = 1, model: str = "small") -> dict:
        """Every piece of every region through DINOv2 (small about 60 ms a piece a turn) or, model "fourier", by the
        Fourier descriptor of its outline (fast, and turns do not matter: it does not see turning), once a turn count
        and model (DINOv2 also keeps every piece's embedding on disk, so a picture split again embeds only new
        pieces): {"pieces": region_pieces of all regions, "sim": how alike every pair of regions is
        (piece_set_similarity), "history": the average linkage, "ms"}."""
        if model == "fourier":
            turns = 1
        if (turns, model) not in self._emb:
            t0 = time.perf_counter()
            pieces = [p for k, o in enumerate(self.objs) for p in region_pieces(o, k)]
            n = len(self.objs)
            if pieces:
                if model == "fourier":
                    s = fourier_similarity(np.array([fourier(p["crop"]) for p in pieces]))
                else:
                    import dino
                    z = dino.embed([p["crop"] for p in pieces], turns, model)
                    s = z @ z.T
                size = np.array([max(p["box"][2], p["box"][3]) for p in pieces], float)
                sim = piece_set_similarity(s, size, np.array([p["ink"] for p in pieces]),
                                           np.array([p["region"] for p in pieces]), n)
            else:
                sim = np.zeros((n, n))
            history = linkage(1.0 - sim) if n > 1 else []
            self._emb[(turns, model)] = {"pieces": pieces, "sim": sim, "history": history,
                                         "ms": (time.perf_counter() - t0) * 1000}
        return self._emb[(turns, model)]

    def groups(self, similarity: float, turns: int = 1, model: str = "small", method: str = "linkage",
               min_size: int = 2, preference: float = 0.5) -> list[list[int]]:
        """The regions in groups, as indices into objs, biggest first; a region like no other is a group of one.
        method "linkage": groups whose members are on average at least `similarity` alike; "hdbscan": HDBSCAN
        with groups of at least `min_size`; "affinity": Affinity Propagation with `preference`."""
        em = self.embeddings(1 if model == "fourier" else turns, model)
        self.converged = True
        if method == "hdbscan":
            return hdbscan(1.0 - em["sim"], min_size)
        if method == "affinity":
            groups, self.converged = affinity_propagation(em["sim"], preference)
            return groups
        return cut(len(self.objs), em["history"], 1.0 - similarity)
