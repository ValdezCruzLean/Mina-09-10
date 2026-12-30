// Brillo que se dibuja encima del material original del objeto.
// Repite el efecto de BrilloAceite/ItemHighlight (franja que recorre el objeto)
// sin reemplazar sus texturas, y le suma un contorno suave permanente.
Shader "ChubbyDevs/BrilloObjeto"
{
    Properties
    {
        [HDR] _ColorBrillo ("Color", Color) = (2.6, 1.9, 0.2, 1)
        _Contorno ("Contorno permanente", Range(0, 1)) = 0.25
        _MainTex ("Textura (recorte)", 2D) = "white" {}
        _Cutoff ("Recorte", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }

        Pass
        {
            Blend One One
            ZWrite Off
            ZTest LEqual
            Offset -1, -1
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _ColorBrillo;
                half _Contorno;
                half _Cutoff;
            CBUFFER_END

            struct Entrada
            {
                float4 posicion : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Salida
            {
                float4 clip : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 mundo : TEXCOORD1;
                float3 normal : TEXCOORD2;
                float niebla : TEXCOORD3;
            };

            Salida vert(Entrada e)
            {
                Salida s;
                s.mundo = TransformObjectToWorld(e.posicion.xyz);
                s.clip = TransformWorldToHClip(s.mundo);
                s.normal = TransformObjectToWorldNormal(e.normal);
                s.uv = TRANSFORM_TEX(e.uv, _MainTex);
                s.niebla = ComputeFogFactor(s.clip.z);
                return s;
            }

            half4 frag(Salida s) : SV_Target
            {
                clip(SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, s.uv).a - _Cutoff);

                float3 vista = normalize(GetWorldSpaceViewDir(s.mundo));
                half borde = 1.0 - saturate(abs(dot(normalize(s.normal), vista)));

                // Mismos valores que el shader de los aceites
                float altura = frac(s.mundo.y + _Time.y * 0.3);
                half franja = 1.0 - smoothstep(0.19, 0.2, altura);

                half3 color = _ColorBrillo.rgb * borde * max(franja, _Contorno);
                return half4(MixFogColor(color, half3(0, 0, 0), s.niebla), 0);
            }
            ENDHLSL
        }
    }
}
