# Lossless optimization review (GPU and CPU)

Written 2026-12-05 for whoever implements it next (a person or another Claude session). It is self-contained: you do not need the conversation it came from.

**What this is.** An independent read of the project for changes that make the frame cheaper **without changing the picture or the gameplay**. Trades that alter the image (upscalers, half-res AO, SSR tuning, Medium soft shadows) are already covered in `reports/Reflections and GPU cost on Unity 7.md` and are listed here only in section 9, for reference.

**State it was read at.** Commit `03175854` (A112), working tree with uncommitted changes, checkout on branch `sasha`. Unity 7000.0.0a22, URP 17.7 (`Library/PackageCache/com.unity.render-pipelines.universal@4bf4c16e9011`), Forward+, DX11.

**Nothing here was measured and nothing was changed.** Every gain is an estimate from reading code. Each item says how sure the reading is:

- **Re-checked** — the lead reviewer read the cited lines.
- **Agent-read** — a review subagent read the code and cited lines; the lead did not re-open them. Open the file and confirm before you edit.

Line numbers are from the state above; they drift. Find the code by the quoted identifier if a line is off.

---

## 1. Ground rules for the implementer

1. **Branch.** `CLAUDE.md`: Claude works in `george`, never commits to a colleague's branch (`sasha`), and goes to `main` only when asked. The checkout was on `sasha` when this was written. Ask the user before switching branches or committing; do not commit unless asked (skill `stealth-commit`).
2. **Read the skill first.** `stealth-code` before any C#, `stealth-styles` before shaders, materials or render features, `stealth-robots` before lamps, perception or robots, `stealth-ui` before HUD, `stealth-level` before `MeshBatcher`, `stealth-verify` before checking.
3. **Verification the user wants** (standing preference): compile and EditMode tests (`Tools/dev.sh tests`, `FILTER=…` for a narrow run), asset rebuild when prefabs or the renderer asset change, a player build only when the user wants to play. **Do not run autopilot scenarios or take screenshots on your own.** The user judges the picture in play. If the user asks for a measurement, the switches already exist: scenarios `gpu`, `spikes`, `texmem` (`Scripts/Game/DevAutomation*.cs`), `PERFOFF=…`, `-noshadowcache`, `NOPROXIES=1`.
4. **One item per change.** Each item below is independent unless it says otherwise. Keep them separate so each can be benched and reverted alone. After each change, run a review subagent on the diff and fix what it confirms (standing preference).
5. **"Lossless" is a claim to keep true.** Every item has an "Exact because" line. If your implementation cannot keep that argument, stop and say so instead of shipping a near-match.
6. **Renderer asset edits.** `Assets/Settings/PC_Renderer.asset` and `PC_RPAsset.asset` are built by `Editor/AssetBuilder*.cs` (`AssetBuilder.Styles.cs` adds the x-ray features). Change the builder, not only the asset, or `FORCE=1` will undo it. Runtime `SetActive` on a feature must be skipped in the editor (it would be saved into the asset) — follow `ScreenSmoothing.cs:92`.
7. **Project rules that bite here:** no `UnityEngine.Random`; numbers for balance go to config assets with a `[Tooltip]`; no `new GameObject` at runtime; game code has no Netcode types; identifiers and comments in English.

## 2. Known numbers (from the project's own reports, for scale)

- Lit house, 1440p, RTX 3070: ~10 ms a frame, GPU ~9.6–10 ms, main thread close behind. Targets: 60 fps minimum on Low, 120–144 on high presets (8.3 ms).
- Bare camera 0.6 ms; URP passes +1.5 ms; game scripts +2.4 ms CPU.
- Lamps off: ~8 ms. Each extra shadowed lamp: ~0.7 ms. Lamp shadow maps: ~2.3–3.5 ms.
- Screen-space passes and post: ~2 ms.
- A shadow-cache tile redraw costs ~10 µs a draw; all 30 faces at once is 21–80 ms.
- GC: ~14 KB a frame.

## 3. Suggested order

First batch (small, self-contained, highest value for effort): **G1, G2, G3, C1, H1**.
Then: H2, C2, G4, G5, C3, C4.
Then the memory and load items (M1–M5), which do not change frame time much.
A1 and A2 need a measurement before any work.

---

## 4. GPU items

### G1. Do not sample a lamp's shadow and cookie where the lamp adds nothing — Re-checked

