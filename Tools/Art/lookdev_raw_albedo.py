"""Experiment (look round 18): each scanned surface's colour as scanned, next to the neutral albedo the game uses.
Writes Assets/_Game/Resources/LookTest/<surface>.jpg (1024) and LookTest/means.txt: surface, the linear mean of the neutral
albedo per channel divided by the raw one's (the tint that keeps a painted thing's colour on average)."""
import os, sys
import numpy as np
from PIL import Image

ROOT = sys.argv[1]
SCANS = os.path.join(ROOT, "Tools/Art/cache/surfaces2k")
NEUTRAL = os.path.join(ROOT, "Assets/_Game/Art/Textures/Surfaces")
OUT = os.path.join(ROOT, "Assets/_Game/Resources/LookTest")
SETS = {  # surface: (scan set, quarter turn)
    "powdercoat": ("Metal027", False), "steel": ("Metal009", False), "plastic": ("Plastic013A", False),
    "plastic_rough": ("Plastic018B", False), "leather": ("Leather026", False), "ceramic": ("Porcelain001", False),
    "cardboard": ("Cardboard004", False), "paper": ("Paper001", False), "felt": ("Fabric034", False),
    "wood": ("american_walnut_veneer", False), "oak": ("oak_veneer_01", True), "timber": ("plywood", False),
    "fabric": ("rough_linen", False), "wool": ("wool_boucle", False), "cloth": ("cotton_jersey", False),
}
N = 1024
lin = lambda a: np.where(a <= 0.04045, a / 12.92, ((a + 0.055) / 1.055) ** 2.4)
os.makedirs(OUT, exist_ok=True)
rows = []
for name, (s, turn) in SETS.items():
    p = os.path.join(SCANS, s, "color.jpg")
    if not os.path.exists(p):
        print("missing", p); continue
    img = Image.open(p).convert("RGB").resize((N, N), Image.LANCZOS)
    if turn: img = img.rotate(-90)
    img.save(os.path.join(OUT, name + ".jpg"), quality=92)
    raw = lin(np.asarray(img, float) / 255).reshape(-1, 3).mean(0)
    neu = lin(np.asarray(Image.open(os.path.join(NEUTRAL, name, "albedo.jpg")).convert("RGB"), float) / 255).reshape(-1, 3).mean(0)
    k = neu / np.maximum(raw, 1e-3)
    rows.append(f"{name} {k[0]:.4f} {k[1]:.4f} {k[2]:.4f}")
    print(f"{name:14s} raw srgb mean {np.asarray(img).reshape(-1,3).mean(0).round(0)} k {k.round(2)}")
open(os.path.join(OUT, "means.txt"), "w").write("\n".join(rows) + "\n")
