Shader "Basanos/HexagonalCell"
{
    Properties
    {
        [Toggle] _UseNormals ("Use Normals as Color", Float) = 0
        [Toggle] _UseCellIndex ("Use Cell Index as Color", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry"
        }
        LOD 100

        Pass
        {
            Name "Unlit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma shader_feature _USENORMALS_ON
            #pragma shader_feature _USECELLINDEX_ON

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            StructuredBuffer<int> _CellIndices;
            StructuredBuffer<float4> _CellColors;
            int _CellCount;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                uint vertexID : SV_VertexID;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                nointerpolation int cellIndex : TEXCOORD1;
                float fogFactor : TEXCOORD2;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.cellIndex = _CellIndices[input.vertexID];
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                half4 color;

                #ifdef _USENORMALS_ON
                    // Convert normals from [-1, 1] to [0, 1] range for color display
                    color.rgb = input.normalWS * 0.5 + 0.5;
                    color.a = 1.0;
                #elif _USECELLINDEX_ON
                    // Debug: visualize cellIdx as color
                    float normalizedIdx = input.cellIndex / (float)_CellCount;
                    color = float4(normalizedIdx, normalizedIdx, normalizedIdx, 1.0);
                #else
                    // Lookup color from cell color buffer
                    color = _CellColors[input.cellIndex];                    
                #endif

                color.rgb = MixFog(color.rgb, input.fogFactor);
                return color;
            }
            ENDHLSL
        }
    }

    FallBack "Universal Render Pipeline/Unlit"
}
