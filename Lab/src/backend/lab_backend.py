# -*- coding: utf-8 -*-
"""
Line camera lab backend worker - JSON-RPC 2.0 over stdio, framed with
Content-Length headers (the LSP / DAP transport), so the C# half is
StreamJsonRpc rather than hand-rolled correlation code:

    Content-Length: 61\r\n
    \r\n
    {"jsonrpc":"2.0","id":1,"method":"load","params":{"path":"film.png"}}

Methods
-------
  load(path, merge=10, merge_y=None,  -> {path, width, height, threshold, inkIsDark, mode, merge, mergeY,
       mode='fixed', alpha=0.5,           alpha, alphaY, eps, epsY, minSamples, inkMask, pieces,
       alpha_y=None, eps=0.5,             objects: [{id, layer, box, ink, pieces, holes, hull, mask}], ms}
       eps_y=None, min_samples=3)
                                          (split the picture into regions; mode 'fixed' grows the ink by
                                          merge x merge_y px as the lab, 'graph' joins 8-connected pieces
                                          by a size-scaled gap, 'dbscan' groups them by DBSCAN on
                                          that gap (eps as alpha, min_samples a core's pieces),
                                          'none' keeps every piece apart;
                                          merge_y / alpha_y default to merge / alpha)
  group(similarity=0.5, turns=1,      -> {model, method, minSize, preference, converged, turns, similarity,
        model='small', method='linkage',   ids, sim, groups, pieces, embedMs, ms}
        min_size=2, preference=0.5)       (the loaded regions grouped by their pieces through DINOv2-small,
                                          -base or ('fourier') the Fourier descriptor of the outline, which
                                          takes no turns: sim is how alike every pair of regions is (each piece's best
                                          match in the other, pieces within 2x in size, the lower way),
                                          rows and columns in the order of ids; groups biggest first;
                                          method 'linkage': a group's regions on average at least
                                          `similarity` alike; 'hdbscan': HDBSCAN, groups of at least
                                          min_size, similarity not used, the regions in none one a group;
                                          'affinity': Affinity Propagation with that preference;
                                          pieces: {region, box, ink}, every 8-connected piece, none
                                          left out; turns > 1 averages the embedding over turned crops)
                                          %TEMP%/LineCameraLab/films; panel 1 cut wide is kept as the
                                          source of the test cases)
  teach(films)                        -> {width, height, threshold, inkIsDark, taught, regions, rois,
                                          films: [{path, role, message, align}], align (film 2's), maps,
                                          pictures, ms}
                                          (film 1 is the golden and must be the picture loaded; its
                                          regions are the loaded ones in the groups of the last group
                                          call, none if not grouped; every further film is aligned and
                                          its ink added; every region starts with the default limits;
                                          pictures {name: path} of every step: coarse_n, fine_n, second_n,
                                          before_after_n for film n, inkprob of all the films merged)
  limits(group, tolerance, min_area[, min_thickness, match_min, ink_min, ink_max]) -> {regions}
                                          (every region of the group takes these: tolerance and smallest
                                          defect (px), the two a print's kind changes; thinnest defect (px),
                                          smallest match score, ink ratio range; those left out stay)
  saveModel(folder)                   -> {folder, files}   (from then on every change is written there)
  openModel(folder)                   -> {folder, name, width, height, threshold, inkIsDark, taught,
                                          rois, groups: [{group, regions, tolerance, minArea, minThickness,
                                          matchMin, inkMin, inkMax}], pictures}
  inspect(path)                       -> {what, passed, located, summary, reason, align, failed, defects,
                                          cards, blobs, pictures, ...}
                                          (a frame from a file through the inspector against the model taught or
                                          opened; cards: every defect, worst first, no picture yet (card);
                                          the test cases are frames too: tools/run_cases.py writes them)
  card(index)                         -> {picture}   (defect `index` of the last inspection zoomed, drawn now)
  ping()                              -> {pong: true}
  shutdown()                          -> {bye: true}, then the read loop stops

Errors use the spec's reserved codes plus three of our own: -32001 when the
image or the maths fails, -32002 when a value is well-formed but out of range,
-32003 when the DINOv2 model asked for or onnxruntime is missing (group only).

Run standalone to smoke-test:  python lab_backend.py --selftest
"""
import base64
import io
import json
import os
import sys
import time

