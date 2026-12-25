Shader "Rides/Road"
{
    Properties
    {
        _BaseMap ("Aggregate",2D)="white"{}
        _BumpMap ("Normal",2D)="bump"{}
        _Weather ("Weathering",2D)="gray"{}
        _Dirt ("Shoulder",2D)="gray"{}
        _Tread ("Tyre wear",2D)="white"{}
        _Contact ("Contact",2D)="black"{}
        _Style ("Forest, winter, desert, night",Vector)=(0,0,0,0)
        _Road ("Half width and spatial frequencies",Vector)=(4,.25,.1,.03125)
        _Tint ("Tint",Color)=(1,1,1,1)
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
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
            TEXTURE2D(_Dirt); SAMPLER(sampler_Dirt);
            TEXTURE2D(_Tread); SAMPLER(sampler_Tread);
            TEXTURE2D(_Weather); SAMPLER(sampler_Weather);
            CBUFFER_START(UnityPerMaterial)
                float4 _Road;
                half4 _Style, _Tint;
            CBUFFER_END

            float Stripe(float distanceFromLine, float halfWidth)
            {
                float a=max(.0025,fwidth(distanceFromLine)*.58);
                return saturate((halfWidth+a-abs(distanceFromLine))/(2*a));
            }

            // In road coordinates each lamp has a fixed pose. Evaluate its
            // diffuse pool and the view-dependent sheen in the same draw as
            // the deck, with no per-lamp geometry, cameras or shadow maps.
            half3 Lamp(float2 road, half3 tangentView,half3 N, half3 albedo, half wet, float side)
            {
                float lampCycle=road.y*_Road.w-(side>0?.25:.75);
                float2 d=float2(side*2.75-road.x,(.5-frac(lampCycle+.5))/_Road.w);
                float attenuation=rcp(1+.034*dot(d,d));
                float3 dir=normalize(float3(d,7.03));
                half diffuse=saturate(dot(N,dir))*attenuation;
                // Project to the reflected point on the lamp plane. The
                // fractional longitudinal gap also works between two lamps.
                float2 ray=reflect(-tangentView,N).xy;
                float2 target=ray*7.03/max(.085,tangentView.z);
                float2 gap=float2(d.x-target.x,(.5-frac(lampCycle+.5+target.y*_Road.w))/_Road.w);
                float2 width=float2(.79,3.5)+abs(target.y)*float2(.029,.09);
                float2 rel=gap/width;
                half lobe=rcp(1+dot(rel,rel));
                half glint=lobe*lobe*wet*rcp(1+.022*abs(target.y));
                return half3(1,.70,.43)*(albedo*diffuse*1.27+glint*.34);
            }

            half4 Frag(Out i):SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 road=i.uv;
                float2 p=i.world.xz;
                float width=_Road.x, x=road.x, ax=abs(x), edge=width-ax;
                float2 uv=road*_Road.y;
                half forest=_Style.x, snow=_Style.y, sand=_Style.z, night=_Style.w;
                half3 raw=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,uv).rgb;
                half3 weather=SAMPLE_TEXTURE2D(_Weather,sampler_Weather,p*.173).rgb;
                half3 variation=SAMPLE_TEXTURE2D(_Weather,sampler_Weather,p*.031).rgb;
                half3 dirt=SAMPLE_TEXTURE2D(_Dirt,sampler_Dirt,p*.395).rgb;
                half patch=saturate(Grain(variation)*6.5-.21);
                half grit=saturate(Grain(raw)*2.75+Grain(weather)*1.4);
                half3 base=lerp(raw,weather*(1.65-.65*forest),.09+.41*patch)*_Tint.rgb;
                base*=.83+.33*patch;
                // Soft tyre polishing and broken shoulders instead of a tile
                // of perfectly repeated cracks to either side of the rider.
                float tyre=lerp(abs(abs(ax-width*.49)-.79),abs(ax-.87),forest);
                float rut=tyre+(.5-patch)*.21;
                half track=1-smoothstep(.065,.48,rut);
                half rubber=SAMPLE_TEXTURE2D(_Tread,sampler_Tread,float2(saturate(.5+rut*1.9),road.y*_Road.z)).a;
                base*=1-track*(.09+rubber*.21)*(.21+patch);
                if(forest>.5)
                {
                    half moss=(1-smoothstep(.1,.9,ax))*(.3+patch*.59);
                    base=lerp(base,dirt*half3(.68,.89,.55),moss);
                    base=lerp(base,raw*half3(.85,.87,.86),track*.61);
                }

                float wiggle=(patch-.5)*.012+(grit-.5)*.008;
                float edgeLine=Stripe(edge-.34+wiggle,.061);
                float dashDistance=abs(frac(road.y*_Road.z)-.5);
                float dashAA=max(.003,fwidth(road.y*_Road.z)*.52);
                float dash=1-smoothstep(.144-dashAA,.144+dashAA,dashDistance);
                float yellow=Stripe(ax-.122+wiggle,.052)*(night+sand);
                float white=max(edgeLine,Stripe(x+wiggle,.065)*dash*(1-sand-night));
                float paint=saturate(max(white,yellow))*(1-forest);
                half3 pigment=lerp(half3(.73,.73,.66),half3(.93,.54,.082),saturate(yellow*4));
                half wear=saturate(.12+grit*.81+patch*.24);
                base=lerp(base,pigment*(.62+.37*grit),paint*wear);

                half scatter=(patch-.5)*.35+(grit-.6)*.16;
                float shoulder=.32+forest*1.23+snow*.22+sand*.17;
                half debris=(1-smoothstep(.012,shoulder,edge+scatter*(forest+1)))*(1-night);
                base=lerp(base,dirt,debris);
                half ao=Occlusion(i.world)*lerp(.76,1.0,smoothstep(0,1.05,edge));
                half3 tangent=normalize(i.tangent.xyz);
                half3 bitangent=normalize(cross(i.normal,tangent))*i.tangent.w;
                half3 detail=UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap,sampler_BumpMap,uv));
                detail.xy*=lerp(.5,.19,night);
                detail=normalize(detail);
                half3 normal=normalize(tangent*detail.x+bitangent*detail.y+i.normal*detail.z);
                Light sun;
                half3 radiance=Irradiance(i.world,normal,ao,sun)
                    + ao*(1-night)*half3(.085,.109,.138);
                half3 V=GetWorldSpaceNormalizeViewDir(i.world);
                half3 H=SafeNormalize(sun.direction+V);
                half nl=saturate(dot(normal,sun.direction));
                half spec=pow(saturate(dot(H,normal)),42.0h)*.048h;
                half3 col=radiance*base+spec*sun.color*sun.shadowAttenuation*nl;
                if(night>.5)
                {
                    half wet=saturate(.22+patch*.4+grit*.51-track*.25);
                    half3 view=half3(dot(V,tangent),dot(V,bitangent),dot(V,i.normal));
                    col+=half3(.054,.084,.158)*wet*pow(1-saturate(dot(V,normal)),4.0h);
                    col+=Lamp(road,view,detail,base,wet,1)+Lamp(road,view,detail,base,wet,-1);
                    col+=pigment*paint*.075;
                    col+=half3(.047,.105,.18)*exp2(-max(edge,0)*1.15)*wet;
                }
                return half4(MixFog(col,i.fog),1);
            }
            ENDHLSL
        }
    }
}
