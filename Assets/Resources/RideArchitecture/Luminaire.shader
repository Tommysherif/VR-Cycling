Shader "Rides/Harbour Lamps"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend One One
            ColorMask RGB
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Attributes
            {
                float3 center : POSITION;
                float2 offset : TEXCOORD0;
                half4 light : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half2 disk : TEXCOORD0;
                half3 rgb : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                float3 v = TransformWorldToView(TransformObjectToWorld(input.center));
                // All the halos share one draw call. Expand in each eye's view plane.
                v.xy += input.offset;
                output.positionCS = mul(UNITY_MATRIX_P, float4(v,1));
                output.disk = sign(input.offset);
                output.rgb = MixFogColor(input.light.rgb, half3(0,0,0), ComputeFogFactor(output.positionCS.z));
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                half r = dot(input.disk, input.disk);
                half mask = saturate(1-r);
                return half4(input.rgb * mask * mask / (1 + 37 * r),0);
            }
            ENDHLSL
        }
    }
}
