# Research papers on temporal AA, temporal reconstruction and detail-preserving AA (2016-2026), for a custom URP pass

Scope note: about 17 tool calls. Two primary PDFs (Yang et al. survey and the KIT minimal-CNN TAA paper) could NOT be opened: the survey's author-hosted PDF failed a TLS check, the EG diglib bitstream returned 403, and the KIT PDF downloaded as binary with no PDF text tool on this machine (no pypdf/fitz/poppler). Facts about those two come from their abstract pages and from search-result excerpts and are marked. Statements marked "(background, not re-verified)" are from prior knowledge, not opened sources this session. Treat them as leads to check.

## Q1. Yang, Liu & Salvi 2020 survey: taxonomy and recommendations

### Takeaway
The survey splits TAA into two parts, sample accumulation and history validation (rejection or rectification), and adds temporal upsampling as an extension of that framework. It names smoothed-out small or sharp features and the ghosting-versus-flicker trade-off as the main open problems. Its full recommendations section could not be opened this session.

### Cited Findings
- Bibliographic record: Computer Graphics Forum 39(2), 2020, pp. 607-621, DOI 10.1111/cgf.14018 (Eurographics STAR). The EG Digital Library lists it under CC BY 4.0, so it is open access. — [EG Digital Library](https://diglib.eg.org:443/handle/10.1111/cgf14018); [NVIDIA Research page](https://research.nvidia.com/labs/rtr/publication/yang2020survey)
- The survey defines TAA as temporally amortized supersampling and calls it the most widely used AA technique in real-time renderers and engines. — [NVIDIA Research page](https://research.nvidia.com/labs/rtr/publication/yang2020survey)
- Its taxonomy has two main components, (1) sample accumulation and (2) history validation, each with algorithmic and implementation choices. It extends the framework to temporal upsampling, analyses open problems, reviews existing improvements, and summarises related algorithms. — [NVIDIA Research page](https://research.nvidia.com/labs/rtr/publication/yang2020survey)
- Search-result excerpt of the survey text: "small, sharp features are smoothed out in the output in highly detailed scenes". Rejection and rectification can wrongly invalidate history because of jitter-induced colour changes. Avoiding ghosting and avoiding flicker are "often contradicting goals" in designing history rejection or rectification. — [survey PDF via diglib (excerpt only; full text returned 403)](https://diglib.eg.org/server/api/core/bitstreams/53732e70-b64d-46f4-bbae-865eb7673a35/content)
- The publication page lists no code. — [NVIDIA Research page](https://research.nvidia.com/labs/rtr/publication/yang2020survey)
- Alternative mirrors for the PDF: the author PDF at behindthepixels.io (TLS failure from this agent), [ResearchGate](https://www.researchgate.net/publication/342908936_A_Survey_of_Temporal_Antialiasing_Techniques), and [Semantic Scholar](https://www.semanticscholar.org/paper/A-Survey-of-Temporal-Antialiasing-Techniques-Yang-Liu/f7cd6cf1595c617fd171f909edcd8c0f377ba87e).
- A practical testbed that implements many TAA variants (depth culling, out-of-screen rejection and others) for comparing rejection parameters: TU Wien student report, 2023. — [Cech 2023, TU Wien](https://www.cg.tuwien.ac.at/research/publications/2023/cech-2023-taa/cech-2023-taa-Report.pdf)

### Inferences
- (Background, not re-verified) The survey's rectification section covers neighbourhood clamping (min/max AABB, Karis 2014), clipping toward the AABB centre, variance clipping (Salvi 2016, mean ± gamma·sigma in YCoCg), and history resampling with Catmull-Rom/bicubic filters to reduce blur. It also covers motion-vector dilation (closest depth in 3x3), luminance-weighted blending against flicker, and adaptive blend factors. For the user's renderer, these are the "classic TAA" baseline that the techniques below build on.
- MJP's 9-tap Catmull-Rom HLSL gist is directly reusable for sharper history sampling. — [MJP gist](https://gist.github.com/TheRealMJP/c83b8c0f46b63f3a88a5986f4fa982b1)

### Gaps
- The survey's exact recommendation list, per-technique ratings and figures were not read (PDF unreachable). The report writer should not quote specific survey recommendations beyond the abstract and excerpts above.

## Q2. Techniques aimed at thin features, sharpness and history handling

### Takeaway
Of the named techniques, the ones a small team can ship as screen-space passes on a forward renderer with depth and motion vectors are: CMAA2 (open code, about 0.2 ms), SMAA 1x/T2x and Filmic SMAA (open SMAA code; Filmic SMAA described in slides), and SRAA (a post-process over super-resolution depth and normals). DCAA and AGAA need raster-pipeline changes (coverage masks, aggregate G-buffers) and do not fit a single full-screen pass. No 2024-2026 paper turned up that is specifically about thin-feature history rejection.

### Cited Findings

**SMAA 1x / S2x / T2x / 4x (Jimenez et al., EG 2012)**
- Core idea: morphological edge AA with pattern detection, extended with spatial multisampling (S2x) and temporal supersampling (T2x = SMAA 1x plus temporal supersampling). — [SMAA paper, EG 2012](https://www.iryoku.com/smaa/downloads/SMAA-Enhanced-Subpixel-Morphological-Antialiasing.pdf); [SMAA project page](https://www.iryoku.com/smaa/)
- Fixes: jaggies on edges; T2x also adds temporal subpixel coverage. Inputs: colour (or luma/depth) for edges; T2x adds 2-sample jitter, the previous frame and velocity. — [SMAA paper](https://www.iryoku.com/smaa/downloads/SMAA-Enhanced-Subpixel-Morphological-Antialiasing.pdf)
- Reference code: public SMAA shader source linked from the project page. — [SMAA project page](https://www.iryoku.com/smaa/)
- A community port offers FXAA 3.11, CMAA2 and SMAA 1x/S2x/T2x/4x side by side in one renderer, a useful integration reference. — [MHGURecomp PR #103](https://github.com/morerokk/MHGURecomp/pull/103)

**Filmic SMAA (Jimenez, SIGGRAPH 2016 Advances course)**
- Presented in Advances in Real-Time Rendering 2016 as the morphological/temporal AA used in production in Activision games. Its stated principle is preserving image sharpness at all costs. — [Advances 2016](https://advances.realtimerendering.com/s2016/); [Activision Research page](https://research.activision.com/publications/archives/filmic-smaasharp-morphological-and-temporal-antialiasing)
- Filmic SMAA T2x ran on PS4 and Xbox One with a 0.75-1.05 ms performance target on PS4 at 1080p (search excerpt from the slides). — [Filmic SMAA slides (KlayGE mirror)](http://www.klayge.org/material/4_11/Filmic%20SMAA%20v7.pdf); [Jimenez publications](https://www.iryoku.com/publications/)
- A related later Activision deck, "Dynamic Temporal Antialiasing and Upsampling in Call of Duty", exists. The fetch failed with a connection reset, so its content was not read. — [Activision PDF](https://www.activision.com/cdn/research/Dynamic_Temporal_Antialiasing_and_Upsampling_in_Call_of_Duty_v4.pdf)
- Third-party commentary on the 2016 Activision talks. — [C0DE517E blog](http://c0de517e.blogspot.com/2016/08/activision-siggraph-2016.html)

**CMAA2 (Intel, 2018)**
- A post-process AA meant to smooth edges with minimal blur of the source image at low cost. It supports HDR buffers, can be combined with MSAA, and minimises bandwidth so it scales to high resolutions. — [CMAA2 GitHub](https://github.com/GameTechDev/CMAA2); [Intel CMAA2 paper, 2018](https://www.intel.com/content/dam/develop/external/us/en/documents/conservative-morphological-anti-aliasing-2-0-v2.pdf)
- Intel's paper reports CMAA2 scoring above SMAA and FXAA in its quality comparison (exact scores are in the PDF, not read here). — [Intel CMAA2 paper](https://www.intel.com/content/dam/develop/external/us/en/documents/conservative-morphological-anti-aliasing-2-0-v2.pdf)
- Code: MIT-style open repo (compute-shader HLSL), now archived and unmaintained by Intel. Ports exist: a UE4.27-5.6 plugin and a Godot proposal. — [CMAA2 GitHub](https://github.com/GameTechDev/CMAA2); [UE plugin](https://github.com/virus-on/CMAA2Plugin); [Godot discussion](https://github.com/godotengine/godot-proposals/discussions/14420)
- Cost: a community measurement puts it at about 0.17-0.18 ms; it smooths edges like SMAA 1x while keeping textures sharper (not an official benchmark). — [MHGURecomp PR #103](https://github.com/morerokk/MHGURecomp/pull/103)

**SRAA, Subpixel Reconstruction AA (Chajdas, McGuire, Luebke, I3D 2011; just before the date window)**
- Combines 1x shading with subpixel visibility. It runs as a post-process over the shaded image plus super-resolution depth and normal buffers, so shaders need no changes. It respects geometric edges better than MLAA and has a fixed cost independent of scene complexity. — [NVIDIA Research](https://research.nvidia.com/publication/2011-02_subpixel-reconstruction-antialiasing); [TUM page](https://cs.cit.tum.de/cg/research/publications/2011/subpixel-reconstruction-antialiasing)
- 1.8 ms at 1280x720 for quality comparable to 4-16x shading (2011 hardware). — [NVIDIA Research](https://research.nvidia.com/publication/2011-02_subpixel-reconstruction-antialiasing); [talk slides](https://research.nvidia.com/sites/default/files/pubs/2011-02_Subpixel-Reconstruction-Antialiasing/sraa-talk.pdf)

**DCAA, Decoupled Coverage AA (Wang, Wyman, He, Sen, HPG 2015)**
- Extends MSAA by decoupling coverage from visibility: each merged surface stores a 64-bit coverage mask and one depth, using less memory than 8x MSAA. It runs in real time and significantly reduces geometric aliasing in complex scenes. — [NVIDIA Research](https://research.nvidia.com/publication/2015-08_decoupled-coverage-anti-aliasing); [paper PDF](https://cwyman.org/papers/hpg15_dcaa.pdf); [slides](https://cwyman.appspot.com/supplement/dcaa/2015_8_7_hpg2015_slides.pdf)

**AGAA, Aggregate G-Buffer AA (Crassin, McGuire, Fatahalian, Lefohn, I3D 2015; UE4 talk 2016)**
- Uses rasterisation to build a compact pre-filtered per-pixel geometry representation (aggregates) and shades it at a fixed rate. Two aggregates per pixel come close to 8x MSAA with about 30% less memory. The 2016 SIGGRAPH talk implemented it in UE4, approximating deferred lighting from a 4x/8x super-sampled G-buffer with at most two lighting evaluations per pixel. — [NVIDIA Research (I3D 2015)](https://research.nvidia.com/labs/rtr/publication/crassin2015agaa); [AGAA in UE4](https://research.nvidia.com/publication/2016-07_Aggregate-G-Buffer-Anti-Aliasing)

**Temporally Reliable Motion Vectors (Zeng, Liu, Yang, Wang, Yan; EG 2021)**
- Targets cases where ordinary motion vectors fail (shadows, glossy reflections, disocclusion). It adds a stochastic glossy-reflection motion vector and a dual motion vector for occlusions, giving significantly better temporal results than prior work with negligible overhead. — [paper PDF (UCSB)](https://sites.cs.ucsb.edu/~lingqi/publications/paper_trmv.pdf); [EG DL](https://diglib.eg.org/handle/10.1111/cgf142616); [project page](https://zheng95z.github.io/publications/trmv21)
- Aimed at ray-traced denoising. The dual-MV-for-disocclusion idea can carry over to rasterised TAA history fetch (inference; see below).

**Edge TAA, ETAA (Xu, Luo et al., about 2023)**
- An improved TAA that uses time-iterative edge detection to find spatially and temporally aliased pixels, plus an approximate minimum filter to suppress flicker from high-energy noise. The authors claim a better flicker/ghosting/blur balance than standard TAA, with more detail kept under camera motion. — [Semantic Scholar](https://www.semanticscholar.org/paper/Edge-temporal-anti-aliasing-Xu-Luo/e22f93d36547c220ba4ac5f7e5cecdca41105bb6)

**Adaptive TAA with ray tracing (NVIDIA, Marrs et al., HPG 2018)**
- Runs TAA on most pixels and builds a segmentation mask of failure areas (blur, jaggies, flicker); those pixels are ray-traced for extra samples, approaching 8x SSAA quality within a game frame budget. — [HEXUS news](https://www.hexus.net/tech/news/graphics/120656-nvidia-adds-ray-tracing-tech-temporal-anti-aliasing-taa/) (secondary source)

**Volumetric TAA (2026 thesis, Gothenburg)**
- Variance clipping applied directly to froxel volumetric data, plus heuristic anti-flicker, greatly reduces ghosting with only slight added flicker. — [GUPEA thesis](https://gupea.ub.gu.se/items/e05613c2-e1d4-48b0-b41e-c32f4b0ecbae/full)

**Improved TAA sampling (Lund student thesis)**
- Covers jitter-pattern choices for TAA (not opened). — [LUP thesis](https://lup.lub.lu.se/student-papers/record/8971248/file/8971249.pdf)
- Spatiotemporal blue-noise masks (2021) describe history rejection as a soft restart that clamps history to a neighbourhood colour bound instead of discarding it. — [arXiv 2112.09629](https://arxiv.org/html/2112.09629v1.pdf)

### Inferences
- For a forward URP renderer with depth and motion vectors, cost and complexity rank roughly as follows. CMAA2 (single compute pass family, open code) is lowest, then SMAA 1x (3 passes plus lookup textures), then SMAA T2x / Filmic SMAA (needs jitter, velocity, history; about 1 ms on PS4-class hardware). SRAA needs extra super-resolution depth/normal buffers, i.e. a depth/normal prepass at 4x, which is moderate. DCAA and AGAA need custom rasterisation and coverage storage, which is high and not a post-pass.
- Filmic SMAA's combination, morphological AA on the current frame before temporal blending with a sharp (bicubic) history fetch, directly addresses the blur complaint about classic TAA. A morphological pass (SMAA/CMAA2) feeding a TAA resolve is a plausible pattern for this project.
- No 2024-2026 paper was found that targets thin features under history rejection specifically. The named items "frequency-decomposed TAA", "TAA with sample masks" and "confidence-weighted rectification" could not be confirmed as named papers this session.

### Gaps
- Not found or not verified: any paper literally titled "frequency-aware/frequency-decomposed TAA", "TAA with sample masks", or "sub-pixel geometry-aware reprojection". Salvi's 2016 GDC variance clipping talk and Karis's 2014 UE4 TAA talk were not opened (background knowledge only).
- Filmic SMAA slide internals (history filter, clamping variant, sharpening details) were not read: one fetch failed and the other came back only as a search excerpt.
- CMAA2 versus SMAA quality numbers are in Intel's PDF, which was not read.
- ETAA venue and year are not confirmed beyond the Semantic Scholar listing.

## Q3. Lightweight neural TAA/reconstruction small enough to run as a shader

### Takeaway
Two research lines fit: the KIT "Minimal CNNs for TAA" (HPG 2023), a tiny fully convolutional kernel-prediction network that keeps thin features where variance-clipping TAA blows them up, and the 2026 "Real-Time Neural Hair G-Buffer AA", about 1 ms at 1080p with code linked. Neither was confirmed to ship open weights. Both need a trained network run in a compute shader, which is far more work than a classic resolve.

### Cited Findings
- **Minimal Convolutional Neural Networks for Temporal Anti Aliasing**, Herveau, Piochowiak, Dachsbacher, HPG 2023, DOI 10.2312/hpg.20231134. A minimal fully convolutional network with kernel prediction for AA. Per a search excerpt of the PDF, variance-clipping TAA tends to blow up thin features under fast motion, while their method keeps edges intact. — [KIT project page](https://cg.ivd.kit.edu/english/neuraltaa.php); [PDF](https://cg.ivd.kit.edu/publications/2023/neuraltaa/2023_neuraltaa.pdf); [HPG 2023 paper list](https://www.realtimerendering.com/kesen/hpg2023Papers.htm)
  - Architecture size, timings, PSNR/SSIM and code release: NOT obtained. The PDF downloaded but could not be text-extracted, and the project page rendered empty to the fetcher.
- **Real-Time Neural Hair G-Buffer Anti-Aliasing** (arXiv 2605.17557 v3, 2026), from the arXiv HTML:
  - Inputs: a spatial module (coverage plus 3-channel tangent), then a temporal module with 14 channels (spatial output 5, reprojected history 5, motion vectors 2, motion-vector difference 2), then analytic tangent-guided filtering using position/depth and the view-projection matrix. — [arXiv HTML](https://arxiv.org/html/2605.17557)
  - Network: a dual-branch U-Net (base width 32, up to 256-channel bottleneck with shifted-window attention) and a temporal residual CNN (32 channels, 4 residual blocks). — [arXiv HTML](https://arxiv.org/html/2605.17557)
  - Timing at 1920x1080: 1.0 ms total (spatial 0.6, temporal 0.3, filter 0.1) on an unnamed GPU with 14,592 cores and 96 GB. Table 1 says 0.8 ms, an internal inconsistency. Baselines: TAA 0.1 ms, FSR 0.5, DLSS 0.5, MSAA 2.0, SSAA 3.1. — [arXiv HTML](https://arxiv.org/html/2605.17557)
  - Quality, static hair (PSNR/SSIM/FLIP): input 14.97/0.8845/0.0338, TAA 19.92/0.9347/0.0283, FSR 19.07/0.9218/0.0289, DLSS-DLAA 20.08/0.9338/0.0289, ours 27.43/0.9659/0.0073. Dynamic: ours 28.57/0.9756/0.0075 versus TAA 21.83/0.9706/0.0181 and DLSS 22.37/0.9680/0.0175. — [arXiv HTML](https://arxiv.org/html/2605.17557)
  - Code and data linked at theo-wu.github.io/NeuralHairGAA; weights are not explicitly mentioned. Trained on 1,000 samples of four hairstyles from Unreal. — [arXiv HTML](https://arxiv.org/html/2605.17557)
  - Hair-specific (it needs a tangent G-buffer), so it is not a general scene TAA.
- The survey's NVIDIA page links the recurrent denoising autoencoder (Chaitanya et al. 2017) as related temporal reconstruction work. — [NVIDIA Research page](https://research.nvidia.com/labs/rtr/publication/yang2020survey)
- A 2023 arXiv paper on low-latency space-time supersampling for real-time rendering exists (not opened). — [arXiv 2312.10890](https://arxiv.org/pdf/2312.10890)
- An HPG/arXiv 2025 paper, "ReFrame: layer caching for accelerated inference in real-time rendering", targets cheaper neural rendering inference (not opened). — [arXiv 2506.13814](https://arxiv.org/pdf/2506.13814)

### Inferences
- For a small team, a minimal CNN in the KIT style is the most plausible neural option. It still needs a training pipeline (supersampled ground truth from the game itself), weight export, and a hand-written compute-shader inference path, or Unity Sentis. That is a large step up in complexity from a heuristic TAA resolve.
- The hair paper's metrics show a learned method beating TAA and DLAA by about 7 dB PSNR on very thin geometry. That indicates the size of the thin-feature headroom, but it is a hair-specific number.

### Gaps
- KIT minimal-CNN numbers (parameters, ms, PSNR/FLIP) and code availability are unknown. The next step is to read the PDF with a PDF text tool or the EG DL page for DOI 10.2312/hpg.20231134.
- Not checked: Intel's neural TAA/XeSS-related research, AMD FSR 4 research papers, Xiao et al. 2020 "Neural Supersampling" (code availability), and 2024-2026 I3D/HPG small-network AA papers.

## Q4. Reported quality metrics and timings (summary)

### Takeaway
Timings found this session: CMAA2 about 0.17-0.18 ms (community), Filmic SMAA T2x 0.75-1.05 ms on PS4 at 1080p, SRAA 1.8 ms at 720p (2011 GPUs), TAA 0.1 ms versus neural hair AA 1.0 ms at 1080p (modern GPU). Full PSNR/SSIM/FLIP tables were found only for the neural hair paper.

### Cited Findings
- CMAA2 0.17-0.18 ms (community measurement). — [MHGURecomp PR #103](https://github.com/morerokk/MHGURecomp/pull/103)
- Filmic SMAA T2x 0.75-1.05 ms on PS4 at 1080p. — [Filmic SMAA slides](http://www.klayge.org/material/4_11/Filmic%20SMAA%20v7.pdf)
- SRAA 1.8 ms at 1280x720, quality comparable to 4-16x shading. — [NVIDIA Research](https://research.nvidia.com/publication/2011-02_subpixel-reconstruction-antialiasing)
- AGAA at 2 aggregates is close to 8x MSAA with about 30% less memory. — [NVIDIA Research](https://research.nvidia.com/labs/rtr/publication/crassin2015agaa)
- DCAA uses less memory than 8x MSAA. — [NVIDIA Research](https://research.nvidia.com/publication/2015-08_decoupled-coverage-anti-aliasing)
- TRMV has negligible overhead. — [EG DL](https://diglib.eg.org/handle/10.1111/cgf142616)
- Neural hair GAA PSNR/SSIM/FLIP and timing tables are under Q3. — [arXiv HTML](https://arxiv.org/html/2605.17557)

### Inferences
- These timings come from very different hardware generations and are not directly comparable. The user's own GPU profile of each pass is the only reliable number.

### Gaps
- No PSNR/FLIP numbers were obtained for CMAA2, SMAA, Filmic SMAA, ETAA or the KIT CNN.
