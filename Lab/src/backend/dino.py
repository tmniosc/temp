# -*- coding: utf-8 -*-
"""
DINOv2 embeddings of the regions, for grouping them by how alike they look - optional.

Two models, the same use: needs onnxruntime and the model's file in models/ (the ONNX exports of facebook/dinov2-*
by onnx-community on Hugging Face, Apache-2.0):

    small   models/dinov2_small.onnx   onnx-community/dinov2-small   onnx/model.onnx   88.5 MB   384 numbers
    base    models/dinov2_base.onnx    onnx-community/dinov2-base    onnx/model.onnx   346.6 MB  768 numbers

Without them the regions still split, only the grouping is missing; available() says which is missing.

    crop      the region's own ink, black on white, padded to a square with a 12 % margin, 224 x 224 px
              (so its size drops out), ImageNet mean / std
    embed     the CLS token of the last layer, 384 (small) or 768 (base) numbers, L2-normalised; with turns > 1 the crop is turned
              to 0, 360/turns, ... degrees and the embeddings are averaged, because the model is NOT
              turn-invariant by itself
    distance  cosine, as the Euclidean distance between the normalised vectors (|a - b|^2 = 2 - 2 cos)

Measured 2026-10-30 on single shapes (cut to the true number of kinds): the 20-shape film 100 % (it tells a ring from a disc,
which the Fourier descriptor cannot), the 96-shape film 61 % with one turn and 77 % with four (it joins
the three kinds of triangle, trefoil and quatrefoil, pentagon and hexagon: grouped by idea rather than by
exact shape). About 80 ms a region a turn on a CPU.

    cache     every crop's CLS (by the crop's own pixels, the turn and the model) is kept in models/cache/ and in
              memory, so a picture split again (another alpha: the pieces are the same 8-connected bits of ink) or the
              program started again embeds only the pieces it has not seen; "progress: embedding k / n pieces" goes to
              stderr while new ones are embedded (the window shows it)
"""
from __future__ import annotations

import hashlib
import os
import struct
import sys

import cv2
import numpy as np

MODELS = {"small": "dinov2_small.onnx", "base": "dinov2_base.onnx"}
NAMES = {"small": "DINOv2-small", "base": "DINOv2-base"}
SIZE = 224
MARGIN = 0.12
MEAN = np.array([0.485, 0.456, 0.406], np.float32)
STD = np.array([0.229, 0.224, 0.225], np.float32)
BATCH = 16

_sessions = {}
_cache = {}                     # model -> {key of a crop and turn: its CLS, L2-normalised}


def path(model: str = "small") -> str:
    """Where the model's file is."""
    return os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "models", MODELS[model]))


def available(model: str = "small") -> tuple[bool, str]:
    """(usable, why not)."""
    try:
        import onnxruntime  # noqa: F401
    except Exception as exc:                                           # not installed, or a broken wheel
        return False, "onnxruntime cannot be imported ({}): pip install onnxruntime".format(type(exc).__name__)
    if not os.path.isfile(path(model)):
        return False, "no model at {}".format(path(model))
    return True, ""


def _sess(model: str):
    if model not in _sessions:
        import onnxruntime as ort
        _sessions[model] = ort.InferenceSession(path(model), providers=["CPUExecutionProvider"])
    return _sessions[model]


def crop(ink: np.ndarray, angle: float = 0.0) -> np.ndarray:
    """The 3 x 224 x 224 input the model sees for one region, turned by `angle` degrees."""
    h, w = ink.shape
    side = int(max(h, w) * (1 + 2 * MARGIN)) + 2
    sq = np.zeros((side, side), np.uint8)
    y0, x0 = (side - h) // 2, (side - w) // 2
    sq[y0:y0 + h, x0:x0 + w] = ink
    if angle:
        m = cv2.getRotationMatrix2D((side / 2, side / 2), angle, 1.0)
        sq = cv2.warpAffine(sq, m, (side, side), flags=cv2.INTER_LINEAR)
    sq = cv2.resize(sq, (SIZE, SIZE), interpolation=cv2.INTER_AREA)
    img = 1.0 - sq.astype(np.float32) / 255                             # black ink on white film
    rgb = np.repeat(img[:, :, None], 3, axis=2)
    return ((rgb - MEAN) / STD).transpose(2, 0, 1)


def _cache_file(model: str) -> str:
    return os.path.join(os.path.dirname(path(model)), "cache", "dino_{}.npz".format(model))


def _key(ink: np.ndarray, angle: float) -> str:
    """A crop by its own pixels and the turn: the same piece of ink is the same key in any picture."""
    h = hashlib.sha1(struct.pack("<iid", ink.shape[0], ink.shape[1], angle))
    h.update(np.ascontiguousarray(ink).tobytes())
    return h.hexdigest()


def _cached(model: str) -> dict:
    """The model's cache, read from disk the first time (empty when there is none, or it cannot be read)."""
    if model not in _cache:
        kept = {}
        try:
            with np.load(_cache_file(model)) as f:
                kept = dict(zip((str(k) for k in f["keys"]), f["vecs"]))
        except (OSError, ValueError, KeyError):
            pass
        _cache[model] = kept
    return _cache[model]


def _save(model: str) -> None:
    """The cache written whole, through a temporary file so a reader never sees half of it."""
    kept = _cache[model]
    file = _cache_file(model)
    try:
        os.makedirs(os.path.dirname(file), exist_ok=True)
        with open(file + ".tmp", "wb") as fh:
            np.savez(fh, keys=np.array(list(kept), dtype="U40"), vecs=np.stack(list(kept.values())).astype(np.float32))
        os.replace(file + ".tmp", file)
    except OSError:
        pass                                                           # not kept: embedded again next time


def embed(inks: list[np.ndarray], turns: int = 1, model: str = "small") -> np.ndarray:
    """One L2-normalised row per region (CLS token, averaged over `turns` turns); crops seen before come from the
    cache, only the new ones go through the model."""
    angles = [360.0 * k / turns for k in range(turns)]
    jobs = [(i, a, _key(inks[i], a)) for i in range(len(inks)) for a in angles]
    kept = _cached(model)
    todo = list({k: (i, a, k) for i, a, k in jobs if k not in kept}.values())   # a crop met twice is embedded once
    for s in range(0, len(todo), BATCH):
        print("progress: embedding {} / {} pieces".format(s, len(todo)), file=sys.stderr, flush=True)
        part = todo[s:s + BATCH]
        batch = np.stack([crop(inks[i], a) for i, a, _ in part]).astype(np.float32)
        cls = _sess(model).run(None, {"pixel_values": batch})[0][:, 0]
        cls /= np.linalg.norm(cls, axis=1, keepdims=True)
        for (_, _, k), v in zip(part, cls):
            kept[k] = v.astype(np.float32)
    if todo:
        _save(model)
    sums = np.zeros((len(inks), len(next(iter(kept.values())))), np.float64)
    for i, _, k in jobs:
        sums[i] += kept[k]
    return sums / np.linalg.norm(sums, axis=1, keepdims=True)
