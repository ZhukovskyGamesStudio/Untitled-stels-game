# Many shadowed lamps in URP — Deferred/Deferred+, light LOD, alternatives (2026-12-05)

Project state read from D:\GitHub\usg-u7: PC_Renderer `m_RenderingMode: 2` (Forward+), `m_DepthPrimingMode: 2` (forced);
PC_RPAsset additional shadow atlas 8192, tiers 256/512/1024, soft shadows quality 3 (high), `m_SupportsLightLayers: 1`
(rendering layers already on). Surface.shader has UniversalForward/ShadowCaster/DepthOnly/DepthNormals/MotionVectors —
**no UniversalGBuffer pass**; Hair and BoneTint are forward only too. LightBudget hides far lamps with cullingMask 0;
ShadowCache keeps static casters on layer 20, excluded from lamp culling masks.

Legend: [doc] official docs, [measured] your own numbers, [guess] my reasoning, not verified.

## 1. Deferred and Deferred+

- What they are [doc]: Deferred writes a G-buffer and lights each pixel once per light; unlimited lights per opaque object.
  Deferred+ (6.1+) is "a deferred path with GPU Resident Drawer and GPU occlusion support", recommended "for scenes with a
  large number of lights and GameObject instances"; it uses Forward+ (clustered lists) for transparent and forward-only
  opaque passes and has the Forward+ light limit (256 visible per camera on desktop).
- Shadows [doc + guess]: shadow maps are rendered by the same AdditionalLightsShadowCasterPass in every path, into the same
  atlas. Deferred does not reduce caster drawing, and sampling/filtering per shadowed light per pixel is the same. **It does
  nothing for your measured cost driver (casters per view).**
- Overdraw: Forward+ with forced depth priming already shades each visible pixel once — the main win of deferred you
  already have. [guess]
- Cost of the G-buffer at 1440p [guess]: ~3.7 Mpx × 4 RTs (+ depth, + an extra RT if Rendering Layers are used [doc]) ≈
  60–75 MB written and read back; on a 3070 (448 GB/s) ≈ 0.3–0.6 ms. A possible offset: SSAO/SSR may read G-buffer normals
  instead of a DepthNormals prepass, but depth priming isn't used in deferred, so the net is likely ±0.5 ms.
- Breaks / costs [doc]: no MSAA (TAA/DLSS/FSR/STP are fine — they work on the resolved colour); Rendering Layers add a G-buffer
  target "which might impact performance"; shaders without a deferred pass are drawn forward "at the end of rendering" —
  Surface needs a `UniversalGBuffer` pass, and any custom lighting in it would be replaced by URP Lit's BRDF in deferred
  lighting (keep it `UniversalForwardOnly` if it is custom-lit). Hair/BoneTint → `UniversalForwardOnly`. Encoded normals are
  less accurate unless "Accurate G-buffer normals" is on (cost "insignificant" on desktop [doc]). Camera stack overlays render
  forward. Shadowmask/Subtractive lights are forward-optimised. No public desktop ms comparisons found.
- When it pays [guess]: many overlapping **unshadowed** lights per pixel (dozens), lots of cheap geometry with GPU occlusion.
  Not your case: your cost is a handful of shadowed lamps.

## 2. "Light LOD" per light (LlamAcademy pattern)

- Pattern: each light switches shadow resolution, soft→hard, shadows off, light off by camera distance. Unity's own
  optimisation page suggests the same: "use scripting to turn shadow-casting real-time lights off depending on the distance".
  I could not find the LlamAcademy source itself.
- Resolution and soft→hard: your measurement (≤0.3 ms for soft quality) and the "cost ∝ casters per view, not resolution"
  finding say these levers are small. Lower tiers mainly save atlas space (more lights fit) and raster fill for big casters;
  vertex/draw cost per face stays. [measured + guess]
- Compared to LightBudget: the LOD pattern is per-light and greedy — it cannot cap the total count (5 lamps at 3 m → all
  shadowed), knows nothing of visibility, floors or leaks. LightBudget already does the useful part (count cap, nearest/seen
  first, hysteresis). Nothing worth adopting except maybe a third band "lit, no shadow, room-isolated" (see 3c).

## 3. Other ways to many shadowed lamps in URP

a. **No built-in caching in URP** (Unity 6.x/7 docs): Unity's roadmap lists "Shadow Maps Caching" for URP (per-light update
   modes like HDRP's OnDemand/mixed cached) as Planned — not shipped. Third party: Corgi Cached Shadows (URP, rendergraph,
   renders additional-light shadows over several frames; tested up to 6000.2). Your ShadowCache already does the static half.