- **Where:** `Assets/_Game/Art/Shaders/SurfaceForward.hlsl:275-276` calls `UniversalFragmentPBR` (the `_StealthBrdf` path above it is switched on only by look tools: `DevAutomation.Look.cs:297`). URP's loop is `ShaderLibrary/Lighting.hlsl:318-330`; the fetch is `ShaderLibrary/RealtimeLights.hlsl:235-251` and `:263-273`.
- **Why it costs:** `GetAdditionalLight` computes distance attenuation, then **always** calls `AdditionalLightShadow` (16 taps: the asset has `m_SoftShadowQuality: 3`, High, a 7×7 tent) and `SampleAdditionalLightCookie`. Only afterwards does `LightingPhysicallyBased` multiply by `distanceAttenuation * shadowAttenuation * saturate(N·L)`. Forward+ clusters know nothing of walls or facing, so a pixel is handed every lamp near it: lamps past their range window, lamps behind the surface, lamps of the next room. The project's own note says per-pixel soft shadow sampling is the real per-lamp cost.
- **Fix:** add our own copy of `UniversalFragmentPBR` (about 70 lines; `SurfaceLighting.hlsl` is the natural home, next to `StealthFragmentPBR`) and call it from `SurfaceForward.hlsl:276`. Keep every line identical except the two additional-light loops, which become:

  ```hlsl
  // inside LIGHT_LOOP_BEGIN(pixelLightCount) … LIGHT_LOOP_END, and the same in the directional pre-loop
  #if USE_CLUSTER_LIGHT_LOOP
      int index = lightIndex;
  #else
      int index = GetPerObjectLightIndex(lightIndex);
  #endif
  Light light = GetAdditionalPerObjectLight(index, inputData.positionWS);   // no shadow, no cookie yet
  if (IsMatchingLightLayer(light, meshRenderingLayers)
      && light.distanceAttenuation * saturate(dot(inputData.normalWS, light.direction)) > 0.0)
  {
      light.shadowAttenuation = AdditionalLightShadow(index, inputData.positionWS, light.direction, shadowMask,
          _AdditionalLightsOcclusionProbes[index], receiveShadows, inputData.geometricNormalWS, inputData.positionCS.xy, true);
      light.color *= SampleAdditionalLightCookie(index, inputData.positionWS);
      if (!isSurfaceTypeTransparent && ScreenSpaceOcclusionAvailable() && IsLightingFeatureEnabled(DEBUGLIGHTINGFEATUREFLAGS_AMBIENT_OCCLUSION))
          light.color *= aoFactor.directAmbientOcclusion;
      lightingData.additionalLightsColor += LightingPhysicallyBased(brdfData, brdfDataClearCoat, light,
          inputData.normalWS, inputData.viewDirectionWS, surfaceData.clearCoatMask, useSpecularHighlights, useClearCoat);
  }
  ```

  Copy the argument lists from this URP version, not from this sketch (overloads change between versions). Mark the `if` with `UNITY_BRANCH`: the shadow fetch is `SampleCmpLevelZero` and the cookie an explicit-LOD sample, so a real branch is legal. Do the same in `StealthFragmentPBR` (`SurfaceLighting.hlsl:238-269`) so the look tools match.
- **Exact because:** URP's contribution is `brdf * light.color * (distanceAttenuation * shadowAttenuation) * saturate(dot(normalWS, light.direction))`, with the same shading normal. Where the tested product is 0 the term is exactly 0 whatever the shadow and cookie say. The layer test only moves earlier. `inputData.geometricNormalWS` is set by `LitForwardPass.hlsl:115`, so the receiver bias is unchanged.
- **Also apply to:** `Skin.shader`, `Hair.shader`, `Shade.shader` if they light through the same URP call (check; smaller screen share).
- **Watch for:** a URP upgrade changes `UniversalFragmentPBR`; leave a comment naming the URP version copied and what differs. The falloff docs say a custom lighting pass needs `#pragma multi_compile _ _LIGHT_FALLOFF_QUADRATIC` to honour Quadratic falloff; the project is on Inverse Squared (`UniversalRenderPipelineGlobalSettings.asset`, `m_LightFalloffMode: 0`), so nothing changes today.
- **Estimate:** probably the largest GPU item here; grows with shadowed lamps on screen. Unknown until benched (`gpu` scenario; compare with all lamp shadows off to see the ceiling).
- **Unity docs:** this is the documented route — "Custom lighting in URP … achieve better performance", light loop with `LIGHT_LOOP_BEGIN`. URP itself has an attenuation early-out in this loop, for Quest only (`Lighting.hlsl:323-325`).

### G2. Turn off the unused opaque-colour copy — Re-checked

- **Where:** `Assets/Settings/PC_RPAsset.asset:24` `m_RequireOpaqueTexture: 1`, `m_OpaqueDownsampling: 1`.
- **Why it costs:** URP copies the camera colour to `_CameraOpaqueTexture` after opaques every frame, for every camera that does not opt out.
- **Evidence nobody reads it:** no shader, include or shader graph under `Assets` contains `_CameraOpaqueTexture` or `SampleSceneColor` (there are no shader graphs). URP's SSR feature asks only for depth, normals and motion (`ScreenSpaceReflectionPass.cs:127-144`) and reads colour from history (`:377-395`); the Unity 7 manual says the same (SSR with After Opaque off "uses the color from the previous frame"). `ScreenBounce`, `GasFog` and `ScreenFxaa` use the full-screen feature's own `fetchColorBuffer`. The feed cameras already set `requiresColorOption = Off` (`Editor/AssetBuilder.Screens.cs:343,372`).
- **Fix:** set it to 0 where the builder creates the pipeline asset (find where `PC_RPAsset` is written in `Editor/AssetBuilder*.cs`; if the asset is hand-kept, edit the asset and say so).
- **Exact because:** nothing samples the texture.
- **Check before shipping:** grep again, including URP Lit materials using a refraction-like feature (none found), and any package shader the game instantiates.
- **Estimate:** small GPU (one full-screen blit to a half-size target) plus its render target memory.

