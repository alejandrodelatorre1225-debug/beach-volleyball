// Soft round dots, for sand in the air.
Shader "Volleyball/Dust"
{
    Properties
    {
        _Hard("How sharp the edge is", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "PlaceShared.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Hard;
            CBUFFER_END

            struct Corner
            {
                float4 position : POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct Spot
            {
                float4 position : SV_POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            Spot Vertex(Corner corner)
            {
                Spot spot;
                spot.position = TransformObjectToHClip(corner.position.xyz);
                spot.color = corner.color;
                spot.uv = corner.uv * 2 - 1;
                return spot;
            }

            half4 Fragment(Spot input) : SV_Target
            {
                half inside = saturate(1 - dot(input.uv, input.uv));
                return half4(input.color.rgb, input.color.a * saturate(inside * inside * _Hard));
            }
            ENDHLSL
        }
    }
}
