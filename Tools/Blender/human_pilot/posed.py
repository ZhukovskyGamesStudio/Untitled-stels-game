"""The clothes as they are seen: with the arms down. They are hung on arms held out and the game's skeleton lets those down; the
shoulder is put right there and carried back to the rest."""
import os
import sys

import bpy
import numpy as np

sys.path[:0] = [os.path.dirname(os.path.dirname(os.path.abspath(__file__)))]
from humanlib import anim  # noqa: E402

_down = None


def down():
    """{bone: rest → where it is when he stands (4 × 4)}; leaves the scene empty."""
    global _down
    if _down is None:
        bpy.ops.wm.read_factory_settings(use_empty=True)
        anim.use_figure(True)
        rig = anim.skeleton()
        idle = next(a for a in anim.animate(rig) if a.name == "Idle")
        rig.animation_data.action = idle
        if getattr(idle, "slots", None):
            rig.animation_data.action_slot = idle.slots[0]
        bpy.context.scene.frame_set(1)
        _down = {b.name: np.array(rig.pose.bones[b.name].matrix @ b.matrix_local.inverted()) for b in rig.data.bones}
        bpy.ops.wm.read_factory_settings(use_empty=True)
    return _down


def carried(w):
    """The matrices that carry points with the weights `w` ({bone: per point}) there: n × 4 × 4."""
    whole = np.maximum(sum(w.values()), 1e-9)
    return sum((v / whole)[:, None, None] * _down[b][None] for b, v in w.items() if b in _down)


def there(m, x):
    return np.einsum("nij,nj->ni", m[:, :3, :3], x) + m[:, :3, 3]


def back(m, x):
    return np.linalg.solve(m[:, :3, :3], (x - m[:, :3, 3])[:, :, None])[:, :, 0]
