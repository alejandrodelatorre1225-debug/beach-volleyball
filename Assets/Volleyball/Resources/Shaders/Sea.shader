// Draws the lagoon, the sea and the pool in the jungle.
Shader "Volleyball/Sea"
{
    Properties
    {
        _Colors("Colors, and how clear it is", 2D) = "white" {}
        _Ripples("Ripples", 2D) = "gray" {}
        _Foam("Foam", 2D) = "black" {}
        _Area("Where the colors lie", Vector) = (0, 0, 1, 0)
        _Horizon("Low sky", Vector) = (1, 1, 1, 1)
        _High("High sky", Vector) = (1, 1, 1, 1)
        _Waves("Waves", Float) = 1
        _Shore("Foam at the shore", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-50" }

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "PlaceShared.hlsl"

            TEXTURE2D(_Colors); SAMPLER(sampler_Colors);
            TEXTURE2D(_Ripples); SAMPLER(sampler_Ripples);
            TEXTURE2D(_Foam); SAMPLER(sampler_Foam);

            CBUFFER_START(UnityPerMaterial)
                float4 _Area, _Horizon, _High;
                float _Waves, _Shore;
            CBUFFER_END

            struct Spot
            {
                float4 position : SV_POSITION;
                float3 at : TEXCOORD0;
            };

            Spot Vertex(float4 position : POSITION)
            {
                Spot spot;
                float3 at = TransformObjectToWorld(position.xyz);
                // Low swells roll in, and the whole edge breathes up and down the sand.
                float t = _Time.y;
                at.y += _Waves * (0.05 * sin(t * 0.55 + at.x * 0.02) + 0.045 * sin(at.z * 0.55 + at.x * 0.09 + t * 1.1) + 0.03 * sin(at.z * 0.31 - at.x * 0.23 + t * 0.8));
                spot.at = at;
                spot.position = TransformWorldToHClip(at);
                return spot;
            }

            half4 Fragment(Spot input) : SV_Target
            {
                float2 p = input.at.xz;
                float t = _Time.y, range = distance(_WorldSpaceCameraPos, input.at);
                half4 water = SAMPLE_TEXTURE2D(_Colors, sampler_Colors, (p - _Area.xy) / _Area.z);

                // Three sizes of ripples drift across each other. The small ones would only shimmer in the distance.
                half3 a = SAMPLE_TEXTURE2D(_Ripples, sampler_Ripples, p / 7 + float2(0.020, 0.032) * t).xyz;
                half3 b = SAMPLE_TEXTURE2D(_Ripples, sampler_Ripples, p.yx / 17 + float2(0.015, -0.010) * t).xyz;
                half3 c = SAMPLE_TEXTURE2D(_Ripples, sampler_Ripples, p / 61 + float2(0.004, 0.006) * t).xyz;
                float2 lean = ((a.xy - 0.5) * 0.9 * exp(-range / 45) + (b.xy - 0.5) * 0.8 * exp(-range / 140) + (c.xy - 0.5) * 0.7) * 0.42 * min(_Waves, 1);
                float3 normal = normalize(float3(lean.x, 1, lean.y));

                float3 view = normalize(_WorldSpaceCameraPos - input.at);
                half mirror = min(0.02 + 0.98 * pow(1 - saturate(dot(normal, view)), 5), 0.62);
                float3 away = reflect(-view, normal);
                away.y = abs(away.y);
                half3 sky = lerp(_Horizon.rgb, _High.rgb, smoothstep(0, 0.75, away.y));

                half3 color = lerp(water.rgb * (0.80 + 0.55 * a.z * b.z), sky, mirror);
                color += _MainLightColor.rgb * (pow(saturate(dot(away, _MainLightPosition.xyz)), 260) * 4);

                // Foam washes up and down the edge, with thin broken lines of it further out.
                half3 foam = SAMPLE_TEXTURE2D(_Foam, sampler_Foam, p / 6 + float2(0.010, -0.030) * t).rgb;
                float edge = water.a / 0.94;
                float wave = frac(edge * 1.6 + t * 0.12 + foam.b * 0.35);
                half wash = smoothstep(0.30, 0, edge) * step(0.004, edge) * (0.55 * foam.r + 0.5);
                wash += smoothstep(0.12, 0, abs(wave - 0.5)) * smoothstep(1, 0.2, edge) * foam.g * 1.3 * step(edge, 0.985);
                wash = saturate(wash) * _Shore;
                color = lerp(color, half3(0.97, 0.99, 0.98) * (0.35 + 0.65 * saturate(_MainLightColor.g)), wash * 0.92);
                return half4(AddFog(color, input.at), max(water.a, wash * 0.9));
            }
            ENDHLSL
        }
    }
}
