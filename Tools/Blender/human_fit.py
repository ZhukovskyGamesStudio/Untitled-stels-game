"""The fit between the tailor's mannequin (humanlib/body.py, face.py: the fields the clothes, the hair and the hats are cut
on) and the figure the game shows (human_body/figure.blend: a sculpted man and his retopology).

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/human_fit.py

Writes human_body/fit.npz: points of the mannequin's skin, where each of them is on the figure, both surfaces' normals
there — what humanlib/figure.py carries every garment over by. Run again only after the figure or the mannequin changes.

Both stand in the same rest pose with the same bones, so the fit starts from the joints and the face's landmarks (a smooth
map through them) and then draws the mannequin's skin onto the figure's, coarse to fine: every point to the nearest point of
the figure that faces the same way, the moves evened out over the neighbours that face the same way (an arm's skin has no say
in the trunk's beside it).
"""
import os
import sys

import bpy
import numpy as np
from mathutils.bvhtree import BVHTree
from mathutils.kdtree import KDTree

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.argv = sys.argv[:1]
import human  # noqa: E402
from humanlib import body, clothes, face, figure, sdf  # noqa: E402


def mannequin():
    """The mannequin's skin as points with normals (metres, the rest pose) and the spacing they were sampled at."""
    c = human.Who("base")
    b = c.b
    parts = [("body", lambda p: body.body(p, b), (-0.50, -0.20, 0.09), (0.50, 0.20, 1.56), 0.0065),
             ("head", lambda p: sdf.smin(c.head_f(p), body.neck(human.mx(p), b), 0.014), (-0.12, -0.16, 1.44), (0.12, 0.15, 1.86), 0.0030),
             ("hand", lambda p: clothes.forearm_skin(human.mx(p), b, 0.0, 0.0), (-0.62, -0.14, 0.80), (0.62, 0.12, 1.25), 0.0045)]
    P, N, H = [], [], []
    for name, f, lo, hi, h in parts:
        o = sdf.mesh("m_" + name, f, lo, hi, h)
        sdf.keep_biggest(o)
        p = sdf.points_of(o)
        g = np.stack([f(p + e) - f(p - e) for e in np.eye(3) * 1e-3], -1)
        g /= np.maximum(np.linalg.norm(g, axis=1, keepdims=True), 1e-9)
        keep = np.ones(len(p), bool)
        for other, f2, *_ in parts:
            if other != name:
                keep &= f2(p) > -0.0015                                 # (inside another part: not the skin)
        if name == "body":
            keep &= (p[:, 2] > 0.10) & (np.abs(p[:, 0]) < 0.48)           # (not the cut ends)
        if name == "head":
            keep &= p[:, 2] > 1.455
        P.append(p[keep]); N.append(g[keep]); H.append(np.full(keep.sum(), h))
        print(f"MANNEQUIN {name}: {keep.sum()} points")
    return c, np.concatenate(P), np.concatenate(N), np.concatenate(H)


def landmarks(c):
    """Pairs (mannequin, figure): the joints of both skeletons and the face's points."""
    a, b = figure.mannequin_joints(), figure.joints()
    old, new = [a[n] for n in a], [b[n] for n in a]
    L = figure.FACE
    f = c.f
    on = lambda q: human.HEAD_C + np.array(q, float) * human.HEAD_S
    for s in (1, -1):
        m = np.array((s, 1, 1))
        e = face.eye_centre(f)
        old += [c.eye_centre(s), human.ear_of(c, s), on(np.array((0.0245 * 1.0, -0.092, e[2] + 0.0185)) * m), on(np.array((0.0285, -0.083, face.mouth_z(f))) * m)]
        new += [L["eye"] * m, L["ear"] * m, L["brow"] * m, L["mouth_corner"] * m]
    tip = lambda z0, z1: min((human.probe(c.head_f, (0, -0.3, z), (0, 1, 0), reach=0.4) for z in np.linspace(z0, z1, 13)), key=lambda q: q[1])
    z = lambda v: human.HEAD_C[2] + v * human.HEAD_S
    old += [tip(z(-0.045), z(-0.015)), human.probe(c.head_f, (0, -0.3, z(face.mouth_z(f))), (0, 1, 0), reach=0.4), tip(z(-0.108), z(-0.088)),
            human.probe(c.head_f, (0, 0.01, 2.0), (0, 0, -1), reach=0.4), human.probe(c.head_f, (0, 0.3, z(0.02)), (0, -1, 0), reach=0.4),
            human.probe(c.head_f, (0, -0.06, 1.45), (0, 0, 1), reach=0.3), human.probe(c.head_f, (0, -0.3, z(0.062)), (0, 1, 0), reach=0.4)]
    new += [L["nose"], L["mouth"], L["chin"], L["crown"], L["occiput"], L["under_chin"], L["forehead"]]
    return np.array(old), np.array(new)


