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
            StructuredBuffer<float4> _BorderColors;
            StructuredBuffer<float> _CellHatchFlags;
            int _CellCount;
            int _BorderSurfaceEnabled;
            float _BorderVisibleDepthFraction;
            int _BorderBandCount;
            int _BorderMaxEdgeSlots;
            int _AnalysisSurfaceEnabled;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 surfaceMeta : TEXCOORD0;
                uint vertexID : SV_VertexID;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                nointerpolation int cellIndex : TEXCOORD1;
                float fogFactor : TEXCOORD2;
                float3 positionWS : TEXCOORD3;
                nointerpolation float surfaceKind : TEXCOORD4;
                float borderDepth : TEXCOORD5;
                nointerpolation int edgeSlot : TEXCOORD6;
                nointerpolation int bandIndex : TEXCOORD7;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.cellIndex = _CellIndices[input.vertexID];
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                output.surfaceKind = input.surfaceMeta.x;
                output.borderDepth = input.surfaceMeta.y;
                output.edgeSlot = (int)round(input.surfaceMeta.z);
                output.bandIndex = (int)round(input.surfaceMeta.w);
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
                    bool isBorderSurface = input.surfaceKind > 0.5;
                    if (isBorderSurface) {
                        if (_BorderSurfaceEnabled == 0 ||
                            input.borderDepth > saturate(_BorderVisibleDepthFraction) ||
                            input.edgeSlot < 0 ||
                            input.edgeSlot >= _BorderMaxEdgeSlots ||
                            input.bandIndex < 0 ||
                            input.bandIndex >= _BorderBandCount) {
                            discard;
                        }

                        int borderIndex = ((input.cellIndex * _BorderMaxEdgeSlots) + input.edgeSlot) * _BorderBandCount + input.bandIndex;
                        color = _BorderColors[borderIndex];
                        if (color.a <= 0.001h) {
                            discard;
                        }
                    } else {
                        color = _CellColors[input.cellIndex];

                        if (_AnalysisSurfaceEnabled != 0 && _CellHatchFlags[input.cellIndex] > 0.5) {
                            float hatch = frac((input.positionWS.x + input.positionWS.y + input.positionWS.z) * 0.06);
                            float hatchMask = step(hatch, 0.42);
                            color.rgb = lerp(color.rgb, saturate(color.rgb + 0.18), hatchMask * 0.32);
                        }
                    }
                #endif

                color.rgb = MixFog(color.rgb, input.fogFactor);
                return color;
            }
            ENDHLSL
        }
    }

    FallBack "Universal Render Pipeline/Unlit"
}
