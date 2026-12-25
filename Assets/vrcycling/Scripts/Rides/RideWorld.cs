using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

// Local metres throughout. The extra scene graph sits above the original scene,
// leaving its baked surfaces, trigger volumes and serialized poses intact.
public enum RideRoute { Coast, Forest, Alpine, Desert, Harbour }

public sealed partial class RideWorld : IDisposable
{
    public readonly Transform Root;
    public readonly RideRoute Route;
    public float Length { get; private set; }
    public float Width => Route == RideRoute.Harbour ? 4.8f : Route == RideRoute.Forest ? 2.8f : 4.4f;
    const int Samples = 4096;
    readonly Vector3[] centres = new Vector3[Samples+1];
    readonly List<Object> owned = new List<Object>();
    readonly Dictionary<string,Material> surfaces = new Dictionary<string,Material>();
    readonly Dictionary<(Material,int,int), Geometry> batches = new Dictionary<(Material,int,int), Geometry>();
    readonly System.Random random;
    float Range(float a, float b) => Mathf.Lerp(a,b,(float)random.NextDouble());

    public RideWorld(RideRoute route)
    {
        Route = route;
        random = new System.Random(8417 + (int)route);
        Root = new GameObject("Free ride - " + route).transform;
        Root.position = Vector3.up * 1000f;
        // Resample each distinct closed 3D curve by arc length once. Progress is
        // measured in metres, independent of grade, angular speed and frame rate.
        var raw = new Vector3[Samples+1];
        var arc = new float[Samples+1];
        for (int i=0; i<=Samples; ++i)
        {
            float a = i * (Mathf.PI*2/Samples);
            float r, y;
            switch (route)
            {
                case RideRoute.Coast: r=444+37*Mathf.Cos(3*a)+13*Mathf.Cos(6*a)+5*Mathf.Sin(8*a); y=2*Mathf.Sin(4*a)+1.1f*Mathf.Sin(7*a); break;
                case RideRoute.Forest: r=340+25*Mathf.Cos(4*a)+11*Mathf.Sin(7*a)+6*Mathf.Cos(11*a); y=4*Mathf.Sin(3*a)-1.5f*Mathf.Sin(9*a); break;
                case RideRoute.Alpine: r=518+50*Mathf.Sin(3*a)+24*Mathf.Cos(6*a)+8*Mathf.Sin(10*a); y=14*Mathf.Sin(2*a)+4*Mathf.Sin(5*a+.5f); break;
                case RideRoute.Desert: r=472+30*Mathf.Sin(2*a)+20*Mathf.Cos(4*a)+6*Mathf.Cos(9*a); y=7*Mathf.Sin(3*a)-2*Mathf.Sin(5*a); break;
                default: r=430+12*Mathf.Cos(3*a)-9*Mathf.Cos(4*a); y=0; break;
            }
            raw[i] = i == Samples ? raw[0] : new Vector3(-r*Mathf.Cos(a),y,r*Mathf.Sin(a));
            if (i>0) arc[i]=arc[i-1]+Vector3.Distance(raw[i-1],raw[i]);
        }
        Length=arc[Samples];
        int k=1;
        for(int i=0;i<Samples;i++)
        {
            float d=Length*i/Samples;
            while(k<Samples && arc[k]<d) ++k;
            centres[i]=Vector3.Lerp(raw[k-1],raw[k],Mathf.InverseLerp(arc[k-1],arc[k],d));
        }
        centres[Samples]=centres[0];
    }

    Vector3 Centre(float s)
    {
        float t=Mathf.Repeat(s,Length)*Samples/Length;
        int i=Mathf.Min((int)t,Samples-1);
        return Vector3.Lerp(centres[i],centres[i+1],t-i);
    }
    public Quaternion Frame(float metres) => Quaternion.LookRotation(Centre(metres+1.5f)-Centre(metres-1.5f));
    public Vector3 Point(float metres,float lateral=0f,float lift=0f)
    {
        Vector3 p=Centre(metres);
        if(lateral!=0f) p+=Vector3.Cross(Vector3.up,Centre(metres+1.5f)-Centre(metres-1.5f)).normalized*lateral;
        p.y+=lift;
        return p;
    }

    public void Build()
    {
        var stages=BuildStages();
        while(stages.MoveNext()) { }
    }

    // Keep displaying the loading panel and servicing headset tracking while
    // preparing large groups of geometry. The editor preview can drain it in one pass.
    public System.Collections.IEnumerator BuildStages()
    {
        BuildRoad();
        yield return null;
        if(Route==RideRoute.Harbour) HarbourArchitecture.Build(this);
        else
        {
            BuildLand();
            yield return null;
            Outcrops();
            if(Route==RideRoute.Coast) ScenicLandmarks.Coast(this);
            if(Route==RideRoute.Desert) ScenicLandmarks.Desert(this);
            ScenicLandmarks.TrailSigns(this);
            yield return null;
            Scatter();
            FinishContacts();
        }
        yield return null;
        if(Route==RideRoute.Coast || Route==RideRoute.Harbour) BuildWater();
        double start=Time.realtimeSinceStartupAsDouble;
        foreach(var pair in batches)
        {
            AddMesh(pair.Key.Item1, pair.Value.Make());
            if(Time.realtimeSinceStartupAsDouble-start<.006) continue;
            yield return null;
            start=Time.realtimeSinceStartupAsDouble;
        }
        batches.Clear();
        var warm=WarmTrees();
        while(warm.MoveNext()) yield return null;
        UpdateScenery(0f);
    }

