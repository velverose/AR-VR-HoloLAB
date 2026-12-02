Shader "ARLab3D/URP_LaserCutaway"
{
    // Студийный PBR-подобный шейдер AR Lab 3D:
    //  - живой лазерный срез (_SliceEnabled / _SlicePlane задаются глобально из LaserCutawayController)
    //  - тени от основного света (прием и отбрасывание)
    //  - отражение «студийного» окружения, френель, лаковый слой (clearcoat)
    //  - процедурные узоры: 1 шлифованный металл, 2 карбон, 3 цвета побежалости, 4 живая ткань
    Properties
    {
        _BaseColor ("Base Color", Color) = (0.85, 0.88, 0.92, 1)
        _BaseMap ("Albedo Texture", 2D) = "white" {}
        _Metallic ("Metallic", Range(0,1)) = 0.5
        _Smoothness ("Smoothness", Range(0,1)) = 0.78
        _EmissionColor ("Emission Color", Color) = (0, 0, 0, 1)
        _Clearcoat ("Clearcoat", Range(0,1)) = 0
        _Pattern ("Pattern (0 none,1 brushed,2 carbon,3 heat,4 organic)", Float) = 0
        _PatternScale ("Pattern Scale", Float) = 10
        _InteriorColor ("Interior (back face) Color", Color) = (0, 0, 0, 0)
        _CutEdgeColor ("Laser Cut Glow Color", Color) = (0.96, 0.25, 0.37, 1)
        _CutEdgeWidth ("Laser Cut Edge Width", Range(0.001, 0.08)) = 0.012
        _SliceImmune ("Ignore Slice (pedestal)", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            float4 _BaseColor;
            float _Metallic;
            float _Smoothness;
            float4 _EmissionColor;
            float _Clearcoat;
            float _Pattern;
            float _PatternScale;
            float4 _InteriorColor;
            float4 _CutEdgeColor;
            float _CutEdgeWidth;
            float _SliceImmune;
        CBUFFER_END

        // Глобальные параметры среза
        float _SliceEnabled;
        float4 _SlicePlane;

        float SliceDistance(float3 positionWS)
        {
            return dot(positionWS, _SlicePlane.xyz) - _SlicePlane.w;
        }

        bool SliceActive()
        {
            return _SliceEnabled > 0.5 && _SliceImmune < 0.5;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 positionWS  : TEXCOORD0;
                float3 normalWS    : TEXCOORD1;
                float2 uv          : TEXCOORD2;
                float3 positionOS  : TEXCOORD3;
            };

            float Hash31(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            float ValueNoise(float3 p)
            {
                float3 i = floor(p);
                float3 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float n000 = Hash31(i);
                float n100 = Hash31(i + float3(1, 0, 0));
                float n010 = Hash31(i + float3(0, 1, 0));
                float n110 = Hash31(i + float3(1, 1, 0));
                float n001 = Hash31(i + float3(0, 0, 1));
                float n101 = Hash31(i + float3(1, 0, 1));
                float n011 = Hash31(i + float3(0, 1, 1));
                float n111 = Hash31(i + float3(1, 1, 1));
                float x00 = lerp(n000, n100, f.x);
                float x10 = lerp(n010, n110, f.x);
                float x01 = lerp(n001, n101, f.x);
                float x11 = lerp(n011, n111, f.x);
                return lerp(lerp(x00, x10, f.y), lerp(x01, x11, f.y), f.z);
            }

            float Fbm(float3 p)
            {
                return ValueNoise(p) * 0.55 + ValueNoise(p * 2.13) * 0.30 + ValueNoise(p * 4.37) * 0.15;
            }

            float3 StudioEnvironment(float3 dir, float smoothness)
            {
                // мягкий градиент «пол-небо» + два софтбокса, как в студии предметной съемки
                float3 sky = float3(0.55, 0.64, 0.78);
                float3 horizon = float3(0.20, 0.24, 0.32);
                float3 ground = float3(0.05, 0.06, 0.08);
                float3 env = dir.y > 0 ? lerp(horizon, sky, saturate(dir.y * 1.4)) : lerp(horizon, ground, saturate(-dir.y * 2.5));
                float sharp = lerp(6.0, 90.0, smoothness);
                env += pow(saturate(dot(dir, normalize(float3(-0.45, 0.75, -0.50)))), sharp) * 2.6;
                env += pow(saturate(dot(dir, normalize(float3(0.80, 0.25, -0.35)))), sharp * 0.7) * 1.1 * float3(0.75, 0.85, 1.0);
                return env;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionHCS = TransformWorldToHClip(OUT.positionWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.positionOS = IN.positionOS.xyz;
                return OUT;
            }

            half4 frag(Varyings IN, bool isFrontFace : SV_IsFrontFace) : SV_Target
            {
                float distToPlane = SliceDistance(IN.positionWS);
                if (SliceActive()) clip(distToPlane);

                float3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv).rgb * _BaseColor.rgb;
                float smooth = _Smoothness;
                float3 N = normalize(isFrontFace ? IN.normalWS : -IN.normalWS);
                float3 p = IN.positionOS * _PatternScale;

                if (_Pattern > 0.5 && _Pattern < 1.5) // шлифованный металл: тонкие продольные риски
                {
                    float streak = ValueNoise(float3(p.x * 0.15, p.y * 22.0, p.z * 22.0));
                    albedo *= 0.86 + 0.24 * streak;
                    smooth = saturate(smooth - 0.10 * streak);
                }
                else if (_Pattern > 1.5 && _Pattern < 2.5) // карбоновое плетение
                {
                    float2 c = float2(p.x + p.z, p.y + 0.5 * p.z);
                    float2 cell = frac(c);
                    float checker = step(0.5, frac(floor(c.x) * 0.5 + floor(c.y) * 0.5));
                    float weave = checker > 0.5 ? cell.x : cell.y;
                    float shade = 0.62 + 0.55 * sin(weave * 3.14159);
                    albedo *= shade;
                    smooth = saturate(smooth + 0.08 * (shade - 0.8));
                }
                else if (_Pattern > 2.5 && _Pattern < 3.5) // цвета побежалости (нагретый металл)
                {
                    float t = frac(IN.positionOS.x * 0.9 + 0.5 + ValueNoise(p * 0.6) * 0.15);
                    float3 gold = float3(0.95, 0.72, 0.35);
                    float3 purple = float3(0.55, 0.32, 0.70);
                    float3 blue = float3(0.30, 0.52, 0.85);
                    float3 tint = t < 0.5 ? lerp(gold, purple, t * 2.0) : lerp(purple, blue, (t - 0.5) * 2.0);
                    albedo *= tint * 1.15;
                }
                else if (_Pattern > 3.5) // живая ткань: бугристая поверхность, прожилки, влажный блеск
                {
                    float n = Fbm(p);
                    const float e = 0.08;
                    float3 g = float3(Fbm(p + float3(e, 0, 0)) - n, Fbm(p + float3(0, e, 0)) - n, Fbm(p + float3(0, 0, e)) - n) / e;
                    float3 gWS = TransformObjectToWorldDir(g, false);
                    N = normalize(N - gWS * 0.035);
                    float vein = smoothstep(0.035, 0.0, abs(ValueNoise(p * 0.5) - 0.5));
                    albedo *= (0.78 + 0.42 * n);
                    albedo = lerp(albedo, albedo * float3(0.55, 0.45, 0.9), vein * 0.5);
                }

                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                float atten = mainLight.shadowAttenuation * mainLight.distanceAttenuation;
                float3 L = normalize(mainLight.direction);
                float3 V = normalize(GetWorldSpaceViewDir(IN.positionWS));
                float3 H = normalize(L + V);

                float NdotL = saturate(dot(N, L));
                float wrap = saturate((dot(N, L) + 0.3) / 1.3);
                float NdotH = saturate(dot(N, H));
                float NdotV = saturate(dot(N, V));

                float3 F0 = lerp(float3(0.04, 0.04, 0.04), albedo, _Metallic);
                float fres = pow(1.0 - NdotV, 5.0);
                float3 F = F0 + (1.0 - F0) * fres * smooth;

                float specPow = exp2(smooth * 10.0 + 1.0);
                float3 directSpec = F * pow(NdotH, specPow) * ((specPow + 8.0) / 25.13) * NdotL * atten;

                float3 skyAmb = float3(0.30, 0.35, 0.46);
                float3 groundAmb = float3(0.10, 0.09, 0.10);
                float3 ambient = lerp(groundAmb, skyAmb, N.y * 0.5 + 0.5);

                float3 diffuse = albedo * (1.0 - _Metallic * 0.9) * (mainLight.color * wrap * atten + ambient);

                float3 R = reflect(-V, N);
                float3 env = StudioEnvironment(R, smooth);
                float3 envSpec = env * F * lerp(0.08, 1.0, smooth);

                float cc = _Clearcoat * (0.04 + 0.96 * fres);
                float3 clearcoat = cc * StudioEnvironment(R, 0.95) + _Clearcoat * pow(NdotH, 512.0) * mainLight.color * atten * 1.5;

                float3 color = diffuse + directSpec * mainLight.color + envSpec + clearcoat + _EmissionColor.rgb;

                if (SliceActive() && distToPlane < _CutEdgeWidth)
                    return half4(_CutEdgeColor.rgb * 1.85, 1.0);

                if (!isFrontFace)
                {
                    // внутренняя стенка полости (видна при срезе)
                    color = _InteriorColor.a > 0.01
                        ? _InteriorColor.rgb * (0.35 + 0.65 * wrap) + _EmissionColor.rgb * 0.5
                        : color * 0.45;
                }

                return half4(color, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Off

            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct ShadowAttributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct ShadowVaryings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
            };

            ShadowVaryings ShadowVert(ShadowAttributes IN)
            {
                ShadowVaryings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 nWS = TransformObjectToWorldNormal(IN.normalOS);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDir = normalize(_LightPosition - posWS);
            #else
                float3 lightDir = _LightDirection;
            #endif
                float4 cs = TransformWorldToHClip(ApplyShadowBias(posWS, nWS, lightDir));
            #if UNITY_REVERSED_Z
                cs.z = min(cs.z, UNITY_NEAR_CLIP_VALUE);
            #else
                cs.z = max(cs.z, UNITY_NEAR_CLIP_VALUE);
            #endif
                OUT.positionCS = cs;
                OUT.positionWS = posWS;
                return OUT;
            }

            half4 ShadowFrag(ShadowVaryings IN) : SV_Target
            {
                if (SliceActive()) clip(SliceDistance(IN.positionWS));
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Off

            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag

            struct DepthAttributes { float4 positionOS : POSITION; };
            struct DepthVaryings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; };

            DepthVaryings DepthVert(DepthAttributes IN)
            {
                DepthVaryings OUT;
                OUT.positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionCS = TransformWorldToHClip(OUT.positionWS);
                return OUT;
            }

            half4 DepthFrag(DepthVaryings IN) : SV_Target
            {
                if (SliceActive()) clip(SliceDistance(IN.positionWS));
                return 0;
            }
            ENDHLSL
        }
    }
    FallBack Off
}
