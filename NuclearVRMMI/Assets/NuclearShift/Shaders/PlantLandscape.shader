// Paysage de la centrale (Quest) : couleur de sommet, éclairage par sommet (lune + ambiance),
// émission dans uv.x (fenêtres, lampadaires), clignotement dans uv.y (feux d'obstacle), brouillard.
// Aucune texture, aucune ombre : un seul matériau pour tout le paysage.
// Calculs en float (pas en half) : sur Android, le compilateur plante sur les half dans le vertex shader.
Shader "NuclearShift/Landscape"
{
    Properties
    {
        _Brightness("Brightness", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Brightness;
            CBUFFER_END
            // Global piloté par PlantDisaster : 1 = coupure de courant, toutes les lumières du site s'éteignent.
            float _PlantBlackout;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 color : COLOR;
                float fog : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
                float3 n = TransformObjectToWorldNormal(input.normalOS);
                Light light = GetMainLight();
                float3 lit = SampleSH(n) + light.color * saturate(dot(n, light.direction) * 0.75 + 0.25);
                // uv.y : 0 = fixe ; ]0,2[ = feu rouge lent (phase) ; >= 2 = flash blanc à double éclat (avion).
                float blink = 1;
                if (input.uv.y >= 2)
                {
                    float f = frac(_Time.y * 0.75 + input.uv.y);
                    blink = step(f, 0.035) + step(0.11, f) * step(f, 0.145);
                }
                else if (input.uv.y > 0)
                {
                    float f = frac(_Time.y * 0.55 + input.uv.y);
                    blink = step(f, 0.3) * (0.35 + 0.65 * smoothstep(0.0, 0.08, f));
                }
                // Un feu clignotant éteint reste sombre (pas d'éclairage ambiant sur la lentille).
                float litScale = input.uv.y > 0 ? 0.08 : 1;
                o.color = input.color.rgb * (lit * _Brightness * litScale + input.uv.x * blink * (1 - _PlantBlackout));
                o.positionCS = p.positionCS;
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                return half4(MixFog(i.color, i.fog), 1);
            }
            ENDHLSL
        }
    }
}
