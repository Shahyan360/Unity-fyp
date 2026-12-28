// A soft painted sky for Lumen's worlds: a zenith-to-horizon gradient, a warm sun glow,
// and slowly drifting procedural clouds lit from the sun's side. Used as the skybox.
Shader "Lumen/Sky"
{
    Properties
    {
        _ZenithColor ("Zenith", Color) = (0.27, 0.48, 0.78, 1)
        _HorizonColor ("Horizon", Color) = (0.86, 0.90, 0.94, 1)
        _GroundColor ("Below horizon", Color) = (0.62, 0.60, 0.56, 1)
        _HorizonSoftness ("Horizon softness", Range(0.05, 1.5)) = 0.45
        _SunDirection ("Sun direction", Vector) = (0.35, 0.32, 0.88, 0)
        _SunColor ("Sun", Color) = (1.0, 0.86, 0.66, 1)
        _SunGlow ("Sun glow", Range(0, 2)) = 0.55
        _SunDisc ("Sun disc", Range(0, 4)) = 1.4
        _CloudColor ("Cloud light", Color) = (1, 1, 1, 1)
        _CloudShade ("Cloud shade", Color) = (0.72, 0.76, 0.84, 1)
        _CloudCover ("Cloud cover", Range(0, 1)) = 0.45
        _CloudSoftness ("Cloud softness", Range(0.02, 0.6)) = 0.22
        _CloudScale ("Cloud scale", Float) = 0.9
        _CloudSpeed ("Cloud drift", Float) = 0.004
        _CloudHeight ("Cloud fade above horizon", Range(0.01, 0.5)) = 0.08
        _Exposure ("Exposure", Range(0.2, 3)) = 1
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
            half4 _ZenithColor, _HorizonColor, _GroundColor, _SunColor, _CloudColor, _CloudShade;
            float4 _SunDirection;
            half _HorizonSoftness, _SunGlow, _SunDisc, _CloudCover, _CloudSoftness, _CloudHeight, _Exposure;
            float _CloudScale, _CloudSpeed;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 direction : TEXCOORD0; };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.direction = input.positionOS.xyz;
                return output;
            }

            float hash(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(hash(i), hash(i + float2(1, 0)), u.x), lerp(hash(i + float2(0, 1)), hash(i + float2(1, 1)), u.x), u.y);
            }
            float fbm(float2 p)
            {
                float value = 0, amplitude = .5;
                [unroll] for (int i = 0; i < 5; i++) { value += amplitude * noise(p); p = p * 2.03 + float2(17.1, 9.2); amplitude *= .5; }
                return value;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float3 d = normalize(input.direction);
                float3 sun = normalize(_SunDirection.xyz);
                float up = d.y;
                float above = saturate(up);
                half3 sky = lerp(_HorizonColor.rgb, _ZenithColor.rgb, pow(above, _HorizonSoftness));
                sky = lerp(sky, _GroundColor.rgb, smoothstep(0.0, -0.08, up));
                float mu = saturate(dot(d, sun));
                // Warm haze near the sun and along the horizon on its side.
                sky += _SunColor.rgb * (_SunGlow * (pow(mu, 6.0) * .55 + pow(mu, 48.0) * .45) + _SunDisc * smoothstep(.9994, .9998, mu));
                sky += _SunColor.rgb * .18 * _SunGlow * pow(1 - above, 4) * (.4 + .6 * pow(mu, 2.0));

                if (up > 0.0 && _CloudCover > 0.001)
                {
                    // Clouds on a flat layer overhead, thinning toward the horizon.
                    float2 uv = d.xz / (up + .18) * _CloudScale + _Time.y * _CloudSpeed * float2(1, .35);
                    float shape = fbm(uv * 1.6);
                    float detail = fbm(uv * 5.1 + 3.7);
                    float density = shape * .78 + detail * .22;
                    float threshold = 1 - _CloudCover;
                    float coverage = smoothstep(threshold, threshold + _CloudSoftness, density);
                    coverage *= smoothstep(0.0, _CloudHeight, up);
                    // Lit edge toward the sun, cooler shade underneath.
                    float lit = saturate(.45 + (fbm(uv * 1.6 + sun.xz * .25) - shape) * 6.0);
                    half3 cloud = lerp(_CloudShade.rgb, _CloudColor.rgb, lit);
                    cloud += _SunColor.rgb * pow(mu, 8.0) * .35;
                    sky = lerp(sky, cloud, coverage * .92);
                }
                return half4(sky * _Exposure, 1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
