using UnityEngine;
using UnityEngine.UI;

// One static canvas mesh for the panel and two pictograms. The only geometry
// refreshed during a ride is the text when a displayed number changes.
[RequireComponent(typeof(CanvasRenderer))]
public sealed class RideDial : MaskableGraphic
{
    public const float Width=368, Height=66;
    public const float Split=9, ValueInset=52;
    const float IconInset=29;
    const int CornerSteps=9;

    public RideDial() { useLegacyMeshGeneration=false; }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        Panel(vh,1.2f,new Color(.96f,1,1,.21f));
        Panel(vh,0,new Color(.026f,.067f,.099f,.87f));
        Stroke(vh,new Vector2(Split,-17),new Vector2(Split,17),1.3f,new Color(.87f,.94f,1,.26f));
        Speed(vh,new Vector2(-Width*.5f+IconInset,0),new Color32(202,248,109,255));
        Heart(vh,new Vector2(Split+IconInset,0),new Color32(255,119,128,255));
    }

    static void Panel(VertexHelper vh,float grow,Color color)
    {
        int first=vh.currentVertCount;
        const int count=4*(CornerSteps+1);
        const float r=17;
        vh.AddVert(Vector3.zero,color,Vector2.zero);
        for(int q=0;q<4;q++)
        {
            var c=new Vector2((q==0||q==3?1:-1)*(Width*.5f-r),(q<2?1:-1)*(Height*.5f-r));
            for(int k=0;k<=CornerSteps;k++)
            {
                float a=(q+(float)k/CornerSteps)*Mathf.PI*.5f;
                var v=c+(r+grow)*new Vector2(Mathf.Cos(a),Mathf.Sin(a));
                vh.AddVert(v,color,Vector2.zero);
            }
        }
        for(int i=0;i<count;i++) vh.AddTriangle(first,first+1+(i+1)%count,first+1+i);
    }

    static void Stroke(VertexHelper vh,Vector2 a,Vector2 b,float width,Color color)
    {
        int i=vh.currentVertCount;
        var d=Vector2.Perpendicular((b-a).normalized)*(.5f*width);
        vh.AddVert(a-d,color,Vector2.zero);
        vh.AddVert(a+d,color,Vector2.zero);
        vh.AddVert(b+d,color,Vector2.zero);
        vh.AddVert(b-d,color,Vector2.zero);
        vh.AddTriangle(i,i+1,i+2); vh.AddTriangle(i,i+2,i+3);
    }

    static void Speed(VertexHelper vh,Vector2 c,Color color)
    {
        c.y-=2;
        for(int k=0;k<=24;k++)
        {
            float a=(208-236*k/24f)*Mathf.Deg2Rad;
            var dir=new Vector2(Mathf.Cos(a),Mathf.Sin(a));
            int i=vh.currentVertCount;
            vh.AddVert(c+dir*10.2f,color,Vector2.zero);
            vh.AddVert(c+dir*13.5f,color,Vector2.zero);
            if(k==0) continue;
            vh.AddTriangle(i-2,i-1,i+1); vh.AddTriangle(i-2,i+1,i);
        }
        Stroke(vh,c-new Vector2(1,1),c+new Vector2(6,6),3.1f,color);
        Stroke(vh,c-Vector2.right*2.1f,c+Vector2.right*2.1f,4.2f,color);
    }

    static void Heart(VertexHelper vh,Vector2 c,Color color)
    {
        // Parametric heart, including the inward notch at the top.
        int i=vh.currentVertCount;
        vh.AddVert(c,color,Vector2.zero);
        const int sides=48;
        for(int k=0;k<sides;k++)
        {
            float t=k*2*Mathf.PI/sides,s=Mathf.Sin(t);
            float h=13*Mathf.Cos(t)-5*Mathf.Cos(2*t)-2*Mathf.Cos(3*t)-Mathf.Cos(4*t);
            vh.AddVert(c+new Vector2(12.8f*s*s*s,.79f*h+2),color,Vector2.zero);
        }
        for(int k=0;k<sides;k++) vh.AddTriangle(i,i+1+k,i+1+(k+1)%sides);
    }
}
