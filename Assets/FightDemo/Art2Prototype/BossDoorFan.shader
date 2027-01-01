Shader "RhythmHunter/Art2/BossDoorFan"
{
    Properties { [HDR] _Color ("Light Color", Color) = (1,0.8,0.4,1) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-10" "RenderType"="Transparent" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend One One
            ZWrite Off
            ZTest LEqual
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half4 _Color;
            float4 _DoorLightPosition, _DoorLightForward, _DoorCone, _FireMotion;
            // Start/end width, revealed length, edge feather. Zero keeps entrance lighting unchanged.
            float4 _ChartGeometry, _LaneEdges, _LanePulse, _LaneGold;
            float _GoldSweep;
            float4 _ChargeRibbon;
            float4 _BeatGuides, _OccupiedGuides, _BeatLamps;
            CBUFFER_END
            struct A { float3 positionOS:POSITION; float2 uv:TEXCOORD0; };
            struct V { float4 positionCS:SV_POSITION; float2 uv:TEXCOORD0; float3 positionWS:TEXCOORD1; float2 chartPosition:TEXCOORD2; };
            V Vert(A i) { V o; o.positionWS=TransformObjectToWorld(i.positionOS); o.positionCS=TransformWorldToHClip(o.positionWS); o.uv=i.uv; o.chartPosition=i.positionOS.xz; return o; }
            half4 Frag(V i):SV_Target
            {
                float2 uv=i.uv;
                float feather=.1;
                if(_ChartGeometry.z>0)
                {
                    // Reconstruct across the trapezoid, rather than interpolating square UVs
                    // independently on its two triangles (which stretches the two edges unequally).
                    uv.y=saturate(i.chartPosition.y/_ChartGeometry.z);
                    float width=max(.001,lerp(_ChartGeometry.x,_ChartGeometry.y,uv.y));
                    uv.x=.5+i.chartPosition.x/width;
                    feather=max(.001,_ChartGeometry.w);
                }
                float edges=smoothstep(0,feather,uv.x)*smoothstep(0,feather,1-uv.x);
                float endFade=1-smoothstep(.6,1,uv.y);
                float weight=edges*endFade;
                if(_DoorCone.w>.5)
                {
                    float3 ray=i.positionWS-_DoorLightPosition.xyz;
                    float distanceToLight=max(length(ray),.001);
                    weight=smoothstep(_DoorCone.y,_DoorCone.z,dot(ray/distanceToLight,_DoorLightForward.xyz));
                    weight*=1-smoothstep(_DoorCone.x*.7,_DoorCone.x,distanceToLight);
                }
                // Optional gentle travelling illumination; zero by default for the entrance light.
                float ripple=.5+.25*sin(uv.y*17-uv.x*9-_FireMotion.x*2.1)
                    +.25*sin(uv.y*31+uv.x*15-_FireMotion.x*3.7);
                weight*=1-_FireMotion.y*ripple;
                half shadow=1;
                #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData=(InputData)0;
                inputData.positionWS=i.positionWS;
                inputData.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.positionCS);
                uint count=GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    #if USE_CLUSTER_LIGHT_LOOP
                        int index=lightIndex;
                    #else
                        int index=GetPerObjectLightIndex(lightIndex);
                    #endif
                    #if USE_STRUCTURED_BUFFER_FOR_LIGHT_DATA
                        float3 lightPosition=_AdditionalLightsBuffer[index].position.xyz;
                    #else
                        float3 lightPosition=_AdditionalLightsPosition[index].xyz;
                    #endif
                    if(dot(lightPosition-_DoorLightPosition.xyz,lightPosition-_DoorLightPosition.xyz)<.0001)
                    {
                        Light light=GetAdditionalLight(lightIndex,i.positionWS,half4(1,1,1,1));
                        shadow=light.shadowAttenuation;
                    }
                LIGHT_LOOP_END
                #endif
                float2 split=lerp(_LaneEdges.xy,_LaneEdges.zw,uv.y);
                float pulse=i.chartPosition.x<split.x ? _LanePulse.x :
                    (i.chartPosition.x<split.y ? _LanePulse.y : _LanePulse.z);
                half3 color=(_Color.rgb*shadow+_LaneGold.rgb*pulse)*weight;
                if (_BeatGuides.z>0)
                {
                    // Sample curvature once per dash for square, stepped pixel edges.
                    float2 p=i.chartPosition;
                    float dash=abs(p.x)/.24;
                    float x=(floor(dash)+.5)*.24;
                    float spacing=max(.001,_BeatGuides.x/_BeatGuides.w);
                    float depth=p.y+_BeatGuides.y*x*x;
                    // Clip the two-tone field to the same curved guides as the impact.
                    if (_ChargeRibbon.w > 0)
                    {
                        float travel = depth / max(.001, _BeatGuides.x);
                        float inside = step(_ChargeRibbon.y,travel) * step(travel,_ChargeRibbon.x);
                        float side = min(uv.x,1-uv.x);
                        float rail = 1-step(.016,side);
                        float tail = step(.001,_ChargeRibbon.y)*(1-step(.012,abs(travel-_ChargeRibbon.y)));
                        float intensity = 1 + _ChargeRibbon.z*.35*_BeatLamps.x;
                        // W stores 1 + gold leading edge, reserving zero for an inactive ribbon.
                        float finalBeat = step(travel, _ChargeRibbon.w-1);
                        half3 redField = color*half3(.83,.32,.39)+half3(.26,.008,.02)*weight;
                        half3 goldField = color*half3(.92,.58,.13)+half3(.56,.25,.003)*weight;
                        color = lerp(color,lerp(redField,goldField,finalBeat),inside);
                        color += lerp(half3(.78,.045,.025),half3(1,.66,.035),finalBeat)*max(rail,tail)*inside*intensity;
                    }
                    float row=clamp(round(depth/spacing),1,_BeatGuides.w);
                    float guard=step(_BeatGuides.w-.5,row);
                    float aa=max(.001,fwidth(p.y)*.5);
                    float thickness=lerp(.041,.064,guard);
                    float stroke=1-smoothstep(thickness-aa,thickness+aa,abs(depth-row*spacing));
                    float mask=step(abs(frac(dash)-.5),.32)*smoothstep(0,.045,min(uv.x,1-uv.x));
                    int lane=p.x<split.x ? 0 : (p.x<split.y ? 1 : 2);
                    float lit=((int)_OccupiedGuides[lane] & (1 << ((int)row-1))) != 0 ? 1 : 0;
                    half3 guide=lerp(half3(.36,.29,.22),half3(.84,.73,.56),lit);
                    color+=lerp(guide,half3(1,.52,.085),guard)*stroke*mask*_BeatGuides.z;
                    // Small stepped lamps sit at the two ends of each guide, outside the falling notes.
                    float edgeDistance=min(uv.x,1-uv.x)*lerp(_ChartGeometry.x,_ChartGeometry.y,uv.y);
                    float2 cell=floor(abs(float2(edgeDistance-.12,depth-row*spacing))/float2(.037,.059));
                    float lamp=cell.x+cell.y;
                    float radius=1+floor(_BeatLamps.x*1.99);
                    float3 lampColor=lerp(float3(.98,.53,.13),float3(.32,.85,1),_BeatLamps.z);
                    color+=lampColor*step(lamp,radius)*(.27+.95*_BeatLamps.x+.22*_BeatLamps.w)
                        *_BeatLamps.y*_BeatGuides.z;
                    // Local Z starts at the boss. Sweep back from the guard line.
                    float front = (1 - _GoldSweep) * (_BeatGuides.x + .6) - .3;
                    float gold = smoothstep(front-.13,front+.13,i.chartPosition.y);
                    color = lerp(color, color.r * half3(.8,.45,.08) + half3(.33,.145,.016)*weight + _LaneGold.rgb*pulse*weight, gold * step(.001,_GoldSweep));
                    color += half3(1,.64,.15)*saturate(1-abs(i.chartPosition.y-front)*4)*weight*step(.001,_GoldSweep);
                    color+=half3(.045,.19,.24)*_BeatLamps.z*weight;
                }
                return half4(color,0);
            }
            ENDHLSL
        }
    }
}