import cv2

import regions_core
from lab.session import Lab

PARSE_ERROR = -32700
INVALID_REQUEST = -32600
METHOD_NOT_FOUND = -32601
INVALID_PARAMS = -32602
INTERNAL_ERROR = -32603
# The spec reserves -32000..-32099 for applications. Domain validation stays out of
# -32602: StreamJsonRpc surfaces -32602 as RemoteMethodNotFoundException.
LAB_ERROR = -32001       # the image could not be read, or the maths failed
INVALID_RANGE = -32002       # a parameter arrived well-formed but out of range
NO_MODEL = -32003            # group: no DINOv2 model, or no onnxruntime



class RpcError(Exception):
    def __init__(self, code, message, data=None):
        super().__init__(message)
        self.code = code
        self.message = message
        self.data = data

    def to_json(self):
        obj = {'code': self.code, 'message': self.message}
        if self.data is not None:
            obj['data'] = self.data
        return obj


# ======================= FRAMING =======================
def read_message(stream):
    """Read one Content-Length framed message. Returns None at end of stream."""
    headers = {}
    while True:
        line = stream.readline()
        if not line:
            return None                     # peer closed the pipe
        line = line.strip()
        if not line:
            break                           # blank line ends the header block
        if b':' in line:
            name, _, value = line.partition(b':')
            headers[name.strip().lower()] = value.strip()

    raw_len = headers.get(b'content-length')
    if raw_len is None:
        raise RpcError(INVALID_REQUEST, "message has no Content-Length header")
    return stream.read(int(raw_len)).decode('utf-8')


def write_message(stream, obj):
    body = json.dumps(obj, separators=(',', ':')).encode('utf-8')
    stream.write(b"Content-Length: " + str(len(body)).encode('ascii') + b"\r\n\r\n")
    stream.write(body)
    stream.flush()


def hull(o):
    """Convex hull of an object's ink, in picture pixels: the outline drawn round a merged object."""
    pts = cv2.findNonZero(o.ink)
    x, y = o.box[0], o.box[1]
    return [[int(px) + x, int(py) + y] for px, py in cv2.convexHull(pts)[:, 0, :]]


def png64(mask):
    """A 0/255 mask as a base64 PNG: the UI tints it in the group's colour."""
    ok, buf = cv2.imencode('.png', mask)
    return base64.b64encode(buf.tobytes()).decode('ascii')


