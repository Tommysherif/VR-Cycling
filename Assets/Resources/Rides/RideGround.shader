Shader "Rides/Terrain"
{
    Properties
    {
        _Soil ("Ground",2D)="white"{}
        _SoilN ("Ground normal",2D)="bump"{}
        _Rock ("Rock",2D)="white"{}
        _RockN ("Rock normal",2D)="bump"{}
        _Layer ("Outcrop",2D)="white"{}
        _Shoulder ("Road verge",2D)="gray"{}
        _Contact ("Occlusion",2D)="black"{}
        _SoilColor ("Ground tint",Color)=(1,1,1,1)
        _StoneColor ("Rock tint",Color)=(1,1,1,1)
        _Climate ("Snow, forest, sand, coastline",Vector)=(0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "RideSurface.hlsl"
            TEXTURE2D(_Soil); SAMPLER(sampler_Soil);
            TEXTURE2D(_Rock); SAMPLER(sampler_Rock);
            TEXTURE2D(_SoilN); TEXTURE2D(_RockN);
            TEXTURE2D(_Layer); TEXTURE2D(_Shoulder);
            CBUFFER_START(UnityPerMaterial)
                half4 _SoilColor, _StoneColor, _Climate;
            CBUFFER_END

            half4 Frag(Out i):SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half3 N=normalize(i.normal);
                float3 p=i.world;
                float2 floorUV=p.xz*.262;
                // Vertical planes favour stone. Sample both projections on
                // cliffs so the layers stay continuous when the path turns.
                half3 soil=SAMPLE_TEXTURE2D(_Soil,sampler_Soil,floorUV).rgb*_SoilColor.rgb;
                half3 layer=SAMPLE_TEXTURE2D(_Layer,sampler_Soil,p.xz*.083).rgb;
                half3 border=SAMPLE_TEXTURE2D(_Shoulder,sampler_Soil,p.xz*.395).rgb;
                half3 strata=SAMPLE_TEXTURE2D(_Layer,sampler_Soil,(p.xz+p.y*.33)*.014).rgb;
                half pattern=saturate(Grain(strata)*4.8 + Grain(layer)*1.55 - .13);
                half slope=1-saturate(N.y);
                half snow=_Climate.x, wood=_Climate.y, sand=_Climate.z;
                half amount=smoothstep(.103,.39,slope + pattern*.14 + (Grain(soil)-.25)*.16 - wood*.084 - snow*.093);
                amount=max(amount,_Climate.w);
                float2 stA=p.zy*.19, stB=p.xy*.19;
                half mixAxis=smoothstep(-.35,.35,abs(N.x)-abs(N.z));
                half3 rock=lerp(SAMPLE_TEXTURE2D(_Rock,sampler_Rock,stB).rgb,
                                SAMPLE_TEXTURE2D(_Rock,sampler_Rock,stA).rgb,mixAxis)*_StoneColor.rgb;
                if(sand*_Climate.w>.5)
                {
                    // Wind-eroded sediment follows elevation even across UV cuts.
                    float bed=p.y+.38*pattern+.016*p.x-.032*p.z;
                    half iron=saturate(.57+.20*sin(bed*.94)+.12*sin(bed*3.45)+.14*sin(bed*8.37));
                    rock*=lerp(half3(.50,.41,.37),half3(.85,.84,.77),iron);
                }
                half3 a=UnpackNormal(SAMPLE_TEXTURE2D(_SoilN,sampler_Soil,floorUV));
                half3 b=UnpackNormal(SAMPLE_TEXTURE2D(_RockN,sampler_Rock,(p.xz+float2(.47,-.61)*p.y)*.22));
                half3 bump=lerp(a,b,amount);
                half3 n=normalize(N+half3(bump.x,0,bump.y)*(.56+amount*.29));
                half3 loam=lerp(soil,layer,(1-snow)*(.14+.52*pattern));
                half3 albedo=lerp(loam,rock,amount);
                albedo*=lerp(.78,1.22,pattern);
                float d=i.uv.x;
                half verge=(1-smoothstep(.035,1.4+wood*.52,d+(pattern-.5)*.55))*(1-_Climate.w);
                albedo=lerp(albedo,border,verge);
                half ao=Occlusion(p)*lerp(.79,1.0,smoothstep(.1,1.4,d));
                Light sun;
                half3 energy=Irradiance(p,n,ao,sun);
                // Open snowfields bounce cool skylight into the shadowed bank.
                half3 col=albedo*(energy+ao*half3(.055,.077,.097));
                col+=albedo*ao*snow*(1-amount)*half3(.31,.54,.87);
                col*=lerp(1,.65,_Climate.w*(1-smoothstep(995,996.45,p.y)));
                return half4(MixFog(col,i.fog),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
    }
}
