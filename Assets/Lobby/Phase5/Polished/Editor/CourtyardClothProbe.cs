#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

// Sample after animation + IK. Uses transient CPU bakes, never scene or source meshes.
// All distances in metres. Only transverse, positive-length crossings count.
// Edge kisses, coplanar faces and near-degenerate triangles are not penetrations.
public static class CourtyardClothProbe
{
    const float Eps=0.000002f;
    struct Tri
    {
        internal Vector3 a,b,c,n,lo,hi;
        internal Tri(Vector3 a,Vector3 b,Vector3 c)
        {
            this.a=a;this.b=b;this.c=c;
            lo=Vector3.Min(a,Vector3.Min(b,c)); hi=Vector3.Max(a,Vector3.Max(b,c));
            var v=Vector3.Cross(b-a,c-a);
            var length=v.magnitude;
            n=length>1e-10f ? v/length : Vector3.zero;
        }
    }

    // Both triangles must straddle the other plane. Intersect their two clipped
    // segments along the shared line of the planes, not just projected boxes.
    static bool Cut(Tri t,Tri plane,out Vector3 p,out Vector3 q)
    {
        var a=t.a; var b=t.b; var c=t.c;
        float x=Vector3.Dot(a-plane.a,plane.n);
        float y=Vector3.Dot(b-plane.a,plane.n);
        float z=Vector3.Dot(c-plane.a,plane.n);
        p=q=Vector3.zero;
        if(Mathf.Min(x,Mathf.Min(y,z))>=-Eps || Mathf.Max(x,Mathf.Max(y,z))<=Eps) return false;
        // Put the lone vertex on its side of the plane first.
        if((x>=0)==(y>=0)){var tmp=a;a=c;c=tmp;float f=x;x=z;z=f;}
        else if((x>=0)==(z>=0)){var tmp=a;a=b;b=tmp;float f=x;x=y;y=f;}
        p=Vector3.LerpUnclamped(a,b,x/(x-y));
        q=Vector3.LerpUnclamped(a,c,x/(x-z));
        return true;
    }

    static bool Crosses(Tri a,Tri b,out float low)
    {
        low=0;
        if(!Cut(a,b,out var p,out var q) || !Cut(b,a,out var r,out var s))return false;
        var axis=q-p; float len=axis.magnitude;
        if(len<=Eps)return false;
        axis/=len;
        float u=Vector3.Dot(r-p,axis), v=Vector3.Dot(s-p,axis);
        float from=Mathf.Max(0,Mathf.Min(u,v)),to=Mathf.Min(len,Mathf.Max(u,v));
        if(to-from<=Eps)return false;
        low=p.y+axis.y*(axis.y<0?to:from);
        return true;
    }

    static Vector3[] Baked(SkinnedMeshRenderer r,Mesh m,Vector3 origin)
    {
        m.Clear();
        r.BakeMesh(m,false);
        var points=m.vertices;
        var mat=r.transform.localToWorldMatrix; // BakeMesh(false) leaves Transform scale out.
        for(int i=0;i<points.Length;i++)points[i]=mat.MultiplyPoint3x4(points[i])-origin;
        return points;
    }
    static List<Tri> Faces(SkinnedMeshRenderer r,Mesh m,Vector3 origin,float maxY)
    {
        var points=Baked(r,m,origin);
        var indices=m.triangles;
        var faces=new List<Tri>(indices.Length/3);
        for(int k=0;k<indices.Length;k+=3)
        {
            var t=new Tri(points[indices[k]],points[indices[k+1]],points[indices[k+2]]);
            if(t.lo.y<maxY && t.n.sqrMagnitude>.5f) faces.Add(t);
        }
        // Sweep from bottom to top. Each candidate pair visits the exact test at most once.
        faces.Sort((a,b)=>a.lo.y.CompareTo(b.lo.y));
        return faces;
    }
    static string F(float x)=>float.IsInfinity(x)||float.IsNaN(x)?"n/a":x.ToString("0.0000",CultureInfo.InvariantCulture);
    static string Gap(Vector3 sole,Transform root)
    {
        if(float.IsInfinity(sole.y))return "n/a";
        float ground=float.NegativeInfinity;
        foreach(var hit in Physics.RaycastAll(sole+Vector3.up*.35f,Vector3.down,1.1f,~0,QueryTriggerInteraction.Ignore))
            if(!hit.collider.transform.IsChildOf(root) && hit.normal.y>.65f)
                ground=Mathf.Max(ground,hit.point.y);
        return F(sole.y-ground);
    }

