Shader "ARLab3D/Glow"
{
    // Светящаяся полупрозрачная оболочка (аддитивная, с френелем):
    // электронные облака, плазма, сопло форсажа, рентген-режим.
    Properties
    {
        _Color ("Color", Color) = (0.22, 0.74, 0.97, 1)
        _Intensity ("Intensity", Float) = 1
        _FresnelPower ("Fresnel Power", Float) = 2
        _Core ("Core Opacity", Range(0,1)) = 0.15
    }

    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }

        Pass
        {
            Name "Glow"
            Tags { "LightMode"="UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float _Intensity;
                float _FresnelPower;
                float _Core;
            CBUFFER_END

            float _SliceEnabled;
            float4 _SlicePlane;

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionHCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionHCS = TransformWorldToHClip(OUT.positionWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                if (_SliceEnabled > 0.5) clip(dot(IN.positionWS, _SlicePlane.xyz) - _SlicePlane.w);
                float3 N = normalize(IN.normalWS);
                float3 V = normalize(GetWorldSpaceViewDir(IN.positionWS));
                float rim = pow(1.0 - saturate(abs(dot(N, V))), _FresnelPower);
                float a = saturate(_Core + rim);
                return half4(_Color.rgb * _Intensity * a, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
