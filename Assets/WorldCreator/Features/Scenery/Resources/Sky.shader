// Gradient sky, low sun, slow flat clouds, and layers of far ridges standing in mist.
Shader "WorldCreator/Sky"
{
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Atmosphere.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 dir : TEXCOORD0;
            };

            Varyings Vert(float4 positionOS : POSITION)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(positionOS.xyz);
                o.dir = positionOS.xyz;
                return o;
            }

            // Ridge height around the horizon. Sampled on a circle so there is no seam.
            float Ridge(float2 flat, float freq, float seed)
            {
                float n = Fbm2(flat * freq + seed);
                float peaks = 1.0 - abs(Noise2(flat * freq * 2.3 + seed * 3.1) * 2.0 - 1.0);
                return n * 0.75 + peaks * 0.35 - 0.5;
            }

            float4 Frag(Varyings i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float2 flat = normalize(d.xz + 1e-5);
                float3 sunDir = normalize(_SunDirection.xyz);

                float3 haze = HazeColor(d);
                float3 col = lerp(haze, _SkyMid.rgb, smoothstep(0.0, 0.2, d.y));
                col = lerp(col, _SkyTop.rgb, smoothstep(0.12, 0.65, d.y));

                float toSun = saturate(dot(d, sunDir));
                float warmSide = saturate(dot(flat, normalize(sunDir.xz)) * 0.5 + 0.5);
                col = lerp(col, _SkyHorizon.rgb * 1.2, pow(warmSide, 6.0) * smoothstep(0.55, -0.02, d.y) * 0.8);
                col += _SunColor.rgb * (pow(toSun, 6.0) * 0.3 + pow(toSun, 90.0) * 0.35);
                col = lerp(col, float3(1.6, 1.25, 0.8), smoothstep(0.99935, 0.99965, toSun));

                // Clouds: a flat layer overhead, drifting slowly.
                float2 cuv = d.xz / (max(d.y, 0.0) + 0.16) * float2(0.9, 1.7) + _Time.y * float2(0.006, 0.0015);
                float n = Fbm2(cuv) + (Noise2(cuv * 7.0) - 0.5) * 0.07;
                float cloud = smoothstep(0.50, 0.60, n) * smoothstep(0.015, 0.13, d.y);
                float under = smoothstep(0.50, 0.66, Fbm2(cuv + float2(0.0, 0.12)));
                float3 cloudLit = lerp(float3(1.0, 0.74, 0.66), _SkyHorizon.rgb * 1.15, pow(toSun, 3.0));
                float3 cloudShade = lerp(_SkyMid.rgb, _SkyTop.rgb, 0.45);
                col = lerp(col, lerp(cloudLit, cloudShade, under * 0.75), cloud * 0.88);

                // Ridges, far to near: each darker and lower than the one behind it.
                float3 ridgeInk = float3(0.07, 0.035, 0.085);
                float far = 0.035 + Ridge(flat, 3.0, 2.0) * 0.14;
                float3 layer = lerp(lerp(haze, ridgeInk, 0.22), haze, smoothstep(0.04, -0.07, d.y) * 0.7);
                col = lerp(col, layer, smoothstep(0.0015, -0.0015, d.y - far));

                float mid = -0.035 + Ridge(flat, 5.0, 11.0) * 0.12;
                layer = lerp(lerp(haze, ridgeInk, 0.45), haze, smoothstep(-0.03, -0.14, d.y) * 0.65);
                col = lerp(col, layer, smoothstep(0.0015, -0.0015, d.y - mid));

                float angle = atan2(d.x, d.z) / 6.2831853; // whole teeth per turn, so no seam
                float tooth = abs(frac(angle * 600.0 + Noise2(flat * 40.0 + 0.5) * 1.5) - 0.5) * 2.0;
                float wood = smoothstep(0.35, 0.65, Noise2(flat * 9.0 + 5.0));
                float near = -0.13 + Ridge(flat, 4.0, 27.0) * 0.12 + (1.0 - tooth) * 0.016 * wood;
                layer = lerp(lerp(haze, ridgeInk, 0.66), _Mist.rgb, smoothstep(-0.11, -0.28, d.y) * 0.9);
                col = lerp(col, layer, smoothstep(0.0015, -0.0015, d.y - near));

                // Below everything: a slow sea of cloud in the valley.
                float2 suv = d.xz / (max(-d.y, 0.0) + 0.12) * 0.8 - _Time.y * 0.004;
                float sea = smoothstep(0.42, 0.68, Fbm2(suv)) * smoothstep(-0.2, -0.45, d.y);
                col = lerp(col, _Mist.rgb, smoothstep(-0.18, -0.4, d.y));
                col = lerp(col, lerp(_Mist.rgb, float3(1.0, 0.72, 0.6), 0.55), sea * 0.8);

                return float4(col, 1);
            }
            ENDHLSL
        }
    }
}
