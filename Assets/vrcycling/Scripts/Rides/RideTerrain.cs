using System.Collections.Generic;
using UnityEngine;

public sealed partial class RideWorld
{
    // World-space noise keeps both sides of the lap seam continuous. Use
    // increasingly broad landforms further from the verge. Multiplying short
    // wavelength noise by range would turn distant slopes into saw teeth.
    float BankHeight(Vector3 p, float d, int side)
    {
        float roll=Mathf.PerlinNoise(120+p.x*.046f,100+p.z*.046f);
        float hill=Mathf.PerlinNoise(120+p.x*.012f,100+p.z*.012f);
        float detail=Mathf.PerlinNoise(320+p.x*.23f,510+p.z*.23f)-.5f;
        float ridge=Mathf.Sin(Mathf.PI*Mathf.PerlinNoise(40+p.x*.0042f,50+p.z*.0042f));
        float h=0, shoulder=Mathf.Min(d,16), distant=Mathf.Max(0,d-16);
        switch(Route)
        {
            case RideRoute.Coast:
                if(side<0) h=-d*(.66f+.41f*roll)+detail*.92f;
                else h=shoulder*(.026f+.13f*roll)+detail*.38f+
                       Mathf.Min(distant,65)*(.09f+.47f*hill+.29f*ridge)+Mathf.Max(0,distant-65)*.15f;
                break;
            case RideRoute.Forest:
                h=shoulder*(.42f*roll+.48f*hill-.37f)+.51f*detail+Mathf.Min(distant,55)*(.42f*hill+.11f);
                break;
            case RideRoute.Alpine:
                h=side<0 ? -shoulder*(.48f-.38f*roll)-distant*(.29f-.21f*hill)+.61f*detail :
                    shoulder*(.08f+roll*.26f)+.67f*detail+
                    Mathf.Min(distant,90)*(.22f+.61f*hill+.51f*ridge)+Mathf.Max(0,distant-90)*(.08f+.49f*ridge);
                // Uneven plough berm, a shallow drainage dip, and exposed bedrock.
                h+=Mathf.Max(0,1-Mathf.Abs(d-1.58f)*.58f)*(.24f+roll*.48f);
                break;
            case RideRoute.Desert:
                h=shoulder*(.21f*roll-.053f)+detail*.32f+
                  Mathf.Min(distant,74)*(.095f+.29f*hill)+Mathf.Max(0,distant-74)*(.03f+.32f*ridge);
                break;
        }
        return -.034f+Mathf.SmoothStep(0,1,d/1.6f)*h;
    }

    // Exact rendered terrain samples for prop placement. The narrow road edge
    // uses denser samples than the distant ridges. Both banks share the same
    // triangle diagonal to keep this interpolation branch independent of side.
    static readonly float[] bankOffsets={-.27f,.23f,.6f,1.03f,1.52f,2.07f,2.74f,3.55f,4.5f,5.7f,7.2f,9,11.4f,14,18,23,30,38,48,60,76,98,126,160,198,236};
    readonly Vector3[][] banks=new Vector3[2][];
    int bankRows;
    Vector3 Bank(float s,float lateral)
    {
        float row=Mathf.Repeat(s,Length)*bankRows/Length;
        int i=Mathf.Min((int)row,bankRows-1), j=0;
        float x=Mathf.Abs(lateral)-Width;
        var grid=banks[lateral<0?0:1];
        int cols=grid.Length/(bankRows+1);
        while(j<cols-2 && bankOffsets[j+1]<x) j++;
        float a=row-i, b=Mathf.InverseLerp(bankOffsets[j],bankOffsets[j+1],x);
        int k=i*cols+j;
        return a>b
            ? grid[k]*(1-a)+grid[k+cols]*(a-b)+grid[k+cols+1]*b
            : grid[k]*(1-b)+grid[k+1]*(b-a)+grid[k+cols+1]*a;
    }

    public float Ground(float metres,float lateral)
    {
        if(bankRows==0 || Mathf.Abs(lateral)<Width) return -.034f;
        return Bank(metres,lateral).y-Centre(metres).y;
    }

    // Far hills gradually follow a radial direction to avoid folding over.
    // Use the actual XZ point as well as its height for distant landmarks.
    public Vector3 LandPoint(float metres,float lateral,float lift=0)
    {
        if(bankRows==0 || Mathf.Abs(lateral)<Width) return Point(metres,lateral,lift);
        return Bank(metres,lateral)+Vector3.up*lift;
    }

