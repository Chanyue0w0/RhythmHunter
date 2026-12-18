Shader "RhythmHunter/Fight/DamageNumberUnlit"
{
    Properties
    {
        [PerRendererData] _PopupGold ("Counter gold", Float) = 0
        [PerRendererData] _PopupOpacity ("Popup Opacity", Range(0,1)) = 1
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "CanUseSpriteAtlas"="True" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            ZWrite Off
            ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float _PopupOpacity, _PopupGold;
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            struct Attributes { float3 positionOS : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                half4 color = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv) * input.color;
                // The digit art has a baked red fill. Remap its intensity while preserving the black outline.
                half value = max(color.r, max(color.g, color.b));
                color.rgb = lerp(color.rgb, half3(1, .69, .08) * saturate(value * 1.8), _PopupGold);
                color.a *= _PopupOpacity;
                return color;
            }
            ENDHLSL
        }
    }
}