    public static Color Hex(string hex)
    {
        ColorUtility.TryParseHtmlString(hex[0]=='#' ? hex : "#"+hex,out var color);
        return color;
    }
    public void Own(Material material) => owned.Add(material);
    public Material Surface(string hex,float smoothness=.25f,float metal=0f,float glow=0f)
    {
        string key=hex+"/"+smoothness+"/"+metal+"/"+glow;
        if(surfaces.TryGetValue(key,out var mat)) return mat;
        mat=glow>0 ? new Material(Resources.Load<Material>("Rides/Glow")) :
            new Material(Shader.Find("Universal Render Pipeline/Lit"));
        mat.name=hex;
        Own(mat);
        mat.SetColor("_BaseColor",Hex(hex));
        mat.SetFloat("_Smoothness",smoothness);
        mat.SetFloat("_Metallic",metal);
        if(glow>0f)
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor",Hex(hex).linear*glow);
        }
        surfaces.Add(key,mat);
        return mat;
    }
    public static Texture2D Texture(string name)
    {
        var tex=Resources.Load<Texture2D>("Rides/"+name);
        if (!tex) throw new InvalidOperationException("Missing ride texture "+name);
        return tex;
    }
    Material Textured(string name,string tint,float tiling,float smoothness=.18f,bool normals=true)
    {
        // Material templates keep normal-map, emission and cutout shader
        // variants in the player even though the routes are built at runtime.
        var mat=new Material(normals ? Resources.Load<Material>("Rides/Road") : Surface(tint,smoothness)) { name=name };
        mat.SetColor("_BaseColor",Hex(tint));
        mat.SetFloat("_Smoothness",smoothness);
        Own(mat);
        mat.SetTexture("_BaseMap",Texture(name));
        mat.SetTextureScale("_BaseMap",Vector2.one*tiling);
        if(normals)
        {
            mat.SetTexture("_BumpMap",Texture(name+"_n"));
            mat.SetFloat("_BumpScale",.74f);
            mat.EnableKeyword("_NORMALMAP");
        }
        return mat;
    }

    // Buffer static details into local cells rather than allocating individual
    // renderers for thousands of windows, lane markings, bolts and rail posts.
    Geometry Batch(Material mat,Vector3 p)
    {
        var key=(mat,Mathf.FloorToInt(p.x/105),Mathf.FloorToInt(p.z/105));
        if(!batches.TryGetValue(key,out var g)) batches.Add(key,g=new Geometry());
        return g;
    }
    public void Box(Material mat, Vector3 center, Vector3 dimensions, Quaternion rotation)
    {
        Vector3 u=rotation*Vector3.right*(dimensions.x*.5f);
        Vector3 v=rotation*Vector3.up*(dimensions.y*.5f);
        Vector3 w=rotation*Vector3.forward*(dimensions.z*.5f);
        var g=Batch(mat,center);
        g.Face(center+w,u,v); g.Face(center-w,-u,v);
        g.Face(center+u,-w,v); g.Face(center-u,w,v);
        g.Face(center+v,u,-w); g.Face(center-v,u,w);
    }
    public void Beam(Material mat, Vector3 a, Vector3 b, float width, float depth)
    {
        var axis=b-a;
        if(axis.sqrMagnitude<.000001f) return;
        var up=Mathf.Abs(axis.normalized.y)>.999f ? Vector3.forward : Vector3.up;
        Box(mat,(a+b)*.5f,new Vector3(width,depth,axis.magnitude),Quaternion.LookRotation(axis,up));
    }

    public Transform AddMesh(Material material, Mesh mesh)
    {
        owned.Add(mesh);
        mesh.name=material.name;
        var obj=new GameObject(material.name,typeof(MeshFilter),typeof(MeshRenderer));
        obj.transform.SetParent(Root,false);
        obj.GetComponent<MeshFilter>().sharedMesh=mesh;
        var renderer=obj.GetComponent<MeshRenderer>();
        renderer.sharedMaterial=material;
        renderer.lightProbeUsage=LightProbeUsage.Off;
        renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;
        mesh.UploadMeshData(true);
        return obj.transform;
    }

    sealed class Geometry
    {
        internal readonly List<Vector3> vertices=new List<Vector3>();
        internal readonly List<Vector2> uv=new List<Vector2>();
        internal readonly List<Vector3> normals=new List<Vector3>();
        internal readonly List<int> triangles=new List<int>();
        internal void Vertex(Vector3 v,float x,float y)
        {
            vertices.Add(v); uv.Add(new Vector2(x,y));
        }
        internal void Quad(int a,int b,int c,int d)
        {
            triangles.Add(a); triangles.Add(b); triangles.Add(c);
            triangles.Add(a); triangles.Add(c); triangles.Add(d);
        }
        internal void Face(Vector3 c,Vector3 u,Vector3 v)
        {
            float w=2*u.magnitude,h=2*v.magnitude;
            int i=vertices.Count;
            Vertex(c-u-v,0,0); Vertex(c+u-v,w,0); Vertex(c+u+v,w,h); Vertex(c-u+v,0,h);
            Quad(i,i+1,i+2,i+3);
        }
        internal Mesh Make()
        {
            var m=new Mesh();
            if(vertices.Count>65534) m.indexFormat=IndexFormat.UInt32;
            m.SetVertices(vertices); m.SetUVs(0,uv); m.SetTriangles(triangles,0);
            if(normals.Count==vertices.Count) m.SetNormals(normals);
            else m.RecalculateNormals();
            m.RecalculateTangents(); m.RecalculateBounds();
            return m;
        }
    }

    public void Dispose()
    {
        if(Root) { Root.gameObject.SetActive(false); Object.Destroy(Root.gameObject); }
        foreach(var item in owned) if(item) Object.Destroy(item);
        owned.Clear();
    }
}
