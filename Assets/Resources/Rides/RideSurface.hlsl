#ifndef RIDE_SURFACE
#define RIDE_SURFACE
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
struct In
{
    float3 p:POSITION;
    float3 n:NORMAL;
    float4 tan:TANGENT;
    float2 uv:TEXCOORD0;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};
struct Out
{
    float4 clip:SV_POSITION;
    float3 world:TEXCOORD0;
    float2 uv:TEXCOORD1;
    half3 normal:TEXCOORD2;
    half4 tangent:TEXCOORD3;
    half fog:TEXCOORD4;
    UNITY_VERTEX_OUTPUT_STEREO
};
Out Vert(In v)
{
    Out o;
    UNITY_SETUP_INSTANCE_ID(v);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    o.world=TransformObjectToWorld(v.p);
    o.clip=TransformWorldToHClip(o.world);
    o.uv=v.uv;
    o.normal=TransformObjectToWorldNormal(v.n);
    o.tangent=half4(TransformObjectToWorldDir(v.tan.xyz),v.tan.w);
    o.fog=ComputeFogFactor(o.clip.z);
    return o;
}
TEXTURE2D(_Contact); SAMPLER(sampler_Contact);
half Occlusion(float3 pos)
{
    return 1.0h-SAMPLE_TEXTURE2D(_Contact,sampler_Contact,pos.xz/1536.0+.5).r;
}
half3 Irradiance(float3 pos, half3 n, half ao, out Light sun)
{
    float4 shadow=TransformWorldToShadowCoord(pos);
    sun=GetMainLight(shadow);
    half shade=lerp(sun.shadowAttenuation,1.0h,GetMainLightShadowFade(pos));
    sun.shadowAttenuation=shade;
    // Preserve some wrap on the grazing side of the low winter and evening sun.
    return (SampleSH(n)*ao + sun.color*(saturate(dot(n,sun.direction)*.96h+.04h)*shade))
           *lerp(.52h,1.0h,ao);
}
half Grain(half3 c)
{
    return dot(c,half3(.27,.62,.11));
}
#endif
