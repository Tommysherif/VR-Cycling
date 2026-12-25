using System.Collections.Generic;
using System.IO;
using UnityEngine;

public sealed partial class RideWorld
{
    // Scanned cliff faces have open edges and split UV islands. Keep their
    // authored UVs, weld only the lighting normals and close the roots into
    // the bank with a separate strip of the local rock material.
    sealed class CliffFace
    {
        readonly Vector3[] xyz, normals;
        readonly Vector2[] uv;
        readonly int[] triangles;
        readonly List<(int a,int b)> boundary=new List<(int,int)>();
        readonly Material material;

        public CliffFace(RideWorld world,string file,string tint)
        {
            string path="RideStones/"+file;
            material=new Material(Resources.Load<Material>("Rides/Road")){ name=file };
            world.Own(material);
            material.SetTexture("_BaseMap",Resources.Load<Texture2D>(path));
            material.SetTexture("_BumpMap",Resources.Load<Texture2D>(path+"_n"));
            material.SetColor("_BaseColor",Hex(tint));
            material.SetFloat("_Smoothness",.14f);
            material.SetFloat("_BumpScale",.86f);
            var data=Resources.Load<TextAsset>(path);
            using(var r=new BinaryReader(new MemoryStream(data.bytes)))
            {
                int n=r.ReadInt32();
                triangles=new int[r.ReadInt32()*3];
                xyz=new Vector3[n]; uv=new Vector2[n]; normals=new Vector3[n];
                for(int i=0;i<n;i++)
                {
                    xyz[i]=new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
                    uv[i]=new Vector2(r.ReadSingle(),r.ReadSingle());
                }
                for(int i=0;i<triangles.Length;i++) triangles[i]=r.ReadUInt16();
            }
            var welded=new Dictionary<Vector3,int>();
            var index=new int[xyz.Length];
            for(int i=0;i<xyz.Length;i++)
            {
                if(!welded.TryGetValue(xyz[i],out index[i])) welded[xyz[i]]=index[i]=i;
            }
            var edges=new HashSet<(int,int)>();
            void Edge(int a,int b) { if(!edges.Remove((b,a))) edges.Add((a,b)); }
            for(int i=0;i<triangles.Length;i+=3)
            {
                int a=index[triangles[i]],b=index[triangles[i+1]],c=index[triangles[i+2]];
                Edge(a,b); Edge(b,c); Edge(c,a);
                Vector3 normal=Vector3.Cross(xyz[b]-xyz[a],xyz[c]-xyz[a]);
                normals[a]+=normal; normals[b]+=normal; normals[c]+=normal;
            }
            for(int i=0;i<xyz.Length;i++) normals[i]=normals[index[i]].normalized;
            boundary.AddRange(edges);
        }

        public void Place(RideWorld w,float s,int side,float setback,Vector3 scale,float height)
        {
            float x=side*(w.Width+setback);
            var centre=w.Bank(s,x);
            if(w.Reserved(s,x) || w.Reserved(s-10,x) || w.Reserved(s+10,x)) return;
            var face=w.Batch(material,centre);
            var skirt=w.Batch(w.rock,centre);
            var axis=Quaternion.LookRotation((w.Point(s)-w.Point(s,x)).normalized);
            int start=face.vertices.Count;
            var inverse=new Vector3(1/scale.x,1/scale.y,1/scale.z);
            for(int i=0;i<xyz.Length;i++)
            {
                Vector3 v=Vector3.Scale(xyz[i],scale);
                Vector3 p=centre+axis*v;
                // Follow the grade along the length of the escarpment.
                p.y+=height*.20f+(w.Bank(s+side*v.x,x).y-centre.y)*.68f;
                face.Vertex(p,uv[i].x,uv[i].y);
                face.normals.Add((axis*Vector3.Scale(normals[i],inverse)).normalized);
            }
            foreach(int t in triangles) face.triangles.Add(start+t);
            Vector3 Heel(int i)
            {
                var v=Vector3.Scale(xyz[i],scale);
                return w.Bank(s+side*v.x*.92f,x+side*(height*.22f+.4f-v.z*.48f))-Vector3.up*.46f;
            }
            foreach(var edge in boundary)
            {
                Vector3 a=face.vertices[start+edge.a],b=face.vertices[start+edge.b];
                Vector3 c=Heel(edge.a),d=Heel(edge.b);
                int k=skirt.vertices.Count;
                skirt.Vertex(b,b.x+.23f*b.z,b.y);
                skirt.Vertex(a,a.x+.23f*a.z,a.y);
                skirt.Vertex(c,c.x+.23f*c.z,c.y);
                skirt.Vertex(d,d.x+.23f*d.z,d.y);
                skirt.Quad(k,k+1,k+2,k+3);
            }
            w.Contact(centre,height,.69f);
        }
    }

    void Outcrops()
    {
        if(Route==RideRoute.Forest) return;
        bool sand=Route==RideRoute.Desert, alpine=Route==RideRoute.Alpine;
        var layer=new CliffFace(this,"SandB",sand?"FFA271":alpine?"BDCEE4":"DCDFD8");
        var wall=new CliffFace(this,"SandA",sand?"FFCBA7":alpine?"CAD5EC":"EEEFE9");
        var seed=new System.Random(371+(int)Route);
        float Next(float a,float b)=>Mathf.Lerp(a,b,(float)seed.NextDouble());
        for(float s=sand?37:28;s<Length-24;s+=Next(49,112))
        {
            int side=sand && (s<50 || seed.Next(2)==0)?-1:1;
            float d=sand?Next(18,29):alpine?Next(12,22):Next(17,26);
            float h=sand?Next(10,17):Next(5,10);
            wall.Place(this,s,side,d,new Vector3(Next(1,1.68f),h/7.19f,1.26f),h);
            layer.Place(this,s+Next(10,16),side,d-2,new Vector3(Next(1.8f,2.7f),h*.145f,1.26f),h*.72f);
            if(sand) layer.Place(this,s-11,side,d-5,new Vector3(1.42f,.89f,1.14f),4.4f);
        }
    }
}