def through(old, new, soft=1e-4):
    """A smooth map of space through the landmarks: an affine part and a radial one (|r|), a little softened."""
    n = len(old)
    phi = lambda d: np.linalg.norm(d, axis=-1)
    K = phi(old[:, None] - old[None]) - np.eye(n) * soft * 30
    A = np.concatenate([old, np.ones((n, 1))], 1)
    M = np.block([[K, A], [A.T, np.zeros((4, 4))]])
    w = np.linalg.solve(M, np.concatenate([new - old, np.zeros((4, 3))]))
    return lambda p: p + phi(p[:, None] - old[None]) @ w[:n] + np.concatenate([p, np.ones((len(p), 1))], 1) @ w[n:]


def neighbours(P, N, k=24):
    kd = KDTree(len(P))
    for i, p in enumerate(P):
        kd.insert(p, i)
    kd.balance()
    I = np.zeros((len(P), k), int)
    D = np.zeros((len(P), k))
    for i, p in enumerate(P):
        for j, (_, q, d) in enumerate(kd.find_n(p, k)):
            I[i, j], D[i, j] = q, d
    W = np.exp(-(D / np.maximum(D[:, -1:], 1e-9) * 1.5) ** 2) * np.clip((N[I] * N[:, None]).sum(-1), 0, 1)
    return I, W / W.sum(1, keepdims=True)


def main():
    c, P, N, H = mannequin()
    old, new = landmarks(c)
    Q = through(old, new)(P)
    print("LANDMARKS", len(old), "largest move %.1f mm" % (np.linalg.norm(new - old, axis=1).max() * 1000))
    tree, normal = figure.tree()
    I, W = neighbours(P, N)
    even = lambda d, n: [d := (d[I] * W[..., None]).sum(1) for _ in range(n)][-1]

    def nearest(q):
        at, nt, dist = np.zeros_like(q), np.zeros_like(q), np.zeros(len(q))
        for i, x in enumerate(q):
            hit, _, f, d = tree.find_nearest(x)
            at[i], nt[i], dist[i] = hit, normal[f], d
        return at, nt, dist
    for turn, rounds in enumerate([60] * 6 + [24] * 6 + [8] * 8 + [3] * 8):
        nq = np.stack([N[:, i] for i in range(3)], 1)
        at, nt, dist = nearest(Q)
        ok = ((nt * nq).sum(1) > 0.35) & (dist < 0.05)
        d = np.where(ok[:, None], at - Q, 0.0)
        # (along the normal: pulled to the nearest point sideways too, the points bunched on ridges)
        d = nt * (d * nt).sum(1, keepdims=True) * 0.9 + d * 0.1
        share = even(ok.astype(float)[:, None], rounds)
        Q += even(d, rounds) / np.maximum(share, 0.2)
        if turn in (0, 5, 11, 19, 27):
            print(f"FIT round {turn}: mean {dist[ok].mean() * 1000:.2f} mm, 95 % {np.percentile(dist[ok], 95) * 1000:.2f} mm, unmatched {100 * (1 - ok.mean()):.1f} %")
    at, nt, dist = nearest(Q)
    np.savez_compressed(os.path.join(figure.DIR, "fit.npz"), old=P.astype(np.float32), new=Q.astype(np.float32), normal=N.astype(np.float32), step=H.astype(np.float32))
    for lo, hi in ((0.1, 0.5), (0.5, 0.8), (0.8, 1.05), (1.05, 1.25), (1.25, 1.45), (1.45, 1.58), (1.58, 1.90)):
        k = (P[:, 2] >= lo) & (P[:, 2] < hi)
        print(f"LEFT {lo:.2f}-{hi:.2f}: mean {dist[k].mean() * 1000:.2f}, 99 % {np.percentile(dist[k], 99) * 1000:.2f}, worst {dist[k].max() * 1000:.1f} mm at {P[k][dist[k].argmax()].round(3)}; moved {np.linalg.norm((Q - P)[k], axis=1).mean() * 1000:.0f} mm")


if __name__ == "__main__":
    main()
