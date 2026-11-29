# TAA / temporal reconstruction in other engines and SDKs: what can be ported to a Unity URP render feature

Research date: 2026-11-29. About 15 tool calls. Several primary sources (Epic's GitHub FAQ page, Bevy's GitHub source, the SIGGRAPH slide decks) returned 403/503/404 or were too large to read. Claims marked **[unverified]** come from background knowledge and were not confirmed in this session.

## Unreal Engine 5 TSR: passes, key ideas, cost, licence constraints

### Takeaway
TSR keeps its history at display resolution, or at 2x display resolution on Epic and Cinematic scalability. Its main parts are parallax disocclusion, shading rejection, flickering (luma oscillation) analysis, history resurrection from older frames kept in a texture array, an FXAA-style spatial anti-aliaser for rejected or under-converged pixels, and a per-pixel Jacobian reprojection field. Epic says you may study the code and reimplement the ideas but may not copy it. Ported code would bring the product under the UE EULA.

### Cited Findings
- TSR is built from these stages: History (accumulates detail at display resolution; History Update is the most expensive pass, quality set by `r.TSR.UpdateHistory` 0–3), Parallax Disocclusion (uses only current-frame depth and velocity), Shading Rejection (compares scene colour, after-DOF translucency and "Color A"), Flickering Temporal Analysis, History Resurrection, Spatial Anti-Aliaser (FXAA-style, hides under-converged areas such as camera cuts), and Reprojection Field (per-pixel Jacobian matrices for sharper reprojection of edges) — [Epic TSR docs](https://dev.epicgames.com/documentation/en-us/unreal-engine/temporal-super-resolution-in-unreal-engine)
- TSR runs after depth of field. Motion blur and tonemapping then run at display resolution — [Epic TSR docs](https://dev.epicgames.com/documentation/en-us/unreal-engine/temporal-super-resolution-in-unreal-engine)
- The "Nyquist-Shannon" history is stored at 200% of display resolution (`r.TSR.History.ScreenPercentage` = 200 on Epic and Cinematic, 100 otherwise). Epic says this makes the history update "4x more expensive." Its purpose is to reduce reprojection blur, which is how TSR stays sharp at native resolution — [Epic TSR docs](https://dev.epicgames.com/documentation/en-us/unreal-engine/temporal-super-resolution-in-unreal-engine)
- History resurrection (Medium and above) keeps older persistent frames in a Texture2DArray, so the fetch count stays the same. It chooses between the previous frame and an older "resurrected" frame, whichever matches better. Defaults: `PersistentFrameCount` = 2, `PersistentFrameInterval` = 31 — [Epic TSR docs](https://dev.epicgames.com/documentation/en-us/unreal-engine/temporal-super-resolution-in-unreal-engine)
- Flickering analysis (High and above) takes a luminance snapshot after opaque lighting. Pixels whose luminance oscillates with a period at or above `r.TSR.ShadingRejection.Flickering.Period` (default 3) are treated as flickering, and rejection is relaxed for them to stabilise moiré. Materials with pixel animation should set "Has Pixel Animation" so they are not stabilised into ghosts — [Epic TSR docs](https://dev.epicgames.com/documentation/en-us/unreal-engine/temporal-super-resolution-in-unreal-engine)
- Thin features: TSR "can't solve the problem of transforming details that are 1 pixel thick that move only half a pixel." Convergence is `TSR1spp = 1000 / (ScreenPercentage^2 * FrameRate)` ms — [Epic TSR docs](https://dev.epicgames.com/documentation/en-us/unreal-engine/temporal-super-resolution-in-unreal-engine)
- Translucency (in place of a reactive mask): translucent materials draw no velocity by default. "Output Depth and Velocity" on a material improves its edges — [Epic TSR docs](https://dev.epicgames.com/documentation/en-us/unreal-engine/temporal-super-resolution-in-unreal-engine)
- Cost: about 0.79 ms at 100% and 0.43 ms at 50% screen percentage (Valley of the Ancient). Fortnite on PS5/XSX costs about 1.5 ms, with about 0.5 ms hidden by async compute. History sample count defaults to 16 (8–32). `r.TSR.Velocity.WeightClampingSampleCount` defaults to 4, and 2 is suggested for more sharpness. `r.TSR.History.R11G11B10` lowers history bandwidth — [Epic TSR docs](https://dev.epicgames.com/documentation/en-us/unreal-engine/temporal-super-resolution-in-unreal-engine)
- Licence: Epic's GitHub FAQ, as quoted in search snippets, says you may study the code and use what you learn to write your own game or a competing engine "as long as you don't copy any of the code" ("Code is copyrighted, but knowledge is free"). The EULA's "Engine Code" covers source and object code. Licensees may post snippets of up to 30 lines only to discuss them — [UE on GitHub FAQ](https://www.unrealengine.com/en-US/ue-on-github) (page returned 403; text taken from search snippets); [UE EULA](https://www.unrealengine.com/en-US/eula)
- Using engine code in a product can bring the product under the EULA, with a 5% royalty above $1M lifetime gross — [UE EULA](https://www.unrealengine.com/en-US/eula); [forum: legal aspects of modified UE algorithms](https://forums.unrealengine.com/t/legal-aspects-of-modified-ue-algorithms/1521532)

### Inferences
- The brief's assumption ("ideas yes, code no") holds. Reimplement from Epic's docs and talks without translating TSR's `.usf` shaders line by line. Close translation is a legal risk.
- For a native-resolution game in URP, these TSR ideas are cheap and portable: (a) a supersampled history (even 1.5x) to fight reprojection blur, (b) spatial AA (FXAA-like) applied only where history was rejected, (c) flicker detection that relaxes clamping on oscillating pixels, which helps thin geometry and moiré. History resurrection and the Jacobian reprojection field cost more to implement.
- A 200% history costs 4x the history update. For a stealth game at native resolution, a history at 100% with a good resampling filter is the more realistic start.

### Gaps
- Epic's TSR talk (Guillaume Abadie, SIGGRAPH Advances 2022 or similar) and its "thin geometry detection" pass were not confirmed. The Advances 2022 page snippets did not name the talk ([advances.realtimerendering.com/s2022](https://advances.realtimerendering.com/s2022/)). "Thin geometry detection" as a named pass is **[unverified]**, though the docs cover the flicker and thin-feature behaviour.
- The last ~6k characters of the TSR doc page (end of the cvar list) were not read.

## AMD FidelityFX FSR 2/3/3.1 (MIT): pass structure, locks, Unity ports, native AA

### Takeaway
FSR2 is the most readable fully documented reconstruction pipeline. Its passes are luminance pyramid, reconstruct & dilate, depth clip, create locks, reproject & accumulate (Lanczos-2 with a YCoCg box), then RCAS. "Locks" protect thin features. It is MIT licensed, and ndepoel's C#/HLSL port (now FSR3Unity, FSR 3.1) is pipeline-agnostic but ships no URP integration. It is the best candidate to port into a URP render feature.

### Cited Findings
- Pass order and resources (FSR2 manual):
  1. Compute luminance pyramid. Outputs 1x1 R32F exposure and 50%-resolution R16F luminance.
  2. Reconstruct & dilate (render resolution). Takes nearest depth in 3x3. Outputs estimated previous depth, dilated depth, dilated motion vectors (R16G16F) and lock input luma.
  3. Depth clip. Outputs colour in YCoCg with a disocclusion mask in alpha (RGBA16F) and a dilated reactive mask (RG8).
  4. Create locks. Outputs a new lock mask (R8).
  5. Reproject & accumulate (presentation resolution). Outputs the upscaled buffer, reprojected locks and luma history.
  6. RCAS.

  — [GPUOpen FSR2 manual](https://gpuopen.com/manuals/fidelityfx_sdk/techniques/super-resolution-temporal/)
- Locks: a lock is created when the 3x3 luma neighbourhood passes a threshold, which keeps "thin features such as wires or chain-link fences." The R channel holds remaining lifetime, which drops each frame by initial length / jitter sequence length. The G channel holds luma at creation. A lock is removed when shading changes or when luma separation in its neighbourhood is large — [GPUOpen FSR2 manual](https://gpuopen.com/manuals/fidelityfx_sdk/techniques/super-resolution-temporal/)
- Depth clip: reprojects depth from the previous camera and compares it against the Akeley separation value `kSep` to build a [0..1] disocclusion mask. This replaces pure colour clamping for disocclusion — [GPUOpen FSR2 manual](https://gpuopen.com/manuals/fidelityfx_sdk/techniques/super-resolution-temporal/)
- Reactive mask (R8, render resolution): marks particles and alpha-blended objects with no depth or MV footprint. 0 means normal and 1 means fully reactive (trust the current frame). The recommended maximum is about 0.9. The transparency & composition mask affects only history protection: 1 removes the lock and the luma-instability effect — [GPUOpen FSR2 manual](https://gpuopen.com/manuals/fidelityfx_sdk/techniques/super-resolution-temporal/)
- Accumulate resampling uses a Lanczos(x,2) 5x5 kernel centred on the display sample, but only 4x4 is sampled. The YCoCg bounding box for rectification is built at the same time. RCAS is a 5-tap cross sharpener that solves for maximum sharpness before clipping and limits noise — [GPUOpen FSR2 manual](https://gpuopen.com/manuals/fidelityfx_sdk/techniques/super-resolution-temporal/)
- History formats: upscaled colour RGBA16F (ping-pong), lock status RG16F, new lock mask R8, luma history RGBA8 (three frames, stability in alpha), previous depth R32 — [GPUOpen FSR2 manual](https://gpuopen.com/manuals/fidelityfx_sdk/techniques/super-resolution-temporal/)
- Inputs: jittered colour (HDR flag), depth (inverted and infinite recommended), MVs in pixel space with `motionVectorScale` (stored internally at 16 bit), optional exposure. Scale modes: Quality 1.5x, Balanced 1.7x, Performance 2.0x, Ultra Performance 3.0x. The shader model is SM6.2 compute — [GPUOpen FSR2 manual](https://gpuopen.com/manuals/fidelityfx_sdk/techniques/super-resolution-temporal/)
- Unity ports: `github.com/ndepoel/FSR2Unity` now resolves to **ndepoel/FSR3Unity** (MIT). It reimplements the FSR 3.1 upscaler backend in C# with HLSL adapted for Unity, not a native-DLL wrapper, and needs Unity 2020.1+ for compute `multi_compile`. It targets BIRP and PPv2. Its README says "core classes and shaders are pipeline-agnostic", so URP and HDRP are possible but not provided. It runs on DX11/12, Vulkan, Metal, consoles and mobile. Known issues: mip bias on Metal, FP16 jitter on Xbox GDK, FP16 crashes on old D3D11 drivers — [ndepoel/FSR3Unity](https://github.com/ndepoel/FSR3Unity)
- AMD's own FSR 1.0 URP sample exists (GPUOpen-Effects/FidelityFX-FSR-Unity-URP, MIT). A paid "FSR 3 – Upscaling for Unity" Asset Store package ($29.99, tested on Unity 6) uses FSR3 code under MIT. No confirmed open-source FSR3 URP renderer feature was found — [search summary incl. Asset Store](https://assetstore.unity.com/packages/tools/utilities/fsr-3-upscaling-for-unity-252172); [awesome.ecosyste.ms entry](https://awesome.ecosyste.ms/projects/github.com%2Fgpuopen-effects%2Ffidelityfx-fsr-unity-urp)
- Native-AA quality, from Godot's docs: FSR2 at 1.0 scale gives "better antialiasing coverage than TAA with less blur, especially in motion," at "High" cost compared with TAA's "Medium" — [Godot 4.5 3D antialiasing](https://docs.godotengine.org/en/4.5/tutorials/3d/3d_antialiasing.html)

### Inferences
- Porting effort into URP is moderate. Take FSR3Unity's pipeline-agnostic core plus its HLSL, and write a `ScriptableRendererFeature` with a RenderGraph pass that feeds `_CameraDepthTexture`, URP motion vectors (convert NDC to pixel scale with `motionVectorScale`) and the jittered camera colour. The pass also has to apply its own jitter and mip bias and run before URP's post stack, or replace URP TAA. URP's own TAA must be off.
- FSR at 1.0x is the closest open-source equivalent of DLAA and TSR-at-native. Locks plus depth-clip disocclusion solve the thin-feature and ghosting problems that plain clamp-TAA (URP's) handles poorly.
- The FSR 3.1 native-AA mode is the same upscaler at a 1.0 ratio. A separate algorithm was not confirmed.

### Gaps
- The FSR licence text was not read in this session. MIT is stated by the FSR3Unity repo and the Asset Store listing. AMD's SDK is MIT by background knowledge **[unverified here]**.
- No details were found on FSR 3.1/4 changes to locks (FSR 3.1 reportedly removed lock textures in favour of other heuristics **[unverified]**), and FSR 4 is ML-based and RDNA4-only **[unverified]**.

## Intel XeSS and NVIDIA DLSS/DLAA via Streamline: self-integration in Unity URP

### Takeaway
Both are possible through Unity's native rendering plugin interface on DX12 (Windows only). Intel publishes an official open-source Unity plugin (HDRP-oriented, Unity 6). For DLSS there are community native plugins for URP, plus paid assets. Streamline in Unity is reported to conflict with engine internals. Both are closed-binary ML upscalers with their own licences, so they cannot be "ported", only integrated.

### Cited Findings
- Intel's official GameTechDev/XeSSUnityPlugin ships a C# package (`com.intel.xess`) and native plugin source usable "directly in Unity6". The reference integration is HDRP. For URP "you will need to provide motion vector data", and the plugin is DX12 only — [GameTechDev/XeSSUnityPlugin](https://github.com/GameTechDev/XeSSUnityPlugin); [Asset Store XeSS plugin](https://assetstore.unity.com/packages/tools/utilities/intel-xess-plugin-for-unity-engine-311773)
- Kuan-Mi/UnityDLSSNR is a community project: a native UnityRHI DX12 plugin that adds DLSS as a URP post-processing effect for Unity 6.3. It is prebuilt for Windows x64, and the NVIDIA-signed DLSS DLL is not included — [Kuan-Mi/UnityDLSSNR releases](https://github.com/Kuan-Mi/UnityDLSSNR/releases); [Unity forum thread](https://discussions.unity.com/t/open-source-dlss-5-neural-rendering-integration-for-unity-6-3-urp/1735124)
- Streamline is NVIDIA's open-source cross-IHV integration layer (DX11/DX12). A Unity forum developer reported Streamline conflicting with Unity internals — [NVIDIA Streamline](https://developer.nvidia.com/rtx/streamline); [NVIDIA dev forum: DLSS Unity integration](https://forums.developer.nvidia.com/t/dlss-unity-integration/360467)
- A paid "NVIDIA DLSS – Upscaling for Unity [Built-in and URP]" asset exists — [Unity forum](https://discussions.unity.com/t/released-nvidia-dlss-upscaling-for-unity-built-in-and-urp/925736)

### Inferences
- These are vendor- and API-locked (DLSS needs RTX, and the plugins here are DX12 only). They would be optional quality modes alongside a portable shader TAA, never the only AA. Note that the network multiplayer co-op game ships the same build to all peers, which is fine because AA is local.
- HDRP has built-in DLSS. URP does not, as far as I know **[unverified for Unity 6.x]**.

### Gaps
- DLSS SDK licence terms (redistribution of `nvngx_dlss.dll`, attribution) and the XeSS licence (Intel Simplified Software License for binaries, MIT for samples) were not read **[unverified]**.
- Whether Unity 6.x URP now ships first-party DLSS or STP alternatives (Unity's own STP upscaler) belongs to an adjacent researcher's scope.

## Open-source engines (Godot, Bevy, O3DE, Filament, Wicked, The Forge, INSIDE, Keijiro)

### Takeaway
Most open TAAs are variations of the same recipe: Halton jitter, reprojection with MV dilation, YCoCg neighbourhood clamp/clip, and a Catmull-Rom history fetch. Godot additionally exposes FSR2 at native scale as a higher-quality AA. Playdead's INSIDE TAA is MIT, written for Unity and easy to read, but dated.

### Cited Findings
- Godot 4: TAA works only in Forward+. It is softer than no AA, especially in motion, and can ghost. It is best for specular and shader aliasing and supports transparency. Since 4.2, FSR 2.2 is built in and can run at 1.0 scale as AA (default sharpness 0.2, where higher values sharpen less) — [Godot 4.5 3D antialiasing](https://docs.godotengine.org/en/4.5/tutorials/3d/3d_antialiasing.html)
- Godot's TAA reportedly came from Spartan Engine's TAA (PR godotengine/godot#61319). Spartan later replaced its own TAA with FSR2. This is secondhand — [bevy issue #3663 comment](https://github.com/bevyengine/bevy/issues/3663)
- Bevy TAA uses an 8-entry Halton(2,3) jitter, ping-pong history textures in the view target format at physical target size, and blends in tonemapped space when HDR. It requires MSAA off and correct motion vectors for everything on screen. Its documented downsides are ghosting and "thin geometry may flicker or disappear". A `reset` flag clears history — [bevy taa/mod.rs](https://raw.githubusercontent.com/bevyengine/bevy/main/crates/bevy_anti_alias/src/taa/mod.rs)
- Playdead INSIDE TAA (`playdeadgames/temporal`, MIT, Unity 5.0+): neighbourhood clamping (credited to Sousa's SMAA 1tx), YCoCg clipping and neighbourhood rounding (Karis), unbiased-luminance-difference weighting (Lottes), and a motion-blur reconstruction filter (McGuire). The repo includes the GDC 2016 slides — [playdeadgames/temporal](https://github.com/playdeadgames/temporal)
- **[unverified]** Background knowledge, not checked this session:
  - Bevy's shader cites Karis 2014 (UE4 "High Quality Temporal Supersampling") and uses Catmull-Rom history sampling with variance-style clipping.
  - O3DE has a TAA pass (Apache-2.0/MIT) with a contrast-adaptive sharpening pass.
  - Filament (Apache-2.0) has TAA with options for history reprojection filters (Catmull-Rom / Blackman-Harris "lanczos-like") and variance clipping.
  - Wicked Engine (MIT) has TAA and FSR2 integration.
  - The Forge (Apache-2.0) has TAA samples.
  - Keijiro has Unity TAA experiments.

### Inferences
- For readable, licence-clean reference code: Playdead (MIT, Unity HLSL) is the simplest. Filament and Bevy (Apache/MIT) are modern clamp-TAA designs. FSR2/3 (MIT) is the full reconstruction design. None of these licences prevents copying into a commercial Unity game, as long as notices are kept.
- None of the simple open TAAs has an answer for thin features beyond clamping. FSR's locks and TSR's flicker analysis are the two documented approaches.

### Gaps
- Bevy's WGSL shader path 404'd (the file has been renamed, probably `.wesl`), so its exact filters were not read.
- O3DE, Filament, Wicked and The Forge were not fetched.

## Shipped proprietary engines with published talks (Activision, Decima, others)

### Takeaway
Activision's Filmic SMAA combines morphological AA with temporal supersampling and filtering, and that is how CoD keeps sharpness: a spatial edge AA does most of the edge work, so the temporal part can be weaker. CoD's later upsampler (TU2x) builds on it. Decima (Horizon Zero Dawn) shipped an FXAA+TAA hybrid at 0.86 ms rather than SMAA. The same pattern, a cheap spatial AA plus temporal, matches TSR's spatial anti-aliaser.

### Cited Findings
- "Filmic SMAA: Sharp Morphological and Temporal Antialiasing" (Jimenez, SIGGRAPH 2016) is Activision's in-game technique, with slides downloadable from Activision Research — [Activision Research](https://research.activision.com/publications/archives/filmic-smaasharp-morphological-and-temporal-antialiasing)
- Filmic SMAA has a morphological component, a temporal supersampling component and a temporal filtering component. The CoD SIGGRAPH 2017 upsampler is "built on Filmic SMAA" as an orthogonal extension ("Filmic SMAA TU2x", dynamic resolution plus temporal upsampling) — [Dynamic Temporal AA and Upsampling in CoD (PDF)](https://www.activision.com/cdn/research/Dynamic_Temporal_Antialiasing_and_Upsampling_in_Call_of_Duty_v4.pdf)
- SMAA T2x (2011) combines morphological AA with temporal reprojection for subpixel features. It cost 1.3 ms at 1080p on a GTX 470 — [SMAA paper](https://www.iryoku.com/smaa/downloads/SMAA-Enhanced-Subpixel-Morphological-Antialiasing.pdf); [iryoku.com/smaa](https://iryoku.com/smaa/)
- Decima, from "Advances in Lighting and AA" (de Carpentier & Ishiyama, SIGGRAPH 2017): the AA comparison listed no AA 0.31 ms, FXAA 0.55 ms, FXAA+TAA 0.86 ms, and SMAA ~1.26 ms (the source wrote "с", likely a typo for ms). The shipped approach was FXAA+TAA, not SMAA+TAA as the brief assumed. The talk also covered a <2 ms 2160p checkerboard "tangram" resolve on PS4 Pro — [Decima Siggraph 2017 slides](https://www.advances.realtimerendering.com/s2017/DecimaSiggraph2017.pdf); [Guerrilla article](https://guerrilla-games.com/read/decima-engine-advances-in-lighting-and-aa); [DualShockers report](https://www.dualshockers.com/guerrilla-lighting-tech-horizon-zero-dawn-2160-checkerboard/)
- NVIDIA's Adaptive Temporal AA (Marrs, Sathe et al. 2018) is a related academic design. It falls back to ray-traced supersampling on rejected pixels — [ATAA preprint](https://research.nvidia.com/sites/default/files/pubs/2018-08_Adaptive-Temporal-Antialiasing/adaptive-temporal-antialiasing-preprint.pdf)

### Inferences
- The recurring way shipped engines keep native sharpness is to let a spatial/morphological AA (SMAA, FXAA) resolve geometric edges, keep the temporal blend conservative, and use a sharp history filter (Catmull-Rom/Lanczos) plus light sharpening (CAS/RCAS). For URP, that means SMAA (URP already has it) or FXAA in front of, or merged with, a custom TAA. This is cheap and portable.

### Gaps
- id Tech 7 (Doom Eternal TAA plus sharpening), Frostbite, Ubisoft Anvil/Snowdrop (temporal upscaling/checkerboarding talks) and Remedy Northlight (Control: TAA and DLSS) were not researched in this session for lack of tool budget. All of them are **[unverified]**.
- The Decima slide internals (how FXAA and TAA are combined, the history filter) were not read. The 2017 PDF is the primary source to read next.
