// The lit pass of Stealth/Surface: URP's lighting of a surface with wear worked into it.
#ifndef STEALTH_SURFACE_FORWARD_INCLUDED
#define STEALTH_SURFACE_FORWARD_INCLUDED

#include "SurfaceInput.hlsl"
#include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareNormalsTexture.hlsl"
#include "SurfaceLighting.hlsl"
#include "Haunted.hlsl"
#include "RoomGI.hlsl"

// How much of an outer edge a pixel is (0 a face or a hollow .. 1 a right angle): the normals and places a few millimetres
// to either side, from the normals the ambient occlusion has drawn already — nothing is baked, any shape will do, whether
// whether its bevels are smooth, faceted or missing. Fades out before the edge is as thin as a pixel. A thin rod is not all
// edge: round, it bends twice as much over twice the distance, an edge no more than it did (a stand's tubes, chair legs and
// handles were worn in blotches all over).
half Bend(float2 uv, float2 d, float3 positionWS, float limit)
{
    float2 ua = uv + d, ub = uv - d;
    float3 pa = ComputeWorldSpacePosition(ua, SampleSceneDepth(ua), UNITY_MATRIX_I_VP);
    float3 pb = ComputeWorldSpacePosition(ub, SampleSceneDepth(ub), UNITY_MATRIX_I_VP);
    float3 ab = pa - pb;
    half onModel = step(length(pa - positionWS), limit) * step(length(pb - positionWS), limit);   // not over the model's outline
    return dot(SampleSceneNormals(ua) - SampleSceneNormals(ub), ab / max(length(ab), 1e-5)) * onModel;
}

half OuterEdge(float2 uv, float3 positionWS)
{
    const float reach = 0.0055;
    float away = max(dot(positionWS - GetCameraPositionWS(), -UNITY_MATRIX_V[2].xyz), 0.05);
    float tall = reach * abs(UNITY_MATRIX_P._m11) / (2.0 * away);       // the reach, share of the picture's height
    float px = tall * _ScaledScreenParams.y;
    // Gone before the rubbed strip is a pixel wide (full from two pixels, none under 0.8: about 2 m and 5 m at 1080p). Drawn
    // at a pixel's width it was found in one frame and missed in the next as the view moved: edges of furniture across the
    // room sparkled.
    half fade = saturate((px - 0.8) / 1.2);
    if (fade <= 0.0) return 0.0;
    float2 o = max(px, 1.0) * (_ScaledScreenParams.zw - 1.0);
    half across = Bend(uv, float2(o.x, 0.0), positionWS, reach * 4.0), along = Bend(uv, float2(0.0, o.y), positionWS, reach * 4.0);
    half best = max(across, along);
    if (best <= 0.22) return 0.0;
    half wide = Bend(uv, across >= along ? float2(2.0 * o.x, 0.0) : float2(0.0, 2.0 * o.y), positionWS, reach * 8.0);
    half rod = wide > 0.0 ? smoothstep(1.2, 1.55, wide / best) : 0.45;
    return smoothstep(0.22, 0.75, best) * (1.0 - smoothstep(1.45, 1.6, best)) * (1.0 - rod) * fade;
}

// The lit pass's vertices and, with them, where the model's own baked maps lie: its second UV set and which slice of the
// shared arrays is its own — from the renderer (_ShapeSlice) or, in a mesh merged of many models, from each vertex.
struct SurfaceAttributes
{
    Attributes lit;
    float2 shapeId : TEXCOORD3;         // merged meshes: x slice + 1 (0 none), y ±2 (−2 where the part was mirrored)
};

struct SurfaceVaryings
{
    Varyings lit;
    float4 shape : TEXCOORD12;          // xy the second UV set, z the slice (−1 none), w the frame's sign
};

