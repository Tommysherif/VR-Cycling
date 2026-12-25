using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public sealed partial class RideWorld
{
    // Route-distance cells keep draw counts independent of lap length. All
    // leaves are fixed in world space for stereo, no camera-facing rotation.
    readonly List<(float s,float radius,Renderer renderer)> vergeCells=new List<(float,float,Renderer)>();

    sealed class Fronds
    {
        readonly List<Vector3> points=new List<Vector3>();
        readonly List<Vector4> attributes=new List<Vector4>();
        readonly List<int> indices=new List<int>();
        readonly Material material;
        readonly RideWorld world;
        readonly float range;
        public Fronds(RideWorld world,string atlas,Vector4 tint,float range)
        {
            this.world=world;
            this.range=range;
            material=new Material(Resources.Load<Shader>("Rides/RideFoliage")) {name="Verge "+atlas};
            world.Own(material);
            material.SetTexture("_Leaf",Resources.Load<Texture2D>("RideTrees/"+atlas));
            material.SetVector("_Tint",tint);
            material.SetVector("_Range",new Vector4(range*.66f,1/(range*.34f),0,0));
        }

        public void Branch(Vector3 basePoint,Vector3 tip,Vector3 halfSpan,Vector4 rect,float light)
        {
            int i=points.Count;
            points.Add(basePoint-halfSpan);
            points.Add(basePoint+halfSpan);
            points.Add(tip+halfSpan);
            points.Add(tip-halfSpan);
            attributes.Add(new Vector4(rect.x,rect.y,0,light));
            attributes.Add(new Vector4(rect.z,rect.y,0,light));
            attributes.Add(new Vector4(rect.z,rect.w,1,light));
            attributes.Add(new Vector4(rect.x,rect.w,1,light));
            indices.Add(i); indices.Add(i+1); indices.Add(i+2);
            indices.Add(i); indices.Add(i+2); indices.Add(i+3);
        }

        public void Submit(float centre,float halfLength)
        {
            if(points.Count==0) return;
            var mesh=new Mesh();
            mesh.SetVertices(points);
            mesh.SetUVs(0,attributes);
            mesh.SetTriangles(indices,0);
            var obj=world.AddMesh(material,mesh);
            var renderer=obj.GetComponent<MeshRenderer>();
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            renderer.motionVectorGenerationMode=MotionVectorGenerationMode.Camera;
            world.vergeCells.Add((centre,range*1.32f+halfLength+10,renderer));
            points.Clear();
            attributes.Clear();
            indices.Clear();
        }
    }

    void PlantVerge()
    {
        bool forest=Route==RideRoute.Forest, coast=Route==RideRoute.Coast, snow=Route==RideRoute.Alpine;
        bool desert=Route==RideRoute.Desert;
        bool headset=RideLighting.HeadsetQuality;
        // Standard Assets' original RGBA grass, branch and multi-view tree
        // atlases. Only the occupied UV rectangles are used for the cards.
        var broadleaf=new Vector4(.01f,.504f,.49f,.997f);
        var needles=new Vector4(.004f,.003f,.496f,.997f);
        var spine=new Vector4(.003f,.003f,.197f,.451f);
        var full=new Vector4(.009f,.009f,.991f,.991f);
        float visibility=headset?.77f:1;
        var blades=!snow ? new Fronds(this,"GrassFrond01AlbedoAlpha",forest?
            new Vector4(.84f,.83f,.91f,0):desert?new Vector4(1.66f,.84f,.82f,0):new Vector4(.92f,.86f,.88f,0),62*visibility):null;
        var stalks=!snow ? new Fronds(this,"GrassFrond02AlbedoAlpha",forest?
            new Vector4(.87f,1.04f,1.01f,0):desert?new Vector4(1.33f,.81f,.88f,0):new Vector4(1.08f,1.04f,.97f,0),57*visibility):null;
        var shrubs=new Fronds(this,snow || desert?"Conifer/Conifer_Desktop_Atlas":"Broadleaf/Broadleaf_Desktop_Atlas",
            snow?new Vector4(.77f,.88f,.82f,.69f):desert?new Vector4(1.86f,1.1f,.84f,0):new Vector4(.99f,.97f,1.16f,0),103*visibility);
        var palms=coast?new Fronds(this,"Palm/Palm_Desktop_Atlas",new Vector4(.86f,1.05f,.84f,0),87*visibility):null;
        var pines=forest || snow?new Fronds(this,"Conifer/Conifer_Desktop_Atlas_Billboards",
            snow?new Vector4(.91f,1.07f,1.22f,.12f):new Vector4(.87f,1.09f,1f,0),snow?349:146):null;

        int cells=Mathf.CeilToInt(Length/49);
        float step=Length/cells;
        for(int cell=0;cell<cells;cell++)
        {
            float start=cell*step, end=start+step;
            if(!snow)
            {
                // Sown patches leave gaps of bare soil, with fine seed stalks
                // interleaved with the shorter, denser grass.
                float interval=desert?.86f:coast?.34f:.24f;
                for(float s=start;s<end;s+=interval*Range(.4f,1.7f))
                {
                    int side=coast || Range(0,1)>.5f?1:-1;
                    float u=Range(0,1);
                    float d=.46f+u*u*(desert?10:6.7f);
                    float x=(Width+d)*side;
                    var p=Bank(s,x);
                    float cover=Mathf.PerlinNoise(55+p.x*.27f,20+p.z*.27f);
                    if(cover<.21f || (d>2 && Reserved(s,x))) continue;
                    int count=desert?2:cover>.55f?4:2;
                    for(int n=0;n<count;n++)
                    {
                        bool tall=Range(0,1)<.34f;
                        float rise=Range(.19f,tall?.71f:.51f)*(.61f+cover);
                        float root=Mathf.Max(rise*.72f+.1f,d+Range(-.58f,.58f));
                        var b=Bank(s+Range(-.78f,.78f),side*(Width+root))-Vector3.up*.079f;
                        if(n==0) Contact(b,.34f+rise*.52f,.32f);
                        Vector3 span=Quaternion.Euler(0,Range(0,180),0)*Vector3.right*(rise*Range(.48f,.83f));
                        float light=Range(.76f,1.27f);
                        var grass=tall?stalks:blades;
                        for(int blade=0;blade<2;blade++)
                        {
                            var tip=b+Vector3.up*rise+Vector3.Cross(span,Vector3.up)*Range(-.43f,.43f);
                            grass.Branch(b,tip,span,full,light);
                            span=Vector3.Cross(span,Vector3.up);
                        }
                    }
                }
            }
            // Branches from a shared rooted centre overlap into low scrub,
            // understorey and sparse frost-covered dwarf pine clusters.
            float spacing=forest?1.02f:coast?1.39f:desert?3.4f:4.5f;
            for(float s=start;s<end;s+=Range(.42f,1.56f)*spacing)
            {
                int side=coast || Range(0,1)>.5f?1:-1;
                float d=Range(2.28f,forest?17:coast?22:14);
                float x=side*(Width+d);
                if(Reserved(s,x)) continue;
                var p=Bank(s,x);
                bool palm=coast && Range(0,1)<.24f;
                float size=Mathf.Min(d-1.44f,Range(.53f,desert?1.23f:palm?1.85f:2.35f));
                float light=Range(.77f,1.22f);
                Contact(p,size*.85f,.56f);
                p.y-=size*.08f;
                float yaw=Range(0,360);
                int branches=palm?8:6;
                for(int j=0;j<branches;j++)
                {
                    var dir=Quaternion.Euler(0,yaw+137.5f*j,0)*Vector3.right;
                    float radial=Range(.23f,.65f);
                    var tip=p+size*(dir*radial+Vector3.up*(1.06f-radial+Range(-.12f,.15f)));
                    var span=Vector3.Cross(dir,Vector3.up)*size*(palm?.17f:snow || desert?.235f:.41f);
                    (palm?palms:shrubs).Branch(p,tip,span,palm || snow || desert?needles:broadleaf,light);
                }
            }
            if(pines!=null)
            {
                // Fill sloping, distant stands with two crossed views instead
                // of activating hundreds of additional LODGroup hierarchies.
                for(float s=start;s<end;s+=Range(.48f,2.23f))
                {
                    int side=Range(0,1)>.52f?1:-1;
                    float x=side*Range(forest?24:31,forest?55:79);
                    var p=Bank(s,x);
                    float density=Mathf.PerlinNoise(33+p.x*.026f,271+p.z*.026f);
                    if(snow && density<.42f) continue;
                    float height=Range(8.2f,19.8f);
                    Contact(p,2.5f,.48f);
                    p.y-=.68f;
                    var span=Quaternion.Euler(0,Range(0,180),0)*Vector3.right*(height*.213f);
                    float light=Range(.72f,1.17f);
                    pines.Branch(p,p+Vector3.up*height,span,spine,light);
                    pines.Branch(p,p+Vector3.up*height,Vector3.Cross(span,Vector3.up),spine,light);
                }
            }
            float mid=start+step*.5f;
            blades?.Submit(mid,step*.5f);
            stalks?.Submit(mid,step*.5f);
            shrubs.Submit(mid,step*.5f);
            palms?.Submit(mid,step*.5f);
            pines?.Submit(mid,step*.5f);
        }
    }
}

