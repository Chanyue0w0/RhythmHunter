Shader "RhythmHunter/Art2/ChartLaneSeparator"
{
    Properties { _Color ("Color", Color) = (0,0,0,0.58) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-9" "RenderType"="Transparent" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half4 _Color;
            CBUFFER_END
            struct A { float3 positionOS:POSITION; float2 uv:TEXCOORD0; };
            struct V { float4 positionCS:SV_POSITION; float2 uv:TEXCOORD0; };
            V Vert(A i) { V o; o.positionCS=TransformObjectToHClip(i.positionOS);o.uv=i.uv;return o; }
            half4 Frag(V i):SV_Target
            {
                // Sample once per virtual pixel so both edges step together.
                float cell = max(1, round(_ScaledScreenParams.y / 360.0));
                float2 delta = (floor(i.positionCS.xy / cell) + .5) * cell - i.positionCS.xy;
                float2 dx = ddx(i.uv);
                float2 uv = i.uv + dx * delta.x + ddy(i.uv) * delta.y;
                float cellWidth = max(abs(dx.x) * cell, 1e-5);
                float columns = max(1, round(.5 / cellWidth));
                clip(.5 * columns * cellWidth - abs(uv.x - .5));
                float fade = smoothstep(0,.02,uv.y) * (1-smoothstep(.9,1,uv.y));
                return half4(_Color.rgb, _Color.a * fade);
            }
            ENDHLSL
        }
    }
}