SurfaceVaryings SurfaceVertex(SurfaceAttributes input)
{
    SurfaceVaryings o;
    o.lit = LitPassVertex(input.lit);
    // Whose maps: a mesh merged of many models says so itself (_ShapeInVertices, set on the merged mesh's renderer) and
    // then each vertex names them; any other mesh has no such data — what is read from a stream a mesh does not have
    // is not zeros (parts of a model picked another model's maps and a mirrored frame) — and is told by its renderer.
    // Nothing names a slice by saying nothing: the number is the slice + 1, so a value that arrives as zero — a block
    // that did not reach the draw, a stream the mesh does not have — means no maps (as −1 it was the first model's:
    // drawers and stall doors, parts with a block of their own, wore the acoustic panel's relief in the build). And a
    // vertex names maps only with its sign of two: a stream of ones is not a name either.
    // The renderer's own number (ShapeMaps.Pack: slot + 1 in bits 0–15, the UV set in 16–17, merged in 18) where it has
    // one — not a property block, which took it out of the SRP Batcher; else the material's own values (tools).
    uint user = unity_RendererUserValue;
    bool fromRenderer = user != 0u;
    float shapeSlice = fromRenderer ? (float)(user & 0xFFFFu) : _ShapeSlice;
    float shapeUv = fromRenderer ? (float)((user >> 16) & 3u) : _ShapeUv;
    bool merged = fromRenderer ? ((user >> 18) & 1u) != 0u : _ShapeInVertices > 0.5;
    bool named = !merged || abs(abs(input.shapeId.y) - 2.0) < 0.25;
    float slice = (named ? (merged ? input.shapeId.x : shapeSlice) : 0.0) - 1.0;
    float mirrored = merged ? (input.shapeId.y < 0.0 ? -1.0 : 1.0) : unity_WorldTransformParams.w;
    // the piece's own shade (PieceHue: the fraction of the merged vertex's y), carried in w beside the sign: |w| = 2 + shade
    float hue = 0.0;
    if (merged)
    {
        float a = abs(input.shapeId.y), f = frac(a) * 5.0;
        hue = (f > 0.05 && f < 0.95) ? (f - 0.1) / 0.8 * 2.0 - 1.0 : 0.0;
    }
    // (the mesh's second UV set, or its third where the part came with a spare one: nothing here is lightmapped; a
    // merged mesh always carries them as its second)
    float2 own = !merged && shapeUv > 1.5 ? input.lit.dynamicLightmapUV : input.lit.staticLightmapUV;
    o.shape = float4(own, slice, mirrored * (2.0 + hue));
    return o;
}

