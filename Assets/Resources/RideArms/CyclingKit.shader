Shader "Rides/Cycling Kit"
{
    Properties
    {
        _Accent("Reflective trim", Color) = (.76,.95,.29,1)
        _Jersey("Jersey", Color) = (.09,.24,.32,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Name "Cloth"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Accent;
                half4 _Jersey;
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
                float3 world : TEXCOORD0;
                half3 normal : TEXCOORD1;
                float2 uv : TEXCOORD2;
                half dorsal : TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.world = TransformObjectToWorld(v.positionOS);
                o.positionCS = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv;
                o.dorsal = smoothstep(-.10, .55, v.normalOS.x * sign(v.positionOS.x));
                return o;
            }

            // Filter the fine stitching and the spiral seam before they become
            // narrower than one pixel. This keeps the weave stable in both eyes.
            half Band(float value, float radius, float pixel)
            {
                pixel = max(.0001, pixel);
                return saturate((radius - abs(value)) / pixel + .5) * saturate(2 * radius / pixel);
            }
            half Thread(float phase, float pixel)
            {
                return Band(frac(phase) - .5, .14, pixel) * saturate(1.5 - 2 * pixel);
            }
            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half3 n = normalize(i.normal);
                half3 v = GetWorldSpaceNormalizeViewDir(i.world);
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    float4 shadowUV = ComputeScreenPos(TransformWorldToHClip(i.world));
                #else
                    float4 shadowUV = TransformWorldToShadowCoord(i.world);
                #endif
                Light light = GetMainLight(shadowUV);
                half3 sun = light.color * light.shadowAttenuation;
                float2 fw = fwidth(i.uv);
                float u = frac(i.uv.x);
                float t = i.uv.y;
                float cm = t * 72;
                float dy = 72 * fw.y;
                half3 carbon = half3(.011, .016, .022);
                half3 ash = half3(.045, .060, .076);
                half3 silver = half3(.58, .66, .69);
                half3 base = carbon;
                half sheen = .027;
                half ao = 1;

                // DropGrip contains one UV tile per material. The hand UVs were
                // projected before flexing the fingers around the lower bend.
                if (i.uv.x < 1)
                {
                    float x = u - .47;
                    float y = t - .373;
                    float edge = abs(x + .07*y) + .80*y*y;
                    half panel = i.dorsal * Band(edge, .195, fw.x) * Band(y, .19, fw.y);
                    half pad = Band(y + .58*x*x - .152, .057, fw.y) * i.dorsal;
                    float2 cells = float2(u*41, t*62);
                    cells.x += .5 * floor(cells.y);
                    float2 pt = frac(cells) - .5;
                    float footprint = max(fw.x*41, fw.y*62);
                    half perforated = saturate(1 - footprint) * saturate((.052 - dot(pt,pt))*19);
                    base = lerp(carbon, ash * (1 - .62*perforated), .86*panel);
                    base = lerp(base, carbon * .64, pad);
                    // Flatlock seam, small reflective piping and the ride insignia.
                    half seam = Band(edge-.18, .006, fw.x) * panel;
                    base += seam * (.026 + .072*Thread(t*59, fw.y*59));
                    base += silver * .55 * Band(y + .58*x*x - .085, .005, fw.y) * panel;
                    float r = x + y*.51;
                    half emblem = Band(r, .079, fw.x) * Band(y+.025, .038, fw.y) *
                        Band(frac(r/.056+.5)-.5, .286, (fw.x+.51*fw.y)/.056);
                    base = lerp(base, _Accent.rgb, panel*emblem);
                    half reinforcement = smoothstep(.62,.73,u) * Band(t-.511,.145,fw.y);
                    base += half3(.024,.032,.041)*reinforcement;
                    base += .052*reinforcement*Band(t-.548,.004,fw.y);
                    ao = .61 + .39 * smoothstep(.09, .21, t);
                    sheen = .022;
                }
                else if (i.uv.x < 2)
                {
                    base = half3(.48, .22, .123);
                    ao = .62 + .38*smoothstep(0, .95, min(cm-2.55, 6.14-cm));
                    sheen = .016;
                }
                else if (i.uv.x < 3)
                {
                    float edge = abs(u-.5) - .178;
                    half insert = Band(u-.5, .178, fw.x);
                    base = _Jersey.rgb * (.44 + .56*insert);
                    base *= 1 - .34 * Band(edge, .006, fw.x);
                    base += .012 * Band(edge+.016, .003, fw.x) * Thread(cm*3.4, dy*3.4);
                    float stripe = cm - 12.8 + 5.2*(u-.5);
                    base = lerp(base, silver, insert * Band(stripe, .117, dy));
                    base = lerp(base, _Accent.rgb, insert * Band(stripe+.77, .33, dy));
                    base = lerp(base, carbon, Band(cm-6.66, .87, dy));
                    base *= 1 - .16*Thread(cm*4.8+u*16, dy*4.8+fw.x*16);
                    sheen = .018;
                }
                else if (i.uv.x < 4)
                {
                    half clasp = Band(u-.49, .155, fw.x);
                    base = lerp(ash*.52, carbon, clasp);
                    base += .08 * Band(abs(cm-1.36)-.90, .044, dy) * Thread(u*56,fw.x*56);
                    base = lerp(base, _Accent.rgb, Band(u-.627, .008, fw.x) * Band(cm-1.37,.60,dy));
                    sheen = .024;
                }
                else if (i.uv.x < 5)
                {
                    // High-grip overlapping tape on the drop bars.
                    float phase = 29*t - (u-.02)/.96;
                    float pixel = 29*fw.y + fw.x/.96;
                    half overlap = Band(frac(phase)-.5, .046, pixel);
                    base = carbon * (1.3 + (.32*frac(phase) - .14)*saturate(1-2*pixel) - .84*overlap);
                    base += .013 * Band(frac(phase)-.415, .027, pixel);
                    base = lerp(base, ash, Band(t-.010, .009, fw.y));
                    base = lerp(base, silver, Band(t-.014, .0016, fw.y));
                    base = lerp(base, carbon*.76, smoothstep(.986,.991,t));
                    base += ash * Band(t-.9971,.0005,fw.y);
                    ao = .39 + .61*smoothstep(.08, .144, abs(t-.713));
                    sheen = .013;
                }
                else if (i.uv.x < 6)
                {
                    float phase = t*32 + 3.0*abs(u-.255);
                    half rib = Thread(phase,32*fw.y+3*fw.x) * Band(t-.325,.27,fw.y);
                    base = ash*(.52+.17*rib);
                    base += .018 * Band(t-.70,.007,fw.y);
                    ao = .67+.33*smoothstep(.08,.3,t);
                    sheen = .032;
                }
                else if (i.uv.x < 7)
                {
                    base = lerp(ash, silver, .105);
                    sheen = .24;
                }
                else
                {
                    base = silver*.53;
                    sheen = .3;
                }

                half diffuse = saturate(dot(n,light.direction));
                half grazing = 1 - saturate(dot(n,v));
                half3 h = SafeNormalize(v + light.direction);
                half spec = pow(saturate(dot(n,h)), 28) * sheen;
                half3 bounce = max(SampleSH(n),half3(.055,.06,.072));
                half3 color = base * (bounce + sun*diffuse);
                color += sheen * grazing*grazing * bounce + spec * sun * diffuse;
                return half4(color*ao,1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On
            ColorMask R
            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Accent;
                half4 _Jersey;
            CBUFFER_END
            struct DepthInput { float3 pos : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct DepthOutput { float4 pos : SV_POSITION; UNITY_VERTEX_OUTPUT_STEREO };
            DepthOutput DepthVert(DepthInput v)
            {
                DepthOutput o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = TransformObjectToHClip(v.pos);
                return o;
            }
            half DepthFrag(DepthOutput i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                return i.pos.z;
            }
            ENDHLSL
        }
    }
}