class Backend:
    """The RPC methods. One instance holds the loaded picture for the session."""

    def __init__(self):
        self.engine = None
        self.groups = None            # the last group call's groups, as indices into engine.objs
        self.lab = Lab()
        self.stop = False

    def _engine(self):
        if self.engine is None:
            raise RpcError(INVALID_RANGE, "no picture loaded: call load first")
        return self.engine

    # ---------- methods ----------
    def rpc_load(self, path, merge=10, mode='fixed', alpha=0.5, merge_y=None, alpha_y=None, eps=0.5, eps_y=None,
                 min_samples=3):
        merge, alpha, eps, min_samples = int(merge), float(alpha), float(eps), int(min_samples)
        eps_y = eps if eps_y is None else float(eps_y)
        if mode not in ('fixed', 'graph', 'dbscan', 'none'):
            raise RpcError(INVALID_RANGE, "mode must be 'fixed', 'graph', 'dbscan' or 'none', got {!r}".format(mode))
        if not (0.05 <= eps <= 5 and 0.05 <= eps_y <= 5):
            raise RpcError(INVALID_RANGE, "eps and eps_y must be 0.05..5, got {} and {}".format(eps, eps_y))
        if not 1 <= min_samples <= 50:
            raise RpcError(INVALID_RANGE, "min_samples must be 1..50, got {}".format(min_samples))
        if not 2 <= merge <= 200:
            raise RpcError(INVALID_RANGE, "merge must be 2..200 px, got {}".format(merge))
        if not 0.05 <= alpha <= 5:
            raise RpcError(INVALID_RANGE, "alpha must be 0.05..5, got {}".format(alpha))
        merge_y = merge if merge_y is None else int(merge_y)
        alpha_y = alpha if alpha_y is None else float(alpha_y)
        if not 1 <= merge_y <= 200:
            raise RpcError(INVALID_RANGE, "merge_y must be 1..200 px, got {}".format(merge_y))
        if not 0.05 <= alpha_y <= 5:
            raise RpcError(INVALID_RANGE, "alpha_y must be 0.05..5, got {}".format(alpha_y))
        try:
            self.engine = regions_core.Engine(path, merge, mode, alpha, merge_y, alpha_y, eps, eps_y, min_samples)
            self.groups = None
        except (FileNotFoundError, ValueError) as exc:
            raise RpcError(LAB_ERROR, str(exc), {'type': type(exc).__name__}) from exc
        e = self.engine
        return {
            'path': os.path.abspath(path),
            'width': int(e.gray.shape[1]),
            'height': int(e.gray.shape[0]),
            'threshold': e.threshold,
            'inkIsDark': bool(e.ink_is_dark),
            'merge': e.merge,
            'mergeY': e.merge_y,
            'inkMask': png64(e.ink),          # step 1 as Otsu left it, before specks are dropped
            'mode': e.mode,
            'alpha': e.alpha,
            'alphaY': e.alpha_y,
            'eps': e.eps,
            'epsY': e.eps_y,
            'minSamples': e.min_samples,
            'pieces': e.graph['pieces'] if e.graph else 0,                     # graph, dbscan: 8-connected pieces
            'objects': [{
                'id': o.id,
                'layer': o.layer,
                'box': list(o.box),
                'ink': o.counts['ink'],
                'pieces': o.counts['pieces'],
                'holes': o.counts['holes'],
                'hull': hull(o),                  # the merged object outlined: convex hull of all its pieces
                'mask': png64(o.ink),
            } for o in e.objs],
            'ms': round(e.ms, 1),
        }

    def rpc_group(self, similarity=0.5, turns=1, model='small', method='linkage', min_size=2, preference=0.5):
        similarity, turns, min_size, preference = float(similarity), int(turns), int(min_size), float(preference)
        if not 0 <= similarity <= 1:
            raise RpcError(INVALID_RANGE, "similarity must be 0..1, got {}".format(similarity))
        if not 1 <= turns <= 8:
            raise RpcError(INVALID_RANGE, "turns must be 1..8, got {}".format(turns))
        if method not in ('linkage', 'hdbscan', 'affinity'):
            raise RpcError(INVALID_RANGE, "method must be linkage, hdbscan or affinity, got {}".format(method))
        if not 0 <= preference <= 1:
            raise RpcError(INVALID_RANGE, "preference must be 0..1, got {}".format(preference))
        if not 2 <= min_size <= 50:
            raise RpcError(INVALID_RANGE, "min_size must be 2..50, got {}".format(min_size))
        import dino
        if model not in dino.MODELS and model != 'fourier':
            raise RpcError(INVALID_RANGE, "model must be small, base or fourier, got {}".format(model))
        if model == 'fourier':
            turns = 1                                      # the descriptor does not see turning
        e = self._engine()
        ok, why = dino.available(model) if model != 'fourier' else (True, '')
        if not ok:
            raise RpcError(NO_MODEL, why)
        em = e.embeddings(turns, model)                    # slow the first time, then kept
        t0 = time.perf_counter()
        groups = e.groups(similarity, turns, model, method, min_size, preference)
        self.groups = groups
        ids = [o.id for o in e.objs]
        return {
            'model': dino.NAMES.get(model, 'Fourier descriptor'),
            'method': method,
            'minSize': min_size,
            'preference': preference,
            'converged': bool(e.converged),
            'turns': turns,
            'similarity': similarity,
            'ids': ids,
            'sim': [[round(float(v), 3) for v in row] for row in em['sim']],
            'groups': [[ids[i] for i in g] for g in groups],
            'pieces': [{
                'region': ids[p['region']],
                'box': list(p['box']),
                'ink': p['ink'],
            } for p in em['pieces']],
            'embedMs': round(em['ms'], 1),
            'ms': round((time.perf_counter() - t0) * 1000, 1),
        }

    def rpc_remove(self, ids):
        """Regions out of the picture's split (their ids, as load gave them): grouping and teaching go on without them.
        The groups made before are dropped (they were made with them); a new load brings every region back."""
        e = self._engine()
        gone = {int(i) for i in ids}
        keep = [o for o in e.objs if o.id not in gone]
        removed = len(e.objs) - len(keep)
        if removed:
            e.objs = keep
            e._emb = {}                                    # the embeddings were laid out by the regions there were
            self.groups = None
        return {'removed': removed, 'left': len(keep)}

    def _lab(self, f, *args, **kw):
        try:
            return f(*args, **kw)
        except (FileNotFoundError, ValueError, KeyError) as exc:
            raise RpcError(LAB_ERROR, str(exc), {'type': type(exc).__name__}) from exc

    def rpc_teach(self, films, always_level=None, ever_level=None, thin_core=None):
        if not films:
            raise RpcError(INVALID_PARAMS, "films is empty: film 1 is the golden")
        e = self._engine()
        if os.path.abspath(films[0]) != os.path.abspath(e.path):
            raise RpcError(INVALID_RANGE, "film 1 must be the picture loaded ({}), got {}".format(e.path, films[0]))
        levels = {}
        if always_level is not None or ever_level is not None:
            always, ever = int(always_level if always_level is not None else 250), int(ever_level if ever_level is not None else 6)
            if not 1 <= ever <= always <= 255:
                raise RpcError(INVALID_RANGE, "levels must be 1 <= ever_level <= always_level <= 255, got {} and {}".format(ever, always))
            levels.update(always=always, ever=ever)
        if thin_core is not None:
            if not 0 <= float(thin_core) <= 10:
                raise RpcError(INVALID_RANGE, "thin_core must be 0..10 px, got {}".format(thin_core))
            levels['thin_core'] = float(thin_core)
        return self._lab(self.lab.teach, list(films), e.objs, self.groups, levels)

    def rpc_limits(self, group, tolerance, min_area, min_thickness=None, match_min=None, ink_min=None, ink_max=None):
        tolerance, min_area = float(tolerance), int(min_area)
        if not 0 <= tolerance <= 10:
            raise RpcError(INVALID_RANGE, "tolerance must be 0..10 px, got {}".format(tolerance))
        if not 1 <= min_area <= 5000:
            raise RpcError(INVALID_RANGE, "min_area must be 1..5000 px, got {}".format(min_area))
        limits = {'tolerance_px': tolerance, 'min_defect_area_px': min_area}
        if min_thickness is not None:
            if not 0 <= int(min_thickness) <= 50:
                raise RpcError(INVALID_RANGE, "min_thickness must be 0..50 px, got {}".format(min_thickness))
            limits['min_defect_thickness_px'] = int(min_thickness)
        if match_min is not None:
            if not -1 <= float(match_min) <= 1:
                raise RpcError(INVALID_RANGE, "match_min must be -1..1, got {}".format(match_min))
            limits['match_score_min'] = float(match_min)
        if (ink_min is None) != (ink_max is None):
            raise RpcError(INVALID_PARAMS, "ink_min and ink_max go together")
        if ink_min is not None:
            if not 0 <= float(ink_min) <= float(ink_max) <= 10:
                raise RpcError(INVALID_RANGE, "ink ratio must be 0 <= ink_min <= ink_max <= 10, got {}..{}".format(ink_min, ink_max))
            limits['ink_ratio_min'], limits['ink_ratio_max'] = float(ink_min), float(ink_max)
        return {'regions': self._lab(self.lab.limits, int(group), **limits)}

    def rpc_saveModel(self, folder):
        return self._lab(self.lab.save, folder)

    def rpc_openModel(self, folder):
        return self._lab(self.lab.open, folder)

    def rpc_inspect(self, path):
        return self._lab(self.lab.inspect, path)

    def rpc_card(self, index):
        return {'picture': self._lab(self.lab.card, int(index))}

    def rpc_ping(self):
        return {'pong': True}

    def rpc_shutdown(self):
        self.stop = True
        return {'bye': True}

    # ---------- dispatch ----------
    def invoke(self, method, params):
        fn = getattr(self, 'rpc_' + method, None) if method.isidentifier() else None
        if fn is None:
            raise RpcError(METHOD_NOT_FOUND, "unknown method: {!r}".format(method))
        try:
            if params is None:
                return fn()
            if isinstance(params, dict):
                return fn(**params)
            if isinstance(params, list):
                return fn(*params)
        except TypeError as exc:
            raise RpcError(INVALID_PARAMS, str(exc)) from exc   # unknown keyword, or wrong arity
        raise RpcError(INVALID_PARAMS, "params must be an object or an array")

    def handle_one(self, req):
        """Run a single request object. Returns a response, or None for a notification."""
        if not isinstance(req, dict):
            return error_response(None, RpcError(INVALID_REQUEST, "request must be an object"))
        rid = req.get('id')
        is_notification = 'id' not in req
        try:
            if req.get('jsonrpc') != '2.0':
                raise RpcError(INVALID_REQUEST, "jsonrpc must be exactly \"2.0\"")
            method = req.get('method')
            if not isinstance(method, str):
                raise RpcError(INVALID_REQUEST, "method must be a string")
            result = self.invoke(method, req.get('params'))
        except RpcError as exc:
            return None if is_notification else error_response(rid, exc)
        except Exception as exc:                  # never let the loop die
            err = RpcError(INTERNAL_ERROR, "{}: {}".format(type(exc).__name__, exc))
            return None if is_notification else error_response(rid, err)
        return None if is_notification else {'jsonrpc': '2.0', 'id': rid, 'result': result}

    def handle_payload(self, text):
        """Parse and run one frame, which the spec allows to be a batch array."""
        try:
            payload = json.loads(text)
        except ValueError as exc:
            return error_response(None, RpcError(PARSE_ERROR, str(exc)))
        if isinstance(payload, list):
            if not payload:
                return error_response(None, RpcError(INVALID_REQUEST, "empty batch"))
            replies = [r for r in (self.handle_one(item) for item in payload) if r]
            return replies or None
        return self.handle_one(payload)

    # ---------- loop ----------
    def serve(self, stdin=None, stdout=None):
        stdin = stdin if stdin is not None else sys.stdin.buffer
        stdout = stdout if stdout is not None else sys.stdout.buffer
        while not self.stop:
            try:
                text = read_message(stdin)
            except RpcError as exc:
                write_message(stdout, error_response(None, exc))
                continue
            if text is None:
                break                              # client closed the pipe
            reply = self.handle_payload(text)
            if reply is not None:
                write_message(stdout, reply)


