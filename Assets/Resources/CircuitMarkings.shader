Shader "Apex/CircuitMarkings"
{
    Properties
    {
        _KerbWidth("Kerb width", Float) = 1.35
        _Pairs("Kerb pairs per metre", Float) = 0.25
        _Rubber("Rubber level", Range(0,1)) = 0
        _Water("Water film", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-50" "RenderType"="Transparent" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Offset -1, -1
            HLSLPROGRAM
            #pragma vertex MarkVertex
            #pragma fragment MarkFragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float _KerbWidth, _Pairs, _Rubber, _Water;
            CBUFFER_END
            struct Input { float4 pos : POSITION; float2 uv : TEXCOORD0; float4 road : TEXCOORD1; };
            struct Varying
            {
                float4 clipPos : SV_POSITION;
                float4 road : TEXCOORD0;
                float lateral : TEXCOORD1;
                float3 world : TEXCOORD2;
                half fog : TEXCOORD3;
            };
            Varying MarkVertex(Input i)
            {
                Varying o;
                o.world = TransformObjectToWorld(i.pos.xyz);
                o.clipPos = TransformWorldToHClip(o.world);
                o.fog = ComputeFogFactor(o.clipPos.z);
                o.lateral = i.uv.x * 4;
                o.road = i.road;
                return o;
            }
            half4 MarkFragment(Varying i) : SV_Target
            {
                float edge = i.road.x - abs(i.lateral);
                float side = i.road.z * sign(i.lateral);
                float aa = max(.012, fwidth(edge) * .6);
                float kerb = smoothstep(.32,.68,side);
                float border = lerp(.32, _KerbWidth + .13, kerb);
                float stripe = 1 - smoothstep(.082-aa,.082+aa,abs(edge-border));
                float blocks = kerb * (1 - smoothstep(_KerbWidth-aa,_KerbWidth+aa,edge));
                float wave = sin(i.road.w * _Pairs * 6.2831853);
                float red = smoothstep(-.09,.09,wave) * blocks;
                float groove = abs(i.lateral - i.road.y);
                float rubber = (1 - smoothstep(.10,.52,abs(groove-.81))) * (.12+.22*_Rubber)
                             + (1 - smoothstep(.6,1.95,groove)) * .092;
                float paint = saturate(stripe + blocks);
                float alpha = lerp(rubber * (1 - .65*_Water), .89 - .19*_Water, paint);
                float dist = distance(i.world, _WorldSpaceCameraPos);
                alpha *= 1 - smoothstep(170,310,dist);
                clip(alpha-.004);
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.world));
                half3 lighting = SampleSH(half3(0,1,0)) + sun.color * saturate(sun.direction.y) * sun.shadowAttenuation;
                half3 pigment = lerp(half3(.8,.82,.78),half3(.68,.022,.012),red);
                half3 rgb = lerp(half3(.004,.004,.005), pigment * (.10 + lighting * .69), paint);
                return half4(MixFog(rgb,i.fog),alpha);
            }
            ENDHLSL
        }
    }
}
