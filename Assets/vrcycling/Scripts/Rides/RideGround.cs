using UnityEngine;
using Unity.Collections;

public sealed partial class RideWorld
{
    // One red channel in route space. A metre in XZ maps to the same texels
    // on every mesh, including where the two ends of the route join.
    const int MapSize=2048;
    const float MapSpan=1536f;
    Texture2D shade;
    NativeArray<byte> pixels;

    void PrepareContacts()
    {
        if(shade) return;
        shade=new Texture2D(MapSize,MapSize,TextureFormat.R8,false,true)
            {name="Static ground occlusion",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};
        owned.Add(shade);
        pixels=shade.GetPixelData<byte>(0);
    }

    public void Contact(Vector3 p,float radius,float strength=.4f)
    {
        if(!shade || radius<.3f) return;
        float scale=MapSize/MapSpan;
        float cx=MapSize*.5f-.5f+p.x*scale, cy=MapSize*.5f-.5f+p.z*scale;
        float r=Mathf.Max(1.1f,radius*scale), inv=1f/(r*r);
        int x0=Mathf.Max(0,(int)(cx-r)), x1=Mathf.Min(MapSize-1,(int)(cx+r));
        int y0=Mathf.Max(0,(int)(cy-r)), y1=Mathf.Min(MapSize-1,(int)(cy+r));
        float dark=255f*Mathf.Clamp01(strength);
        for(int y=y0;y<=y1;++y)
        for(int x=x0;x<=x1;++x)
        {
            float u=x-cx, v=y-cy;
            float f=1-(u*u+v*v)*inv;
            if(f<=0) continue;
            int i=y*MapSize+x;
            pixels[i]=(byte)Mathf.Max(pixels[i],dark*f*f);
        }
    }

    void FinishContacts()
    {
        pixels=default;
        if(shade) shade.Apply(false,true);
    }

    string Shoulder => Route==RideRoute.Desert ? "SandAlbedo" : Route==RideRoute.Forest ?
        "forest_ground_04" : Route==RideRoute.Alpine ? "snow_02" : "GrassRockyAlbedo";

    Material TerrainSurface(Material ground, Material stone, bool sea)
    {
        var mat=new Material(Resources.Load<Shader>("Rides/RideGround")){name=sea?"Shore":"Hillside"};
        Own(mat);
        mat.SetTexture("_Soil",ground.GetTexture("_BaseMap"));
        mat.SetTexture("_SoilN",Texture(ground.name+"_n"));
        mat.SetTexture("_Rock",stone.GetTexture("_BaseMap"));
        mat.SetTexture("_RockN",stone.GetTexture("_BumpMap"));
        mat.SetTexture("_Shoulder",Texture(Shoulder));
        mat.SetTexture("_Layer",Texture(Route==RideRoute.Desert?"SandAlbedo":
            Route==RideRoute.Alpine?"CliffAlbedoSpecular":Route==RideRoute.Coast?"GrassHillAlbedo":"GrassRockyAlbedo"));
        mat.SetTexture("_Contact",shade);
        mat.SetColor("_SoilColor",Hex(Route==RideRoute.Desert?"FFDEBC":Route==RideRoute.Alpine?"F8FBFF":
            Route==RideRoute.Forest?"DBE6CE":"EBEBCD"));
        mat.SetColor("_StoneColor",Hex(Route==RideRoute.Desert?"C3A499":Route==RideRoute.Alpine?"BFD1E4":"E0E5DA"));
        mat.SetVector("_Climate",new Vector4(Route==RideRoute.Alpine?1:0,Route==RideRoute.Forest?1:0,
            Route==RideRoute.Desert?1:0,sea?1:0));
        return mat;
    }
}