### G3. Gas fog marches 32 steps on every pixel, indoors too — Re-checked

- **Where:** `Assets/_Game/Art/Shaders/GasFog.shader:26-47`, `GasCommon.hlsl:14-38`; feature `GasFog` in `PC_Renderer.asset` (injection 550, `fetchColorBuffer: 1`). Globals set by `Scripts/Level/GasView.cs`.
- **Why it costs:** with `_GasOn` set, every pixel runs `GasDepth`: a 32-step loop of `GasDensity`. The fragment only early-outs on `_GasOn < 0.5`.
- **Fix A (shader, trivial):** after computing `world` and `eye`, return `col` when the pixel is not sky and both points are inside the box footprint:

  ```hlsl
  bool eyeIn = all(abs(eye.xz - _GasBox.xy) <= _GasBox.zw);
  bool hitIn = all(abs(world.xz - _GasBox.xy) <= _GasBox.zw);
  if (!sky && eyeIn && hitIn) return half4(col, 1);
  ```

- **Exact because:** `GasDensity` is `… * ramp`, and `ramp = saturate(length(max(abs(p.xz − centre) − half, 0)) / …)` is 0 inside the footprint. The footprint is convex, so every sample on a segment between two inside points is inside: `tau = 0`, `t = 1`, result `col`.
- **Fix B (better):** switch the feature off (`SetActive(false)`, player only) when `_GasOn` is 0, or when the camera is inside and nothing outside is drawn (`RoomCulling.CityShown` false). That also removes its full-resolution colour copy. Fix A stays useful for windows.
- **Estimate:** ~0.2 ms GPU guess indoors, more with Fix B.

### G4. Merge only the shadow-cache faces the camera can see — Agent-read (merge loop re-checked)

- **Where:** `Scripts/Level/ShadowCacheFeature.cs:344-355` (the loop "every face of a cached lamp"), `Art/Shaders/ShadowCacheMerge.shader:38-42` (writes `SV_Depth`, so no early-Z).
- **Why it costs:** all six faces of every cached lamp are copied into URP's atlas every frame: at full budget 12×1024² + 18×512² ≈ 17 M pixels.
- **Fix:** skip the merge (and the redraw) of a face whose pyramid, cut at the lamp's range, does not intersect the camera frustum.
- **Exact because:** a fragment only samples the face its light direction falls in (`CubeMapFaceID` in `Shadows.hlsl:991-998`), and URP filters within one slice; a face no visible fragment can fall in is never sampled. Keep the guard band URP gives the face's projection (the code already uses the slice's own projection for culling) — test against the **unbiased** 90° pyramid enlarged by that band, and be conservative.
- **Risk to watch:** other cameras (feeds, probes) render with their own frustum; the feature is per camera, so test per camera, not once per frame.
- **Estimate:** 20–40 % of the merge, GPU.

### G5. No shadow budget for lamps of rooms nobody sees (Backlog P32) — Agent-read

- **Where:** `Scripts/Level/LightBudget.cs`: `Rank` (`:249-255`) only pushes unseen rooms down the order by adding `Unseen`; `Plan` (around `:127`) still hands them leftover budget. `Bare` (around `:372`) already excludes them.
- **Why it costs:** in a shut small room, 3–4 of 5 slots go to lamps that light nothing on screen: six slices, six merges and a place in every pixel's light loop each.
- **Fix:** a lamp gets budget only if its room is seen, or joins a seen room through an open opening within the lamp's range (the room graph and door states are in `RoomCulling`/`RoomSight`).
- **Exact because:** with the opening rule, a lamp without budget cannot reach a visible pixel except through a wall, which its shadow would have blocked. **This is the one item where "exact" depends on the rule being complete**: glazed doors and windows pass light (the P37 ranking already treats shut glazed doors as seen-through). Include them.
- **Estimate:** medium GPU and CPU in closed rooms; nothing in open halls.

### G6. Skip the two model-map samples where a surface has none — Re-checked

- **Where:** `SurfaceForward.hlsl:105-107`: `_ShapeMasks` and `_ShapeNormals` are sampled for every pixel and then discarded with `lerp`/`* shapeOn` when `slice < 0` (walls, floors, ceilings — most of the screen).
- **Fix:** put both samples in a `UNITY_BRANCH if (shapeOn > 0.5)` using `SAMPLE_TEXTURE2D_ARRAY_GRAD` with the `ddx`/`ddy` of `uv1` (already computed at `:110` as `dux`, `duy`; move them above). Outside the branch `shape = 1`, `shapeXY = 0`.
- **Exact because:** explicit gradients equal the implicit ones; where the branch is skipped the old code multiplied the result away.
- **Watch for:** anisotropic filtering uses the same gradients, so results match; check the sampler count stays within 16.
- **Estimate:** small GPU (two array samples on most pixels).

---

## 5. CPU items

### C1. Switch off the 16 x-ray passes when nothing is marked — Re-checked

