// Vidrio de la botella gigante: casi invisible de frente y blanquecino en los bordes.
Shader "MilkArena/Glass"
{
    Properties
    {
        _Tint("Color", Color) = (0.97,0.98,0.97,1)
        _AlphaFront("Opacidad de frente", Range(0,1)) = 0.2
        _AlphaEdge("Opacidad en los bordes", Range(0,1)) = 0.72
        _EdgePower("Dureza del borde", Float) = 2.2
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "MilkCommon.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _Tint;
            float _AlphaFront;
            float _AlphaEdge;
            float _EdgePower;
        CBUFFER_END

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            float3 normalWS : TEXCOORD1;
        };

        Varyings Vert(Attributes input)
        {
            Varyings o;
            o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
            o.normalWS = TransformObjectToWorldNormal(input.normalOS);
            o.positionCS = TransformWorldToHClip(o.positionWS);
            return o;
        }

        half4 Shade(Varyings i, float strength)
        {
            float3 n = normalize(i.normalWS);
            float3 v = normalize(_WorldSpaceCameraPos - i.positionWS);
            float edge = pow(saturate(1.0 - abs(dot(n, v))), _EdgePower);
            float alpha = lerp(_AlphaFront, _AlphaEdge, edge) * strength;
            float3 col = _Tint.rgb * lerp(0.9, 1.0, saturate(n.y * 0.5 + 0.5));
            col = MilkApplyFog(col, i.positionWS);
            return half4(col, alpha);
        }
        ENDHLSL

        // Primero la cara de atrás del vidrio, más tenue
        Pass
        {
            Name "Back"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragBack
            half4 FragBack(Varyings i) : SV_Target { return Shade(i, 0.5); }
            ENDHLSL
        }

        Pass
        {
            Name "Front"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragFront
            half4 FragFront(Varyings i) : SV_Target { return Shade(i, 1.0); }
            ENDHLSL
        }
    }
}
