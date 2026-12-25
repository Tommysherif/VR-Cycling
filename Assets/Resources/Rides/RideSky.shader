Shader "Rides/Panorama"
{
    Properties
    {
        _Sky("Panorama",2D)="gray"{}
        _Exposure("Exposure",Float)=1
        _SkyTurn("Rotation",Float)=0
        _Haze("Haze",Float)=.065
        _Tint("Tint",Color)=(1,1,1,1)
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_Sky); SAMPLER(sampler_Sky);
            CBUFFER_START(UnityPerMaterial)
                half _Exposure, _SkyTurn, _Haze;
                half4 _Tint;
            CBUFFER_END
            struct In { float3 p:POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Out { float4 clip:SV_POSITION; float3 dir:TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            Out Vert(In v)
            {
                Out o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.dir=v.p;
                o.clip=TransformObjectToHClip(v.p);
                return o;
            }
            half4 Frag(Out i):SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 d=normalize(i.dir);
                float2 uv=.5+float2(-atan2(d.z,d.x)/TWO_PI,asin(d.y)/PI);
                uv.x=frac(uv.x+_SkyTurn);
                float3 col=min(36.0,SAMPLE_TEXTURE2D_LOD(_Sky,sampler_Sky,uv,0).rgb)*_Exposure*_Tint.rgb;
                col=col*(1+.12*col)/(.86+col);
                return half4(lerp(unity_FogColor.rgb,col,smoothstep(-.07,_Haze,d.y)),1);
            }
            ENDHLSL
        }
    }
}