- **Where:** `PC_Renderer.asset`: `RenderObjects` features `Marked*`, `MarkedThing*`, `MuleXray*`, `MuleCalled*` (four each: `…Visible`, plain, `…Outline`, `…Fill`), plus `WorldText`. Added by `Editor/AssetBuilder.Styles.cs:157-166`.
- **Why it costs:** `RenderObjects.AddRenderPasses` (`RenderObjects.cs:248-262`) enqueues the pass whenever the layer mask is not empty; URP does not enable renderer-list culling (no `rendererListCulling` in its Runtime), so each empty pass still builds a renderer list and a render-graph pass — for the player camera, every feed camera and every probe face.
- **Fix:** one small static controller that sets `feature.SetActive(count > 0)` per group when the counts change: marked detectors (`Detector.XrayLayer`), marked things (`MarkedThings`), the mule in a duct and the mule called (`StorageBotAnimator`). Same pattern and editor guard as `ScreenSmoothing.cs:92`; find the features by name once, as `ScreenSmoothing.WorldText()` does. Mind `DevFlags.PinnedPasses`.
- **Exact because:** a pass with no renderer on its layer draws nothing.
- **Watch for:** a mark made this frame must show this frame — switch on in the same place the layer is set, not a frame later. A client marks things too (`GameHUD.cs:615`).
- **Estimate:** small–medium CPU (16 passes × cameras); measure.

### C2. Cache the props that never move in the shadow cache — Agent-read (tracking loop re-checked)

