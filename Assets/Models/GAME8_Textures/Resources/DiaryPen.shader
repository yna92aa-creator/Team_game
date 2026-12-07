Shader "UI/DiaryPen"
{
    Properties
    {
        [PerRendererData] _MainTex ("Diary", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "CanUseSpriteAtlas"="False" }
        Cull Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct Vertex
            {
                float4 position : POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };

            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };

            sampler2D _MainTex;

            Varyings vert(Vertex input)
            {
                Varyings output;
                output.position = UnityObjectToClipPos(input.position);
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }

            float stroke(float distanceToCenter, float halfWidth)
            {
                float feather = max(0.55 * fwidth(distanceToCenter), 0.35);
                return 1 - smoothstep(halfWidth - feather, halfWidth + feather, distanceToCenter);
            }

            fixed4 frag(Varyings input) : SV_Target
            {
                fixed4 paper = tex2D(_MainTex, input.uv);
<<<<<<< Updated upstream
                // Coordinates follow the 1424-wide illustration (original 1364 art moved 60 px right); was the original 1364 × 968 illustration from its top left.
=======
                // Coordinates follow the 1424 × 968 illustration from its top left (the original 1364-wide art moved 60 px right).
>>>>>>> Stashed changes
                float2 pixel = float2(input.uv.x, 1 - input.uv.y) * float2(1424, 968);
                float3 blue = GammaToLinearSpace(float3(0.15, 0.32, 0.62));
                float3 darkInk = GammaToLinearSpace(float3(0.14, 0.16, 0.25));
                #ifdef UNITY_COLORSPACE_GAMMA
                blue = float3(0.15, 0.32, 0.62);
                darkInk = float3(0.14, 0.16, 0.25);
                #endif

                float2 withinWord = step(float2(606, 267), pixel) * step(pixel, float2(689, 301));
                float lightness = max(paper.r, max(paper.g, paper.b));
                float ink = withinWord.x * withinWord.y * (1 - smoothstep(darkInk.b, 0.53, lightness));
                paper.rgb += (blue - darkInk) * ink;

                float2 oval = pixel - float2(647, 283);
                oval.y += oval.x * 0.075;
                float2 radius = float2(49, 23);
                float2 ellipse = oval / radius;
                float ellipseLength = length(ellipse);
                float angle = atan2(ellipse.y, ellipse.x);
                float innerShape = 1 + .045 * sin(3 * angle + .8) + .018 * cos(5 * angle);
                float distanceToRing = abs(ellipseLength - innerShape) *
                    ellipseLength / max(length(ellipse / radius), 0.001);
                float innerPressure = 1.25 + .28 * sin(2 * angle - .4);
                float ring = stroke(distanceToRing, innerPressure) * step(0.5, ellipseLength);
                float2 outer = pixel - float2(649, 283.5);
                outer.y += outer.x * 0.135;
                float2 outerRadius = float2(53, 27);
                float2 outerEllipse = outer / outerRadius;
                float outerLength = length(outerEllipse);
                float outerAngle = atan2(outerEllipse.y, outerEllipse.x);
                float outerShape = 1 + .043 * sin(3 * outerAngle - .9) + .022 * cos(5 * outerAngle + .3);
                float outerDistance = abs(outerLength - outerShape) *
                    outerLength / max(length(outerEllipse / outerRadius), 0.001);
                float outerPressure = 1.15 + .25 * cos(2 * outerAngle + .7);
                ring = max(ring, .85 * stroke(outerDistance, outerPressure) * step(.5, outerLength));

                float run = saturate((pixel.x - 192) / 357);
                float underlineY = lerp(305, 303, run) + 2.3 * sin(run * UNITY_PI);
                float distanceToLine = length(pixel - float2(192 + 357 * run, underlineY));
                paper.rgb = lerp(paper.rgb, darkInk, 0.8 * stroke(distanceToLine, 1.35));
                paper.rgb = lerp(paper.rgb, blue, 0.94 * ring);
                return paper * input.color;
            }
            ENDCG
        }
    }
}
