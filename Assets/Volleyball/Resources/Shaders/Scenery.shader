// Draws everything around the court: sand, trees, buildings and hills.
Shader "Volleyball/Scenery"
{
    Properties
    {
        _Picture("Picture", 2D) = "white" {}
        _Bumps("Bumps", 2D) = "bump" {}
        _Prints("Footprints", 2D) = "gray" {}
        _Tint("Tint", Vector) = (1, 1, 1, 1)
        _BumpSize("Bump size", Float) = 1
        _Shine("Shine", Float) = 0
        _Glow("Light coming through", Float) = 0
        _Flow("How fast it falls", Float) = 0
        _Wind("Wind", Float) = 0
        _Hot("Its own light", Float) = 0
        [HideInInspector] _Cull("Cull", Float) = 2
        [HideInInspector] _Smooth("Alpha to coverage", Float) = 0
        [HideInInspector] _From("Blend from", Float) = 1
        [HideInInspector] _To("Blend to", Float) = 0
        [HideInInspector] _Depth("Write depth", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "PlaceShared.hlsl"

        TEXTURE2D(_Picture); SAMPLER(sampler_Picture);
        TEXTURE2D(_Bumps); SAMPLER(sampler_Bumps);
        TEXTURE2D(_Prints); SAMPLER(sampler_Prints);

        CBUFFER_START(UnityPerMaterial)
            float4 _Picture_TexelSize;
            float4 _Tint;
            float _BumpSize, _Shine, _Glow, _Flow, _Wind, _Hot, _Cull, _Smooth, _From, _To, _Depth;
        CBUFFER_END

        struct Corner
        {
            float4 position : POSITION;
            float3 normal : NORMAL;
            float2 uv : TEXCOORD0;
            float4 color : TEXCOORD1;       // tint, and in W how much the wind moves it
        };

        float3 Place(Corner corner)
        {
            float3 at = TransformObjectToWorld(corner.position.xyz);
            return at + Sway(at, corner.color.w * _Wind);
        }
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]
            AlphaToMask [_Smooth]
            Blend [_From] [_To]
            ZWrite [_Depth]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile_local _ _CUT _PRINTS _FLOW
            #pragma multi_compile_local_fragment _ _BUMPS
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH

            struct Spot
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 at : TEXCOORD1;
                float3 normal : TEXCOORD2;
                half3 color : TEXCOORD3;
            };

            Spot Vertex(Corner corner)
            {
                Spot spot;
                spot.at = Place(corner);
                spot.position = TransformWorldToHClip(spot.at);
                spot.normal = TransformObjectToWorldNormal(corner.normal);
                spot.uv = corner.uv;
                #if _FLOW
                    spot.uv.y += _Time.y * _Flow;
                #endif
                spot.color = corner.color.rgb * _Tint.rgb;
                return spot;
            }

            half4 Fragment(Spot input, bool front : SV_IsFrontFace) : SV_Target
            {
                half4 picture = SAMPLE_TEXTURE2D(_Picture, sampler_Picture, input.uv);
                half alpha = 1;
                #if _CUT
                    // Leaves far away would thin out and vanish, so they count for more there. The edge is one pixel wide.
                    float2 texel = input.uv * _Picture_TexelSize.zw;
                    float level = max(0, 0.5 * log2(max(dot(ddx(texel), ddx(texel)), dot(ddy(texel), ddy(texel)))));
                    alpha = picture.a * (1 + level * 0.12);
                    alpha = saturate((alpha - 0.42) / max(fwidth(alpha), 0.0001) + 0.5);
                    clip(alpha - 0.01);
                #elif _FLOW
                    alpha = picture.a * _Tint.w;
                #endif

                half3 albedo = picture.rgb * input.color;
                float3 normal = normalize(input.normal);
                #if _CUT
                    // Leaves look much the same from both sides. Leaning toward the sky keeps them from going black.
                    normal = front ? normal : -normal;
                    normal = normalize(normal + float3(0, 0.45, 0));
                #endif
                #if _BUMPS
                    float3 bump = UnpackNormal(SAMPLE_TEXTURE2D(_Bumps, sampler_Bumps, input.uv));
                    normal = Bump(float3(bump.xy * _BumpSize, bump.z), normal, input.at, input.uv);
                #endif
                #if _PRINTS
                    // One big picture of footprints lies over the court and the sand around it.
                    float2 inside = abs(input.at.xz);
                    half3 prints = SAMPLE_TEXTURE2D(_Prints, sampler_Prints, input.at.xz / 36 + 0.5).rgb;
                    half shown = saturate(17.8 - max(inside.x, inside.y));
                    prints = lerp(half3(0.5, 0.5, 0.5), prints, shown);
                    albedo *= 1 + (prints.b - 0.5) * 0.65;
                    normal = normalize(normal + float3(prints.r - 0.5, 0, prints.g - 0.5) * 1.3);
                #endif

                Light sun = GetMainLight(TransformWorldToShadowCoord(input.at, false), true, false);
                float fade = GetMainLightShadowFade(input.at);
                half sunlit = lerp(sun.shadowAttenuation, 1, fade);
                float3 view = normalize(_WorldSpaceCameraPos - input.at);
                half3 light = SampleSH(normal) + sun.color * (saturate(dot(normal, sun.direction)) * sunlit);
                half3 color = albedo * light;
                #if _CUT
                    // Sunshine through the leaf, strongest when looking toward the sun.
                    half through = 0.25 + 0.75 * saturate(dot(-normal, sun.direction));
                    through += pow(saturate(dot(-view, sun.direction)), 6) * 0.8;
                    color += albedo * half3(1.05, 1.1, 0.55) * sun.color * (through * _Glow * sunlit * 0.8);
                #endif
                if (_Shine > 0.01)
                {
                    half3 middle = normalize(view + sun.direction);
                    half sharp = exp2(3 + 7 * _Shine);
                    half spec = pow(saturate(dot(normal, middle)), sharp) * (sharp + 8) / 25 * sunlit * _Shine;
                    half rim = (0.04 + 0.5 * pow(1 - saturate(dot(normal, view)), 5)) * _Shine;
                    color += sun.color * (spec * 0.12) + SampleSH(reflect(-view, normal)) * rim;
                }
                // Lava and fire. It swells and dims slowly, not everywhere at once.
                if (_Hot > 0) color = albedo * (light * 0.3 + _Hot * (0.88 + 0.12 * sin(_Time.y * 0.8 + input.at.x * 0.21 + input.at.z * 0.27)));
                #if _FLOW
                    // Beams of light are added on top of what's behind them, so mist would count twice.
                    if (_Tint.w < 1) return half4(color, alpha);
                #endif
                return half4(AddFog(color, input.at), alpha);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Shadow"
            Tags { "LightMode" = "ShadowCaster" }
            Cull [_Cull]
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile_local _ _CUT

            float3 _LightDirection;

            struct Spot
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Spot Vertex(Corner corner)
            {
                Spot spot;
                float3 at = Place(corner);
                float3 normal = TransformObjectToWorldNormal(corner.normal);
                #if _CUT
                    normal = _LightDirection;
                #endif
                spot.position = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(at, normal, _LightDirection)));
                spot.uv = corner.uv;
                return spot;
            }

            half4 Fragment(Spot input) : SV_Target
            {
                #if _CUT
                    clip(SAMPLE_TEXTURE2D(_Picture, sampler_Picture, input.uv).a - 0.35);
                #endif
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "Depth"
            Tags { "LightMode" = "DepthOnly" }
            Cull [_Cull]
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile_local _ _CUT

            struct Spot
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Spot Vertex(Corner corner)
            {
                Spot spot;
                spot.position = TransformWorldToHClip(Place(corner));
                spot.uv = corner.uv;
                return spot;
            }

            half Fragment(Spot input) : SV_Target
            {
                #if _CUT
                    clip(SAMPLE_TEXTURE2D(_Picture, sampler_Picture, input.uv).a - 0.42);
                #endif
                return input.position.z;
            }
            ENDHLSL
        }
    }
}
