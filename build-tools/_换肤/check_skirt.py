"""Count true crossings of the baked skirt and leg surfaces from SkirtSmoke.cs.

Run with Python + numpy + scipy. No files are changed. Examples:
    python check_skirt.py
    python check_skirt.py skirt-original skirt-fixed --summary
    python check_skirt.py skirt-fixed-035 --model D:/path/to/model.vrm

Only moving skirt faces and leg/stocking faces are compared. The fixed waist
seam, duplicate body surfaces, clothes1 and garment self-intersections are
excluded. A pair counts only if the triangle interiors cross along a segment,
not for tangency, coplanarity, an AABB overlap or contact at a shared vertex.
Counts describe the sampled mesh, not pixel visibility or penetration depth.
"""
import argparse
import json
from pathlib import Path
import re
import struct
import sys

import numpy as np
from scipy.spatial import cKDTree


BASE = Path(__file__).resolve().parent / "build" / "ChatSmoke"
MODELS = Path(r"local-models")
PARTS = ("skirt", "leg", "stockings")


def read_surface(model):
    """Map original skin weights to triangles using the model's own indices."""
    with model.open("rb") as inp:
        magic, version, _, n, kind = struct.unpack("<4s4I", inp.read(20))
        if magic != b"glTF" or version != 2 or kind != 0x4E4F534A:
            raise ValueError(f"Not a GLB 2.0 VRM: {model}")
        doc = json.loads(inp.read(n))
        _, chunk = struct.unpack("<2I", inp.read(8))
        if chunk != 0x004E4942:
            raise ValueError("Missing GLB binary chunk")
        start = inp.tell()

        def accessor(key):
            a = doc["accessors"][key]
            view = doc["bufferViews"][a["bufferView"]]
            dtype = np.dtype({5121: "u1", 5123: "<u2", 5125: "<u4", 5126: "<f4"}[a["componentType"]])
            width = {"VEC4": 4, "SCALAR": 1}[a["type"]]
            stride = view.get("byteStride", width * dtype.itemsize)
            offset = a.get("byteOffset", 0)
            inp.seek(start + view.get("byteOffset", 0))
            data = np.ndarray((a["count"], width), dtype, buffer=inp.read(view["byteLength"]),
                              offset=offset, strides=(stride, dtype.itemsize))
            if a.get("normalized"):
                data = data / np.iinfo(dtype).max
            return data

        obj = next(o for o in doc["nodes"] if "mesh" in o and "skin" in o)
        bones = [doc["nodes"][i]["name"] for i in doc["skins"][obj["skin"]]["joints"]]
        faces = {}
        for primitive in doc["meshes"][obj["mesh"]]["primitives"]:
            part = doc["materials"][primitive["material"]]["name"]
            if part not in PARTS:
                continue
            prefix = ("Skirt_",) if part == "skirt" else ("Leg", "Knee", "Ankle")
            mask = np.array([name.startswith(prefix) for name in bones])
            a = primitive["attributes"]
            weight = (mask[accessor(a["JOINTS_0"])] * accessor(a["WEIGHTS_0"])).sum(axis=1)
            tri = accessor(primitive["indices"]).reshape(-1, 3).astype(np.int64)
            # No triangles straddling the seam to the fixed belt or torso.
            keep = (weight[tri] > .01).all(axis=1)
            if not keep.any() or part in faces:
                raise ValueError(f"Unexpected primitive or weights for {part}: {model}")
            faces[part] = tri, keep
        if set(faces) != set(PARTS):
            raise ValueError(f"Missing skirt/leg/stockings primitives: {model}")
        return faces


def bind(directory, model):
    raw = read_surface(model)
    result = {}
    for part in PARTS:
        reference, keep = raw[part]
        disk = np.fromfile(directory / (part + ".tri"), dtype="<i4").reshape(-1, 3)
        # UniVRM combines primitive vertex buffers and flips triangle winding.
        if disk.shape != reference.shape or not np.array_equal(
                np.sort(disk, axis=1) - disk.min(), np.sort(reference, axis=1) - reference.min()):
            raise ValueError(f"Mesh topology differs from {model}: {directory}/{part}.tri")
        result[part] = disk[keep]
    return result


def candidates(a, b):
    """Broad phase using enclosing spheres in size buckets, then exact AABBs."""
    loa, hia = a.min(axis=1), a.max(axis=1)
    lob, hib = b.min(axis=1), b.max(axis=1)
    ca, cb = (loa + hia) * .5, (lob + hib) * .5
    ra = np.linalg.norm(hia - loa, axis=1) * .5
    rb = np.linalg.norm(hib - lob, axis=1) * .5
    buckets = np.frexp(rb)[1]
    indices = []
    for k in np.unique(buckets):
        pick = np.flatnonzero(buckets == k)
        tree = cKDTree(cb[pick])
        rows = tree.query_ball_point(ca, ra + rb[pick].max(), return_sorted=False)
        count = np.fromiter(map(len, rows), dtype=np.intp, count=len(rows))
        if not count.any():
            continue
        i = np.repeat(np.arange(len(a)), count)
        j = pick[np.concatenate(rows[count > 0]).astype(np.intp)]
        ok = ((hia[i] >= lob[j]) & (hib[j] >= loa[i])).all(axis=1)
        indices.append((i[ok], j[ok]))
    if not indices:
        return np.array([], dtype=int), np.array([], dtype=int)
    return tuple(np.concatenate(xs) for xs in zip(*indices))


