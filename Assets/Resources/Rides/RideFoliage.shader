Shader "Rides/Verge"
{
    Properties
    {
        _Leaf ("Foliage",2D)="white"{}
        _Range ("Fade start and inverse width",Vector)=(40,.05,0,0)
        _Tint ("Colour, snow",Vector)=(1,1,1,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="TransparentCutout" "Queue"="AlphaTest" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_Leaf); SAMPLER(sampler_Leaf);
            CBUFFER_START(UnityPerMaterial)
                float4 _Range;
                half4 _Tint;
            CBUFFER_END
            struct In
            {
                float3 p:POSITION;
                float4 uv:TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Out
            {
                float4 clip:SV_POSITION;
                float3 pos:TEXCOORD0;
                float4 uv:TEXCOORD1;
                half2 fade:TEXCOORD2;
                half3 ambient:TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Out Vert(In v)
            {
                Out o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos=TransformObjectToWorld(v.p);
                o.clip=TransformWorldToHClip(o.pos);
                o.uv=v.uv;
                o.fade.x=ComputeFogFactor(o.clip.z);
                o.fade.y=saturate((distance(o.pos,_WorldSpaceCameraPos)-_Range.x)*_Range.y);
                o.ambient=SampleSH(half3(0,1,0));
                return o;
            }
            half4 Frag(Out i):SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half4 leaf=SAMPLE_TEXTURE2D(_Leaf,sampler_Leaf,i.uv.xy);
                // Raise the cutout threshold gradually before retiring a cell.
                clip(leaf.a-(.295h+.72h*i.fade.y));
                half tip=i.uv.z;
                half3 colour=leaf.rgb*_Tint.rgb;
                colour=lerp(colour,dot(colour,half3(.26h,.62h,.12h)).xxx,.17h);
                colour=lerp(colour,half3(.62h,.71h,.79h),_Tint.w*smoothstep(.45h,.94h,tip));
                Light sun=GetMainLight(TransformWorldToShadowCoord(i.pos));
                half shadow=lerp(sun.shadowAttenuation,1.0h,GetMainLightShadowFade(i.pos));
                half3 light=i.ambient+sun.color*(.24h+.54h*saturate(sun.direction.y))*shadow;
                // Translucent blade tips catch the sky, dense roots are occluded.
                colour*=light*lerp(.17h,.99h,tip)*i.uv.w;
                return half4(MixFog(colour,i.fade.x),1);
            }
            ENDHLSL
        }
    }
}

