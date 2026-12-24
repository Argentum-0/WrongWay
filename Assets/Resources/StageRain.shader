Shader "WrongWay/StageRain"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 tint : COLOR;
            };

            Varyings Vert(float3 position : POSITION, float2 uv : TEXCOORD0, half4 color : COLOR)
            {
                Varyings o;
                o.position = TransformObjectToHClip(position);
                o.uv = uv;
                o.tint = color;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 p = i.uv;
                if (i.tint.r < .5)
                {
                    float streak = saturate(1 - abs(p.x)) * saturate(1 - p.y*p.y);
                    return half4(.71, .84, .96, streak * i.tint.a);
                }
                // Clear centre, a dark meniscus and reflected sky at the lower edge.
                p.x *= 1.12 + .25 * p.y;
                float radius = length(p);
                float coverage = 1 - smoothstep(.83, 1, radius);
                float rim = smoothstep(.45, .88, radius);
                float glint = 1 - smoothstep(.08, .32, length(p - float2(-.28, .36)));
                float light = saturate(glint + rim * saturate(-p.y * 1.8));
                half3 water = lerp(half3(.025,.055,.08), half3(.88,.96,1), light);
                return half4(water, coverage * i.tint.a * saturate(.10 + .60*rim + .8*glint));
            }
            ENDHLSL
        }
    }
}
