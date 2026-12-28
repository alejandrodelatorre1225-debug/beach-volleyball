// Draws players. Skin lets some light through, so its shadows have soft, warm edges, and eyes shine sharply.
// The picture's alpha is how shiny each spot is. Where skin and cloth are is set by arrange_skin in Tools/Players/build_players.py.
Shader "Volleyball/Player"
{
    Properties
    {
        [MainTexture] _BaseMap("Picture", 2D) = "white" {}
        _BumpMap("Bumps", 2D) = "bump" {}
        _Whole("1 for a whole body, 0 for hair and hats", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "PlaceShared.hlsl"

        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            float _Whole;
        CBUFFER_END

        struct Corner
        {
            float4 position : POSITION;
            float3 normal : NORMAL;
            float4 tangent : TANGENT;
            float2 uv : TEXCOORD0;
        };
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH

            struct Spot
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 at : TEXCOORD1;
                float3 normal : TEXCOORD2;
                float4 tangent : TEXCOORD3;
            };

            Spot Vertex(Corner corner)
            {
                Spot spot;
                spot.at = TransformObjectToWorld(corner.position.xyz);
                spot.position = TransformWorldToHClip(spot.at);
                spot.normal = TransformObjectToWorldNormal(corner.normal);
                spot.tangent = float4(TransformObjectToWorldDir(corner.tangent.xyz), corner.tangent.w * GetOddNegativeScale());
                spot.uv = corner.uv;
                return spot;
            }

            /// How much a surface with this roughness mirrors the sun toward the camera.
            half Glint(float3 normal, float3 sun, float3 view, half rough, half facing)
            {
                float3 middle = SafeNormalize(sun + view);
                half a = max(rough * rough, 0.003);
                half toward = saturate(dot(normal, middle)), d = toward * toward * (a * a - 1) + 1;
                half strength = 0.04 + 0.96 * pow(1 - saturate(dot(sun, middle)), 5);
                half shape = a * a / (d * d * (4 * lerp(max(facing, 0.05), 1, a)));
                return min(shape * strength, 12);
            }

            half4 Fragment(Spot input) : SV_Target
            {
                half4 picture = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                half3 albedo = picture.rgb;
                float3 plain = normalize(input.normal);
                float3 side = input.tangent.xyz, up = cross(plain, side) * input.tangent.w;
                float3 bump = UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, input.uv));
                float3 normal = normalize(side * bump.x + up * bump.y + plain * bump.z);
                float3 view = normalize(_WorldSpaceCameraPos - input.at);

                bool strip = input.uv.x > 0.5 && input.uv.y > 0.3975;
                half skin = _Whole * ((input.uv.x < 0.5 && !(input.uv.x > 0.324 && input.uv.y > 0.579 && input.uv.y < 0.906)) || (input.uv.y < 0.3975) ? 1 : 0);
                bool eye = _Whole > 0.5 && strip && input.uv.x < 0.6 && input.uv.y < 0.5;
                // Eyes are wet and smooth, whatever the picture says.
                half shine = eye ? 0.93 : picture.a, rough = 1 - shine;
                if (eye) normal = plain;

                // Little sky reaches into a mouth: its lining has no shine at all, and teeth and tongue have their own place in the picture.
                bool teeth = _Whole > 0.5 && strip && input.uv.x > 0.6 && input.uv.x < 0.85 && input.uv.y < 0.5;
                half outside = teeth ? 0.35 : saturate(shine * 10);

                Light sun = GetMainLight(TransformWorldToShadowCoord(input.at, false), true, false);
                half open = lerp(sun.shadowAttenuation, 1, GetMainLightShadowFade(input.at));

                // Red light travels furthest inside skin. It reaches a little past the edge of the shade and smooths over small bumps.
                half3 past = skin * half3(0.30, 0.11, 0.06);
                half3 toward = half3(dot(lerp(normal, plain, 0.55 * skin), sun.direction), dot(lerp(normal, plain, 0.25 * skin), sun.direction), dot(normal, sun.direction));
                half3 lit = saturate((toward + past) / (1 + past));
                half3 shade = lerp(open.xxx, half3(sqrt(open), open, open), skin * 0.7);
                half3 light = sun.color * lit * shade;
                half3 sky = SampleSH(normal);
                light += lerp(sky, SampleSH(plain) * half3(1.08, 0.99, 0.95), 0.5 * skin) * lerp(0.6, 1, outside);
                // Ears and fingers glow when the sun is behind them.
                half through = pow(saturate(dot(-sun.direction, view)), 4) * saturate(1 - dot(plain, view)) * open * skin;
                light += sun.color * half3(0.45, 0.12, 0.06) * through;

                half facing = saturate(dot(normal, view)), edge = pow(1 - facing, 5);
                half3 color = albedo * light;
                // Skin has a dull shine with a finer, oily one on top.
                half glint = Glint(normal, sun.direction, view, rough, facing);
                if (skin > 0.5) glint = glint * 0.75 + 0.35 * Glint(normal, sun.direction, view, rough * 0.62, facing);
                color += sun.color * (glint * saturate(dot(normal, sun.direction)) * open * outside);
                half mirror = (0.04 + max(shine - 0.04, 0) * (eye ? 1 : 0.3) * edge) * (eye ? 1.6 : 1) * outside;
                color += GlossyEnvironmentReflection(reflect(-view, normal), rough, 1) * mirror;
                return half4(AddFog(color, input.at), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;

            float4 Vertex(Corner corner) : SV_POSITION
            {
                float3 at = TransformObjectToWorld(corner.position.xyz);
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(at, TransformObjectToWorldNormal(corner.normal), _LightDirection)));
            }

            half4 Fragment() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vertex
            #pragma fragment Fragment

            float4 Vertex(Corner corner) : SV_POSITION { return TransformObjectToHClip(corner.position.xyz); }

            half Fragment(float4 position : SV_POSITION) : SV_Target { return position.z; }
            ENDHLSL
        }
    }
}