def error_response(rid, exc):
    return {'jsonrpc': '2.0', 'id': rid, 'error': exc.to_json()}


# ======================= SELF TEST =======================
def test_film(path):
    """A small printed film to test on: dark print on light film - words, pads, a hatched pad, traces, icons."""
    import numpy as np
    rng = np.random.default_rng(1)
    img = np.full((600, 1000), 215, np.uint8)
    ink = 40
    for k, word in enumerate(["POWER", "START", "TEMP", "SPIN"]):
        cv2.putText(img, word, (60 + 150 * k, 90), cv2.FONT_HERSHEY_SIMPLEX, 0.9, ink, 2, cv2.LINE_AA)
    for k in range(6):                                              # solid pads
        cv2.rectangle(img, (60 + 70 * k, 160), (100 + 70 * k, 200), ink, -1)
    for x in range(560, 660, 6):                                    # a hatched pad
        cv2.line(img, (x, 160), (x, 240), ink, 2)
    for k in range(5):                                              # parallel traces
        cv2.line(img, (60, 300 + 14 * k), (700, 300 + 14 * k), ink, 2)
    for k in range(4):                                              # ring icons
        cv2.circle(img, (120 + 110 * k, 480), 26, ink, 4)
    cv2.line(img, (780, 120), (780, 540), ink, 2)                   # one long trace
    img = np.clip(img + rng.normal(0, 3, img.shape), 0, 255).astype(np.uint8)
    cv2.imwrite(path, img)


