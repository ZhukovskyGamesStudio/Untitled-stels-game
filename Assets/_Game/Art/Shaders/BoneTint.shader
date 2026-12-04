// A review shader (Editor pictures only: Stealth → Human Held Pictures): the mesh's vertex colours — each finger and
// each part of the hand painted its own colour by the bone it follows — lit by a plain light from the camera, so a
// finger passing through a thing or through another finger is seen at a glance. Vertices the tool found INSIDE
// another finger or inside the held thing carry alpha 0: they are drawn a second time over everything (through the
// thing, through the other finger) in their loud colour — a cut that is hidden in the picture shows as a blot.
// Not used by the game.
Shader "Hidden/Stealth/BoneTint"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Pass
        {
            Name "Tint"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; float3 viewWS : TEXCOORD1; float4 color : COLOR; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 world = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(world);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.viewWS = GetWorldSpaceViewDir(world);
                o.color = v.color;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.normalWS);
                // (an orthographic camera: the view's direction is the camera's own forward)
                float3 v = unity_OrthoParams.w > 0.5 ? normalize(UNITY_MATRIX_V[2].xyz) : normalize(i.viewWS);
                float facing = saturate(abs(dot(n, v)));
                float light = 0.38 + 0.62 * facing;
                return half4(i.color.rgb * light, 1);
            }
            ENDHLSL
        }
        Pass
        {
            // the cuts, over everything
            Name "Cuts"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Off
            ZTest Always
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float4 positionOS : POSITION; float4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float4 color : COLOR; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.color = v.color;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                clip(0.5 - i.color.a);
                // a checker of the cut's colour and black: it reads as a warning on any ground
                float2 cell = floor(i.positionCS.xy / 4.0);
                float check = fmod(cell.x + cell.y, 2.0);
                return half4(lerp(i.color.rgb, half3(0, 0, 0), check * 0.85), 1);
            }
            ENDHLSL
        }
    }
}