b. **Update far lamps less often** — extend ShadowCache: cache dynamic casters too for lamps beyond N m and refresh every k
   frames (or when a mover enters its room). Saves the dynamic-caster draws of those lamps; the per-frame tile blit remains.
   Effort high (URP re-packs the atlas when the set changes; cache must follow tile moves). Gain [guess] 0.1–0.3 ms per lamp.
c. **Per-room isolation with Rendering Layers instead of shadows** for lamps outside the shadow budget: lamp's rendering
   layer mask = its room colour; room shell, furniture and movers in that room carry that bit. In Forward+ the test is a
   per-light bitmask in the light loop — near free; "insignificant" for lights-only use in Forward [doc]. Cost steps at 9, 17,
   25 layers come from the rendering-layers texture (decals/deferred) [doc]; mask is 32 bits. Colour rooms like a graph
   (adjacent/within 9.5 m differ) → ≤8 colours. Loss: no shadows of furniture, no spill through doorways, movers must switch
   bit when they change room. Gain: lets the budget shrink from ~10 to ~3–5 shadowed lamps while far rooms stay lit —
   measured ≈1.8 ms (10→5). Also check per-light **Custom Shadow Layers** (light's shadow layer mask) to keep only the room's
   own casters in a lamp's shadow pass — directly attacks "casters per view" [guess whether URP culls casters with it — verify
   in Frame Debugger].
d. **Spot vs point**: you measured a 120°+ spot ≈ point cost because casters per view dominate; a down-facing point's top
   face is empty anyway. Narrower spots (≤100°) + an unshadowed fill would cut casters but changes the look. Small gain.
e. **Atlas**: 8192² 16-bit is 128 MB and its clear/load each frame costs bandwidth; with ≤5–8 lamps at 512–1024 a 4096 atlas
   fits (5×6×512² ≈ 4096² × 0.47). [guess] 0.1–0.3 ms, effort trivial — but check the cache tiles' layout.
f. Cookies/shadowmask hybrids need baking — not applicable to runtime-built houses.

## Ranked recommendation

1. Profile one frame with 10 shadowed lamps (Frame Debugger/RenderDoc/Nsight): split shadow pass (cache blit + dynamic
   casters + clear) vs lighting pass. ~1 h. Decides everything below.
2. Room isolation by rendering layers (3c) + lower shadow budget to 3–5. ≈1–2 ms [from your measured curve], effort medium.
3. Custom shadow layers per room (3c), if Frame Debugger shows fewer caster draws: 0.3–1 ms [guess], effort low–medium.
4. Smaller atlas (3e): 0.1–0.3 ms [guess], trivial.
5. Time-sliced far shadows (3b): 0.3–1 ms [guess], high effort; or wait for Unity's planned caching.
6. Don't adopt per-light LightLOD (resolution/softness levers ≤0.3 ms measured).
7. Don't switch to Deferred/Deferred+: no shadow saving, ±0.5 ms, needs GBuffer pass work, conflicts with rendering layers.

## Sources
- Rendering paths comparison (6.6): https://docs.unity3d.com/Manual/urp/rendering-paths-comparison.html
- Deferred and Deferred+ (6.6): https://docs.unity3d.com/Manual/urp/rendering/deferred-rendering-path-landing.html
- URP 17.1 what's new (Deferred+): https://docs.unity3d.com/6000.1/Documentation/Manual/urp/whats-new/urp-whats-new.html
- Light limits: https://docs.unity.cn/Manual/urp/lighting/light-limits-in-urp.html
- Shadow resolution/atlas: https://docs.unity.cn/Manual/urp/shadow-resolution-urp.html
- Rendering layers: https://docs.unity3d.com/6000.2/Documentation/Manual/urp/features/rendering-layers-introduction.html
- Shadow optimisation: https://docs.unity3d.com/Manual/shadows-optimization.html
- Roadmap "Shadow Maps Caching" (Planned): https://activation.unity3d.com/roadmap/2152-shadow-maps-caching
- HDRP shadow update mode: https://docs.unity3d.com/Packages/com.unity.render-pipelines.high-definition@16.0/manual/shadow-update-mode.html
- Corgi Cached Shadows: https://assetstore.unity.com/packages/tools/particles-effects/corgi-cached-shadows-for-urp-246936