def selftest():
    """Drive the worker through an in-memory framed pipe and print a summary (group needs the DINOv2
    model; without it those calls answer -32003)."""
    import tempfile
    folder = tempfile.mkdtemp(prefix="lab_selftest_")
    film = os.path.join(folder, "film.png")
    test_film(film)
    import numpy as np
    shot = cv2.imread(film, cv2.IMREAD_GRAYSCALE)                  # film 2: the same print shifted (7, 4) px
    second = os.path.join(folder, "film_2.png")
    cv2.imwrite(second, cv2.warpAffine(shot, np.float32([[1, 0, 7], [0, 1, 4]]), shot.shape[::-1],
                                      borderMode=cv2.BORDER_REPLICATE))
    model = os.path.join(folder, "model")
    calls = [
        {'jsonrpc': '2.0', 'id': 1, 'method': 'ping'},
        {'jsonrpc': '2.0', 'id': 2, 'method': 'load', 'params': {'path': film}},
        {'jsonrpc': '2.0', 'id': 3, 'method': 'load', 'params': {'path': film, 'merge': 16}},
        {'jsonrpc': '2.0', 'id': 4, 'method': 'load', 'params': {'path': film, 'merge': 20, 'merge_y': 4}},
        {'jsonrpc': '2.0', 'id': 5, 'method': 'load', 'params': {'path': film, 'mode': 'graph', 'alpha': 0.5}},
        {'jsonrpc': '2.0', 'id': 6, 'method': 'load', 'params': {'path': film, 'mode': 'graph', 'alpha': 0.8, 'alpha_y': 0.2}},
        {'jsonrpc': '2.0', 'id': 18, 'method': 'load', 'params': {'path': film, 'mode': 'none'}},                     # no merge
        {'jsonrpc': '2.0', 'id': 22, 'method': 'load', 'params': {'path': film, 'mode': 'dbscan', 'eps': 0.5, 'min_samples': 3}},
        {'jsonrpc': '2.0', 'id': 7, 'method': 'load', 'params': {'path': film, 'mode': 'graph', 'alpha': 9}},   # -32002
        {'jsonrpc': '2.0', 'id': 8, 'method': 'load', 'params': {'path': film, 'merge': 500}},                  # -32002
        {'jsonrpc': '2.0', 'id': 9, 'method': 'load', 'params': {'path': film, 'mode': 'blob'}},                # -32002
        {'jsonrpc': '2.0', 'id': 10, 'method': 'load', 'params': {'path': 'nope.png'}},                        # -32001
        {'jsonrpc': '2.0', 'id': 11, 'method': 'nope'},                                                        # -32601
        {'jsonrpc': '2.0', 'id': 12, 'method': 'load', 'params': {'bogus': 1}},                                # -32602
        {'jsonrpc': '2.0', 'id': 13, 'method': 'load', 'params': {'path': film}},
        {'jsonrpc': '2.0', 'id': 14, 'method': 'group', 'params': {'similarity': 0.5}},
        {'jsonrpc': '2.0', 'id': 15, 'method': 'group', 'params': {'similarity': 0.8}},
        {'jsonrpc': '2.0', 'id': 16, 'method': 'group', 'params': {'similarity': 1.5}},                     # -32002
        {'jsonrpc': '2.0', 'id': 19, 'method': 'group', 'params': {'method': 'hdbscan', 'min_size': 2}},
        {'jsonrpc': '2.0', 'id': 20, 'method': 'group', 'params': {'model': 'large'}},                      # -32002
        {'jsonrpc': '2.0', 'id': 21, 'method': 'group', 'params': {'method': 'affinity', 'preference': 0.5}},
        {'jsonrpc': '2.0', 'id': 23, 'method': 'group', 'params': {'model': 'fourier'}},
        {'jsonrpc': '2.0', 'id': 30, 'method': 'teach', 'params': {'films': [film, second]}},
        {'jsonrpc': '2.0', 'id': 31, 'method': 'teach', 'params': {'films': [second]}},                      # -32002
        {'jsonrpc': '2.0', 'id': 41, 'method': 'teach', 'params': {'films': [film, second], 'always_level': 5, 'ever_level': 6}},  # -32002
        {'jsonrpc': '2.0', 'id': 42, 'method': 'teach', 'params': {'films': [film, second], 'always_level': 200, 'ever_level': 20,
                                                                  'thin_core': 2.5}},
        {'jsonrpc': '2.0', 'id': 43, 'method': 'teach', 'params': {'films': [film, second]}},                # the defaults again
        {'jsonrpc': '2.0', 'id': 32, 'method': 'limits', 'params': {'group': 1, 'tolerance': 2.5, 'min_area': 40}},
        {'jsonrpc': '2.0', 'id': 33, 'method': 'limits', 'params': {'group': 1, 'tolerance': 12, 'min_area': 40}},   # -32002
        {'jsonrpc': '2.0', 'id': 38, 'method': 'limits', 'params': {'group': 1, 'tolerance': 2, 'min_area': 24, 'min_thickness': 2,
                                                                  'match_min': 0.55, 'ink_min': 0.8, 'ink_max': 1.2}},
        {'jsonrpc': '2.0', 'id': 40, 'method': 'limits', 'params': {'group': 1, 'tolerance': 2, 'min_area': 24,
                                                                  'ink_min': 1.3, 'ink_max': 1.2}},                # -32002
        {'jsonrpc': '2.0', 'id': 34, 'method': 'saveModel', 'params': {'folder': model}},
        {'jsonrpc': '2.0', 'id': 35, 'method': 'openModel', 'params': {'folder': model}},
        {'jsonrpc': '2.0', 'id': 36, 'method': 'inspect', 'params': {'path': second}},
        {'jsonrpc': '2.0', 'id': 37, 'method': 'inspect', 'params': {'path': 'nope.png'}},                 # -32001
        {'jsonrpc': '2.0', 'id': 39, 'method': 'card', 'params': {'index': 0}},                              # -32001: none
        {'jsonrpc': '2.0', 'id': 17, 'method': 'shutdown'},
    ]
    buf = io.BytesIO()
    for call in calls:
        write_message(buf, call)
    buf.seek(0)
    out = io.BytesIO()
    t0 = time.perf_counter()
    Backend().serve(buf, out)
    elapsed = (time.perf_counter() - t0) * 1000

    out.seek(0)
    while (text := read_message(out)) is not None:
        r = json.loads(text)
        rid = r.get('id')
        if 'error' in r:
            print("id={:<4} error {:>6}  {}".format(str(rid), r['error']['code'], r['error']['message'][:60]))
            continue
        res = r['result']
        if 'ids' in res:
            how = ("HDBSCAN min {}".format(res['minSize']) if res['method'] == 'hdbscan'
                   else "affinity preference {}{}".format(res['preference'], "" if res['converged'] else ", not converged")
                   if res['method'] == 'affinity' else "similarity {}".format(res['similarity']))
            bits = "{} {} regions, {}: groups {}; {} pieces, embed {} ms".format(
                res['model'], len(res['ids']), how, [len(g) for g in res['groups']], len(res['pieces']),
                res['embedMs'])
        elif 'objects' in res:
            how = ("graph alpha {} x {}, {} pieces".format(res['alpha'], res['alphaY'], res['pieces'])
                   if res['mode'] == 'graph' else "no merge" if res['mode'] == 'none'
                   else "dbscan eps {} x {}, min {}, {} pieces".format(res['eps'], res['epsY'], res['minSamples'], res['pieces'])
                   if res['mode'] == 'dbscan' else "fixed {} x {} px".format(res['merge'], res['mergeY']))
            bits = "{} x {}, threshold {}, {} regions, {}, {} ms".format(
                res['width'], res['height'], res['threshold'], len(res['objects']), how, res['ms'])
        elif 'maps' in res:
            a = res['align'] or {}
            bits = "teach {} x {}, {}; film 2 {}, aligned {}/{} at {} px; certain {}, InkEver {}; {} pictures".format(
                res['width'], res['height'], res['regions'], res['films'][1]['role'], a.get('used'), a.get('tried'),
                a.get('residual'), res['maps']['certain'], res['maps']['ink_ever'], len(res['pictures']))
        elif 'passed' in res:
            bits = "inspect {}: {}; {} pictures".format(res['what'], res['summary'], len(res['pictures']))
        elif 'rois' in res:
            bits = "model {} x {}, {} regions, groups {}".format(res['width'], res['height'], res['rois'],
                                                                 [(g['group'], g['regions'], g['tolerance'], g['minArea']) for g in res['groups']])
        else:
            bits = json.dumps(res)[:110]
        print("id={:<4} ok           {}".format(str(rid), bits))
    print("\nreplies stop after shutdown, as intended.  total {:.0f} ms".format(elapsed))


if __name__ == '__main__':
    if '--selftest' in sys.argv:
        selftest()
    else:
        Backend().serve()