def normal(t):
    v = np.cross(t[:, 1] - t[:, 0], t[:, 2] - t[:, 0])
    return v / np.maximum(np.linalg.norm(v, axis=1, keepdims=True), 1e-30)


def crossings(a, b):
    i, j = candidates(a, b)
    if len(i) == 0:
        return i, j
    u, v = a[i], b[j]
    nu, nv = normal(u), normal(v)
    du = np.einsum("ijk,ik->ij", u - v[:, :1], nv)
    dv = np.einsum("ijk,ik->ij", v - u[:, :1], nu)
    eps = 1e-7 * np.linalg.norm(np.ptp(a.reshape(-1, 3), axis=0))
    valid = ((du.min(axis=1) < -eps) & (du.max(axis=1) > eps) &
             (dv.min(axis=1) < -eps) & (dv.max(axis=1) > eps))
    if not valid.any():
        return i[valid], j[valid]
    axis = np.cross(nu[valid], nv[valid])
    axis /= np.maximum(np.linalg.norm(axis, axis=1, keepdims=True), 1e-30)

    def span(t, d):
        # Cut the triangle by the opposite plane, project its two cut points
        # onto the planes' intersection line, and intersect the two intervals.
        h = np.einsum("ijk,ik->ij", t[valid], axis)
        d = d[valid]
        d2, h2 = np.roll(d, 1, axis=1), np.roll(h, 1, axis=1)
        hit = (d >= 0) != (d2 >= 0)
        projection = h + (h2 - h) * d / np.where(hit, d - d2, 1.)
        return np.where(hit, projection, np.inf).min(axis=1), np.where(hit, projection, -np.inf).max(axis=1)

    s0, s1 = span(u, du)
    t0, t1 = span(v, dv)
    hit = np.minimum(s1, t1) - np.maximum(s0, t0) > eps
    return i[valid][hit], j[valid][hit]


def frame_key(path):
    match = re.fullmatch(r"(.+?)(\d*)", path.stem)
    tag, frame = match.groups()
    order = {"idle": 0, "Dragging": 1, "Sitting": 2, "Dancing": 3}
    return order.get(tag.split("-")[0], 4), tag, int(frame or 0)


def analyze(directory, model, summary):
    faces = bind(directory, model)
    other = np.concatenate([faces["leg"], faces["stockings"]])
    largest = max(t.max() for t in faces.values())
    results = {}
    paths = sorted(directory.glob("*.xyz"), key=frame_key)
    if not paths:
        raise ValueError(f"No .xyz frames in {directory}")
    print(directory.name, "faces", *(f"{key}={len(val)}" for key, val in faces.items()))
    if not summary:
        print("frame                pairs  skirt_faces  leg_faces  stocking_faces")
    for path in paths:
        # The first four triples are hip and knee joints, not mesh vertices.
        points = np.fromfile(path, dtype="<f4").reshape(-1, 3)[4:].astype(np.float64)
        if len(points) <= largest or not np.isfinite(points).all():
            raise ValueError(f"Incomplete or non-finite frame: {path}")
        i, j = crossings(points[faces["skirt"]], points[other])
        u = np.unique(j)
        legs = int(np.count_nonzero(u < len(faces["leg"])))
        stats = len(i), len(np.unique(i)), legs, len(u) - legs
        results[path.stem] = stats
        if not summary:
            print(f"{path.stem:20} {stats[0]:5} {stats[1]:12} {stats[2]:10} {stats[3]:15}")
    print("action                hit/frames   pair_sum  skirt_face_sum  worst_frame:skirt_faces")
    groups = {}
    for path in paths:
        groups.setdefault(frame_key(path)[1], []).append(path.stem)
    groups["TOTAL"] = list(results)
    for tag, keys in groups.items():
        worst = max(keys, key=lambda key: results[key][1])
        pairs = sum(results[key][0] for key in keys)
        skirt = sum(results[key][1] for key in keys)
        hit = sum(results[key][0] != 0 for key in keys)
        print(f"{tag:20} {hit:4}/{len(keys):<6} {pairs:10} {skirt:15}  {worst}:{results[worst][1]}")
    return results


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("directories", nargs="*", type=Path, help="Absolute paths or names under build/ChatSmoke")
    parser.add_argument("--summary", action="store_true", help="Hide individual frame rows")
    parser.add_argument("--model", type=Path, help="Use the specified source VRM for skin weights")
    args = parser.parse_args()
    dirs = args.directories or [BASE / d for d in ("skirt-original", "skirt-fixed") if (BASE / d).is_dir()]
    if not dirs:
        parser.error("No captures found under " + str(BASE))
    runs = []
    for directory in dirs:
        if not directory.is_dir():
            directory = BASE / directory
        suffix = directory.name
        name = "未命名1" if suffix.endswith("-alt1") else "洛天依" if suffix.endswith("-alt") else "未命名"
        run = analyze(directory, args.model or MODELS / (name + ".vrm"), args.summary)
        runs.append(run)
    if len(runs) == 2:
        if runs[0].keys() != runs[1].keys():
            sys.exit("Frame names differ; no comparison made.")
        before, after = (sum(row[1] for row in run.values()) for run in runs)
        change = f" ({(after / before - 1) * 100:+.2f}%)" if before else ""
        print(f"Skirt-face crossings, summed over {len(runs[0])} matched frames: {before} -> {after}{change}")


if __name__ == "__main__":
    main()