- **Where:** `Scripts/Level/ShadowRests.cs:58-63` tracks only `AutoDoor.All` and `Items.Storage.All`. `Builds/host.log` (hospital) lists live casters: interactable 210, Plant 47, WallClock 36, WaterCooler 31, CoffeeTable 27, FireCabinet 26, Sofa 24, Armchair 24, keep-unmerged 24, DefibCabinet 17 and more — about 600–800 renderers that never move but are drawn live into every lamp face and the moon each frame (likely Backlog P30's "≈460 unbatched shadow draws").
- **Fix:** track every unmerged prop root, `Interactable` and unmerged scan as a thing at rest; `Stir` it on use or re-dress. `ShadowRests.cs:75` skips two-sided parts — draw those with the two-sided caster material.
- **Exact because:** a cached tile is drawn with URP's own matrices and bias and the nearer depth wins in the merge (already how doors at rest work).
- **Caveat:** scans with Mesh LOD would cast from LOD0 in the cache instead of the camera-distance LOD: a sub-texel edge difference. Either accept it knowingly or leave Mesh-LOD scans live.
- **Do H1 first:** more cached casters means more `Touch` events, and H1 is what stops those from flushing the whole cache.
- **Estimate:** medium CPU and GPU (hundreds of shadow draws a frame).

### C3. About 1,100 near-idle `Update`/`LateUpdate` calls per house — Re-checked (RoomLight, LightSource); rest Agent-read

- **Where and counts** (from code comments and config): `Level/RoomLight.cs:147` ×~300; `Level/LightSource.cs:63` `LateUpdate` ×300+; `Items/Storage.cs:146` ×~190; `Level/AutoDoor.cs:476`, `Level/DoorHandle.cs:36`, `Level/KeyLock.cs:35` on each of 62 doors; `Level/LightSwitch.cs:48`; grates, crates, clocks.
- **Why it costs:** each call crosses native→managed and does a little work before its early-out. `RoomLight.Update` reads `gm.AlarmActive` (→ `Session.ServerTime`), `World.IsOpened(...)` and `Time.time` before its steady check; `LightSource.LateUpdate` reads `Application.isPlaying` and `l.intensity` (a native call) every frame.
- **Fix:** one manager tick keyed on `World.State.OpenedVersion` (`Game/WorldState.cs:15`, today used only by `Storage`) plus the alarm flag; components at rest set `enabled = false` and are woken by the manager. Flickering and alarm lamps keep ticking. `LightSource` applies its scale when the scale or the raw intensity is written, instead of polling. `DoorHandle` and `KeyLock` recompute only on a version change.
- **Exact because:** the same values are applied at the same events; only the polling goes. Keep `RoomLight`'s periodic re-apply (`SteadyRecheck`) — it exists because the style may re-dress panels.
- **Watch for:** `LightSource.LateUpdate` exists because other code writes `light.intensity` directly; find every writer before removing the poll (`RoomLight`, flicker, alarm, `LightBudget`, dev tools).
- **Estimate:** 0.15–0.3 ms main thread.

### C4. `Perception.Illumination` walks every lamp with native calls — Re-checked (loop head); details Agent-read

- **Where:** `Scripts/Enemies/Perception.cs:130-137` onward: for each of `LightSource.All`, `src.Brightness` (→ `isActiveAndEnabled`, `intensity`, `color`), then `light.type`, `transform.position`, `range` — about nine native calls before the range test, and the walk runs twice per player (`:209-219`). `Shaded` (`:193-204`) does up to three `GetComponentInParent` per ray hit.
- **When it runs:** 10 Hz for the HUD eye (`UI/GameHUD.cs:912`), and every frame while a robot or camera has a player in its cone (`Enemies/RobotController.cs:339`, `Perception.cs:296`).
- **Fix:** cache position, range and type per static lamp (they are set when the house is built) and test squared distance first; or keep lamp lists per room. Replace the `GetComponentInParent` calls with a collider→flag dictionary filled at build.
- **Exact because:** same formula, same lamps pass the range test, evaluated in the same order.
- **Watch for:** lamps that do move or change range (flashlights, car headlights, robot lamps) must not be cached, or must refresh.
- **Estimate:** 0.15–0.25 ms on the frames it runs.

### C5. Robots and devices animate and raycast when nobody sees them — Agent-read

- **Where:** `Enemies/RobotAnimator.cs:218-285` (rotors, legs, eye sweep, breathing every frame, docked or not); `Enemies/ProceduralLegs.cs:66-112` (a raycast plus IK per leg per frame); `Enemies/TripodRig.cs:79`, `Enemies/RobotLidar.cs:44`, `Enemies/LidarScanner.cs:34` (`BeamLength` plus `AutoDoor.Clip` over all doors, `Level/AutoDoor.cs:49`); `Enemies/CeilingVacuum.cs:91-99` (2×FanRays raycasts a frame on every peer).
- **Fix:** gate the **visual** part on `Renderer.isVisible` (true when any camera or shadow pass draws it). Keep ticking: the step timer that fires `FootDown` sounds, the server's beams, and the camera `Pivot` (`Enemies/SecurityCamera.cs:79`, read by `TickServer`).
- **Exact because:** nothing drawn changes; sound and detection inputs are kept.
- **Watch for:** with C2 or the shadow cache, a robot "at rest" might be cached — it must still count as visible when it moves into a lamp's reach. Feed cameras count as cameras for `isVisible`, which is what we want.
- **Estimate:** small–medium, scales with robot count.

### C6. Per-frame garbage that buys nothing — Agent-read (`GameHUD.cs:256` re-checked)

About 1.5–2.5 KB of the ~14 KB a frame:

| Where | What | Fix |
|---|---|---|
| `UI/GameHUD.cs:256` | `string.Join(" · ", m_Hints)` over struct `Hint` (boxing + `ToString`, `UI/HudRules.cs:143`) every frame; `CurrentPrompt` is read only by `DevAutomation` and tests | build it lazily on read |
| `GameHUD.cs:327` | `HouseClockRules.Format` twice a frame | cache by whole second |
| `GameHUD.cs:1088` | `HackSlotRules.Layout` allocates `new int[]` | reuse a buffer |
| `GameHUD.cs:1070`, `:602`, `:613`, `:624` | `Loc.F("hud.metres")` with a params array and boxing | cache by the rounded value |
| `GameHUD.cs:606,617` | `foreach` over `IReadOnlyList` (`Game/PingBoard.cs:55`) boxes the enumerator | `for` by index |
| `UI/InventoryUI.cs:695` | `Loc.F("common.points")` every frame | cache by value |
| `Level/Interactable.cs:49` | a closure and delegate per frame (from `Player/PlayerController.Use.cs:142`) | static delegate or loop |
| `Enemies/RobotController.Doors.cs:53` | `m_Agent.path` allocates a `NavMeshPath` per robot per frame near doorways | `CalculatePath` into a kept path, or read `agent.steeringTarget`/corners non-alloc |
| `Level/LightBudget.cs:581` | `FindObjectsByType<Light>()` once a second | registry (`LightSource.All` exists) |
| `Level/ShadowCacheFeature.cs:86`, `:237` | `Mode.GetValue(pass).ToString()` and `FindPass` by string every frame | cache |

All exact (same values shown).

### C7. Small ones — Agent-read

- `UI/InventoryUI.cs:882,898`, `UI/InventoryUI.Bench.cs:258`: `SetAsLastSibling()` per item icon every frame; with two or more icons the order changes each frame and the canvas re-batches for nothing. Give icons their own layer above the blocks, or redraw only when inventory `Version`, drag or expand changes.
- `Level/ReachSearch.cs:27-34`: reads `transform.position` of every `Interactable` (~200) before the height test, each frame. Cache reach points of static targets at `Configure`.
- `Enemies/LaserGate.cs:118-123`: `SetActive` per beam per frame with no change check.
- `Level/RoomCulling.cs:272-279`: hidden rooms' things re-polled (layer, `forceRenderingOff`) every 0.25 s.
- `Level/PanelLights.cs`: sorts and uploads panel data at 5 Hz although the area lighting (`_StealthArea`) is off in the game. Skip unless `_StealthBrdf` is on.
- `Level/RoomFillField.cs:57-69`: looks up every lamp's room at 10 Hz. Cache per lamp.
- `Level/MeshBatcher.cs:287-304, 325-329`: a batch mixing solid and cut-out submeshes puts the solid ones in the shadow proxy but keeps the whole batch casting live (`absorbed = false`) — it casts twice. Only `ProjectorCloth` rooms today. Give cut-out materials their own group key.

---

## 6. Hitches

### H1. Shadow-cache tiles go stale from changes nowhere near them — Re-checked

- **Where:** `Scripts/Level/ShadowCacheFeature.cs:190-204`: `e.Version = version` is set **only inside** `if (draw)` (`:203`). `Scripts/Level/ShadowCache.cs:56-70`: `Touch` keeps the last `KeepChanges = 256` changes; older ones advance `s_Forgotten`. `StaleSince` (`:83-90`) returns true for any tile with `since < s_Forgotten`, "whatever they reach". `Scripts/Level/ShadowRests.cs:183-212`: `Hold`/`Wake` call `Touch` once **per part**, so one door passage or cabinet is roughly 10–25 touches.
- **Effect:** a tile checked every frame and found fresh keeps its old version. After 256 touches anywhere in the house — about a dozen door or cabinet events, robots on patrol included — every in-use face is older than `s_Forgotten` and is redrawn in the same frame (21–80 ms by the project's own measure).
- **Fix:** in the feature, when a tile is known and not stale, set `e.Version = version` too (one line; `version` is the value already captured for this frame). And in `ShadowRests`, one `Touch` per thing with the encapsulated bounds of its parts.
- **Exact because:** "not stale at version V" means no change since the tile was drawn reaches it, so the tile is valid as of V; stamping it V loses nothing.
- **Test:** `ShadowCache` is a plain static class — add an EditMode test: a tile stamped fresh each "frame" stays fresh after 300 far-away `Touch` calls and goes stale after one near `Touch`.
- **Estimate:** removes a recurring whole-cache redraw; large for hitches.

### H2. A redraw is faces × all casters in native calls — Re-checked

- **Where:** `ShadowCacheFeature.cs:316-335`: per face, per caster: Unity null check, `r.enabled`, `r.bounds`, `activeInHierarchy`, `TryGetComponent<MeshFilter>`, `GetSharedMaterials`, `GetShaderPassEnabled`, `FindPass("ShadowCaster")`. With 2,690 casters (365 proxies + 2,325 parts at rest in the hospital log), one lamp entering is 6 × 2,690 iterations; a room change is 30 faces. `ShadowCache.cs:114` `Release` does a linear `List.Remove` per part.
- **Fix:** store bounds, mesh, materials and pass indices when a caster is added or held (they are static while held); range-test once per lamp, then frustum-test per face; swap-remove by stored index.
- **Optional:** pre-draw tiles of the next lamps in the budget queue at one or two faces a frame (48 of 256 cells are in use), so entering lamps find their tiles ready. And a cap on redraws per frame (the "Unity 7 frame fixes" report names this as the next step) — a cap is **not** lossless on the frame it defers (a stale tile shows for a frame or two); say so if you add it.
- **Exact because:** the same draws are issued.

### H3. No shader or pipeline-state warm-up exists (Backlog P24) — Agent-read

- `GraphicsSettings.asset`: `m_PreloadedShaders: []`; no `.shadervariants` or `.graphicsstate` assets; no warm-up call in `Scripts`; no `IPreprocessShaders`.
- The material side is small: 3,208 materials, 12 shaders, 32 distinct (shader, keyword set) pairs — a collection traced once and warmed at boot is cheap.
- Lossless by nature (only when compilation happens). Needs a traced collection from a play session, so it needs the user.

---

## 7. Memory and load

### M1. Merged room meshes are 64 bytes a vertex of plain floats — Re-checked

- **Where:** `Scripts/Level/MeshBatcher.cs:218-233` (`SetVertices`, `SetNormals`, `SetTangents`, `SetUVs` 0/1/3). Log `Logs/texmem2.log`: one batch of 155,296 vertices is 10.9 MB; "meshes loaded, not readable: 1064, 878 MB".
- **Fix:** `SetVertexBufferParams` with position Float32×3 (12), normal SNorm16×4 (8), tangent SNorm16×4 (8), uv0 Float32×2 (8), uv1 UNorm16×2 (4), uv3 (slice, sign) Float16×2 (4): 64 → 44 bytes, −31 %. Fill through `NativeArray` writes.
- **"Lossless" here means below visibility, not bit-exact:** SNorm16 normals are accurate to ~0.002°; UNorm16 over a 0–1 UV is 1/65536 (a 2048 map has 32 steps per texel). **Check first** that uv1 really stays in 0–1 and that uv3's slice index (up to a few hundred, plus ±2) is exact in Float16 (integers are exact to 2048). uv0 stays float because finishes tile far beyond 0–1.
- **Caveat from the Unity docs:** Surface Cache GI needs meshes readable from shaders (Default Mesh Buffer Target = Raw). The project tried and reverted it. If it ever returns, test it against the packed layout first.
- **Estimate:** about −200 MB video memory, less vertex fetch.

### M2. The content archive is uncompressed (3.47 GB) — Re-checked

- **Where:** `Assets/_Game/Editor/ContentBuild.cs:37-43`: `BuildContentDirectoryParameters` sets no `compression`; the default is `BuildCompression.Uncompressed`. A zlib-1 sample of `content0.archive` compressed to 0.43.
- **Fix:** `compression = BuildCompression.LZ4` (or LZ4HC). Roughly 1.7–2.1 GB.
- **Measure after:** house load time on NVMe (LZ4 decompression is usually cheaper than the read it saves, but check). No effect on the picture.

### M3. Model-map arrays carry spare slices — Agent-read

- `Logs/texmem2.log`: "slots 97 used, arrays of 112" — 15 × 6.66 MB ≈ 100 MB of neutral maps at Full. `Scripts/Level/ShapeLibrary.cs:165` `GrowBy = 16`; each `Grow` re-creates and copies both arrays.
- **Fix:** size once from `HouseManifest` before the build, then grow by 4 (keep spare slots for loot and reinforcements arriving later, as P27 notes).

### M4. Texture upload is at defaults (Backlog P23) — Re-checked

- `ProjectSettings/QualitySettings.asset`: `asyncUploadTimeSlice: 2`, `asyncUploadBufferSize: 16`; no code sets them.
- **Fix:** raise to 8–16 ms and 64 MB while the loading screen or the drive is up, back to 2 ms in play (`QualitySettings.asyncUploadTimeSlice/BufferSize`).

### M5. Collision meshes are cooked at runtime — Agent-read (`bakeCollisionMeshes: 0` re-checked)

- 1,442 of 1,443 prefab `MeshCollider`s (all non-convex) use the render mesh; `ProjectSettings.asset:115` `bakeCollisionMeshes: 0`.
- **Fix:** turn Prebake Collision Meshes on and confirm the content build (P27) honours it. No cook timing exists in any log; measure house build time before and after.

### M6. Smaller ones — Agent-read

- **Stack traces in the player log:** `ProjectSettings.asset:59` `m_StackTraceTypes` is ScriptOnly for every type. `Builds/host.log` has 74 × "NetworkVariable is written to, but doesn't know its NetworkBehaviour yet" with ~30 stack lines each at item spawn (`WorldItemNet.PushState` before `Spawn`). Set Log and Warning to None for non-dev builds in `AssetBuilder.Scene.cs` (`BuildPlayerWithSettings`) and fix the `PushState` order (skill `stealth-net`).
- **Shader variants built for nothing:** `GraphicsSettings.asset` `m_BrgStripping: 2` (Keep All) is left from the reverted GPU Resident Drawer trial, and every pass of `Surface.shader` has `multi_compile_instancing`; `m_FogStripping: 1` keeps Linear/Exp/Exp2 while only Exp2 is used (`GameManager.cs:433-434`). Strip both. Build size and load only.
- **Hair:** five `Hair.hair` meshes (8.5–13.5 MB each) plus `Hair.beard` 9.6 MB look loaded at once (~62 MB); not traced. A `Loadable` per worn piece would fix it.
- **`enableDirectStorage: 0`** while `dstorage.dll` ships: try it for load time.
- **Shadow proxy meshes** (`MeshBatcher.cs:285-310`) copy vertices unwelded at 24 bytes, including vertices of non-casting submeshes. Welding identical positions cuts shadow vertex work with no visible change.

---

## 8. Measure before investing

### A1. Moon shadows

- The moon is a static directional light with soft shadows (`Editor/AssetBuilder.Scene.cs:173-185`); URP renders two 4096 cascades over 35 m every frame with every shown proxy and live caster.
- First: an A/B with moon shadows off (a dev switch exists for lamp shadows; add or reuse one) to see what it costs.
- If it is worth it, the lossless route is to cache it like the lamps (a static moon over a static house).
- **Do not** lower Max Distance or the cascade count as a "free" fix: shadows end at that distance, and the moon would then shine through roofs and walls beyond it (the scene comment says the shadow is what keeps it out).
- **Do not** expect the Screen Space Shadows feature to help: Unity says it does not change the look, but its gain is avoiding cascade reads under overdraw, which forced depth priming (`m_DepthPrimingMode: 2`) already removes; `Stealth/Surface` also lacks the `_MAIN_LIGHT_SHADOWS_SCREEN` keyword.

### A2. Big halls submit all their furniture

- Room furniture is one renderer per room (`Scripts/Level/PropBatches.cs:149`), so a hall submits everything, behind the camera too. Splitting by 10 m cell, as the shell does, is exact — but adds draws in small rooms. Measure in the business-centre atrium first.

### A3. Suspected, unverified

- Robots have a `CapsuleCollider` and `NavMeshAgent` but no `Rigidbody` (`Editor/AssetBuilder.Actors.cs:557-570`); door leaves and drawers likewise. Moving static colliders can make `Physics.SyncTransforms` and query-tree updates dearer; profile `Physics.SyncColliderTransform` before adding kinematic bodies.
- `Player/HumanRig.cs:512` runs a floor raycast and bone writes for remote players even when their Animator is culled.
- `Audio/VoicePlayback.cs:86-112` decodes Opus on the main thread per remote speaker.
- `ScreenBounce` and `GasFog` each use `fetchColorBuffer: 1` (a full-resolution HDR copy each). An own pass writing to a new target and swapping `cameraColor` would remove both copies.
- Feed and terminal cameras keep TAA and SSR history targets (`Logs/texmem2.log`: 4× colour and 4× SSR-depth history).
- Rendering layers are enabled in the pipeline asset (`m_SupportsLightLayers: 1`) but no lamp uses them (only `MeshBatcher` carries the mask through). Unity calls the cost "insignificant" for lights in forward; switching it off is optional.

---

## 9. Not lossless — excluded on purpose (see the other reports)

These change the image. They are the bigger levers for 120 fps and are already planned; do not mix them into "lossless" changes.

- Upscaler at Quality (DLSS/FSR 2): the largest GPU lever.
- AO at half resolution. Live settings are in the **volume override** (`Assets/Settings/DefaultVolumeProfile.asset`, `ScreenSpaceAmbientOcclusionVolumeOverride`): SSAO mode, Custom, full resolution, depth-normals source. In Unity 7 the renderer feature's own values (`PC_Renderer.asset`) are read-only leftovers — do not edit those.
- SSR tuning (minimum smoothness, box blur, linear marching).
- Soft shadows Medium (per light: `Soft Shadows Quality` exists on each lamp).
- Fewer or simpler shadow casters (P33), Mesh LOD for furniture (P35).
- Throttling chase re-pathing (`RobotBrain.cs:674`) or staggering vision raycasts (`Perception.cs:254-268`): both change detection or path timing.
- Anisotropic filtering per texture instead of ForceEnable: masks soften slightly at grazing angles.
- A cap on shadow-cache redraws per frame (see H2).

## 10. Ruled out

- **GPU Resident Drawer:** tried, 1 ms slower in merged houses (Backlog P30).
- **Spot lamps instead of point lamps:** tried, rejected for the look (P29).
- **Surface Cache GI:** tried and reverted (10× too weak, leaks, ~4 s warm-up); needs static batching off and raw mesh buffers; compute fallback on DX11.
- **Baked shadows (Shadowmask) and Adaptive Probe Volumes:** editor-baked only; a generated house cannot use them.
- **Light cookies instead of shadows:** a cookie darkens everything in a direction, in front of the occluder too, and knows nothing of moving things.
- **Branching around `OuterEdge`'s screen reads:** already real branches — this URP reads scene depth with `LOAD_TEXTURE2D_X` and normals with an explicit LOD (`DeclareDepthTexture.hlsl:31-39`, `DeclareNormalsTexture.hlsl:18-27`).
- **BC5 for normal maps, BC4/BC1 for masks:** same bits per pixel as now, or a lossy repack.
- **Releasing readable source meshes after merging** (299 MB): `ProceduralLegs`, `SensorRig`, `ScreenFaces` read them.

## 11. Checked and already good — leave alone

- **Culling:** `RoomCulling`/`RoomSight` run off the main thread, allocate little, and hide room batches with their shadow proxies.
- **Shadow cache:** keyed by (lamp, face, size), so tier swaps cost nothing; casters frustum-culled per face on redraw; URP's atlas is trimmed to the used power of two.
- **Lamps:** `RoomLight` has a steady early-out and shared glow materials, no property blocks; three cookie textures in all; loot casts no shadows.
- **Probes:** 128 px, no shadows, AO muted, one face a frame, shown within 22 m, refresh every 60 s.
- **Feed and map cameras:** one target a frame on a period, no shadows or post, 320×200 and 640×384.
- **Physics:** every per-frame query is NonAlloc; one spherecast shared per frame (`Player/LookTarget.cs`); no `FixedUpdate` or collision callbacks; auto-sync off.
- **Network:** `NetSync.Set` is equality-guarded, lists go by version, tick rate 30, `NetworkTransform` only on players, robots, items, car and bot.
- **HUD:** 15 nested canvases, one raycast target among ~716 graphics, writes guarded by change checks (`UI/UiElements.cs`), map redraw by version.
- **Hot paths:** no `Debug.Log`, `Find*`, `SendMessage` or LINQ per frame; `Tuning.*` and `VisualStyles.World` cached.
- **Textures (1,272):** none readable, 22 uncompressed (1.9 MB of sprites), max 2048, mips and streaming set, sRGB flags right.
- **Audio:** 185 mono clips, ~13.5 MB; music compressed in memory and loaded in the background.
- **Player settings:** DX11 first, native graphics jobs, GPU skinning, incremental GC; URP strips unused, debug and post-processing variants.

## 12. Unity 7 manual cross-check

The "Lighting in URP" section of the Unity 7 manual (67 pages: shadows, AO, reflections and SSR, probe volumes, Surface Cache GI, rendering layers, custom lighting, references) was read in full on 2026-12-05 against this list. Root: `https://docs.unity.com/en-us/engine/7000.0/manual/lighting-overview/lighting`.

- Nothing in it contradicts an item above.
- It confirms **G1** (custom Forward+ light loop is the documented route) and **G2** (SSR reads the previous frame's colour, not the opaque texture).
- It adds the falloff-keyword note to G1, the two "do not" notes to A1, the Surface Cache caveat to M1, and the AO-settings location in section 9.
- Its own shadow checklist (simplified shadow meshes, switching lamps by script with a fade, fewer casters) is already done here or on the backlog (P32, P33).
- Useful limits it states: Forward+ renders up to 256 additional lights per camera on desktop (a house has ~300 room lamps — worth one check that culling keeps the visible count under it in the largest hall); a point lamp's shadow costs about six spot lamps; reflection probes blend per pixel, two per object at most.
