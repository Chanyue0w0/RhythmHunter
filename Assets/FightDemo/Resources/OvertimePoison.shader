Shader "RhythmHunter/OvertimePoison"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-10" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 _Fog; // accepted combat beats, intensity, hit pulse, opacity
            struct Varyings { float4 positionCS : SV_POSITION; float4 screen : TEXCOORD0; };
            Varyings vert(float3 positionOS : POSITION)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(positionOS);
                o.screen = ComputeScreenPos(o.positionCS);
                return o;
            }
            float hash(float2 p)
            {
                float3 h = frac(p.xyx * float3(.1031,.1030,.0973));
                h += dot(h, h.yzx + 33.33);
                return frac((h.x+h.y)*h.z);
            }
            float noise(float2 p)
            {
                float2 i=floor(p), t=frac(p);
                t=t*t*(3-2*t);
                return lerp(lerp(hash(i),hash(i+float2(1,0)),t.x),
                            lerp(hash(i+float2(0,1)),hash(i+1),t.x),t.y);
            }
            half4 frag(Varyings input) : SV_Target
            {
                float2 uv=input.screen.xy/input.screen.w;
                float2 grid=float2(round(180*_ScreenParams.x/_ScreenParams.y),180);
                float2 px=floor(uv*grid);
                uv=px/grid;
                // Keep the timing gem, ticks and the back wall clear.
                clip(min(uv.y-.176,.59-uv.y));
                float time=floor(_Fog.x*12)/12;
                float strength=_Fog.y, pulse=_Fog.z;
                float side=abs(uv.x-.5)*2;
                float reach=lerp(.19,1.17,strength)+.035*sin(6.283*time)+.04*pulse;
                float2 flow=float2(side*5+time*.29,uv.y*39);
                float n=noise(flow+noise(flow*.55)*1.5);
                float detail=noise(float2(uv.x*17,uv.y*63)-time*.19);
                float mask=smoothstep(.175,.245,uv.y)*(1-smoothstep(.42,.585,uv.y));
                float front=side+reach-1+.42*(detail-.5)+.16*sin(uv.y*32);
                float density=(n*.65+detail*.35)*mask*saturate(front*4+.58);
                float alpha=step(.24,density)*.19+step(.38,density)*.24+step(.53,density)*.24+step(.66,density)*.18;
                float3 color=lerp(float3(.038,.145,.04),float3(.137,.365,.028),step(.53,density));
                color+=pulse*float3(.065,.13,.012);
                float2 cell=floor(px/float2(24,31));
                float seed=hash(cell+8);
                float age=frac(time*.26+seed*8);
                float2 pos=round(float2(4+seed*15,4+age*22));
                float2 d=abs(px-cell*float2(24,31)-pos);
                float radius=1+floor(seed*2.8);
                float dist=max(max(d.x,d.y),.68*(d.x+d.y));
                if(seed<.43+strength*.43 && front>0 && age<.91 && mask>.25 && dist<=radius+.2 && dist>radius-1)
                    return half4(.51,.87,.032,_Fog.w*.95);
                return half4(color,alpha*_Fog.w);
            }
            ENDHLSL
        }
    }
}
