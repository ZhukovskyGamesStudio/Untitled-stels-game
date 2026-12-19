"""The maps of the sculpted hairstyles (human_hairpack.py) for the game, out of the ones baked with them from the dense sculpts.

  python Tools/Blender/human_hairpack_maps.py <folder with hair_NN_BaseColor|Normal|Roughness.png> <out: Art/Textures/Humans>

The colour is the player's choice (HumanRig.ApplyLook multiplies by it), so the albedo is only how light each lock is: the baked
brown without its hue, its middle brought to MIDDLE. The mask is the wardrobe's: G occlusion, A smoothness. `hair_NN` is the
N-th of STYLES.
"""
import os
import sys

import numpy as np
from PIL import Image

STYLES = ("coils sweep curtains veil rolls cornrows loops chopped ringlets dreads topknot feathered shag frontbun curls short_afro "
          "undercut close tousled wavy quiff antennae neatbun loose fade flames bouffant highbun mohawk ringed sidepart layered "
          "flipped pineapple halves afro long forelock").split()
SIZE = 512                      # as every item of the head's slots
MIDDLE, CONTRAST = 0.74, 0.85   # the albedo's middle (linear) and how much of the baked light and dark stays
GLOSS = (0.22, 0.46)            # smoothness, the range kept (shinier, it was wet clay)


def small(path, mode):
    return np.asarray(Image.open(path).convert(mode).resize((SIZE, SIZE), Image.BOX)).astype(float) / 255


def main(source, out):
    for n, name in enumerate(STYLES, 1):
        at = os.path.join(source, f"hair_{n:02d}_")
        light = (small(at + "BaseColor.png", "RGB") ** 2.2) @ (0.3, 0.5, 0.2)
        grey = np.clip(MIDDLE * (np.maximum(light, 1e-4) / np.median(light)) ** CONTRAST, 0.10, 1.0) ** (1 / 2.2)
        normal = small(at + "Normal.png", "RGB") * 2 - 1
        normal /= np.maximum(np.linalg.norm(normal, axis=2, keepdims=True), 1e-6)
        mask = np.zeros((SIZE, SIZE, 4))
        mask[..., 1] = np.clip(0.55 + 0.45 * light / np.median(light), 0.4, 1)      # (the furrows between locks are the dark of the bake)
        mask[..., 3] = np.clip(1 - small(at + "Roughness.png", "L"), *GLOSS)
        for suffix, data in (("base", np.repeat(grey[..., None], 3, 2)), ("normal", normal * 0.5 + 0.5), ("mask", mask)):
            Image.fromarray((data * 255 + 0.5).astype(np.uint8)).save(os.path.join(out, f"human_base__{name}_outfit_{suffix}.png"), optimize=True)
    print(f"MAPS of {len(STYLES)} hairstyles -> {out}")


if __name__ == "__main__":
    main(*sys.argv[1:3])