    Material rock;
    void BuildLand()
    {
        string stone=Route==RideRoute.Coast ? "seaside_rock" : Route==RideRoute.Desert ? "sandstone_cracks" : "rock_face_03";
        string tint=Route==RideRoute.Desert ? "D6A986" : Route==RideRoute.Forest ? "ABB396" : "D6D7DC";
        rock=Textured(stone,tint,.27f);
        Material ground;
        switch(Route)
        {
            case RideRoute.Forest: ground=Textured("forest_ground_04","D3D5BC",.225f,.18f,false); break;
            case RideRoute.Desert: ground=Textured("red_sand","FAD0AA",.158f,.18f,false); break;
            case RideRoute.Alpine: ground=Textured("snow_02","EFF7FF",.23f,.32f); break;
            default: ground=Textured("grass_ground","D0C68F",.2f,.18f,false); break;
        }
        var soil=TerrainSurface(ground,rock,false);
        var coastRock=Route==RideRoute.Coast?TerrainSurface(ground,rock,true):rock;
        int n=bankRows=Mathf.CeilToInt(Length/100)*64;
        for(int side=-1;side<=1;side+=2)
        {
            bool sea=Route==RideRoute.Coast && side<0;
            int cols=sea?15:bankOffsets.Length;
            var grid=banks[side<0?0:1]=new Vector3[(n+1)*cols];
            for(int i=0;i<n;i++)
            {
                float s=Length*i/n;
                var c=Centre(s);
                var radial=new Vector3(-c.x,0,-c.z).normalized;
                var right=Point(s,1)-c;
                for(int k=0;k<cols;k++)
                {
                    float d=bankOffsets[k];
                    var dir=Vector3.Lerp(right,radial,Mathf.SmoothStep(0,1,(d-28)/92));
                    var p=c+dir*((Width+d)*side);
                    p.y+=BankHeight(p,d,side);
                    grid[i*cols+k]=p;
                }
            }
            System.Array.Copy(grid,0,grid,n*cols,cols);
            for(int j=0;j<n;j+=64)
            {
                var g=new Geometry();
                var normals=new List<Vector3>(65*cols);
                for(int i=j;i<=j+64;i++)
                for(int k=0;k<cols;k++)
                {
                    int v=i*cols+k;
                    var along=grid[(i+1)%n*cols+k]-grid[(i+n-1)%n*cols+k];
                    var across=grid[v+(k==cols-1?0:1)]-grid[v-(k==0?0:1)];
                    normals.Add(Vector3.Cross(along,across).normalized*side);
                    g.Vertex(grid[v],bankOffsets[k],0);
                    if(k==0 || i==j) continue;
                    int t=g.vertices.Count-1;
                    if(side>0) g.Quad(t-cols-1,t-1,t,t-cols);
                    else g.Quad(t-cols-1,t-cols,t,t-1);
                }
                var mesh=g.Make();
                mesh.SetNormals(normals);
                AddMesh(sea?coastRock:soil,mesh);
            }
        }
        Relief(ground);
        Escarpments(Route==RideRoute.Desert ? TerrainSurface(ground,rock,true) : Route==RideRoute.Coast ? coastRock : soil);
    }

    bool Reserved(float s,float x)
    {
        if(Route==RideRoute.Coast || Route==RideRoute.Desert)
            return ScenicLandmarks.KeepClear(Route==RideRoute.Coast,s,x);
        return ScenicLandmarks.NearShelter(Route,s,x);
    }

    // Keep the native SpeedTree mesh / billboard LOD chain for nearby trees.
    // Only change placements after crossing 3 metres, including on lap wrap.
    sealed class Plant
    {
        internal int species;
        internal float s,scale,yaw;
        internal Vector3 p;
        internal GameObject instance;
    }
    readonly List<Plant> plants=new List<Plant>();
    readonly GameObject[] species=new GameObject[3];
    readonly Stack<GameObject>[] pools={new Stack<GameObject>(),new Stack<GameObject>(),new Stack<GameObject>()};
    float lastStreamingPosition=-1000f;
    float TreeRadius => Route==RideRoute.Forest ? 142f : 355f;

