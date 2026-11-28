Shader "CrimeScene/WindowRain"
{
    Properties
    {
        _Color ("Rain Color", Color) = (0.47, 0.55, 0.66, 1)
        _RainBottom ("Bottom", Float) = 0
        _RainTop ("Top", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _RainBottom;
                float _RainTop;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float height : TEXCOORD0;
            };

            Varyings Vert(float3 positionOS : POSITION)
            {
                Varyings output;
                float3 world = TransformObjectToWorld(positionOS);
                output.positionCS = TransformWorldToHClip(world);
                output.height = world.y;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                clip(min(input.height - _RainBottom, _RainTop - input.height));
                return _Color;
            }
            ENDHLSL
        }
    }
}
