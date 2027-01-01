Shader "Hidden/LocalFormula/RaceLighting"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        ZTest Always ZWrite Off Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
        #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

        TEXTURE3D(_CloudNoise);
        TEXTURE2D(_RoadData);
        TEXTURE2D(_RoadMirror);
        TEXTURE2D(_LightingDelta);
        float4 _RaceWeather; // water film, cloud cover, night, preset
        float4 _RacePlane;
        float4x4 _MirrorVP;
        float _HasMirror;
        float4 _LightSize;

        float RaceEyeDepth(float2 uv)
        {
            return LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
        }

        float3 AtDepth(float2 uv, float raw)
        {
            #if !UNITY_REVERSED_Z
                raw = lerp(UNITY_NEAR_CLIP_VALUE, 1, raw);
            #endif
            return ComputeWorldSpacePosition(uv, raw, UNITY_MATRIX_I_VP);
        }

        float3 RaceScene(float2 uv)
        {
            return SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv, 0).rgb;
        }

        // Test the road against scene depth, including on overpasses.
        struct RoadVertex { float4 positionCS : SV_POSITION; float3 normal : TEXCOORD0; };
        RoadVertex RoadVert(float3 pos : POSITION, float3 normal : NORMAL)
        {
            RoadVertex o;
            o.positionCS = TransformObjectToHClip(pos);
            o.normal = TransformObjectToWorldNormal(normal);
            return o;
        }
        float4 RoadFrag(RoadVertex input) : SV_Target
        {
            float2 uv = input.positionCS.xy * _LightSize.zw;
            float z = LinearEyeDepth(input.positionCS.z, _ZBufferParams);
            clip(.04 + z * .012 - abs(RaceEyeDepth(uv) - z));
            return float4(input.normal, z);
        }

        float RaceNoise(float3 p)
        {
            return SAMPLE_TEXTURE3D_LOD(_CloudNoise, sampler_LinearRepeat, p, 0).r;
        }

        float CloudDensity(float3 p)
        {
            float h = (p.y - 720) / 430;
            float profile = saturate(h * 6) * saturate((1 - h) * 3);
            float3 q = (p + float3(_Time.y * 7, 0, _Time.y * 2)) * float3(.00009, .00018, .00009);
            float n = RaceNoise(q) * .59 + RaceNoise(q * 2.17) * .28 + RaceNoise(q * 5.07) * .13;
            // Raise coverage at low angles without filling the clear-day sky.
            return profile * smoothstep(.608, .86, n + .44 * _RaceWeather.y);
        }

        float3 Clouds(float3 sky, float3 ray, float jitter)
        {
            if (ray.y < .025) return sky;
            float3 sun = _MainLightPosition.xyz;
            float nearT = max(0, (720 - _WorldSpaceCameraPos.y) / ray.y);
            int steps = _RaceWeather.w > 2 ? 20 : (_RaceWeather.w > 1 ? 13 : 8);
            float stride = (430 / max(.065, ray.y)) / steps;
            float trans = 1;
            float3 scatter = 0;
            float rim = pow(saturate(dot(sun, ray)), 10);
            float3 ambient = lerp(float3(.34,.43,.55), float3(.012,.02,.04), _RaceWeather.z);
            [loop] for (int i = 0; i < steps; i++)
            {
                float3 p = _WorldSpaceCameraPos + ray * (nearT + (i + jitter) * stride);
                float d = CloudDensity(p);
                if (d < .005) continue;
                float shade = CloudDensity(p + sun * 95);
                if (_RaceWeather.w > 1) shade += .50 * CloudDensity(p + sun * 222);
                float light = exp(-2.25 * shade);
                float alpha = 1 - exp(-d * stride * .011);
                float3 direct = _MainLightColor.rgb * light * (.54 + rim) * (1 - .91 * _RaceWeather.z);
                float altitude = saturate((p.y - 720) / 430);
                scatter += trans * alpha * (ambient * (.62 + .74 * altitude) + direct);
                trans *= 1 - alpha;
                if (trans < .025) break;
            }
            return lerp(sky, sky * trans + scatter, smoothstep(.025, .11, ray.y));
        }

        // Integrate scattering through the cascaded main-light shadow map.
        float3 LightShafts(float3 ray, float distanceWS, float jitter)
        {
            int steps = _RaceWeather.w > 2 ? 12 : (_RaceWeather.w > 1 ? 8 : 5);
            float stride = min(130, distanceWS) / steps;
            float sum = 0;
            [loop] for (int i = 0; i < steps; i++)
            {
                float3 p = _WorldSpaceCameraPos + ray * ((i + jitter) * stride);
                float visibility = MainLightRealtimeShadow(TransformWorldToShadowCoord(p));
                sum += lerp(visibility, 1, GetMainLightShadowFade(p));
            }
            float phase = .18 + .82 * pow(saturate(dot(_MainLightPosition.xyz, ray)), 6);
            return _MainLightColor.rgb * sum * stride * phase * (.00042 + .00032 * _RaceWeather.y);
        }

        // A single diffuse bounce from nearby visible surfaces.
        float3 Indirect(float2 uv, float3 pos, float3 n, float3 base, float eye)
        {
            float3 incoming = 0;
            float obstruction = 0;
            float2 radius = float2(UNITY_MATRIX_P._m00, abs(UNITY_MATRIX_P._m11)) * (.72 / max(2, eye));
            float2 dir = float2(1, 0);
            int count = _RaceWeather.w > 2 ? 10 : 6;
            [loop] for (int i = 0; i < count; i++)
            {
                dir = mul(float2x2(-.7374, -.6755, .6755, -.7374), dir);
                float2 q = uv + radius * dir * ((i + 1.0) / count);
                if (any(q <= 0) || any(q >= 1)) continue;
                float3 delta = AtDepth(q, SampleSceneDepth(q)) - pos;
                float r2 = dot(delta, delta);
                float cosine = saturate(dot(n, delta) * rsqrt(max(r2, .001)) - .065);
                float weight = cosine * saturate(1 - r2 / 9);
                incoming += min(RaceScene(q), 3) * weight;
                obstruction += weight;
            }
            float3 reflectance = saturate(sqrt(max(base, 0)) + .06);
            return (incoming * reflectance * .72 - base * obstruction * .52) / count;
        }

        float4 TraceReflection(float3 pos, float3 ray)
        {
            float previous = .04;
            int count = _RaceWeather.w > 2 ? 24 : 16;
            [loop] for (int i = 1; i <= count; i++)
            {
                float travel = .12 * i + .072 * i * i;
                float3 p = pos + ray * travel;
                float z = -TransformWorldToView(p).z;
                if (z < .1) break;
                float2 uv = ComputeNormalizedDeviceCoordinates(p, UNITY_MATRIX_VP);
                if (any(uv <= 0) || any(uv >= 1)) break;
                if (z > RaceEyeDepth(uv))
                {
                    float lo = previous, hi = travel;
                    [unroll] for (int j = 0; j < 4; j++)
                    {
                        float mid = .5 * (lo + hi);
                        p = pos + ray * mid;
                        uv = ComputeNormalizedDeviceCoordinates(p, UNITY_MATRIX_VP);
                        if (-TransformWorldToView(p).z > RaceEyeDepth(uv)) hi = mid;
                        else lo = mid;
                    }
                    p = pos + ray * hi;
                    uv = ComputeNormalizedDeviceCoordinates(p, UNITY_MATRIX_VP);
                    float gap = -TransformWorldToView(p).z - RaceEyeDepth(uv);
                    float2 edge = min(uv, 1 - uv);
                    float weight = saturate(min(edge.x, edge.y) * 14) *
                        saturate(1 - gap / (.32 + .022 * hi)) * smoothstep(.12, .55, hi);
                    return float4(RaceScene(uv), weight);
                }
                previous = travel;
            }
            return 0;
        }

        float3 WetRoad(float3 base, float3 p, float3 viewRay, float3 n, float eye)
        {
            float patches = RaceNoise(p * .009) * .6 + RaceNoise(p * .043) * .4;
            float film = smoothstep(.03, .94, _RaceWeather.x * (.55 + patches));
            // Small capillary ripples break up near reflections while keeping
            // distant painted lines and signs stable on shallow viewing rays.
            float2 ripple = float2(RaceNoise(p * .097), RaceNoise(p.zxy * .121)) - .5;
            n = normalize(n + float3(ripple.x, 0, ripple.y) * .038 * film * (1 - smoothstep(3, 24, eye)));
            float3 reflected = base;
            if (_HasMirror > .5)
            {
                float planeError = abs(dot(_RacePlane, float4(p, 1)));
                float2 uv = ComputeNormalizedDeviceCoordinates(p, _MirrorVP) + ripple * (.003 * film);
                float2 edge = min(uv, 1 - uv);
                float fade = saturate(1 - planeError * 2) * saturate(min(edge.x, edge.y) * 16);
                reflected = lerp(base, SAMPLE_TEXTURE2D_LOD(_RoadMirror, sampler_LinearClamp, uv, 0).rgb, fade);
            }
            float4 hit = TraceReflection(p + n * .044, reflect(viewRay, n));
            reflected = lerp(reflected, hit.rgb, hit.a);
            float fresnel = .035 + .52 * pow(1 - saturate(dot(-viewRay, n)), 5);
            return lerp(base, reflected, film * fresnel * (1 - smoothstep(38, 88, eye)));
        }

        float4 Integrate(Varyings input) : SV_Target
        {
            float2 uv = input.texcoord;
            float raw = SampleSceneDepth(uv);
            float eye = LinearEyeDepth(raw, _ZBufferParams);
            float3 pos = AtDepth(uv, raw);
            float3 v = pos - _WorldSpaceCameraPos;
            float3 ray = normalize(v);
            float3 n = SafeNormalize(cross(ddy(pos), ddx(pos)));
            if (dot(n, ray) > 0) n = -n;
            float jitter = frac(52.982 * frac(dot(input.positionCS.xy, float2(.06711, .005837))));
            float3 original = RaceScene(uv);
            float3 color = original;
            if (eye > _ProjectionParams.z * .995)
                color = Clouds(original, ray, jitter);
            else if (_RaceWeather.w > 1)
            {
                if (eye < 42)
                    color += Indirect(uv, pos, n, original, eye) * (1 - smoothstep(24, 42, eye));
                if (_RaceWeather.x > .01 && eye < 88)
                {
                    float4 road = SAMPLE_TEXTURE2D_LOD(_RoadData, sampler_PointClamp, uv, 0);
                    if (road.w > 0 && abs(road.w - eye) < .04 + eye * .012)
                        color = WetRoad(color, pos, ray, normalize(road.xyz), eye);
                }
            }
            color += LightShafts(ray, length(v), jitter);
            return float4(color - original, eye);
        }

        // Depth-aware upsample keeps cloud edges off wings and reflections off tyres.
        float4 Composite(Varyings input) : SV_Target
        {
            float2 uv = input.texcoord;
            float eye = RaceEyeDepth(uv);
            float2 coord = uv * _LightSize.xy - .5;
            float2 blend = frac(coord);
            float4 result = 0;
            [unroll] for (int i = 0; i < 4; i++)
            {
                float2 offset = float2(i & 1, i >> 1);
                float2 q = (floor(coord) + offset + .5) * _LightSize.zw;
                float4 sampleLight = SAMPLE_TEXTURE2D_LOD(_LightingDelta, sampler_PointClamp, q, 0);
                float2 w = lerp(1 - blend, blend, offset);
                float weight = w.x * w.y * saturate(1 - abs(sampleLight.a - eye) / (.15 + eye * .16));
                result += float4(sampleLight.rgb, 1) * weight;
            }
            return float4(max(0, RaceScene(uv) + result.rgb / max(.1, result.a)), 1);
        }
        ENDHLSL

        Pass
        {
            Name "Asphalt"
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex RoadVert
            #pragma fragment RoadFrag
            ENDHLSL
        }
        Pass
        {
            Name "Race lighting"
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Integrate
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            ENDHLSL
        }
        Pass
        {
            Name "Depth aware composite"
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Composite
            ENDHLSL
        }
    }
    FallBack Off
}
