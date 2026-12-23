Shader "RhythmHunter/GoblinRageOutline"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Texels ("Source texels per outline pixel", Float) = 8
        _Pixel ("Art pixel in local units", Float) = 0.08
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "CanUseSpriteAtlas"="False" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/GlobalSamplers.hlsl"
            TEXTURE2D(_MainTex);
            float4 _MainTex_TexelSize;
            float _Pixel, _Texels;
            struct Input
            {
                float3 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Output
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };
            Output Vert(Input v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                SetUpSpriteInstanceProperties();
                Output o;
                // Full-rect frames can touch the texture border at the feet.
                float2 direction = v.uv * 2 - 1;
                v.positionOS.xy += direction * _Pixel;
                o.positionCS = TransformObjectToHClip(UnityFlipSprite(v.positionOS, unity_SpriteProps.xy));
                o.uv = v.uv + direction * _MainTex_TexelSize.xy * _Texels;
                o.color = v.color * unity_SpriteColor;
                return o;
            }
            half Mask(float2 uv)
            {
                half a = SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_PointClamp, uv, 0).a;
                return all(uv >= 0) && all(uv < 1) ? step(.5, a) : 0;
            }
            half4 Frag(Output i) : SV_Target
            {
                float3 pixel = float3(_MainTex_TexelSize.xy * _Texels, 0);
                half edge = max(max(Mask(i.uv + pixel.xz), Mask(i.uv - pixel.xz)),
                                max(Mask(i.uv + pixel.zy), Mask(i.uv - pixel.zy)));
                return half4(i.color.rgb, i.color.a * edge * (1 - Mask(i.uv)));
            }
            ENDHLSL
        }
    }
}
