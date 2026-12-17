Shader "Cloudwake/Volumetric Cloud Sea"
{
    Properties
    {
        _NoiseVolume ("Tileable density noise", 3D) = "white" {}
        _CloudShadow ("Cloud shadow", Color) = (0.59,0.67,0.82,1)
        _CloudLight ("Cloud light", Color) = (1,0.970,0.955,1)
        _WaterDeep ("Water depth tint", Color) = (0.44,0.65,0.73,1)
        _WaterShallow ("Water surface tint", Color) = (0.72,0.88,0.85,1)
        _Coverage ("Density threshold", Range(0.20,0.72)) = 0.33
        _Opacity ("Optical density", Range(1,12)) = 8.3
        _Height ("Layer height", Range(0.5,3.5)) = 2.1
        _CloudScale ("Cloud size", Range(2,14)) = 6.0
        _Wind ("Wind X and Z", Vector) = (0.11,0.05,0,0)
        [IntRange] _Steps ("March steps", Range(12,40)) = 26
        [HideInInspector] _WakeField ("Wake field", 2D) = "black" {}
        [HideInInspector] _WakeBounds ("Wake center and inverse span", Vector) = (0,0,0,0)
        [HideInInspector] _Boat ("Boat position and heading", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" "RenderType"="Opaque" }
        Pass
        {
            Name "Cloud Sea"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE3D(_NoiseVolume); SAMPLER(sampler_NoiseVolume);
            TEXTURE2D(_WakeField); SAMPLER(sampler_WakeField);
            CBUFFER_START(UnityPerMaterial)
                half4 _CloudShadow, _CloudLight, _WaterDeep, _WaterShallow;
                float4 _Wind, _WakeBounds, _Boat;
                float _Coverage, _Opacity, _Height, _CloudScale, _Steps;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
            };

            Varyings Vertex(float3 positionOS : POSITION)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(positionOS);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                return output;
            }

            float4 Noise(float3 p)
            {
                return SAMPLE_TEXTURE3D_LOD(_NoiseVolume, sampler_NoiseVolume, p, 0);
            }

            float Density(float3 world, float time)
            {
                float h = world.y / _Height;
                float3 p = float3(world.x - _Wind.x * time, world.y * 1.10, world.z - _Wind.y * time);
                float3 uv = p / (_CloudScale * 6);
                float3 turned = float3(uv.x * 0.8 - uv.z * 0.6, uv.y, uv.x * 0.6 + uv.z * 0.8);
                float4 fine = Noise(turned * 1.76 + float3(0.39, 0.17, 0.52));
                float4 primary = Noise(uv + (fine.rgb - 0.5) * 0.037);
                float billows = primary.r * 0.49 + primary.g * 0.30 + fine.b * 0.21;
                float2 wakeOffset = (fine.rg - 0.5) * (0.32 + h * 0.35);
                float2 fieldUV = (world.xz + wakeOffset - _WakeBounds.xy) * _WakeBounds.z + 0.5;
                float edge = saturate((0.5 - max(abs(fieldUV.x - 0.5), abs(fieldUV.y - 0.5))) * 18);
                float2 wake = SAMPLE_TEXTURE2D_LOD(_WakeField, sampler_WakeField, fieldUV, 0).rg * edge;
                float vertical = 0.31 * pow(abs(h - 0.39) / 0.61, 1.9) + 0.17 * smoothstep(0.66, 1, h);
                float cleared = wake.x * 0.66;
                float packed = wake.y * smoothstep(0.27, 0.54, billows) * 0.09;
                float shape = billows - _Coverage - vertical - cleared + packed;
                return smoothstep(-0.018, 0.23, shape) * smoothstep(0, 0.11, h) * (1 - smoothstep(0.83, 1, h));
            }

            float3 Water(float2 p, float time)
            {
                float4 broad = Noise(float3(p.x * 0.026, 0.21, p.y * 0.026));
                float4 ripples = Noise(float3(p.x * 0.076 + time * 0.009, 0.7, p.y * 0.098 - time * 0.012));
                float basin = smoothstep(0.18, 0.79, broad.r * 0.78 + broad.g * 0.22);
                float wave = sin(p.x * 3.6 + p.y * 4.2 + ripples.g * 9 + time * 1.2)
                           + sin(p.y * 5.6 - p.x * 1.1 + ripples.b * 8 - time * 1.3);
                float sheen = smoothstep(1.38, 1.98, wave) * (0.018 + ripples.a * 0.045);
                float3 color = lerp(_WaterDeep.rgb, _WaterShallow.rgb, basin * 0.82 + ripples.r * 0.18);
                float2 offset = p - _Boat.xy + float2(0.10, -0.12);
                float2 heading = _Boat.zw;
                float2 across = float2(heading.y, -heading.x);
                float2 hull = float2(dot(offset, across) / 0.66, dot(offset, heading) / 1.4);
                float shadow = (1 - smoothstep(0.48, 1.41, length(hull))) * saturate(length(heading));
                return (color + sheen * float3(0.6,0.93,1)) * (1 - shadow * 0.28);
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                float3 towardsCamera = GetWorldSpaceNormalizeViewDir(input.positionWS);
                float distanceToTop = _Height / max(towardsCamera.y, 0.05);
                float3 marchTop = input.positionWS + towardsCamera * distanceToTop;
                float stepLength = distanceToTop / _Steps;
                float jitter = InterleavedGradientNoise(input.positionCS.xy, 0) * 0.75 + 0.12;
                float time = _Time.y;
                float visibility = 1;
                float3 scattered = 0;
                const float3 towardsSun = float3(-0.59, 0.68, 0.44);

                [loop] for (int i = 0; i < (int)_Steps; ++i)
                {
                    float3 samplePoint = marchTop - towardsCamera * ((i + jitter) * stepLength);
                    float density = Density(samplePoint, time);
                    if (density > 0.002)
                    {
                        float lightProbe = Density(samplePoint + towardsSun * 0.40, time);
                        float lightFar = Density(samplePoint + towardsSun * 0.92, time);
                        float sunlight = exp(-1.72 * (lightProbe * 0.61 + lightFar * 0.42 + density * 0.17));
                        float brightness = saturate(0.12 + sunlight * 0.86 + (density - lightProbe) * 0.10);
                        float3 lighting = lerp(_CloudShadow.rgb, _CloudLight.rgb, brightness);
                        float alpha = 1 - exp(-density * stepLength * _Opacity);
                        scattered += visibility * alpha * lighting;
                        visibility *= 1 - alpha;
                        if (visibility < 0.007) break;
                    }
                }
                return half4(scattered + visibility * Water(input.positionWS.xz, time), 1);
            }
            ENDHLSL
        }
    }
}
