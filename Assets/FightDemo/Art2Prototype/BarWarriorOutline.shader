Shader "RhythmHunter/Bar/WarriorOutline"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        [ToggleUI] _OutlineEnabled ("Outline Enabled", Float) = 1
        [Enum(OnePixel,1,Thin,2,Medium,4,Thick,6,Custom,0)] _WidthPreset ("Outline Width (px)", Float) = 1
        [IntRange] _CustomWidth ("Custom Width (px)", Range(1, 7)) = 1
        _OutlineColor ("Outline Color", Color) = (0,0,0,1)
        [ToggleUI] _OutlineOnly ("Highlight only", Float) = 0
        _AlphaThreshold ("Alpha Threshold", Range(0.05,0.95)) = 0.5
        [ToggleUI] _PixelSnap ("Pixel Snap", Float) = 1
        _AmbientTint ("Hero Fill Tint", Color) = (1,.96,.94,1)
        _AmbientStrength ("Hero Fill", Range(0,1)) = .48
        _LightInfluence ("Room Light Influence", Range(0,2)) = .56
        [PerRendererData] _BarLightOrigin ("World Card Center And Scale", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "CanUseSpriteAtlas"="False" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            ZWrite Off
            ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _LIGHT_LAYERS
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/GlobalSamplers.hlsl"

            TEXTURE2D(_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float _OutlineEnabled, _WidthPreset, _CustomWidth, _AlphaThreshold, _PixelSnap;
                half4 _OutlineColor;
                float _OutlineOnly;
                half4 _AmbientTint;
                half _AmbientStrength, _LightInfluence;
                float4 _BarLightOrigin;
            CBUFFER_END
            #include "Art2Lighting.hlsl"

            struct Attributes
            {
                float3 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                float3 positionWS : TEXCOORD1;
                half3 vertexLight : TEXCOORD2;
            };
            Varyings Vert(Attributes v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                SetUpSpriteInstanceProperties();
                Varyings o;
                float3 local = UnityFlipSprite(v.positionOS, unity_SpriteProps.xy);
                o.positionCS = TransformObjectToHClip(local);
                // Use the upright card at the feet, independent of the artwork's anti-clipping offset.
                o.positionWS = _BarLightOrigin.w > 0 ? _BarLightOrigin.xyz + local * _BarLightOrigin.w
                                                     : TransformObjectToWorld(local);
                o.vertexLight = VertexLighting(o.positionWS, half3(0,.6,-.8));
                if (_PixelSnap > 0.5)
                {
                    // Move all four corners by the same offset so the quad never changes size.
                    float4 pivot = TransformObjectToHClip(float3(0,0,0));
                    float2 halfSize = _ScaledScreenParams.xy * 0.5;
                    float2 px = pivot.xy / pivot.w * halfSize;
                    o.positionCS.xy += (round(px) - px) / halfSize * o.positionCS.w;
                }
                o.uv = v.uv;
                o.color = v.color * unity_SpriteColor;
                return o;
            }

            half4 Artwork(float2 uv)
            {
                // Idle and Walk have different import filters. Use the same alpha silhouette for both.
                return SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_PointClamp, uv, 0);
            }
            half Neighbours(float2 uv, float2 x, float2 y)
            {
                half a = max(Artwork(uv + x).a, Artwork(uv - x).a);
                a = max(a, max(Artwork(uv + y).a, Artwork(uv - y).a));
                a = max(a, max(Artwork(uv + x + y).a, Artwork(uv - x - y).a));
                return max(a, max(Artwork(uv + x - y).a, Artwork(uv - x + y).a));
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float2 dx = ddx(i.uv), dy = ddy(i.uv);
                half4 sprite = Artwork(i.uv);
                if (_OutlineOnly > .5 && sprite.a >= _AlphaThreshold) discard;
                if (sprite.a > 0)
                    sprite.rgb *= Art2Light(half3(0,.6,-.8), i.positionWS, i.vertexLight,
                        GetNormalizedScreenSpaceUV(i.positionCS), .5h);
                if (_OutlineEnabled < 0.5)
                    return sprite * i.color;

                // Always fill the first pixel next to the silhouette, even for wider presets.
                int width = (int)clamp(round(_WidthPreset > 0 ? _WidthPreset : _CustomWidth), 1, 7);
                half a = Neighbours(i.uv, dx, dy);
                [loop] for (int r = 2; r <= width; ++r)
                    a = max(a, Neighbours(i.uv, dx * r, dy * r));
                half4 edge = half4(_OutlineColor.rgb, step(_AlphaThreshold, a) * _OutlineColor.a);
                half4 result = sprite.a >= _AlphaThreshold ? half4(sprite.rgb, 1) : edge;
                return result * i.color;
            }
            ENDHLSL
        }
    }
}
