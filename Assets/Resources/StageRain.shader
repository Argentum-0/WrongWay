Shader "WrongWay/StageRain"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float _Clock, _Speed, _Wet, _Blade;
            struct Output { float4 position:SV_POSITION; float2 uv:TEXCOORD0; float outside:TEXCOORD1; };
            Output Vert(float3 p:POSITION,float2 uv:TEXCOORD0)
            {
                Output o;
                o.uv=uv;
                o.outside=p.z;
                if (p.z>1)
                {
                    p.y=frac((p.y-_Clock*10)/8)*8;
                    p.x+=(uv.x-.5)*.021+uv.y*.025;
                    p.y+=uv.y*.34;
                    p.z+=uv.y*_Speed*.034;
                }
                o.position=TransformObjectToHClip(p);
                return o;
            }
            float Hash(float2 p)
            {
                float3 n=frac(p.xyx*float3(.1031,.1030,.0973));
                n+=dot(n,n.yzx+33.33);
                return frac((n.x+n.y)*n.z);
            }
            half4 Frag(Output i):SV_Target
            {
                if (i.outside>1)
                    return half4(.54,.72,.92,.19*(1-abs(i.uv.y*2-1))*saturate(1-i.outside/25));
                float2 pos=(i.uv-.5)*float2(1.86,.68)+float2(0,1.52);
                float2 delta=pos-float2(pos.x<-.05?-.84:-.05,1.193);
                float angle=atan2(delta.y,delta.x);
                float film=1;
                if (angle>0 && angle<1.62 && length(delta)<.78)
                    film=lerp(.03,.24,saturate(abs(angle-_Blade)*1.5))+_Wet*.97;
                float2 cell=pos*float2(24,22);
                float2 id=floor(cell);
                float seed=Hash(id);
                float age=frac(seed*19+_Clock*(.36+seed*.5));
                float2 center=float2(.2+.6*Hash(id+8),.75-.51*age*age);
                float2 d=(frac(cell)-center)/float2(.055+.12*seed,.10+.13*seed);
                float r=length(d);
                float fade=smoothstep(0,.15,age)*(1-smoothstep(.72,1,age));
                float shine=1-smoothstep(.12,.48,length(d-float2(-.26,.39)));
                float edge=smoothstep(.56,.86,r);
                float alpha=(1-smoothstep(.76,1,r))*fade*saturate(film);
                return half4(lerp(float3(.025,.055,.09),float3(.82,.93,1),shine+.26*edge),
                    alpha*(.25+.46*shine+.18*edge));
            }
            ENDHLSL
        }
    }
}
