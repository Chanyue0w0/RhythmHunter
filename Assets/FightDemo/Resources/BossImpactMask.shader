Shader "RhythmHunter/BossImpactMask"
{
    Properties { [PerRendererData] _MainTex ("Sprite", 2D) = "white" {} }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "CanUseSpriteAtlas"="True" }
        Cull Off ZWrite Off ZTest Always Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma editor_sync_compilation
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            struct Output { float4 position:SV_POSITION; float2 uv:TEXCOORD0; fixed4 tint:COLOR; };
            Output vert(appdata_full v)
            {
                Output o;
                o.position=UnityObjectToClipPos(v.vertex);
                o.uv=v.texcoord.xy;
                o.tint=v.color;
                return o;
            }
            fixed4 frag(Output i):SV_Target
            {
                return fixed4(i.tint.rgb,i.tint.a*tex2D(_MainTex,i.uv).a);
            }
            ENDCG
        }
    }
}
