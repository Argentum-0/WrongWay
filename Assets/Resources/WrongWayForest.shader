Shader "WrongWay/Forest"
{
    Properties { [HideInInspector] _Cull("Cull", Float) = 0 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            float4 _StageMist;
            struct Varyings {
                float4 clip : SV_POSITION;
                float3 world : TEXCOORD0;
                half3 albedo : TEXCOORD1;
                half3 normal : TEXCOORD2;
                half mist : TEXCOORD3;
            };
            Varyings Vert(float3 pos:POSITION, float3 normal:NORMAL, half4 color:COLOR)
            {
                Varyings o;
                o.world = TransformObjectToWorld(pos);
                o.clip = TransformWorldToHClip(o.world);
                o.albedo = SRGBToLinear(color.rgb);
                o.normal = TransformObjectToWorldNormal(normal);
                o.mist = smoothstep(_StageMist.w > 0 && _StageMist.x < 100 ? _StageMist.x : 10, _StageMist.w > 0 ? min(116,_StageMist.y) : 116, distance(o.world, _WorldSpaceCameraPos));
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                Light sun = GetMainLight();
                half shadow = MainLightRealtimeShadow(TransformWorldToShadowCoord(i.world));
                shadow = lerp(shadow, 1, GetMainLightShadowFade(i.world));
                half3 sky = half3(.40,.49,.61) * (.72 + .28 * i.normal.y);
                sky *= _StageMist.w > 0 ? _StageMist.z : 1;
                half3 direct = sun.color * saturate(.16 + .84 * dot(i.normal,sun.direction)) * shadow;
                return half4(lerp(i.albedo * (sky + direct), unity_FogColor.rgb, i.mist), 1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
