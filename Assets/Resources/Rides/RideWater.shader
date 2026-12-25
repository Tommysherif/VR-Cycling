Shader "Rides/Water"
{
    Properties
    {
        _Waves("Waves",2D)="bump"{}
        _Swell("Wind swell",2D)="bump"{}
        _Foam("Whitecaps",2D)="black"{}
        _SkyTurn("Sky rotation",Float)=0
        _Sky("Panorama",2D)="gray"{}
        _Night("Night",Float)=0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_Waves); SAMPLER(sampler_Waves);
            TEXTURE2D(_Swell); SAMPLER(sampler_Swell);
            TEXTURE2D(_Foam); SAMPLER(sampler_Foam);
            TEXTURE2D(_Sky); SAMPLER(sampler_Sky);
            CBUFFER_START(UnityPerMaterial)
                half _Night, _SkyTurn;
            CBUFFER_END
            struct In { float3 p:POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Out { float4 clip:SV_POSITION; float3 world:TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            Out Vert(In v)
            {
                Out o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.world=TransformObjectToWorld(v.p);
                o.clip=TransformWorldToHClip(o.world);
                return o;
            }
            half4 Frag(Out i):SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 u=i.world.xz;
                float t=_Time.y;
                float2 a=UnpackNormal(SAMPLE_TEXTURE2D(_Waves,sampler_Waves,u*.057+t*float2(.014,.018))).xy;
                float2 b=UnpackNormal(SAMPLE_TEXTURE2D(_Waves,sampler_Waves,u.yx*.18-t*float2(.023,.009))).xy;
                float2 swell=UnpackNormal(SAMPLE_TEXTURE2D(_Swell,sampler_Swell,u*.026+t*float2(.007,.003))).xy;
                float dst=distance(i.world,_WorldSpaceCameraPos);
                float3 n=normalize(float3((.27*a+.18*b+.47*swell)*lerp(1,.29,smoothstep(14,130,dst)),1).xzy);
                float3 v=GetWorldSpaceNormalizeViewDir(i.world);
                float3 r=reflect(-v,n);
                float2 uv=.5+float2(-atan2(r.z,r.x)/TWO_PI,asin(abs(r.y))/PI);
                uv.x=frac(uv.x+_SkyTurn);
                half3 sky=min(2.5,SAMPLE_TEXTURE2D_LOD(_Sky,sampler_Sky,uv,1.7).rgb);
                half f=pow(1-saturate(dot(v,n)),4);
                half3 seabed=lerp(half3(.013,.26,.29),half3(.006,.081,.16),smoothstep(6,58,dst));
                half3 col=lerp(seabed,sky*.58,.06+.55*f);
                float wind=SAMPLE_TEXTURE2D(_Foam,sampler_Foam,u*.072+a*.11+t*.006).r;
                float crest=smoothstep(.8,1.22,length(a+b*.52+swell))*wind*(1-smoothstep(12,54,dst));
                half highlight=pow(saturate(dot(r,normalize(float3(.616,.743,-.262)))),144);
                col+=highlight*half3(1.65,1.52,1.36)+crest*.084;
                col=lerp(col,half3(.005,.016,.044)+sky*float3(.058,.076,.12)*f+crest*.047,_Night);
                return half4(lerp(col,unity_FogColor.rgb,smoothstep(94,415,dst)),1);
            }
            ENDHLSL
        }
    }
}
