Shader "WrongWay/DriverVision"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
        #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

        half4 Blur(float2 uv, float2 axis)
        {
            float depth = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
            half4 color = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture,sampler_LinearClamp,uv,0);
            if (depth <= 8.0) return color;
            float radius = saturate((depth - 8.0) / 17.0);
            float2 stepUV = axis * (_ScreenParams.y * 0.003 * radius) / _ScreenParams.xy;
            half total = 1;
            [unroll] for (int i = -7; i <= 7; ++i)
            {
                if (i == 0) continue;
                float2 p = saturate(uv + stepUV * i);
                // Keep the dashboard and hands out of the distant scenery.
                float sampleDepth = LinearEyeDepth(SampleSceneDepth(p), _ZBufferParams);
                half w = exp2(-0.055 * i * i) * saturate(sampleDepth - 8.0);
                color += w * SAMPLE_TEXTURE2D_X_LOD(_BlitTexture,sampler_LinearClamp,p,0);
                total += w;
            }
            return color / total;
        }
        half4 Horizontal(Varyings v) : SV_Target { return Blur(v.texcoord,float2(1,0)); }
        half4 Vertical(Varyings v) : SV_Target { return Blur(v.texcoord,float2(0,1)); }
        ENDHLSL
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Horizontal
            ENDHLSL
        }
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Vertical
            ENDHLSL
        }
    }
}
