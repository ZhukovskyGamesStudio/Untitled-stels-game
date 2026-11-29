# Anti-aliasing and upscaling in Unity versions newer than 6000.6 (URP), as of 2026-11-29

Context: the project is on Unity 6000.6.0f1, URP 17.6.0 (checked locally in `Library/PackageCache/com.unity.render-pipelines.universal@8457e85b8184/package.json`), Forward+, custom HLSL shaders (`Art/Shaders/Surface*.hlsl`) and custom renderer features.

Release status snapshot (from sources below): 6000.6 is the current "Supported" manual (docs.unity3d.com/Manual redirects to the 6000.6 manual); **6000.7 (Unity 6.7) is in beta (6000.7.0b7 seen), planned to become 6.7 LTS**; Unity 7.0 is in alpha (community testers on "7.0 alpha"). No 6.7 final release date was found.

## 1. When does the upscaler framework (ENABLE_UPSCALER_FRAMEWORK, IUpscaler, Upscaler Priority) become enabled for URP, with which packages, and does it give DLAA / FSR native AA at render scale 1.0?

### Takeaway
The framework is **already in the project's own URP 17.6 / SRP Core (6000.6) source, but compiled out** behind `ENABLE_UPSCALER_FRAMEWORK`. It is the official, documented URP feature in **Unity 6.7 (6000.7, beta now, target 6.7 LTS)**: URP asset > Quality > Scaling Mode = Upscaling > Upscaler Priority list, with DLSS 4 (NVIDIA built-in package `com.unity.modules.nvidia`), FSR 2/3/4 (AMD built-in package `com.unity.modules.amd`), MetalFX and STP. Yes, it offers native-resolution AA: DLSS Quality Mode **DLAA**, FSR3/FSR4 Quality Mode **Native AA**, and temporal upscalers keep running at Render Scale 1.0.

