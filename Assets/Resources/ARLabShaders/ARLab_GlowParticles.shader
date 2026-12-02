Shader "ARLab3D/GlowParticles"
{
    // Облака светящихся точек (квантовые облака |psi|^2, потоки воздуха, газа и крови).
    // Каждая точка — квадрат из 4 вершин с общим центром; вершинный шейдер разворачивает его к камере.
    // uv  = угол квадрата (-1..1); uv2.x = фаза мерцания; uv2.y = позиция в потоке (0..1).
    Properties
    {
        _Color ("Color", Color) = (0.22, 0.74, 0.97, 1)
        _Intensity ("Intensity", Float) = 1
        _Size ("Point Size", Float) = 0.05
        _Twinkle ("Twinkle", Range(0,1)) = 0.4
        _FlowAxis ("Flow Axis", Vector) = (1, 0, 0, 0)
        _FlowStart ("Flow Start", Float) = 0
        _FlowEnd ("Flow End", Float) = 1
        _FlowSpeed ("Flow Speed (cycles/sec)", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }

        Pass
        {
            Name "GlowParticles"
            Tags { "LightMode"="UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float _Intensity;
                float _Size;
                float _Twinkle;
                float4 _FlowAxis;
                float _FlowStart;
                float _FlowEnd;
                float _FlowSpeed;
            CBUFFER_END

            float _SliceEnabled;
            float4 _SlicePlane;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 corner     : TEXCOORD0;
                float2 data       : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 corner      : TEXCOORD0;
                float  fade        : TEXCOORD1;
                float3 positionWS  : TEXCOORD2;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 p = IN.positionOS.xyz;
                float fade = 1.0;
                if (abs(_FlowSpeed) > 0.0001)
                {
                    float t = frac(IN.data.y + _Time.y * _FlowSpeed);
                    float3 axis = normalize(_FlowAxis.xyz);
                    p = p - axis * dot(p, axis) + axis * lerp(_FlowStart, _FlowEnd, t);
                    fade = sin(t * 3.14159);
                }
                float twinkle = 1.0 - _Twinkle + _Twinkle * (0.5 + 0.5 * sin(_Time.y * 3.1 + IN.data.x * 6.2831));
                float3 positionWS = TransformObjectToWorld(p);
                float3 positionVS = TransformWorldToView(positionWS);
                float scale = length(float3(UNITY_MATRIX_M._m00, UNITY_MATRIX_M._m10, UNITY_MATRIX_M._m20));
                positionVS.xy += IN.corner * _Size * scale;
                OUT.positionHCS = TransformWViewToHClip(positionVS);
                OUT.corner = IN.corner;
                OUT.fade = fade * twinkle;
                OUT.positionWS = positionWS;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                if (_SliceEnabled > 0.5) clip(dot(IN.positionWS, _SlicePlane.xyz) - _SlicePlane.w);
                float d = length(IN.corner);
                float a = saturate(1.0 - d);
                a = a * a * (1.0 + 2.0 * saturate(1.0 - d * 3.0));
                return half4(_Color.rgb * _Intensity * a * IN.fade, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
