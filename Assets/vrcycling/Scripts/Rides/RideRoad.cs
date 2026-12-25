using UnityEngine;
using UnityEngine.Rendering;

public sealed partial class RideWorld
{
    void BuildRoad()
    {
        bool trail=Route==RideRoute.Forest, bridge=Route==RideRoute.Harbour;
        bool desert=Route==RideRoute.Desert, snow=Route==RideRoute.Alpine;
        if(!bridge) PrepareContacts();
        var deck=new Material(Resources.Load<Shader>("Rides/RideRoad")){name="Road surface"};
        Own(deck);
        deck.SetTexture("_BaseMap",Texture(trail?"gravel_road":"asphalt_04"));
        deck.SetTexture("_BumpMap",Texture(trail?"gravel_road_n":"asphalt_04_n"));
        deck.SetTexture("_Weather",Texture(trail?"forest_ground_04":"asphalt_02"));
        deck.SetTexture("_Dirt",Texture(Shoulder));
        deck.SetTexture("_Tread",Texture("SkidTrailAlbedo"));
        deck.SetTexture("_Contact",bridge?Texture2D.blackTexture:shade);
        deck.SetVector("_Style",new Vector4(trail?1:0,snow?1:0,desert?1:0,bridge?1:0));
        // UV.x stores signed metres across the road. UV.y is chainage. All
        // longitudinal repeat counts are integral so the last slab meets the first.
        deck.SetVector("_Road",new Vector4(Width,Mathf.Round(Length/(trail?3.2f:4.05f))/Length,
            Mathf.Round(Length/10)/Length, Mathf.Round(Length/32)/Length));
        deck.SetColor("_Tint",Hex(trail?"D9DAC9":bridge?"949FA9":desert?"B3B0AB":snow?"A9B3BB":"A7AAAB"));
        var post=Surface("DDDCD4",.34f);
        var band=Surface("333438",.22f);
        var rail=Textured("asphalt_04","F3F6FB",.35f,.44f,false);
        rail.SetFloat("_Metallic",.32f);
        var reflector=Surface("F77F32",.31f,0,.16f);
        var pier=bridge?Surface("676979"):null;
        int n=Mathf.CeilToInt(Length/100)*80;
        float step=Length/n;
        for(int j=0;j<n;j+=80)
        {
            var g=new Geometry();
            for(int k=0;k<=80;k++)
            {
                float s=(j+k)*step;
                g.Vertex(Point(s,-Width),-Width,s);
                g.Vertex(Point(s, Width), Width,s);
                int i=2*k;
                if(k>0) g.Quad(i-2,i,i+1,i-1);
            }
            var m=g.Make();
            // Terrain runs beneath the thin asphalt edge, so the deck itself
            // does not have to be submitted again for the shadow map.
            var tr=AddMesh(deck,m);
            tr.GetComponent<MeshRenderer>().shadowCastingMode=ShadowCastingMode.Off;
        }
        if(trail) return;
        for(int i=0;i<n;i+=2)
        {
            float s=i*step,t=s+2*step;
            if(bridge)
            {
                Beam(pier,Point(s,0,-.62f),Point(t,0,-.62f),Width*2+.08f,1.19f);
                continue;
            }
            for(int side=-1;side<=1;side+=2)
            {
                bool guard=side<0 && (Route==RideRoute.Coast || snow && i%320<248);
                float x=side*(Width+.23f);
                if(guard)
                {
                    WSection(rail,s,t,x);
                    Box(rail,Point(s,x-.097f,.16f),new Vector3(.092f,1.19f,.111f),Frame(s));
                    if(i%8==0)
                    {
                        Box(band,Point(s,x,.785f),new Vector3(.056f,.135f,.112f),Frame(s));
                        Box(reflector,Point(s,x,.796f),new Vector3(.06f,.076f,.12f),Frame(s));
                    }
                }
                else if(i%20==0)
                {
                    float h=snow?1.41f:.92f;
                    Box(post,Point(s,x,(h-.35f)*.5f),new Vector3(.108f,h+.35f,.093f),Frame(s));
                    Box(band,Point(s,x,h-.172f),new Vector3(.112f,.235f,.097f),Frame(s));
                    Box(reflector,Point(s,x,h-.172f),new Vector3(.067f,.085f,.101f),Frame(s));
                    Contact(Point(s,x),.84f);
                }
            }
        }
    }

    // Rolled galvanised barrier. The ridges use different face normals so
    // grazing light produces the successive bright and dark bands of a W beam.
    static readonly Vector2[] Lip={
        new Vector2(-.024f,.495f),new Vector2(.047f,.505f),new Vector2(.06f,.557f),
        new Vector2(-.014f,.615f),new Vector2(-.014f,.641f),new Vector2(.06f,.70f),
        new Vector2(.047f,.755f),new Vector2(-.025f,.768f)
    };
    void WSection(Material mat,float s,float t,float x)
    {
        var a=Point(s,x);
        var b=Point(t,x);
        var u=Frame(s)*Vector3.right;
        var v=Frame(t)*Vector3.right;
        var g=Batch(mat,a);
        for(int k=1;k<Lip.Length;++k)
        {
            var p=Lip[k-1]; var q=Lip[k];
            int i=g.vertices.Count;
            g.Vertex(a+u*p.x+Vector3.up*p.y,s,p.y);
            g.Vertex(a+u*q.x+Vector3.up*q.y,s,q.y);
            g.Vertex(b+v*q.x+Vector3.up*q.y,t,q.y);
            g.Vertex(b+v*p.x+Vector3.up*p.y,t,p.y);
            g.Quad(i,i+1,i+2,i+3);
        }
    }

    void BuildWater()
    {
        var mat=new Material(Resources.Load<Shader>("Rides/RideWater")) {name="Bay"};
        Own(mat);
        bool night=Route==RideRoute.Harbour;
        mat.SetTexture("_Waves",Resources.Load<Texture2D>("RideTrees/SmallWaves"));
        mat.SetTexture("_Swell",Texture("WaterBump"));
        mat.SetTexture("_Foam",Texture("SimpleFoam"));
        mat.SetTexture("_Sky",Texture(RideLighting.SkyName(Route)));
        mat.SetFloat("_SkyTurn",RideLighting.SkyTurn(Route));
        mat.SetFloat("_Night",night?1:0);
        var g=new Geometry();
        g.Face(Vector3.down*(night?6:5),Vector3.right*1800,Vector3.back*1800);
        AddMesh(mat,g.Make()).GetComponent<MeshRenderer>().shadowCastingMode=ShadowCastingMode.Off;
    }
}
