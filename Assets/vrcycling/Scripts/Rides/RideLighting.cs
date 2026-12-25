using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Settings apply only to the selected outdoor route. No pipeline or lighting
// asset in the project is edited at runtime.
public sealed class RideLighting : System.IDisposable
{
    readonly bool oldFog=RenderSettings.fog;
    readonly float reflections=RenderSettings.reflectionIntensity;
    readonly FogMode mode=RenderSettings.fogMode;
    readonly Color fog=RenderSettings.fogColor, sky=RenderSettings.ambientSkyColor,
                   horizon=RenderSettings.ambientEquatorColor, floor=RenderSettings.ambientGroundColor;
    readonly float near=RenderSettings.fogStartDistance,far=RenderSettings.fogEndDistance;
    readonly AmbientMode ambient=RenderSettings.ambientMode;
    readonly Material backdrop=RenderSettings.skybox;
    readonly Light originalSun=RenderSettings.sun;
    readonly RenderPipelineAsset original=QualitySettings.renderPipeline;
    readonly UniversalRenderPipelineAsset pipeline;
    readonly Material panorama;
    readonly Light sun;
    readonly Light[] lights;
    static readonly string[] Names={"kloofendal_48d_partly_cloudy_puresky","misty_pines","lago_disola","qwantani_sunset_puresky","qwantani_dusk_1_puresky"};
    public static string SkyName(RideRoute r) => Names[(int)r];
    // Align the azimuth of each scanned sun with the key light and water.
    public static float SkyTurn(RideRoute r) => r==RideRoute.Coast?.031f:
        r==RideRoute.Alpine?.63f:r==RideRoute.Desert?.45f:0;
    public static float Sightline(RideRoute r) => r==RideRoute.Forest?158:
        r==RideRoute.Harbour?492:r==RideRoute.Desert?555:473;
    public static bool HeadsetQuality
    {
        get
        {
#if UNITY_EDITOR
            if(Application.isBatchMode && System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-rideBench")>=0) return true;
#endif
            return UnityEngine.XR.XRSettings.isDeviceActive;
        }
    }

    public RideLighting(RideRoute route)
    {
        lights=System.Array.FindAll(Object.FindObjectsOfType<Light>(),l=>l.enabled && l.type==LightType.Directional);
        foreach(var l in lights) l.enabled=false;
        if(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
        {
            bool tracked=HeadsetQuality;
            var profile=tracked ? Resources.Load<UniversalRenderPipelineAsset>("Rides/HeadsetOutdoors") : urp;
            pipeline=Object.Instantiate(profile ? profile : urp);
            pipeline.name="Free ride quality";
            pipeline.shadowDistance=tracked ? 40 : 74;
            QualitySettings.renderPipeline=pipeline;
        }
        sun=new GameObject("Route sunlight").AddComponent<Light>();
        sun.type=LightType.Directional;
        sun.shadows=route==RideRoute.Harbour ? LightShadows.None : LightShadows.Soft;
        sun.shadowBias=.105f; sun.shadowNormalBias=.29f; sun.shadowStrength=.93f;
        RenderSettings.sun=sun;
        RenderSettings.reflectionIntensity=route==RideRoute.Harbour?.08f:.36f;
        RenderSettings.ambientMode=AmbientMode.Trilight;
        RenderSettings.fog=true; RenderSettings.fogMode=FogMode.Linear;
        panorama=new Material(Resources.Load<Shader>("Rides/RideSky"));
        panorama.SetTexture("_Sky",RideWorld.Texture(SkyName(route)));
        switch(route)
        {
            case RideRoute.Coast: Set(48,-67,1.35f,"FFF0D8","A8C9EB","95AABA","908576","B5D9EB",58,424,1.02f,"FFFFFF"); break;
            case RideRoute.Forest: Set(32,139,1.45f,"FFF0CD","A1BBC8","849985","535844","A7BEB5",9,132,.74f,"E9F4F7"); break;
            case RideRoute.Alpine: Set(50,79,1.08f,"FFF3E2","ADC9EF","99AFCE","9EAFC6","CCDCEF",85,414,1.24f,"F4FAFF"); break;
            case RideRoute.Desert: Set(13,144,1.61f,"FFCE9F","C5BDC5","C79D89","85665B","E6B595",60,486,.9f,"FFF0D7"); break;
            default: Set(17,122,.45f,"A3BAFF","6C82AA","566488","363F57","394C72",88,446,.21f,"9AB1F0"); break;
        }
        panorama.SetFloat("_SkyTurn",SkyTurn(route));
        panorama.SetFloat("_Haze",route==RideRoute.Forest ? .44f:.065f);
        RenderSettings.skybox=panorama;
    }
    void Set(float elevation,float yaw,float intensity,string direct,string top,string middle,string bottom,string haze,float start,float end,float exposure,string tint)
    {
        sun.transform.rotation=Quaternion.Euler(elevation,yaw,0);
        sun.intensity=intensity; sun.color=RideWorld.Hex(direct);
        RenderSettings.ambientSkyColor=RideWorld.Hex(top);
        RenderSettings.ambientEquatorColor=RideWorld.Hex(middle);
        RenderSettings.ambientGroundColor=RideWorld.Hex(bottom);
        RenderSettings.fogColor=RideWorld.Hex(haze);
        RenderSettings.fogStartDistance=start; RenderSettings.fogEndDistance=end;
        panorama.SetFloat("_Exposure",exposure); panorama.SetColor("_Tint",RideWorld.Hex(tint));
    }
    public void Dispose()
    {
        if(sun) { sun.enabled=false; Object.Destroy(sun.gameObject); }
        foreach(var l in lights) if(l) l.enabled=true;
        RenderSettings.sun=originalSun;
        RenderSettings.reflectionIntensity=reflections;
        RenderSettings.fog=oldFog; RenderSettings.fogMode=mode; RenderSettings.fogColor=fog;
        RenderSettings.fogStartDistance=near; RenderSettings.fogEndDistance=far;
        RenderSettings.ambientMode=ambient;
        RenderSettings.ambientSkyColor=sky;
        RenderSettings.ambientEquatorColor=horizon;
        RenderSettings.ambientGroundColor=floor;
        RenderSettings.skybox=backdrop;
        if(panorama) Object.Destroy(panorama);
        if(pipeline) { QualitySettings.renderPipeline=original; Object.Destroy(pipeline); }
    }
}
