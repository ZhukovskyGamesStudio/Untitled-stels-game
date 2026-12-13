# Unity 7 frame fixes: what was found, fixed and measured (2026-12-04)

All numbers: development build, RTX 3070, 2560×1440, hospital seed 42 house 3, unless said. Nothing is committed.

## 1. Stutters while walking: the lamps' shadow cache

**Cause.** The cached-shadow feature keeps a tile per lamp face and redraws it when it is new, stale or moved. A redraw costs ~10 µs a draw, so all 30 faces cost 21–80 ms. Two things forced whole-lamp redraws all the time:

- **Sharp/medium tier swaps.** The budget swapped which lamps got sharp maps. A resized face was a new key, so 796 "resized" redraws in a 30-room walk.
- **Lamps entering the budget.** Lamps entered and left as the eye moved: 243 entries in a walk.

**Fixed.**

| Fix | Where |
|---|---|
| Tiles keyed by size, so a tier swap finds its old tile | `ShadowCacheFeature` |
| Hysteresis on the lamp queue: a shadowed lamp keeps its place until a rival is ~16 % nearer, a sharp one until ~29 % | `LightBudget.Sticky` |
| Per-face frustum culling of casters | `ShadowCacheFeature` |
| Room probe refresh every 60 s (was much more often; a face is 6–8 ms of main thread) | `RoomProbes` |
| SSAO muted while a probe renders | `LightBudget` |
| Probes shown within 22 m, kept until 26 m | `RoomProbes.Shown` |

**Measured** (`spikes`, 30 rooms):

| | hitches (> 33 ms) | p50 | p99 | cache redraws | lamp entries |
|---|---|---|---|---|---|
| before | 31 | 10.6 | 20.2 | 518 new + 796 resized | — |
| after the fixes | 17–24 | 10.7 | 20.2–21.6 | 834–846 new, 0 resized | 243 |
| + view-share ranking (§2) | 17–26 | 9.9–10.7 | 20.7–22.6 | 707–714 | 178 |

Most of the stutters that remain have no cache event before them: they are something else, such as teleport arrival and streaming. The scenario teleports between rooms, which overstates the churn compared with walking. A redraw cap per frame (Unreal does this) is the next step if stutters are still felt.

## 2. Lamp budget by what the eye sees (P37)

The ranking changed from "nearest seen room first" to squared distance ÷ the share of the eye's 360° ray fan that lands in the lamp's room. Rays continue through a shut glazed door at any distance, because its light reaches the eye even when the room behind is not drawn.

- The camera's room still comes first and unseen rooms last.
- A seen room on another floor counts as share 0.1.

The budget stays the same size, so there is no frame cost. Churn fell (lamp entries 243 → 178) and the lamp pictures are the same, with one room two steps dimmer because a different neighbour was chosen. One room came out dark in one run out of four; three repeats were all lit. Judge it in play.

## 3. DX12 on Unity 7 (P40): no

| | p50 | p99 | hitches | graphics memory |
|---|---|---|---|---|
| **DX11, native jobs (default)** | 10.7 | 20.7 | 17 | 2.2 GB |
| DX11, split jobs | 10.3 | 23.7 | 36 | 2.2 GB |
| DX12, native jobs | 11.5 | 24.9 | 35 | 3.4 GB |
| DX12, split jobs | 11.6 | 28.2 | 49 | 3.3 GB |

DX12 builds pipeline states on first use (a 1.8 s freeze, more stutters), its GPU frame is ~0.8 ms longer, and it uses +1.1 GB. The driver's disk cache did not remove the stutters (the second DX12 run, same shaders, had more), and Unity's own state-object recording is off (`d3d12CollectStateObjectDatabase: 0`). Retry after the alpha with a recorded `GraphicsStateCollection` per house kind, warmed behind the loading screen: that separates the pipeline-state stutters from the engine's synchronisation cost, which only fewer passes can reduce.

## 4. One material per model (P38)

Scenario `props`: 48 dressed copies of each door kind, nothing else on screen, one shadowed lamp.

| Door | renderers | materials | draws | main | render thread | GPU |
|---|---|---|---|---|---|---|
| (nothing) | — | — | 49 | 4.6 | 0.5 | 1.9 |
| hospital, baked (one material) | 5 | 2 | 411 | 4.8 | 0.7 | 3.1 |
| swing door | 21 | 7 | 1869 | 5.0 | 1.2 | 3.1 |
| steel door | 18 | 4 | 1568 | 5.0 | 1.2 | 3.1 |

The grid is the same for every kind, so the kinds compare fairly; not all 48 copies are in view, so the draws are per grid, not 48 × a door. About 1,450 more draws cost ~0.5 ms render thread and ~0.2 ms main, and **nothing on the GPU**. The lit house is GPU-bound (GPU 8–9 ms; main's useful work ~4.5–5 ms), so baking or array materials do not raise the frame rate today. They buy CPU headroom for the 120–144 fps target once the GPU gets cheaper (presets, upscaling), and they save video memory and authoring (`Logs/baked_vs_array.md`). Most furniture is already merged per room, so the whole-house gain would be ~1–1.5 ms render thread.

## 5. Textures and triangles (P39)

At Full texture size (`texmem`), textures are 1.43 GB:

| What | Size | Note |
|---|---|---|
| **Model-map arrays** | 746 MB | 97 slices; not streamed |
| Render targets | 514 MB | |
| Ordinary textures | 146 MB | 315 of 593 stream their mips (125 MB) |

Mipmaps are on for every texture but 12 pixel-art and the sky. Everything except the arrays, screens and a few UI sprites streams. Meshes take 1.18 GB, of which 299 MB are readable copies.

- **The model maps are where texture size by on-screen size pays.** At 800 texels/m a 2048 slice is sampled at full size only closer than ~1.5 m, yet it is most of the memory. Halving the slices (1024 normals / 512 masks) takes the arrays from ~640 to ~160 MB a house.
- **Triangles.** The 19.8 M "placed" total of this run counted merged furniture twice (fixed in the scenario since): it is an upper bound. 7.8 M are in merged room meshes. The potted-plant scan alone is 47 × 80.5 k = 3.8 M at LOD0. It has generated mesh LODs, and the bench with all plants hidden showed no gain (lit 7.0–7.3 vs 7.4–7.7 ms main, GPU equal within noise), so the LODs work. It is still far too heavy for memory and close-ups: decimate it to ~6–10 k. The other scans are worth the same check (a cardboard box is ~17 k). Our own furniture has no mesh LODs; none of it showed up as a cost.

## What to fix next, in order

1. **Play the build** and judge the lamps (P37) and stutters. If stutters remain, add a per-frame cap on cache redraws, with a mask fallback so a lamp never leaks light.
2. **GPU is the limit:**
   - Lamp shadows cost ~2.3 ms, ~0.7 ms per extra shadowed lamp.
   - The DepthNormals prepass and screen-space passes cost ~2 ms.
   - The levers are soft shadows at Medium, SSAO at half resolution, SSR min smoothness 0.35–0.45, depth priming, and DLSS/FSR2 on DX11 (~2–3 ms).
3. **Model maps at half size** (one constant) and keep them only on hero models: ~0.5 GB less video memory a house.
4. **Decimate the heavy scans** (plant first).
5. **One material per model** only when the CPU becomes the limit: render thread ~0.5 ms per ~1,500 draws.