    // Size each pool against the densest part of this loop. A 16-metre
    // margin covers the half-step between samples and 12 metres of hysteresis.
    System.Collections.IEnumerator WarmTrees()
    {
        if(!RideLighting.HeadsetQuality || plants.Count==0) yield break;
        int[] peak=new int[species.Length], active=new int[species.Length];
        for(float s=0;s<Length;s+=32f)
        {
            System.Array.Clear(active,0,active.Length);
            foreach(var tree in plants)
            {
                float d=Mathf.Abs(tree.s-s);
                if(Mathf.Min(d,Length-d)<=TreeRadius+28f) active[tree.species]++;
            }
            for(int i=0;i<peak.Length;i++) peak[i]=Mathf.Max(peak[i],active[i]);
        }
        double start=Time.realtimeSinceStartupAsDouble;
        for(int type=0;type<species.Length;type++)
        for(int n=0;n<peak[type];n++)
        {
            var obj=Object.Instantiate(species[type],Root);
            obj.SetActive(false);
            pools[type].Push(obj);
            if(Time.realtimeSinceStartupAsDouble-start<.005) continue;
            yield return null;
            start=Time.realtimeSinceStartupAsDouble;
        }
    }

    public void UpdateScenery(float s)
    {
        if(Mathf.Abs(s-lastStreamingPosition)<3) return;
        lastStreamingPosition=s;
        float radius=TreeRadius;
        // Return old objects first. This also handles the lap boundary where
        // the first rows in the list are encountered before the old tail.
        foreach(var plant in plants)
        {
            if(!plant.instance) continue;
            float gap=Mathf.Abs(plant.s-s);
            if(Mathf.Min(gap,Length-gap)<=radius+12) continue;
            plant.instance.SetActive(false);
            pools[plant.species].Push(plant.instance);
            plant.instance=null;
        }
        foreach(var plant in plants)
        {
            if(plant.instance) continue;
            float gap=Mathf.Abs(plant.s-s);
            if(Mathf.Min(gap,Length-gap)>radius) continue;
            int type=plant.species;
            var pool=pools[type];
            var obj=pool.Count>0 ? pool.Pop() : Object.Instantiate(species[type],Root);
            obj.transform.localPosition=plant.p;
            obj.transform.localRotation=Quaternion.Euler(0,plant.yaw,0);
            obj.transform.localScale=Vector3.one*plant.scale;
            obj.SetActive(true);
            plant.instance=obj;
        }
        foreach(var cell in vergeCells)
        {
            float gap=Mathf.Abs(cell.s-s);
            bool visible=Mathf.Min(gap,Length-gap)<cell.radius;
            if(cell.renderer.enabled!=visible) cell.renderer.enabled=visible;
        }
    }

    void Scatter()
    {
        bool forest=Route==RideRoute.Forest,coast=Route==RideRoute.Coast,desert=Route==RideRoute.Desert;
        if(forest) species[0]=Resources.Load<GameObject>("RideTrees/Broadleaf");
        if(forest || Route==RideRoute.Alpine) species[1]=Resources.Load<GameObject>("RideTrees/Conifer");
        if(coast) species[2]=Resources.Load<GameObject>("RideTrees/Palm");
        if(coast)
        {
            // A staggered grove on the approach to the lighthouse.
            foreach(var (s,x,scale,yaw) in new[] {
                (17.2f,11.4f,1.07f,58f), (21.6f,14.9f,1.48f,192f), (26.8f,12.6f,1.17f,26f),
                (24.1f,17.4f,1.13f,270f), (40.7f,21.8f,1.62f,149f), (46.5f,23.3f,1.39f,204f)})
            {
                var p=Bank(s,x);
                Contact(p,1.83f,.62f);
                plants.Add(new Plant {s=s,species=2,p=p-Vector3.up*.22f,scale=scale,yaw=yaw});
            }
        }
        if(!desert)
        {
            float spacing=forest ? 1.62f : coast ? 9.8f : 4.9f;
            for(float s=0;s<Length;s+=Range(.57f,1.45f)*spacing)
            {
                int side=coast || Range(0,1)>.5f ? 1:-1;
                float d=coast ? Range(2.8f,17) : forest ? Range(2.4f,23) : Range(3.3f,29);
                float x=side*(Width+d);
                if(Reserved(s,x)) continue;
                var p=Bank(s,x);
                // Broadleaf groves and sheltered pockets of pine rather than
                // alternating species at fixed intervals.
                float grove=Mathf.PerlinNoise(350+p.x*.023f,213+p.z*.023f);
                int type=coast ? 2 : forest && grove+Range(-.18f,.18f)<.49f ? 0:1;
                float scale=type==2 ? Range(.9f,1.6f) : type==1 ? Range(.34f,.79f) : Range(.44f,.81f);
                if(type==0 && d<4.5f) scale=Mathf.Min(scale,.58f);
                Contact(p,type==2?1.7f:2.8f,.62f);
                plants.Add(new Plant {s=s,species=type,p=p-Vector3.up*(type==2?.16f:.32f),scale=scale,yaw=Range(0,360)});
            }
        }
        PlantVerge();
    }
}

