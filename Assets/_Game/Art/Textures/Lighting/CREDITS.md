# Lighting data

- `ltc_ggx.bytes` — the GGX table of linearly transformed cosines (E. Heitz, J. Dupuy, S. Hill, D. Neubelt, "Real-Time
  Polygonal-Light Shading with Linearly Transformed Cosines", 2016). The numbers are those of Unity's High Definition
  Render Pipeline (`LtcData.BRDF_GGX.cs`, shipped with the editor under the Unity Companion License), written out as
  raw half floats by `Tools/Art/ltc_table.py`; the asset builder makes `Resources/Lighting/LtcGgx.asset` of it.
