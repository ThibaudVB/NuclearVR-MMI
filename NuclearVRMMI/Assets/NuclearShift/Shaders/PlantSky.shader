// Ciel de la centrale (Quest) : dôme partiel en couleur de sommet, sans brouillard ni texture.
// color.r = proximité de l'horizon (dégradé), color.g = étoiles / lune.
// _BaseColor est piloté par RepairMapSystems (nuit → aube) : les étoiles s'effacent quand il s'éclaircit.
Shader "NuclearShift/Sky"
{
    Properties
    {
        _BaseColor("Tint", Color) = (0.008, 0.014, 0.035, 1)
        _EmissionColor("Emission (unused)", Color) = (0, 0, 0, 1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+450" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _EmissionColor;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half3 color : COLOR;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                // Valeurs en espace linéaire. Nuit : zénith très sombre, horizon bleu avec un léger halo orangé
                // (éclairage de la centrale). Aube : RepairMapSystems éclaircit _BaseColor vers l'orange.
                half h = input.color.r;
                half3 night = lerp(half3(0.0016, 0.0024, 0.0075), half3(0.010, 0.016, 0.045), h * h * h)
                            + half3(0.02, 0.011, 0.004) * pow(h, 10);
                half dawn = saturate(dot(_BaseColor.rgb, half3(0.3, 0.6, 0.1)) * 9);
                half3 day = lerp(half3(0.03, 0.06, 0.16), _BaseColor.rgb * 1.7, h * h);
                o.color = lerp(night, day, dawn) + input.color.g * (1 - dawn) * half3(0.85, 0.9, 1.0);
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                return half4(i.color, 1);
            }
            ENDHLSL
        }
    }
}
