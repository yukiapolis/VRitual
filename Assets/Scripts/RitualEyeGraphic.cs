using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Procedural vector icon: a quiet circle, eye and bottom-up circular fill. No texture dependency.
[RequireComponent(typeof(CanvasRenderer))]
public sealed class RitualEyeGraphic : MaskableGraphic
{
    float fill;
    bool showEye = true;
    public void HideEye(){showEye=false;SetVerticesDirty();}
    public void SetFill(float value){value=Mathf.Clamp01(value);if(Mathf.Abs(fill-value)<.0001f)return;fill=value;SetVerticesDirty();}
    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();float r=Mathf.Min(rectTransform.rect.width,rectTransform.rect.height)*.48f;
        var center=rectTransform.rect.center;
        Disk(vh,center,r,new Color(.15f,.13f,.10f,.20f),1);
        Disk(vh,center,r*.94f,new Color(.61f,.53f,.35f,.52f),fill);
        var ink=new Color(.70f,.66f,.53f,.82f);
        for(int i=0;i<72;i++){float a=i*Mathf.PI*2/72,b=(i+1)*Mathf.PI*2/72;Line(vh,center+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*r,center+new Vector2(Mathf.Cos(b),Mathf.Sin(b))*r,r*.026f,ink);}
        if (!showEye) return;
        for(int side=-1;side<=1;side+=2)for(int i=0;i<32;i++)
        {
            float a=i/32f,b=(i+1)/32f;
            Line(vh,center+new Vector2(Mathf.Lerp(-.62f,.62f,a),Mathf.Sin(a*Mathf.PI)*.28f*side)*r,center+new Vector2(Mathf.Lerp(-.62f,.62f,b),Mathf.Sin(b*Mathf.PI)*.28f*side)*r,r*.032f,ink);
        }
        Disk(vh,center,r*.12f,ink,1);
    }
    static void Line(VertexHelper vh,Vector2 a,Vector2 b,float width,Color color)
    {
        var d=b-a;var n=new Vector2(-d.y,d.x).normalized*width*.5f;int k=vh.currentVertCount;
        vh.AddVert(a+n,color,Vector2.zero);vh.AddVert(b+n,color,Vector2.zero);vh.AddVert(b-n,color,Vector2.zero);vh.AddVert(a-n,color,Vector2.zero);
        vh.AddTriangle(k,k+1,k+2);vh.AddTriangle(k,k+2,k+3);
    }
    static void Disk(VertexHelper vh,Vector2 center,float radius,Color color,float fraction)
    {
        if(fraction<=0)return;
        float top=center.y-radius+2*radius*fraction;
        var polygon=new List<Vector2>();var last=center+new Vector2(Mathf.Cos(71*Mathf.PI*2/72),Mathf.Sin(71*Mathf.PI*2/72))*radius;
        for(int i=0;i<72;i++)
        {
            var p=center+new Vector2(Mathf.Cos(i*Mathf.PI*2/72),Mathf.Sin(i*Mathf.PI*2/72))*radius;
            bool inside=p.y<=top,was=last.y<=top;
            if(inside!=was)polygon.Add(Vector2.Lerp(last,p,(top-last.y)/(p.y-last.y)));
            if(inside)polygon.Add(p);last=p;
        }
        if(polygon.Count<3)return;int k=vh.currentVertCount;
        foreach(var p in polygon)vh.AddVert(p,color,Vector2.zero);
        for(int i=1;i<polygon.Count-1;i++)vh.AddTriangle(k,k+i,k+i+1);
    }
}