    public static string Sample(Animator body)
    {
        if(!body || !body.isHuman || !body.avatar || !body.avatar.isValid)return "clothError=invalidHumanoid";
        var root=body.transform;
        var origin=root.position;
        SkinnedMeshRenderer hem=null,pants=null,skin=null;
        foreach(var r in body.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if(!r.sharedMesh)continue;
            string name=r.name;
            if(name.StartsWith("clothePadme",StringComparison.OrdinalIgnoreCase))hem=r;
            if(name.StartsWith("Object_29",StringComparison.OrdinalIgnoreCase) || name.StartsWith("pants.",StringComparison.OrdinalIgnoreCase))pants=r;
            if(name=="bod" || name=="bod.003" || name=="Body")skin=r;
        }
        if(!hem || !pants)return "clothError=missingPair_"+(hem?hem.name:"none")+"/"+(pants?pants.name:"none");
        var hip=body.GetBoneTransform(HumanBodyBones.Hips);
        var l=body.GetBoneTransform(HumanBodyBones.LeftFoot);
        var rFoot=body.GetBoneTransform(HumanBodyBones.RightFoot);
        if(!hip || !l || !rFoot)return "clothError=missingBones";
        float hipY=hip.position.y-origin.y;
        float maxY=Mathf.Abs(root.lossyScale.y)*(hem.name.StartsWith("clothePadme.001",StringComparison.Ordinal)?11.6f:1.16f);
        var mesh=new Mesh{hideFlags=HideFlags.HideAndDontSave};
        try
        {
            var a=Faces(hem,mesh,origin,maxY);
            var b=Faces(pants,mesh,origin,maxY);
            if(a.Count==0 || b.Count==0)return "clothError=emptyBake_"+a.Count+"/"+b.Count;
            int pairs=0, belowHip=0, start=0;
            float lowest=float.PositiveInfinity;
            foreach(var t in a)
            {
                while(start<b.Count && b[start].hi.y<t.lo.y)start++;
                for(int j=start;j<b.Count;j++)
                {
                    var v=b[j];
                    if(v.lo.y>t.hi.y)break;
                    if(v.hi.y<t.lo.y || v.lo.x>t.hi.x || v.hi.x<t.lo.x || v.lo.z>t.hi.z || v.hi.z<t.lo.z)continue;
                    if(!Crosses(t,v,out float y) || y>=maxY)continue;
                    pairs++; if(y<hipY)belowHip++;
                    lowest=Mathf.Min(lowest,y);
                }
            }
            Vector3 left=l.position-origin,right=rFoot.position-origin;
            Vector3 ls=Vector3.positiveInfinity,rs=Vector3.positiveInfinity;
            if(skin)
            {
                foreach(var p in Baked(skin,mesh,origin))
                {
                    var dl=(p-left).sqrMagnitude;var dr=(p-right).sqrMagnitude;
                    if(Mathf.Min(dl,dr)>.09f)continue;
                    if(dl<=dr){if(p.y<ls.y)ls=p;}else if(p.y<rs.y)rs=p;
                }
            }
            return "hemPairs="+pairs+" belowHip="+belowHip+" lowest="+F(lowest)+" cropY="+F(maxY)+
                " hipY="+F(hipY)+" footY="+F(left.y)+"/"+F(right.y)+" soleY="+F(ls.y)+"/"+F(rs.y)+
                " gapToCollider="+Gap(ls+origin,root)+"/"+Gap(rs+origin,root)+
                " tested="+a.Count+"/"+b.Count+" rendering="+(hem.enabled && pants.enabled && hem.gameObject.activeInHierarchy && pants.gameObject.activeInHierarchy);
        }
        finally{UnityEngine.Object.DestroyImmediate(mesh);}
    }
}
#endif
