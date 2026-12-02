Shader "Hidden/TeamGame/InvestigationOutline"
{
    Properties
    {
        _ColorMask ("Color mask", Float) = 15
        _StencilComp ("Stencil comparison", Float) = 6
        _StencilPass ("Stencil operation", Float) = 0
        _OutlineTint ("Outline tint", Color) = (0.447, 0.812, 1, 1)
        _PixelOffset ("Pixel offset", Vector) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-20" }
        Pass
        {
            Cull Off
            ZWrite Off
            ZTest LEqual
            Offset -1, -1
            ColorMask [_ColorMask]
            Stencil
            {
                Ref 8
                ReadMask 8
                WriteMask 8
                Comp [_StencilComp]
                Pass [_StencilPass]
            }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"
            float4 _PixelOffset;
            half4 _OutlineTint;
            float4 Vert(float4 position : POSITION) : SV_POSITION
            {
                float4 clip = UnityObjectToClipPos(position);
                clip.xy += 2.0 * _PixelOffset.xy * clip.w / _ScreenParams.xy;
                return clip;
            }
            half4 Frag() : SV_Target { return _OutlineTint; }
            ENDHLSL
        }
    }
}
