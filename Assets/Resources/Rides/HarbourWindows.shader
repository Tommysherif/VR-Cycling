Shader "Rides/Harbour Windows"
{
    Properties
    {
        _Sky ("Panorama", 2D) = "gray" {}
        _SkyTurn ("Rotation", Float) = 0
        _Daylight ("Daylight reflection", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_Sky);
            SAMPLER(sampler_Sky);
            CBUFFER_START(UnityPerMaterial)
                half _SkyTurn, _Daylight;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 metres : TEXCOORD2;
                half fog : TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionWS = TransformObjectToWorld(v.positionOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.metres = v.uv;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            float Hash(float2 p)
            {
                float3 u = frac(p.xyx * float3(.1031, .11369, .13787));
                u += dot(u, u.yzx + 19.19);
                return frac((u.x + u.y) * u.z);
            }

            // Trace the eye ray from the glazing into a local room-sized box.
            // Each eye sees correct parallax without an interior mesh per window.
            half Interior(float2 paneUV, float2 size, float3 n, float3 view, float random, float coverage)
            {
                float2 side = float2(dot(view, float3(n.z,0,-n.x)), view.y);
                float3 ray = float3(-side, max(.001,dot(view,n)));
                float2 from = (paneUV - .5) * size;
                float2 limit = (.5 * size - sign(ray.xy) * from) / max(abs(ray.xy), .001);
                float back = (2.7 + random * 1.75) / ray.z;
                float t = min(back, min(limit.x, limit.y));
                float3 hit = float3(from, 0) + t * ray;
                half ceiling = step(.499 * size.y, hit.y);
                half farWall = step(back - .001, t);
                half brightness = .32 + .21 * farWall + .15 * saturate(hit.y * .6);
                half fixture = 1 - smoothstep(.08, .21 + coverage, abs(hit.z - 1.15));
                brightness += ceiling * (.095 + .98 * fixture);
                // Soft lower-room silhouettes and partially closed roller blinds.
                brightness *= .25 + .75 * smoothstep(-.96, -.66, hit.y + .26 * random);
                float shade = smoothstep(.91 - .42 * random, .96 - .42 * random, paneUV.y);
                return lerp(brightness, .16, shade * step(.47, random));
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 n = normalize(i.normalWS);
                float3 view = GetWorldSpaceNormalizeViewDir(i.positionWS);
                float3 r = reflect(-view, n);
                float2 skyUV = .5 + float2(-atan2(r.z, r.x) / TWO_PI, asin(clamp(r.y,-1,1)) / PI);
                skyUV.x = frac(skyUV.x + _SkyTurn);
                half3 sky = min(SAMPLE_TEXTURE2D_LOD(_Sky, sampler_Sky, skyUV, 2).rgb, 3.0);
                // At the coast and desert the frames, mullions and shutters are
                // modelled. A single sample from that route's panorama supplies
                // the moving reflection, without a planar-reflection camera.
                UNITY_BRANCH
                if (_Daylight > .5)
                {
                    half fresnel = pow(1 - saturate(dot(n, view)), 4);
                    half3 glassColor = half3(.009,.017,.021) + sky * half3(.56,.75,.85)
                        * (.125 + .42 * fresnel) * (.37 + .63 * smoothstep(-.16,.09,r.y));
                    return half4(MixFog(glassColor, i.fog),1);
                }

                // One seed per planar elevation, independent of the camera or stereo eye.
                float plane = round(dot(i.positionWS.xz, n.xz));
                float style = Hash(float2(plane, 5));
                float2 size = float2(1.65 + style, 3.45);
                float2 cells = i.metres / size;
                float2 room = floor(cells);
                float2 cellSize = max(fwidth(cells), .001);
                float2 edge = abs(frac(cells) - .5) * 2;
                float2 aperture = float2(.95 - style * .15, .77 - style * .21);
                float2 glass = 1 - smoothstep(aperture - cellSize, aperture + cellSize, edge);
                float coverage = max(cellSize.x, cellSize.y);

                // Neighbouring rooms share a light temperature. Fade the pattern when
                // mullions and individual windows become smaller than a pixel.
                float suite = Hash(float2(floor(room.x / 3), room.y + plane));
                float blinds = Hash(room + plane);
                float lit = step(.645, suite * .64 + blinds * .36 + .118 * style);
                half3 lamp = lerp(half3(.62,.81,1), half3(1,.63,.32), smoothstep(.23,.62,frac(suite * 5)));
                half3 frame = lerp(half3(.009,.013,.021), half3(.052,.064,.083), style);
                half3 tint = lerp(half3(.49,.74,.95), half3(.37,.54,.7), style);
                half3 reflection = sky * tint * (.08 + .14 * pow(1 - saturate(dot(n,view)), 3));
                half interior = .4;
                UNITY_BRANCH
                if (coverage < .185 && lit > .5)
                {
                    half detail = Interior(frac(cells), size, n, view, blinds, coverage);
                    interior = lerp(detail, interior, smoothstep(.07, .185, coverage));
                }
                // Fine aluminium mullions and horizontal shadow gaps between storeys.
                float divider = 1 - smoothstep(.018 - cellSize.x, .018 + cellSize.x, edge.x);
                glass.x *= 1 - divider * .8 * step(.48,style) * (1-smoothstep(.03,.15,coverage));
                frame *= .46 + .54 * (1 - smoothstep(.93 - cellSize.y, .93 + cellSize.y, edge.y));
                half3 pane = reflection * (.84 + .32 * blinds) + lamp * lit * (.51 + .83 * suite) * interior;
                half3 color = lerp(frame, pane, glass.x * glass.y);
                half3 distant = lerp(frame, reflection + half3(.091,.072,.051), aperture.x * aperture.y);
                color = lerp(color, distant, smoothstep(.29, .85, coverage));
                color = lerp(color, frame, abs(n.y));
                return half4(MixFog(color, i.fog), 1);
            }
            ENDHLSL
        }
    }
}
