// (lighting includes as of 2026-12-27: RoomGI.hlsl - a line to change when only an include did, so that builds see it)
// A cloud's puffs (a robot's gas, smoke): each lit once, at its middle, not at each pixel. URP's lit particles asked every
// lamp's shadow map at every pixel of every puff — a hundred sheets over the whole screen when the player stands in the
// cloud: 6 ms of a 1080p frame (scenario "faults", 2026-12-24). Here a puff takes, at its middle (its corners reach under
// the floor and into the next room), the room's solved light (RoomGI.hlsl: what bounces there and what the fixtures the
// room carries give, from every side alike — a puff has no face) and each lamp with a light of its own, with its cookie
// and its shadow map; a lamp with no shadow map is shut in by the plan's walls (StealthWallBetween), so a cloud in a dark
// room stays dark whatever burns next door. The pixel only reads the puff's picture. The sun and the moon are not counted
// (a window's light is in the room's solved light). The particles must send their Center stream (the builder sets it).
Shader "Stealth/Cloud"
{
    Properties
    {
        _BaseMap("Puff", 2D) = "white" {}
        _BaseColor("Colour", Color) = (1, 1, 1, 1)
        _CloudBase("The floor the cloud lies on, world y (a puff born under it is lit as one over it)", Float) = -100000
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Plane" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            // (whole-program keywords: the lamps are read in the vertex stage)
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile _ _LIGHT_COOKIES
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "RoomGI.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            float _CloudBase;
            CBUFFER_END

            // A lamp's own light on a puff: a surface turned every way takes a quarter of what one facing the lamp does.
            #define CLOUD_LAMP_SHARE 0.25
            // How far over its floor a puff is lit at the least, metres (the cloud's dome reaches under the floor).
            #define CLOUD_OVER_FLOOR 0.4

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                float4 uvCentre : TEXCOORD0; // the particle system's streams UV (xy) and Center (zw, and the next x)
                float centreZ : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                half4 lightFog : TEXCOORD1; // the light on the puff, and the fog at this corner
            };

            // A lamp's shadow at a point of the air: one tap of its map (URP's SampleAdditionalLightRealtimeShadow without the
            // soft filters, which a puff's middle has no use for), faded out with distance as URP fades it.
            half LampShadow(int lightIndex, float3 p, half3 toLamp)
            {
                half4 params = GetAdditionalLightShadowParams(lightIndex);
                int slice = params.w;
                if (slice < 0) return half(1.0);
                UNITY_BRANCH
                if (params.z) slice += CubeMapFaceID(-toLamp);
                float4 c = mul(_AdditionalLightsWorldToShadow[slice], float4(p, 1.0));
                c.xyz /= max(c.w, 1e-5);
                half lit = SAMPLE_TEXTURE2D_SHADOW(_AdditionalLightsShadowmapTexture, sampler_LinearClampCompare, c.xyz);
                lit = lerp(half(1.0), lit, params.x);
                lit = (c.z <= 0.0 || c.z >= 1.0) ? half(1.0) : lit;
                return lerp(lit, half(1.0), GetAdditionalLightShadowFade(p));
            }

            // What one lamp gives a point of the air.
            half3 LampOn(int lightIndex, float3 p)
            {
                Light lamp = GetAdditionalPerObjectLight(lightIndex, p);
                if (!(lamp.distanceAttenuation > 0.0) || !IsMatchingLightLayer(lamp, GetMeshRenderingLayer())) return 0;
                half3 light = lamp.color * lamp.distanceAttenuation;
                UNITY_BRANCH
                if (GetAdditionalLightShadowParams(lightIndex).w < 0.0)
                {
                    // no shadow map (a small spot, a lamp the budget left without, any lamp in a mirror's picture): the
                    // plan's walls shut it in
#if USE_STRUCTURED_BUFFER_FOR_LIGHT_DATA
                    float4 lampAt = _AdditionalLightsBuffer[lightIndex].position;
#else
                    float4 lampAt = _AdditionalLightsPosition[lightIndex];
#endif
                    UNITY_BRANCH
                    if (lampAt.w > 0.5)
                    {
                        // (with the doors' map a ceiling fixture has no shadow map either: its own room's baked share
                        // for what faces up, nothing in another room — the light through a doorway is CloudLight's)
                        bool fixture = false;
                        UNITY_BRANCH
                        if (_LampBake > 2.5)
                        {
                            float room;
                            fixture = StealthLampBakeFixture(lampAt, room);
                        }
                        UNITY_BRANCH
                        if (fixture) light *= StealthLampBakeOpen(lampAt, p, float3(0.0, 1.0, 0.0));
                        else
                        {
                            UNITY_BRANCH
                            if (StealthWallBetween(p, float3(0.0, 0.0, 0.0), lampAt.xyz)) return 0;
                        }
                    }
                }
                else light *= LampShadow(lightIndex, p, lamp.direction);
                return light * SampleAdditionalLightCookie(lightIndex, p); // (white where the lamp has none)
            }

            half3 CloudLight(float3 p)
            {
                // the room's solved light from its six sides, and the style's ambient
                float3 light = RoomGIReadFrom(p, 0, float3(1, 0, 0), false, false) + RoomGIReadFrom(p, 0, float3(-1, 0, 0), false, false)
                    + RoomGIReadFrom(p, 0, float3(0, 1, 0), false, false) + RoomGIReadFrom(p, 0, float3(0, -1, 0), false, false)
                    + RoomGIReadFrom(p, 0, float3(0, 0, 1), false, false) + RoomGIReadFrom(p, 0, float3(0, 0, -1), false, false);
                light *= 1.0 / 6.0;
                // (the baked lamp shadows, when on: the probes carry their fixtures' straight light unhidden, the map hides it —
                // the fixtures hang overhead, so by what the map keeps for a surface facing up)
                UNITY_BRANCH
                if (_LampBake > 0.5)
                {
                    float3 direct = RoomGIReadFrom(p, 0, float3(1, 0, 0), true, false) + RoomGIReadFrom(p, 0, float3(-1, 0, 0), true, false)
                        + RoomGIReadFrom(p, 0, float3(0, 1, 0), true, false) + RoomGIReadFrom(p, 0, float3(0, -1, 0), true, false)
                        + RoomGIReadFrom(p, 0, float3(0, 0, 1), true, false) + RoomGIReadFrom(p, 0, float3(0, 0, -1), true, false);
                    light -= min(direct * (1.0 / 6.0), light) * (1.0 - StealthLampBakeShare(p, float3(0, 1, 0)));
                }
                // (and the next rooms' fixtures' light through the doorways, from whichever side it comes: as a lamp's)
                UNITY_BRANCH
                if (_LampBake > 2.5)
                    light += StealthLampBakeDoorLight(p, float3(0.0, 1.0, 0.0), float3(0.577, 0.577, 0.577), StealthLampBakeCell(p).x) * CLOUD_LAMP_SHARE;
                light += 0.5 * (SampleSH(half3(0, 1, 0)) + SampleSH(half3(0, -1, 0)));
#if defined(_ADDITIONAL_LIGHTS)
                float3 lamps = 0;
    #if USE_CLUSTER_LIGHT_LOOP
                // The lamps near a point are listed by its place on the screen and its depth. A puff's middle may stand off
                // the screen or behind the eye: the list is asked at the nearest place that has one (the point pushed
                // before the eye, its screen place clamped), the light itself is counted at the middle.
                float3 ahead = GetViewForwardDir();
                float3 at = p + ahead * max(0.0, 0.3 - dot(ahead, p - GetCameraPositionWS()));
                float4 screen = ComputeScreenPos(TransformWorldToHClip(at));
                float2 uv = saturate(screen.xy / max(screen.w, 1e-4));
                ClusterIterator it = ClusterInit(uv, at, 0);
                uint lightIndex = 0;
                [loop] while (ClusterNext(it, lightIndex))
                {
                    lightIndex += URP_FP_DIRECTIONAL_LIGHTS_COUNT;
                    lamps += LampOn(lightIndex, p);
                }
    #else
                uint count = GetAdditionalLightsCount();
                [loop] for (uint i = 0u; i < count; i++) lamps += LampOn(GetPerObjectLightIndex(i), p);
    #endif
                light += lamps * CLOUD_LAMP_SHARE;
#endif
                return light;
            }

            Varyings Vert(Attributes i)
            {
                Varyings o = (Varyings)0;
                float3 p = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(p);
                o.color = i.color * _BaseColor;
                o.uv = TRANSFORM_TEX(i.uvCentre.xy, _BaseMap);
                float3 middle = TransformObjectToWorld(float3(i.uvCentre.zw, i.centreZ));
                middle.y = max(middle.y, _CloudBase + CLOUD_OVER_FLOOR);
                int standsIn = StealthStandsIn(middle, 0.0);
                o.lightFog = half4((CloudLight(middle) + StealthOpenSky(standsIn, 0.0)) * StealthEyeHeld(standsIn, middle), ComputeFogFactor(o.positionCS.z));
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half4 puff = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv) * i.color;
                half3 colour = MixFog(puff.rgb * i.lightFog.rgb, i.lightFog.a);
                return half4(colour * puff.a, puff.a); // (premultiplied)
            }
            ENDHLSL
        }
    }
}
