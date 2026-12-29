// (lighting includes as of 2026-12-29 a: GooForward.hlsl, SurfaceLighting.hlsl, RoomGI.hlsl — a line to change when only an include did, so that builds see it)
// The polluter's goo: a thick green liquid with a round edge, a wet shine and a little washing-powder froth. One shader for the
// puddle that spreads over the house (GooSheet: the mesh says how deep it is) and for what runs down the machine itself — the
// film from its tub, the stream out of its drum, the pool in the tub (WasherBody says how far each has run). Where there is no
// goo the sheet is cut away: opaque, so it is lit, shaded and mirrored as the floor it lies on.
Shader "Stealth/Goo"
{
    Properties
    {
        [MainColor] _BaseColor("Where it is thin", Color) = (0.42, 0.56, 0.16, 1)
        _DeepColor("Where it is thick", Color) = (0.20, 0.34, 0.07, 1)
        _FrothColor("Its froth", Color) = (0.72, 0.78, 0.52, 1)
        _Froth("How much froth", Range(0, 1)) = 0.8
        _Smoothness("Smoothness", Range(0, 1)) = 0.93
        _Metallic("Metallic", Range(0, 1)) = 0
        [Enum(Floor, 0, Film, 1, Stream, 2, Pool, 3)] _Kind("What it is", Float) = 0
        _Head("Has run so far down, metres", Float) = 0
        _Tail("Runs from here on, metres", Float) = 0
        _Stir("Stirred", Range(0, 1)) = 0
        _Clock("Its clock, seconds", Float) = 0
        _Between("Between the last step and this", Range(0, 1)) = 1
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 2
        [HideInInspector][MainTexture] _BaseMap("", 2D) = "white" {}
        [HideInInspector] _BumpMap("", 2D) = "bump" {}
        [HideInInspector] _BumpScale("", Float) = 1
        [HideInInspector] _Cutoff("", Float) = 0.5
        [HideInInspector] _OcclusionStrength("", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" "RenderPipeline" = "UniversalPipeline" "UniversalMaterialType" = "Lit" "IgnoreProjector" = "True" }
        LOD 300

        HLSLINCLUDE
        #define _NORMALMAP 1
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite On
            Cull [_Cull]
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex GooVertex
            #pragma fragment GooFragment
            // (as Stealth/Surface's)
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SCREEN_SPACE_REFLECTION
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SHADOWS_PCSS
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "GooForward.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull [_Cull]
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex GooDepthVertex
            #pragma fragment GooDepthFragment
            #include "GooDepth.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull [_Cull]
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex GooDepthVertex
            #pragma fragment GooNormalsFragment
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #pragma multi_compile _ _WRITE_SMOOTHNESS
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include "GooDepth.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "MotionVectors"
            Tags { "LightMode" = "MotionVectors" }
            ColorMask RG
            Cull [_Cull]
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex GooDepthVertex
            #pragma fragment GooMotionFragment
            #define GOO_MOTION 1
            #include "GooDepth.hlsl"
            ENDHLSL
        }
    }
}
