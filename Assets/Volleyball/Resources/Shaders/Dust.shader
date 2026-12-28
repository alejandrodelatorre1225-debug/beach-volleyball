// Sand in the air: small round grains, or painted clouds of them.
Shader "Volleyball/Dust"
{
    Properties
    {
        [NoScaleOffset] _Cloud("Picture of a cloud of sand", 2D) = "white" {}
        _Painted("0 for a round grain, 1 for the picture", Float) = 0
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
                float _Painted;
            CBUFFER_END
            TEXTURE2D(_Cloud); SAMPLER(sampler_Cloud);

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
                spot.uv = corner.uv;
                return spot;
            }

            half4 Fragment(Spot input) : SV_Target
            {
                float2 away = input.uv * 2 - 1;
                half4 grain = half4(1, 1, 1, saturate((1 - dot(away, away)) * 4));
                return input.color * lerp(grain, SAMPLE_TEXTURE2D(_Cloud, sampler_Cloud, input.uv), _Painted);
            }
            ENDHLSL
        }
    }
}
