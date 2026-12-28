"""The pilot's materials as the game draws them (human_beside.py: URP's Lit, Stealth/Hair), by a mesh's name."""
import human_beside as beside

WHITE = (1, 1, 1, 1)
HAIR = beside.srgb((0.30, 0.225, 0.17))                   # a dark, dusty brown


def material(name, folder, flat=False, clay=False):
    stem = name.split(".")[0]
    if stem == "skin":
        return beside.lit(name, beside.maps(folder, "skin"), beside.srgb(beside.SKIN[0]), flat, clay).m
    if stem == "eyes":
        return beside.lit(name, beside.maps(folder, "skin"), WHITE, flat).m
    if stem in ("lashes", "hair", "brows", "stubble"):
        return strands(name, folder, clay)
    return beside.lit(name, beside.maps(folder, stem), WHITE, flat, clay).m


def strands(name, folder, clay=False):
    """Stealth/Hair, as near as a path tracer's own shader comes: the strands' alpha and shade, the depth shade of the second UV."""
    import os
    t = beside.Tree(name)
    s = t.image(os.path.join(folder, "strands.png"), True)
    fine = name.split(".")[0] != "hair"
    colour = t.times(s.outputs[0], tuple(c * (0.5 if fine else 1.0) for c in HAIR[:3]) + (1,))
    if not fine:
        card = t.n("UVMap", uv_map="Card")
        xy = t.n("SeparateXYZ")
        t.link(card.outputs[0], xy.inputs[0])
        grey = t.n("CombineColor")
        for i in range(3):
            t.link(xy.outputs[1], grey.inputs[i])
        colour = t.times(colour, grey.outputs[0])
    if clay:
        t.b.inputs["Base Color"].default_value = (0.4, 0.4, 0.4, 1)
    else:
        t.link(colour, t.b.inputs["Base Color"])
    t.b.inputs["Roughness"].default_value = 0.60
    t.b.inputs["Specular IOR Level"].default_value = 0.20
    a = t.n("Math", operation="MULTIPLY" if fine else "GREATER_THAN")
    t.link(s.outputs[1], a.inputs[0])
    a.inputs[1].default_value = 0.9 if fine else 0.40
    t.link(a.outputs[0], t.b.inputs["Alpha"])
    return t.m
