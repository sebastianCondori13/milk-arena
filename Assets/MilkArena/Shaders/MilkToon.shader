// Material único del juego. El mapa usa luz horneada (sombras difuminadas y rebote de luz);
// los personajes usan una luz casi plana. _Alpha < 1 solo se usa para lo que tapa al personaje.
Shader "MilkArena/Toon"
{
    Properties
    {
        _BaseColor("Color", Color) = (1,1,1,1)
        _BaseMap("Textura (modelos de Rodin)", 2D) = "white" {}
        _Wrap("Luz envolvente", Range(0,1)) = 0.8
        _Flash("Parpadeo", Range(0,1)) = 0
        _FlashColor("Color de parpadeo", Color) = (1,1,1,1)
        _Alpha("Transparencia", Range(0,1)) = 1
        _Form("Sombreado de forma", Range(0,2)) = 1
        _Pattern("Textura (manchas)", Range(0,0.5)) = 0
        _PatternScale("Tamaño de las manchas", Float) = 1
        _Rim("Brillo de borde (personajes)", Range(0,1)) = 0.28

        [HideInInspector] _SrcBlend("Src", Float) = 1
        [HideInInspector] _DstBlend("Dst", Float) = 0
        [HideInInspector] _ZWrite("ZWrite", Float) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "MilkCommon.hlsl"

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            float4 _BaseMap_ST;
            half4 _FlashColor;
            float _Wrap;
            float _Flash;
            float _Alpha;
            float _Form;
            float _Pattern;
            float _PatternScale;
            float _Rim;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_ZWrite]
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ LIGHTMAP_ON
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv0 : TEXCOORD0;
                float2 uv1 : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 lightmapUV : TEXCOORD2;
                float2 uv : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.lightmapUV = input.uv1 * unity_LightmapST.xy + unity_LightmapST.zw;
                o.uv = TRANSFORM_TEX(input.uv0, _BaseMap);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float3 n = normalize(i.normalWS);

            #if defined(LIGHTMAP_ON)
                float3 light = SampleLightmap(i.lightmapUV, n) * _MilkLightmapGain;
                // La luz horneada deja del mismo tono todas las caras de un bloque.
                // Esto le da a cada cara su propio tono según el sol, y los biseles brillan un poco.
                light *= MilkForm(n, _Form);
            #else
                float3 light = MilkLighting(n, _Wrap);
            #endif

                // Los modelos de Rodin traen su textura; los bloques viejos usan la blanca por defecto
                float3 baseColor = _BaseColor.rgb * SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb;
                [branch] if (_Pattern > 0.001)
                    baseColor *= MilkPattern(i.positionWS, _PatternScale, _Pattern);

                float3 col = baseColor * light;

            #if !defined(LIGHTMAP_ON)
                // Personajes y objetos que se mueven: un borde de luz suave que los despega del fondo
                float3 toCam = normalize(_WorldSpaceCameraPos - i.positionWS);
                float rim = 1.0 - saturate(dot(n, toCam));
                rim = rim * rim * rim * _Rim;
                col += (0.55 + 0.45 * _MilkSunColor) * rim;
            #endif
                col = lerp(col, _FlashColor.rgb, _Flash);
                col = MilkApplyHaze(col, i.positionWS.y);
                col = MilkApplyFog(col, i.positionWS);
                // Lo que tapa al personaje se aclara un poco, como vidrio esmerilado.
                col = lerp(col, _MilkSkyHorizon, (1.0 - _Alpha) * 0.3);
                col += MilkDither(i.positionCS.xy);
                return half4(col, _Alpha);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float4 DepthVert(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                return TransformObjectToHClip(input.positionOS.xyz);
            }

            half4 DepthFrag(float4 positionCS : SV_POSITION) : SV_Target { return positionCS.z; }
            ENDHLSL
        }

        // Le dice al horneado de qué color es la superficie, para que la luz rebote con ese color.
        Pass
        {
            Name "Meta"
            Tags { "LightMode" = "Meta" }
            Cull Off

            HLSLPROGRAM
            #pragma vertex MetaVert
            #pragma fragment MetaFrag
            #pragma shader_feature EDITOR_VISUALIZATION
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/MetaInput.hlsl"

            struct MetaAttributes
            {
                float4 positionOS : POSITION;
                float2 uv1 : TEXCOORD1;
                float2 uv2 : TEXCOORD2;
            };

            float4 MetaVert(MetaAttributes input) : SV_POSITION
            {
                return UnityMetaVertexPosition(input.positionOS.xyz, input.uv1, input.uv2);
            }

            half4 MetaFrag(float4 positionCS : SV_POSITION) : SV_Target
            {
                MetaInput meta = (MetaInput)0;
                meta.Albedo = _BaseColor.rgb * (1.0 - _Pattern * 0.25);
                meta.Emission = 0;
                return UnityMetaFragment(meta);
            }
            ENDHLSL
        }
    }
}