void SurfaceFragment(
    SurfaceVaryings sv
    , out half4 outColor : SV_Target0
#ifdef _WRITE_RENDERING_LAYERS
    , out uint outRenderingLayers : SV_Target1
#endif
)
{
    Varyings input = sv.lit;
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

    // The model's own maps (nothing where it has none). Their normals are in the tangent space of the second UV set,
    // which no vertex carries: its frame is found from how the place and that UV change across the pixel — right
    // whatever was merged or turned on the way here.
    float2 uv1 = sv.shape.xy;
    float slice = floor(sv.shape.z + 0.5);
    half shapeOn = (slice >= 0.0 ? 1.0 : 0.0) * _ShapesBound * (1.0 - _ShapesOff);
    // (read only where the model has them: most of a room's surfaces have none. The mip bias by hand: the plain array read
    // has it, the one with gradients does not)
    float2 dux = ddx(uv1), duy = ddy(uv1);
    half4 shapeMask = half4(1.0, 1.0, 1.0, 128.0 / 255.0);
    half2 shapeXY = 0.0;
    UNITY_BRANCH
    if (shapeOn > 0.0)
    {
        shapeMask = SAMPLE_TEXTURE2D_ARRAY_GRAD(_ShapeMasks, sampler_ShapeMasks, uv1, max(slice, 0.0), dux * _GlobalMipBias.y, duy * _GlobalMipBias.y);
        shapeXY = SAMPLE_TEXTURE2D_ARRAY_GRAD(_ShapeNormals, sampler_ShapeNormals, uv1, max(slice, 0.0), dux * _GlobalMipBias.y, duy * _GlobalMipBias.y).rg * 2.0 - 1.0;
    }
    half3 shape = lerp(half3(1.0, 1.0, 1.0), shapeMask.rgb, shapeOn);
    // the model's own sheen pattern (Tools/Art/shape_story.py): above 0 handled and shinier, under it grimy and duller
    half shapeStory = (shapeMask.a - 128.0 / 255.0) * 2.0 * shapeOn;
    float3 faceN = normalize(input.normalWS);
    float3 dpx = ddx(input.positionWS), dpy = ddy(input.positionWS);
    float3 perpY = cross(dpy, faceN), perpX = cross(faceN, dpx);
    float3 shapeT = perpY * dux.x + perpX * duy.x, shapeB = perpY * dux.y + perpX * duy.y;
    float shapeScale = rsqrt(max(max(dot(shapeT, shapeT), dot(shapeB, shapeB)), 1e-20));
    // (the sign: our models are imported mirrored in X, their UVs are not, and the bake never flips an island — so the
    // frame found this way is the mirror of the one the map was baked in: without the minus every rib was a slot,
    // checked on a picture; an object mirrored once more by its scale turns it back)
    half3 shapeBend = -(shapeT * shapeXY.x + shapeB * shapeXY.y) * shapeScale * shapeOn * sign(sv.shape.w);

    half4 base = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
    half4 mask = SurfaceMaskMap(input.uv);
    half3 albedo = base.rgb * _BaseColor.rgb;
    half metal = max(mask.r, _Metallic);                                // (a material with the flat mask says it itself)
    half smooth = mask.a;
    half occlusion = LerpWhiteTo(mask.g, _OcclusionStrength) * shape.r;
    s_MicroAo = LerpWhiteTo(mask.g, _OcclusionStrength);              // (the texture's joints and pores alone: a shape's wide shade is no cone round the normal)

    // the wear, at its own scale: turned a little against the surface's tile, so the two never repeat together
    float2 metres = input.uv / max(abs(_BaseMap_ST.xy), 1e-4);
    // a room's finish (a kit material: _Finish 1): its UVs are in tiles of whatever size the room's look gives, and a
    // trim's are stretched along its run — so its wear is laid over the world, in the plane the face lies in: a smudge
    // is the same size in every room. And it is worn as much as the style says (_FinishWear: a drawn style keeps clean walls).
    float3 faceAbs = abs(cross(dpx, dpy));                              // (the triangle's own plane, not the smoothed normal: one choice for a whole face — no seam across a rounded one)
    // (a little in favour of the later plane: on a face at 45° the derivatives' noise would flip the choice from pixel to pixel)
    float2 inWorld = faceAbs.y > 1.03 * max(faceAbs.x, faceAbs.z) ? input.positionWS.xz : (faceAbs.x > 1.03 * faceAbs.z ? input.positionWS.zy : input.positionWS.xy);
    metres = lerp(metres, inWorld, _Finish);
    half wearK = lerp(1.0, _FinishWear, _Finish);
    float2 wuv = metres / max(_WearTile, 1e-3);
    half4 wear = SAMPLE_TEXTURE2D(_WearMap, sampler_WearMap, wuv);
    half4 wear2 = SAMPLE_TEXTURE2D(_WearMap, sampler_WearMap, float2(0.83 * wuv.x - 0.56 * wuv.y, 0.56 * wuv.x + 0.83 * wuv.y) * 0.41 + 0.37);
    float3 normalWS = normalize(input.normalWS);
    float over = frac(input.positionWS.y / max(_FloorHeight, 0.1) + 1e-3) * _FloorHeight;

    // what a hand's breadth and more is like: slow waves, dents, clouds in the colour and the sheen — it is there from across
    // the room, where the grain has melted away
    float2 ruv = metres / max(_ReliefTile, 1e-3);
    half4 relief = SAMPLE_TEXTURE2D(_ReliefMap, sampler_ReliefMap, ruv);
    half far = SAMPLE_TEXTURE2D(_ReliefMap, sampler_ReliefMap, float2(0.79 * ruv.x - 0.61 * ruv.y, 0.61 * ruv.x + 0.79 * ruv.y) * 0.31 + 0.11).b;
    half clouds = ((relief.b - 0.5) + 1.4 * (far - 0.5)) * 2.0 * _Clouds * wearK;
    albedo *= 1.0 + clouds;
    // (the gloss patterns laid from the shared wear and relief maps, the same on every material — off unless asked back:
    // the gloss is then what the surface's and the model's own textures give)
    half procSheen = _ShaderSheenOn;
    smooth *= 1.0 - 1.2 * clouds * procSheen;
    half2 waves = (relief.rg * 2.0 - 1.0) * 0.2 * _Relief * wearK;

    // a wall is marked where hands, chairs and feet reach
    half band = lerp(1.0, saturate(exp(-pow((over - 0.9) / 0.32, 2.0)) + exp(-pow(over / 0.24, 2.0))), _WallBand);

    // handling: greasy marks dull a shiny thing and shine a dull one
    half prints = SAMPLE_TEXTURE2D(_WearMap, sampler_WearMap, wuv * 2.9 + 0.19).r; // the size of fingers
    // the sheen alone, unevenly — the colour stays: a door wiped here and not there, a top polished where things slide,
    // at three sizes (a cloud across the room, a hand's wipe, a finger's) so that one piece is not one gloss; and duller
    // where the model's own parts shelter the surface from the cloth (its baked shadowing)
    // (centred on the wear map's means as they are read - sRGB, see AssetBuilder.Families: 0.25 and 0.34, its means as
    // drawn, made every surface duller on the whole. And most in the middle of the range: times the smoothness itself, a
    // chromed tube had a fifth of its area clipped to a perfect mirror.)
    half uneven = (relief.b - 0.5) * 2.9 + (wear.b - 0.095) * 4.0 + (prints - 0.133) * 3.0;
    smooth = saturate(smooth);
    // (s + 2k s(1 - s) stays within 0..1 only for |k| <= 0.5)
    half sheenK = clamp((uneven * 0.22 * procSheen + shapeStory * 0.5) * _SheenVary * wearK, -0.5, 0.5);
    smooth += sheenK * 2.0 * smooth * (1.0 - smooth);
    albedo *= 1.0 - 0.16 * saturate(-shapeStory) * _SheenVary * wearK;  // (grime is a little darker too)
    smooth *= 1.0 - 0.6 * (1.0 - shape.r) * _SheenVary * wearK;
    half smudge = saturate(prints * wear2.r * 1.7 + wear2.r * 0.35) * _Smudges * band * wearK;
    // (on a satin surface — most paint and plastic — a greasy print is the shinier spot: by the first rule alone it was
    // the same gloss as the surface, and nothing showed)
    half smudged = lerp(lerp(0.62, 0.46, smooth), lerp(0.72, 0.42, smoothstep(0.35, 0.75, smooth)), _SmudgeSheen);
    smooth = lerp(smooth, smudged, smudge * 0.75 * procSheen);
    albedo *= 1.0 - 0.07 * smudge;

    // hairlines: bright in the light, through to what is under the paint where they are deep
    half handled = smoothstep(0.3, 0.85, wear2.r * 1.1 + wear2.b * 0.5); // where hands and things get at it, not all over
    half scratch = saturate(wear.g * 1.3 + wear2.g * 0.7) * _Scratches * lerp(0.12, 1.0, handled) * band * wearK;
    smooth = lerp(smooth, smooth * 0.72, saturate(scratch * 1.3) * procSheen);
    albedo = lerp(albedo, lerp(albedo, _WearColor.rgb, 0.55), scratch);

    // edges rubbed through
    float2 screenUv = GetNormalizedScreenSpaceUV(input.positionCS);
    half edge = 0.0;
    #if defined(_SCREEN_SPACE_OCCLUSION)                                // (its normals are there only with it)
    if ((_EdgeWear > 0.0 || _EdgePolish > 0.0) && shapeOn < 0.5) edge = OuterEdge(screenUv, input.positionWS);
    #endif
    half modelEdge = saturate((1.0 - shape.g) * 1.7);                  // the model's own edges: the same from any distance
    edge = max(edge, modelEdge);
    half rub = saturate(wear2.b * 1.3 + wear.r * 0.6 + wear2.g * 0.5);
    half worn = edge * smoothstep(0.95 - _EdgeWear, 1.45 - 0.6 * _EdgeWear, 0.35 + rub) * wearK;
    // an edge that hands and things brush past, not yet through its paint: burnished — a dull surface shines along it, a
    // glossy one is scuffed duller
    // (without the shader's patterns only the model's baked edges are burnished, evenly: no edges found on the screen, no
    // rub from the shared wear map)
    half polished = lerp(modelEdge * 0.675, edge * (0.35 + 0.65 * rub), procSheen) * (1.0 - worn) * _EdgePolish * wearK;
    smooth = lerp(smooth, lerp(0.74, 0.5, smoothstep(0.5, 0.85, smooth)), polished);
    albedo = lerp(albedo, _WearColor.rgb, worn);
    metal = lerp(metal, _WearMetal, worn);
    smooth = lerp(smooth, _WearSmooth, worn);

    // dirt: stains, runs down the sides, what gathers in corners and near the floor
    half side = saturate(1.4 - 1.6 * abs(normalWS.y));
    // Stains are where something happened (a spill, a leak, a hand that keeps going there), not a film over all of it: the
    // stain map evenly everywhere read as a cheap grunge overlay (play of 2026-12-15). Kept in a few patches where the slow
    // clouds are darker: about a tenth of a kept thing, a fifth of a worked one, a third of one left for years; stronger there.
    half patchLo = 0.65 - 0.2 * _Stains;                               // (the band's middle at the share wanted: its start left a third less)
    half stainPatch = smoothstep(patchLo, patchLo + 0.1, 1.0 - far);
    half runPatch = smoothstep(patchLo - 0.08, patchLo + 0.12, 1.0 - far);
    half dirt = wear2.b * _Stains * 1.6 * stainPatch + (wear.a * 0.8 + wear2.a * 0.5) * side * _Streaks * 1.3 * runPatch;
    #if defined(_SCREEN_SPACE_OCCLUSION)
    // (the occlusion picture is at full strength now — it was at half — and three times wider: the same dirt for the
    // same corner, not twice as much of it)
    half corner = saturate(1.0 - SampleAmbientOcclusion(screenUv));
    dirt += corner * _Corners * (0.45 + 0.55 * rub);
    #endif
    dirt += (1.0 - shape.b) * _Corners * (0.5 + 0.5 * rub);            // the model's own cavities
    half low = saturate(1.0 - over / 0.28);
    dirt += low * low * _FloorDirt * (0.35 + 0.65 * saturate(wear.b + wear2.a + wear.r * 0.5));
    dirt = saturate(dirt) * (1.0 - 0.75 * worn) * wearK;
    albedo = lerp(albedo, albedo * _DirtColor.rgb, dirt);
    smooth *= 1.0 - 0.55 * dirt;
    metal *= 1.0 - 0.5 * dirt;
    // dust lies on what faces up, thicker where nothing wipes it (the model's cavities) and thinner where hands do: matt
    // and a little paler — a cabinet's top is not its front
    half up = saturate(normalWS.y);
    half dust = up * up * up * saturate(0.55 + 0.9 * (wear2.a - 0.2) + 0.6 * (1.0 - shape.b) - 0.5 * handled) * _Dust * wearK;
    smooth *= 1.0 - 0.7 * dust;
    metal *= 1.0 - 0.5 * dust;
    albedo = lerp(albedo, lerp(albedo, half3(0.3, 0.29, 0.27), 0.3), dust); // (house dust, linear: a black top greys, a pale one hardly changes)
    albedo *= lerp(1.0, shape.r, _ShapeShade);                          // where its parts shut the light out, whatever lamp shines
    // less light gets into a corner: at the floor, and under the ceiling. Above the ceiling's height — a hall of several
    // storeys: the wall goes on — it fades out again as softly, and comes back as softly under the next floor: no dark
    // belt between the storeys, and no hard line at either height
    half atCeiling = exp(-abs(_RoomHeight - over) / 0.22);
    half atFloor = exp(-over / 0.18) + exp(-max(_FloorHeight - over, 0.0) / 0.18);
    albedo *= 1.0 - _Contact * wearK * saturate(atFloor + atCeiling);

    // the colour-mad eyes (Haunted.hlsl): a room's finish by which way it faces, a thing one toy colour, glossy. Only the
    // haunted player's screen has _Hallucinate above 0: everywhere else this is one uniform branch not taken
    UNITY_BRANCH
    if (_Hallucinate > 0.001)
    {
        half3 mad = _Finish > 0.5 ? HauntedFinish(input.positionWS, faceN, _HallucinateTime) : HauntedThing(slice, _BaseColor.rgb);
        albedo = lerp(albedo, mad * HauntShade(albedo), _Hallucinate);
        metal *= 1.0 - _Hallucinate;
        smooth = lerp(smooth, _Finish > 0.5 ? smooth : 0.75, _Hallucinate);
    }

    SurfaceData s = (SurfaceData)0;
    s.alpha = 1.0;
    s.albedo = albedo;
    s.metallic = metal;
    s.smoothness = saturate(smooth);
    s.normalTS = SampleNormal(input.uv, TEXTURE2D_ARGS(_BumpMap, sampler_BumpMap), _BumpScale);
    s.occlusion = occlusion;

    // A glossy surface seen at a grazing angle mirrors the lamps across the room in its slow waves: big wet blotches a few
    // metres ahead that swim as one walks (2026-12-04 play, polished floors). The waves fade there — the shine stays even;
    // looked down at, or on a matt surface, they are as they were.
    float3 toEye = normalize(GetCameraPositionWS() - input.positionWS);
    half graze = saturate(dot(faceN, toEye) * 2.5);                     // (1 from ~24° to the surface up, fading to 0 at grazing)
    waves *= lerp(1.0, graze * graze, saturate((s.smoothness - 0.35) * 2.5));
    s.normalTS = normalize(half3(s.normalTS.xy + waves, s.normalTS.z));

#if defined(_SURFACE_VIEW)
    // what the surface is, not how it is lit (the look-dev tool; without post-processing the picture holds the numbers)
    if (_SurfaceView > 0.5)
    {
        half3 view = _SurfaceView < 1.5 ? s.albedo : (_SurfaceView < 2.5 ? s.smoothness.xxx : (_SurfaceView < 3.5 ? s.metallic.xxx : s.occlusion.xxx));
        outColor = half4(view, 1.0);
    #ifdef _WRITE_RENDERING_LAYERS
        outRenderingLayers = EncodeMeshRenderingLayer();
    #endif
        return;
    }
#endif

    InputData inputData;
    InitializeInputData(input, s.normalTS, inputData);
    inputData.normalWS = normalize(inputData.normalWS + shapeBend);
    // Paint seen along the wall is glossier than its head-on gloss says: the makers' sheets give a low-sheen wall paint
    // 0–10 gloss units at 60° and 10–35 at 85° — no one roughness is both (the pigment's roughness hides at a grazing
    // look). There the surface is as smooth as _GrazeSheen (0: no such paint): a lamp down the corridor lies along the wall.
    UNITY_BRANCH
    if (_GrazeSheen > 0.001)
    {
        half along = 1.0 - smoothstep(0.09, 0.5, saturate(dot(inputData.normalWS, inputData.viewDirectionWS))); // (none up to 60° off the normal, all of it from 85°)
        s.smoothness = lerp(s.smoothness, max(s.smoothness, _GrazeSheen), along * (1.0 - _GrazeSheenOff));
    }
    // Specular anti-aliasing (Kaplanyan & Hoffman 2016, as HDRP's geometric normal filtering): where the normal turns fast
    // across one pixel — a rolled door edge, a bevel of a few millimetres baked into the model's map — the lamp's highlight
    // would be a hairline the pixel grid steps and the next frame loses (pale ragged rims along every edge of the designed
    // furniture, smeared by TAA); the surface is made as rough there as the spread of normals under the pixel is.
    {
        // (the surface's own curve and its baked bevels, not every bump of its tiling texture: that would dull all gloss)
        float3 n = normalize(input.normalWS + shapeBend);
        float3 du = ddx(n), dv = ddy(n);
        // ...and the texture's bumps only where they are finer than a pixel: close up its normal turns slowly from pixel to
        // pixel and adds next to nothing, far off it flips between neighbours (a steel tile's scratches on a vault wheel's
        // flat hub sparkled frame to frame) and the gloss spreads instead
        float3 bump = inputData.normalWS - n;                           // (the texture's own turn, the shape's taken out)
        float3 dm = ddx(bump), dn = ddy(bump);
        float variance = SpecularAAVariance * (dot(du, du) + dot(dv, dv) + SpecularAATexture * (dot(dm, dm) + dot(dn, dn))) * (1.0 - _SpecularAAOff);
        float rough = (1.0 - s.smoothness) * (1.0 - s.smoothness);
        float filtered = sqrt(saturate(rough * rough + min(2.0 * variance, SpecularAAThreshold * SpecularAAThreshold)));
        s.smoothness = 1.0 - sqrt(filtered);
    }
    InitializeBakedGIData(input, inputData);
    inputData.bakedGI += RoomGIAt(inputData.positionWS, inputData.normalWS); // (the room's solved bounce light: RoomGI.hlsl)
    int standsIn = StealthStandsIn(inputData.positionWS, inputData.normalWS);
    inputData.bakedGI += StealthOpenSky(standsIn, inputData.normalWS);
    // Our own lighting (SurfaceLighting.hlsl), as Stealth/Lit has. URP's beside it (StealthUniversalPBR, by _StealthBrdf 0) was
    // a look tool's comparison: a whole second lighting in every pixel's shader, never run in the game, cost a 1440p frame
    // 0.1 ms by being there and doubled the pass's compile (2026-12-17).
    half4 color = StealthFragmentPBR(inputData, s, _Fuzz * (1.0 - _FuzzOff));
    // no two pieces alike: a little lighter or darker, the darker a little warmer (aged, sun-bleached; PieceHue). On the
    // lit colour, not the albedo: an albedo that varies by pixel ran through every light loop and made the forward pass
    // compile eight times longer (37 → 300 s in its test); the highlight's ±4 % with it is not seen.
    half pieceHue = (half)(abs(sv.shape.w) - 2.0) * _PieceVary;
    color.rgb *= (1.0 + pieceHue) * (1.0 - 0.3 * pieceHue * half3(1.0, 0.0, -1.0)); // (darker: red up, blue down)
    color.rgb = MixFog(color.rgb, inputData.fogCoord); // (after the shade: a piece lost in the fog shows no outline)
    color.rgb *= StealthEyeHeld(standsIn, inputData.positionWS);
    outColor = half4(color.rgb, 1.0);

#ifdef _WRITE_RENDERING_LAYERS
    outRenderingLayers = EncodeMeshRenderingLayer();
#endif
}

#endif
