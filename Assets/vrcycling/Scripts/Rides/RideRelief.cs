using System.IO;
using UnityEngine;

public sealed partial class RideWorld
{
    // Re-use the Unity Technologies sample's natural groups at three scales.
    // The rougher, smaller scree is concentrated around the larger outcrops.
    void Relief(Material sand)
    {
        bool desert=Route==RideRoute.Desert, coast=Route==RideRoute.Coast;
        string[] names={"Rocks01","Rocks02","Rocks03","Dunes01","Dunes02"};
        for(int variant=0;variant<(desert ? 5:3);variant++)
        {
            var source=Resources.Load<GameObject>("RideTerrain/"+names[variant]);
            var mesh=source.GetComponentInChildren<MeshFilter>().sharedMesh;
            Bounds bounds=mesh.bounds;
            Vector3[] verts=mesh.vertices;
            int[] indices=mesh.triangles;
            bool dune=variant>=3;
            for(float s=Range(0,12);s<Length;s+=dune?Range(47,111):Range(10,23))
            {
                int side=Range(0,1)<.5f?-1:1;
                bool beach=coast && side<0;
                float d=dune ? Range(21,52) : beach ? Range(2.3f,7) : Range(2.1f,19);
                float x=side*(Width+d);
                if(Reserved(s,x)) continue;
                float w=dune?Range(14,24):Mathf.Min((d-1.46f)*1.31f,beach?Range(3,8):Range(.55f,5.2f));
                int count=dune?1:(int)Range(1.6f,4.2f);
                for(int layer=0;layer<count;layer++)
                {
                    float ds=layer==0?s:s+Range(-1.2f,1.2f)*w;
                    float dx=layer==0?x:x+Range(-.76f,.76f)*w;
                    float span=layer==0?w:w*Range(.14f,.49f);
                    if(Mathf.Abs(dx)-Width<1.46f+span*.72f || Reserved(ds,dx)) continue;
                    var center=Bank(ds,dx);
                    float height=span*Range(dune?.063f:.31f,dune?.129f:.67f);
                    var scale=new Vector3(span/bounds.size.x,height/bounds.size.y,span*Range(.62f,1f)/bounds.size.z);
                    var turn=Quaternion.Euler(0,Range(0,360),0);
                    var g=Batch(dune?sand:rock,center);
                    int first=g.vertices.Count;
                    foreach(Vector3 vertex in verts)
                    {
                        var v=turn*Vector3.Scale(vertex-bounds.center,scale);
                        var p=Bank(ds+v.z,dx+v.x)+Vector3.up*(v.y+.065f*height);
                        g.Vertex(p,p.x+.6f*p.y,p.z+.3f*p.y);
                    }
                    foreach(int index in indices) g.triangles.Add(first+index);
                    if(!dune) Contact(center,span*.92f,.56f);
                }
            }
        }
    }

    // CliffLOD is the subdivided main ridge from Cliff.fbx, reduced to
    // 1535 triangles after removing detached rocks. The source is from
    // Unity Technologies' Tanks Tutorial. Vertex x runs along the ridge, z
    // points towards the road. Embed its open back and ends in the actual
    // hillside. Several scales of ledge replace the old circular columns.
    void Escarpments(Material hillside)
    {
        if(Route==RideRoute.Forest) return;
        var data=Resources.Load<TextAsset>("RideTerrain/CliffLOD");
        Vector3[] vertices;
        int[] indices;
        using(var file=new BinaryReader(new MemoryStream(data.bytes)))
        {
            vertices=new Vector3[file.ReadInt32()];
            indices=new int[file.ReadInt32()*3];
            for(int i=0;i<vertices.Length;i++)
                vertices[i]=new Vector3(file.ReadSingle(),file.ReadSingle(),file.ReadSingle());
            for(int i=0;i<indices.Length;i++) indices[i]=file.ReadUInt16();
        }
        bool desert=Route==RideRoute.Desert, coast=Route==RideRoute.Coast;
        for(int side=desert?-1:1;side<=1;side+=2)
        for(float s=Range(30,60);s<Length;s+=Range(65,120))
        {
            int layers=desert?2:1;
            for(int layer=0;layer<layers;layer++)
            {
                float front=layer==1 ? Range(65,86) : desert ? Range(18,38) : coast ? Range(24,42) : Range(9,26);
                float width=layer==1?Range(70,140):Range(42,83);
                float depth=layer==1?Range(28,45):Range(16,29);
                float height=layer==1?Range(27,56):desert?Range(16,33):coast?Range(11,23):Range(15,36);
                float x=side*(Width+front+depth*.48f);
                if(Reserved(s,x)) continue;
                Vector3 center=Bank(s,x);
                var g=Batch(hillside,center);
                int start=g.vertices.Count;
                foreach(var v in vertices)
                {
                    float u=(v.x-.5f)*side*width;
                    float fade=Mathf.SmoothStep(0,1,(Mathf.Min(v.x,1-v.x)-.065f)*10f)*Mathf.SmoothStep(0,1,v.z*4f);
                    float distance=front+(1-v.z)*depth;
                    float rise=v.y;
                    if(desert)
                    {
                        // The sandstone cap survives erosion better than the
                        // softer beds below it. Bend the face in shallow bands
                        // and round off the spires without tessellating at runtime.
                        float strata=v.y*height+1.3f*Mathf.Sin((s+u)*.084f);
                        distance+=fade*(.83f*Mathf.Sin(strata*.97f)+.34f*Mathf.Sin(strata*2.3f));
                        rise-=Mathf.Max(0,v.y-.74f)*.61f;
                    }
                    var p=Bank(s+u,side*(Width+distance));
                    p.y+=height*(rise*fade-.31f);
                    g.Vertex(p,distance,0);
                }
                foreach(var i in indices) g.triangles.Add(start+i);
                Contact(center,depth*.57f,.38f);
            }
        }
    }
}

