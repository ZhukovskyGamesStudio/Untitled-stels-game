"""The GGX table of linearly transformed cosines (Heitz et al. 2016) as raw half floats, for the rectangle lamps of Stealth/Surface.

The numbers are HDRP's (it ships with the editor, Unity Companion License): 64 x 64 texels, RGBA16F, each the four free
entries m00 m02 m11 m20 of M^-1; u = perceptual roughness, v = sqrt(1 - cos theta). The asset builder turns the file into
a texture (AssetBuilder.Lighting, Resources/Lighting/LtcGgx).

    python Tools/Art/ltc_table.py [path to LtcData.BRDF_GGX.cs]
"""
import os, re, struct, sys

EDITOR = "C:/Program Files/Unity/Hub/Editor/6000.6.0f1/Editor/Data/Resources/PackageManager/BuiltInPackages"
SOURCE = EDITOR + "/com.unity.render-pipelines.high-definition/Runtime/Material/LTCAreaLight/Generated/LtcData.BRDF_GGX.cs"
OUT = os.path.join(os.path.dirname(__file__), "..", "..", "Assets", "_Game", "Art", "Textures", "Lighting", "ltc_ggx.bytes")


def main():
    src = sys.argv[1] if len(sys.argv) > 1 else SOURCE
    text = open(src, encoding="utf-8").read()
    body = text[text.index("{", text.index("s_LtcMatrixData_BRDF_GGX")) + 1:]
    body = body[:body.index("};")]
    body = re.sub(r"//[^\n]*", "", body)
    values = [int(v) for v in re.findall(r"\d+", body)]
    assert len(values) == 64 * 64 * 4, len(values)
    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    with open(OUT, "wb") as f:
        f.write(struct.pack("<%dH" % len(values), *values))
    print(os.path.normpath(OUT), len(values) * 2, "bytes")


if __name__ == "__main__":
    main()