### Cited Findings
- Unity staff (ElaineK, 2026-05-26): "We have recently moved our target from Unity 6.6 to Unity 6.7 LTS for the upscaling framework" (broader scope, dynamic-resolution improvements, more upscalers, partner feedback). The earlier "Render Pipelines strategy for 2026" post had planned it for 6.6 with DLSS4 SR, FSR3, console upscalers and external upscaler plugins — [Unity Discussions: When is DLSS going to be native in URP?](https://discussions.unity.com/t/when-is-dlss-going-to-be-native-in-urp/1721131)
- Unity's official article: in Unity 6.7 LTS, URP adds "an expanded set of modern upscalers, including NVIDIA DLSS 4.5 Super Resolution"; features are being unlocked during the 6.7 beta — [Unity: The path to a single Render Pipeline in Unity 7](https://unity.com/topics/the-path-to-a-single-render-pipeline-in-unity-7)
- Unity's oliverschnabel (2026-10-07): DLSS and FSR 2 "were HDRP-only for a long time"; URP 6.7 adds them alongside STP. robcupisz (2026-10-12) on the unified upscaler reaching the beta: "Any minute now!" — [Unity Discussions: path to a single RP, page 3](https://discussions.unity.com/t/the-path-to-a-single-render-pipeline-in-unity-7/1737908?page=3)
- 6000.7.0b7 release notes list "Graphics: Added a URP Upscaler Priority List" and a fix for an exception when resizing a viewport with alpha processing + a temporal upscaler — [Unity 6000.7.0b7 release notes](https://unity.com/releases/editor/beta/6000.7.0b7)
- Community "hidden preview" (DevDunk, 2026-10-08, tested in 7.0 alpha, others in 6000.7.0b2): enable NVIDIA / AMD / MetalFX built-in packages, add scripting defines `ENABLE_UPSCALER_FRAMEWORK` + `ENABLE_NVIDIA` (DLSS4) or `ENABLE_AMD` (FSR 2–4), then choose upscaling in the URP asset and order the priority. DevDunk (2026-10-22): latest beta and alpha have upscalers enabled by default. Caveats: not public, may be unstable; DLAA reported not working in PC VR (mgear) — [Unity Discussions: Unified Upscalers DLSS4 & FSR4 in URP (hidden preview)](https://discussions.unity.com/t/unity-unified-upscalers-dlss4-fsr4-in-urp-hidden-preview/1738596)
- 6000.7 manual, URP asset Quality section: Scaling Mode = None / Supersampling / Upscaling; Upscaler Priority entries: Auto (Bilinear or Nearest-Neighbor), Bilinear, Nearest-Neighbor, FSR 1.0, Spatial-Temporal Post-Processing, Deep Learning Super Sampling 4, FSR 2, FSR 3, FSR 4, MetalFX Temporal, MetalFX Spatial. DLSS 4: requires NVIDIA built-in package, Windows D3D11/D3D12/Vulkan, Resolution Mode = Quality Mode or Custom Scaling, DLSS Quality Mode = Maximum Performance / Balanced / Maximum Quality / Ultra Performance / **DLAA**, per-mode Render Presets. FSR 2: AMD built-in package, D3D11/D3D12/Vulkan, modes Quality 1.5 / Balanced 1.7 / Performance 2.0 / Ultra Performance 3.0, sharpening (default 0.92), reactive mask. FSR 3 and FSR 4: AMD built-in package, **D3D12 only**, modes include **Native AA**; FSR 4 has no reactive-mask setting. STP: stays active at render scale 1.0, sets camera AA to TAA, has a Reactive Mask option — [Unity 6.7 manual: URP asset reference](https://docs.unity.com/en-us/engine/6000.7/manual/render-pipelines/universal-render-pipeline/urp-reference/universalrp-asset)
- 6000.7 manual, upscaling intro: URP upscales only when Render Scale < 1.0, **but a temporal upscaler (or FSR 1 sharpening) also runs at 1.0**; values within 0.05 of 1.0 count as 1.0. In Quality Mode URP ignores Render Scale. Temporal upscalers run **in place of the TAA pass** (after Stop NaNs, SMAA, DoF; before Motion Blur, Bloom, tonemapping) and use TAA's jitter and motion vectors. Alpha Processing can rebuild alpha for color-only upscalers (STP, FSR) — [Unity 6.7 manual: Introduction to upscaling in URP](https://docs.unity.com/en-us/engine/6000.7/manual/cameras/urp/change-resolution-scale-urp/upscaling-introduction)
- 6000.7 manual setup: Quality > Scaling Mode = Upscaling; add upscalers with "+" (menu offers "Open Package Manager" for missing package-provided ones); new URP assets start with STP then Auto; reactive mask requires Opaque Texture on and Opaque Downsampling = None — [Unity 6.7 manual: Set up upscaling in URP](https://docs.unity.com/en-us/engine/6000.7/manual/cameras/urp/change-resolution-scale-urp/upscaling-set-up)
- 6000.7 manual comparison table: FSR 2/3/4, DLSS 4 SR, MetalFX listed as URP "Yes, with ... built-in package and ... in Upscaler Priority"; XeSS not listed; TAAU and CAS remain HDRP-only — [Unity 6.7 manual: Introduction to changing resolution scale](https://docs.unity.com/en-us/engine/6000.7/manual/cameras/resolution-scale/introduction). (Note: the WebSearch summary of the same page claimed DLSS 4/FSR 2 were HDRP-only; the fetched page content contradicts that — trust the fetched content.)
- Local project source (URP 17.6.0 / SRP Core, 6000.6): `Runtime/Upscaling/IUpscaler.cs` (`public interface IUpscaler : IRenderGraphRecorder`, `AbstractUpscaler`, `IUpscalerContext`), `DLSSIUpscaler.cs`, `FSR2IUpscaler.cs`, `STP/STPIUpscaler.cs` and URP-side `AutoUpscaler`/`BilinearUpscaler`/`PointUpscaler`/`FSR1Upscaler` all exist. IUpscaler/STP are wrapped in `#if ENABLE_UPSCALER_FRAMEWORK`; DLSS in `#if ENABLE_UPSCALER_FRAMEWORK && ENABLE_NVIDIA && ENABLE_NVIDIA_MODULE`; FSR2 in `#if ENABLE_UPSCALER_FRAMEWORK && ENABLE_AMD && ENABLE_AMD_MODULE`. The Core runtime asmdef sets `ENABLE_NVIDIA_MODULE` from `com.unity.modules.nvidia` and `ENABLE_AMD_MODULE` from `com.unity.modules.amd`. In 6000.6 there are no FSR3/FSR4 runtime files in Core (only DLSS, FSR2, STP) — local files under `D:/GitHub/Untitled-stels-game/Library/PackageCache/com.unity.render-pipelines.core@2d66c71e606e/Runtime/Upscaling/` (inspected directly).
- GitHub `Unity-Technologies/Graphics` master (URP package.json version 17.7.0, i.e. 6000.7 line): `IUpscaler.cs` no longer starts with `#if ENABLE_UPSCALER_FRAMEWORK`; DLSS gate is now only `#if ENABLE_NVIDIA && ENABLE_NVIDIA_MODULE`; Editor has `DLSSOptionsEditor`, `FSR2/FSR3/FSR4OptionsEditor`, `MetalFXTemporalOptionsEditor`, `STPOptionsEditor` — [Graphics repo, Upscaling folder](https://github.com/Unity-Technologies/Graphics/tree/master/Packages/com.unity.render-pipelines.core/Runtime/Upscaling) (checked via GitHub API 2026-11-29)
- Third-party/community: a URP DLSS package README says Upscaling Filter = IUpscaler is the entry point and camera TAA should be disabled when a temporal upscaler is active — [Kuan-Mi/UnityDLSSNR README](https://github.com/Kuan-Mi/UnityDLSSNR/blob/main/Packages/top.kuanmi.dlss.urp/README.md); an FSR4 wrapper uses the framework and falls back to FSR 3.1 — [AchiraStudio/unity-fsr4-wrapper](https://github.com/AchiraStudio/unity-fsr4-wrapper). A third-party roadmap write-up puts DLSS 4.5/FSR 2–4/MetalFX under Unity 7 instead — [indietooling](https://indietooling.com/posts/unity-6-7-lts-unity-7-roadmap) — contradicted by Unity's own posts above.

### Inferences
- On 6000.6 the framework could in theory be force-enabled by adding `ENABLE_UPSCALER_FRAMEWORK` (and `ENABLE_NVIDIA`/`ENABLE_AMD` + enabling the built-in modules) — that is exactly the "hidden preview" route — but it is unsupported and in 6000.6 only DLSS, FSR2 and STP exist as IUpscalers (no FSR3/4 "Native AA"). On 6000.7 the defines appear to be removed/automatic.
- For a game rendering at native res, the 6.7 path gives three native-AA options from one menu: DLSS (DLAA mode, NVIDIA RTX only), FSR 3/4 Native AA (D3D12 only; FSR4 ML on RDNA4, per the wrapper README fallback logic) and STP at scale 1.0 (all compute-capable GPUs). Order them in Upscaler Priority with STP as fallback.
- Since DLSS/FSR replace the TAA pass, all of them depend on the same jitter + motion vectors as URP TAA — custom shaders must write correct motion vectors (MotionVectors pass) or they will smear, exactly as with TAA/STP today.
- `ENABLE_NVIDIA` is presumably defined by the editor on supported platforms (as in HDRP), but I did not find documentation confirming whether users must add it manually in 6000.7.

### Gaps
- No official 6.7 "What's new" page section on upscaling was found (the URP what's-new page in the 6000.7 manual still shows the URP 17.0 content). Final 6.7 GA/LTS date not found.
- XeSS: not listed in any 6.7 table; no source on XeSS in URP.
- Whether DLSS 4.5 (Unity's article) vs "DLSS 4" (manual) is just naming; whether Ray Reconstruction / Frame Generation is included — no source (one tester reported conflicts with frame generation, unverified forum claim).

## 2. Changes to URP TAA or STP after 6000.6

### Takeaway
The main STP change in the 6.7 line is **reactive-mask support** (URP asset option, stencil source in code) plus **alpha upscaling for color-only upscalers** and STP becoming one entry of the Upscaler Priority list. No documented change to the URP TAA algorithm itself was found; temporal upscalers reuse TAA's jitter/motion vectors.

### Cited Findings
- 6000.7 URP asset: STP has a **Reactive Mask** option ("reduces ghosting on transparent or animated surfaces"), gated by Opaque Texture on + Opaque Downsampling None; reactive mask sub-settings Use Component Max, Scale, Apply Threshold, Threshold, Binary Value — [Unity 6.7 manual: URP asset reference](https://docs.unity.com/en-us/engine/6000.7/manual/render-pipelines/universal-render-pipeline/urp-reference/universalrp-asset)
- Reactive mask supported for STP, FSR 2/3 and MetalFX Temporal (macOS 14.4+/iOS 17.4+) — [Unity 6.7 manual: Set up upscaling](https://docs.unity.com/en-us/engine/6000.7/manual/cameras/urp/change-resolution-scale-urp/upscaling-set-up)
- Graphics master: `STPIUpscaler` declares `reactiveMaskSource => ReactiveMaskSource.Stencil` and feeds `io.reactiveMask` into `config.inputStencil`; commit history of the Upscaling folder includes "Add alpha upscaling support for color-only upscalers" (2026-09-14) and "[SRP-1341] Port reactive mask shader to HDRP" (2026-09-16) — [Graphics repo STPIUpscaler.cs](https://github.com/Unity-Technologies/Graphics/blob/master/Packages/com.unity.render-pipelines.core/Runtime/STP/STPIUpscaler.cs) (GitHub API, 2026-11-29)
- 6.7 manual: STP still cannot be used with dynamic resolution in URP — [Unity 6.7 manual: changing resolution scale](https://docs.unity.com/en-us/engine/6000.7/manual/cameras/resolution-scale/introduction)
- Local URP 17.6 CHANGELOG TAA/STP entries are older items (warning when TAA+MSAA both on, STP shader stripping, TAA frame-index fix with history reset + STP, "Scriptable TAA settings") — local file `Library/PackageCache/com.unity.render-pipelines.universal@8457e85b8184/CHANGELOG.md`.
- oliverschnabel: URP got TAA in 2023.1 — [Unity Discussions page 3](https://discussions.unity.com/t/the-path-to-a-single-render-pipeline-in-unity-7/1737908?page=3)

### Inferences
- The STP reactive mask is the most relevant new lever for this project's ghosting complaints on transparent/animated surfaces; it requires the opaque texture at full res (extra memory + copy).
- I did not find an internal ticket "GFXRT-366" in public sources.

### Gaps
- No public changelog for URP 17.7/18.x on docs.unity3d.com Packages was fetched (URP is now a core package; changelogs live in release notes). No STP sharpness setting found in 6.7 docs. No source on TAA quality changes in 6.7/7.0.

## 3. Roadmap items for anti-aliasing

### Takeaway
Unity's public roadmap direction is "URP is the single pipeline": unified upscaling framework in 6.7 LTS (DLSS 4.5 SR, FSR, MetalFX, console upscalers, external upscaler plugins). Built-In RP removed in Unity 7.0; HDRP deprecated in 7.0. No dedicated new AA mode (beyond upscalers) announced.

### Cited Findings
- Built-In RP deprecated in 6.5, available through 6.7 LTS — [Unity: Render Pipelines strategy for 2026](https://unity.com/topics/render-pipelines-strategy-for-2026)
- Built-In "obsolete and removed in Unity 7.0"; HDRP deprecated in 7.0, supported through the first Unity 7 LTS ("currently estimated ... end of 2027"); 6.7 LTS supported until end of 2028 — [Unity: The path to a single Render Pipeline in Unity 7](https://unity.com/topics/the-path-to-a-single-render-pipeline-in-unity-7)
- Other 6.7 URP graphics: GTAO ("Modern SSAO" public; existing SSAO feature settings no longer applied), AgX tonemapping, fixed exposure, Surface Cache GI, XR Temporal Pixel Synthesis, URP keywords to dynamic branch, Migration Wizard — [6000.7.0b7 release notes](https://unity.com/releases/editor/beta/6000.7.0b7); Unity Graphics Kernel backend in 6.7 (StevenK_Unity3D, 2026-09-21) — [Graphics updates with the Unity 6.7 Beta](https://discussions.unity.com/t/graphics-updates-with-the-unity-6-7-beta-release-we-want-to-hear-your-feedback/1737140)
- Community feedback (not staff): put TAA/SMAA in the same "AA" menu as upscalers instead of per-camera — [hidden preview thread](https://discussions.unity.com/t/unity-unified-upscalers-dlss4-fsr4-in-urp-hidden-preview/1738596)

### Gaps
- No Unite 2025 / GDC 2026 talk content on AA found within the budget. No staff statement on XeSS, SMAA/FXAA changes or a new MSAA path.

## 4. Upgrade risks for a URP Forward+ project with custom HLSL and render features

### Takeaway
Compatibility Mode (non-Render-Graph) has been behind `URP_COMPATIBILITY_MODE` since 6.3 and is no longer developed; any custom render feature must be Render Graph (`RecordRenderGraph`). 6.7 brings several URP behavior changes (SSAO replaced, Shader Graph options removed, keyword dynamic branching, new Unity Graphics Kernel backend) that could affect custom shaders. Temporal upscalers have hard requirements (no MSAA, no camera stacking, post-processing on, no dynamic resolution, UniversalAdditionalCameraData present).

### Cited Findings
- 6.3: Compatibility Mode moved behind `URP_COMPATIBILITY_MODE`, described as temporary and "removed in a future release very soon" — [Render Graph Updates in Unity 6.3](https://discussions.unity.com/t/render-graph-updates-in-unity-6-3/1668122); upgraded 6.3 projects had build issues when render graph disabled — [Issue tracker](https://issuetracker.unity3d.com/issues/projects-upgraded-to-6-dot-3-fail-to-build-due-to-render-graph-being-disabled-on-upgrade-by-default); Unity no longer develops the non-render-graph path — [URP upgrade guide](https://docs.unity3d.com/Manual/urp/upgrade-guide-unity-6-1.html). No source found confirming the exact removal version.
- Temporal upscaler requirements in 6.7: Universal Renderer only (not 2D), post-processing enabled on camera and renderer, MSAA disabled, no camera stacking, Allow Dynamic Resolution off, Universal Additional Camera Data component required, Tile-Only Mode renderers unsupported; Scene view/preview/reflection cameras not upscaled — [Unity 6.7 manual: Upscaler requirements and limitations](https://docs.unity.com/en-us/engine/6000.7/manual/cameras/urp/change-resolution-scale-urp/upscaling-requirements)
- 6000.7.0b7 notes relevant to custom shaders: fixed custom shaders rendering magenta when calling `ApplyTonemap`/`ApplyColorGrading`; fixed `_GBUFFER_NORMALS_OCT` defined in custom shaders that do not declare it; Forward+ point/spot lights disappearing near screen edges fixed; Render Graph native pass closing after 8 raster passes fixed; Shader Graph "Back To Front/Front To Back" render face removed; dynamic branch for URP keywords — [6000.7.0b7 release notes](https://unity.com/releases/editor/beta/6000.7.0b7)
- Graphics master recent commit "[Scripting] Fix SRP Core and VFX Graph warnings on .NET 10 and C# 14" (2026-11-18) — [Graphics repo commits](https://github.com/Unity-Technologies/Graphics/commits/master) (GitHub API)

### Inferences
- Since the project is already on 6000.6 with Render Graph (6.x default), the Render Graph risk is mostly about any remaining `Execute`-style passes; the 6.7 jump itself is minor-version within Unity 6 and URP 17.x (17.6 → 17.7), so the ScriptableRendererFeature API should be largely stable.
- Custom HLSL that includes URP ShaderLibrary files may be affected by the keyword → dynamic-branch change and the new graphics backend (UGK); retest stripping and variants.
- The "Scripting ... .NET 10 and C# 14" commit hints at a scripting-runtime change in the 7.0 line, which could matter for Netcode/Steamworks.NET — speculative.

### Gaps
- No sources found on Netcode for GameObjects 2.x or Steamworks.NET compatibility with 6000.7 / 7.0.
- No list of ScriptableRendererFeature API breaks for 6.7 found.

## 5. Can the newer TAA/STP/upscaler source be read now?

### Takeaway
Yes. `Unity-Technologies/Graphics` is public, not archived, last pushed 2026-11-25; `master` carries URP 17.7.0 (the 6000.7 line) including IUpscaler, DLSS/FSR2 IUpscalers, STP with reactive mask, and option editors for FSR3/FSR4/MetalFX. Also, the project's own 6000.6 package cache already contains the gated framework source.

### Cited Findings
- GitHub API: `archived: false`, `pushed_at: 2026-11-25T12:25:55Z`, default branch `master`; latest commits "Merge pull request #8323 from Unity-Technologies/internal/master", "Make scalingMode public" (2026-11-24) — [Unity-Technologies/Graphics](https://github.com/Unity-Technologies/Graphics)
- Development happens internally, the public repo is a mirror of the latest changes — [IMPORTANT: Upcoming changes to the Graphics repository](https://discussions.unity.com/t/important-upcoming-changes-to-the-graphics-repository/871814)
- Several commits touching "PlatformDependent"/"Platforms" folders have redacted messages (console/vendor code) — [Graphics repo Upscaling folder history](https://github.com/Unity-Technologies/Graphics/commits/master/Packages/com.unity.render-pipelines.core/Runtime/Upscaling) (GitHub API)

### Inferences
- The FSR3/FSR4/DLSS native implementations live in the closed built-in modules (`com.unity.modules.amd` / `com.unity.modules.nvidia`), so only the SRP-side glue (inputs, jitter, reactive mask, resolution) can be read; STP's full shader source is readable.

### Gaps
- Did not check whether a 6000.7-specific branch exists (branch listing showed only `master` and unrelated branches in the first 100).
