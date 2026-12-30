#if UNITY_EDITOR
using System;
using System.IO;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

// Compare bod against Object_29 under the same animated skeleton.
// Count transverse triangle-pair crossings, not exposed pixels or penetration depth.
// Cut / Crosses adapted from the project's CourtyardClothProbe (units: metres).
public sealed class B37Cloth : IDisposable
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

    static bool Crosses(Tri a,Tri b,out Vector3 midpoint)
    {
        midpoint=Vector3.zero;
        if(!Cut(a,b,out var p,out var q) || !Cut(b,a,out var r,out var s))return false;
        var axis=q-p; float len=axis.magnitude;
        if(len<=Eps)return false;
        axis/=len;
        float u=Vector3.Dot(r-p,axis), v=Vector3.Dot(s-p,axis);
        float from=Mathf.Max(0,Mathf.Min(u,v)),to=Mathf.Min(len,Mathf.Max(u,v));
        if(to-from<=Eps)return false;
        midpoint=p+axis*((from+to)*.5f);
        return true;
    }

    // First two columns partition pelvis/spine/thigh crossings. A distant hand or
    // inward-turned ankle is never a pelvis hit, even when close to the hip.
    const int Core=0, ThighOrTrunk=1, Ankle=2, Shin=3, Arm=4, Other=5, N=6;
    static int Region(string name)
    {
        if(name.Contains("Hand") || name.Contains("Arm") || name.Contains("Shoulder")) return Arm;
        if(name.Contains("Foot") || name.Contains("Toe")) return Ankle;
        if(name.Contains("UpLeg") || name.Contains("Hips") || name.Contains("Spine")) return ThighOrTrunk;
        if(name.Contains("Leg")) return Shin;
        return Other;
    }
    static int[] Regions(SkinnedMeshRenderer r,int[] triangles)
    {
        var w=r.sharedMesh.boneWeights;
        var bones=r.bones;
        if(w.Length!=r.sharedMesh.vertexCount)throw new Exception("Art37: no per-vertex weights on bod");
        var group=Array.ConvertAll(bones,b=>Region(b.name));
        var scores=new float[N];
        var result=new int[triangles.Length/3];
        for(int i=0;i<result.Length;i++)
        {
            Array.Clear(scores,0,N);
            for(int j=0;j<3;j++)
            {
                var k=w[triangles[3*i+j]];
                if(k.weight0>0)scores[group[k.boneIndex0]]+=k.weight0;
                if(k.weight1>0)scores[group[k.boneIndex1]]+=k.weight1;
                if(k.weight2>0)scores[group[k.boneIndex2]]+=k.weight2;
                if(k.weight3>0)scores[group[k.boneIndex3]]+=k.weight3;
            }
            int pick=Other;
            for(int j=1;j<N;j++)if(scores[j]>scores[pick])pick=j;
            result[i]=pick;
        }
        return result;
    }

    // Build a median hierarchy over the pants once, then refit it every pose.
    // Refit remains conservative even when the legs cross.
    struct Node { public Vector3 lo,hi; public int first,count,l,r; }
    readonly Node[] nodes;
    readonly Tri[] faces;
    readonly int[] order,skinIndices,pantsIndices,regions;
    readonly int[] counts=new int[N],frames=new int[N],maxima=new int[N];
    readonly SkinnedMeshRenderer skin,pants;
    readonly Transform hips,lf,rf;
    readonly Mesh bake;
    readonly List<Vector3> points;
    readonly StringBuilder report=new StringBuilder("frame\tpelvisCore\totherTrunkThigh\tfootAnkle\tshin\tarmHand\tother\tallPairs\n");
    readonly string file;
    int used,samples;
    Vector3 left,right;

    public B37Cloth(Animator subject,string path)
    {
        foreach(var r in subject.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if(r.name=="bod")skin=r;
            if(r.name=="Object_29")pants=r;
        }
        hips=subject.GetBoneTransform(HumanBodyBones.Hips);
        lf=subject.GetBoneTransform(HumanBodyBones.LeftFoot);
        rf=subject.GetBoneTransform(HumanBodyBones.RightFoot);
        if(!skin||!pants||!hips||!lf||!rf)throw new Exception("Art37: missing female body/legs");
        skinIndices=skin.sharedMesh.triangles;
        pantsIndices=pants.sharedMesh.triangles;
        regions=Regions(skin,skinIndices);
        faces=new Tri[pantsIndices.Length/3];
        if(faces.Length==0 || regions.Length==0)throw new Exception("Art37: empty skin or trousers");
        order=new int[faces.Length];
        for(int i=0;i<order.Length;i++)order[i]=i;
        nodes=new Node[faces.Length*2];
        points=new List<Vector3>(Math.Max(skin.sharedMesh.vertexCount,pants.sharedMesh.vertexCount));
        file=path;
        bake=new Mesh{hideFlags=HideFlags.HideAndDontSave};
    }

    void Bake(SkinnedMeshRenderer r)
    {
        bake.Clear();
        r.BakeMesh(bake,false);
        bake.GetVertices(points);
        if(points.Count!=r.sharedMesh.vertexCount)throw new Exception("Art37: count mismatch on "+r.name);
        // For these rigs BakeMesh(false) already carries the scales through
        // skinning. Check against bone matrices before testing intersections.
        var m=Matrix4x4.TRS(r.transform.position,r.transform.rotation,Vector3.one);
        if(samples==0)CheckBasis(r,m);
        var origin=hips.position;
        for(int i=0;i<points.Count;i++)points[i]=m.MultiplyPoint3x4(points[i])-origin;
    }
    readonly StringBuilder basisLog=new StringBuilder();
    void CheckBasis(SkinnedMeshRenderer r, Matrix4x4 m)
    {
        var skinMesh=r.sharedMesh;
        var vertices=skinMesh.vertices;
        var bindings=skinMesh.bindposes;
        var bones=r.bones;
        var weights=skinMesh.boneWeights;
        float unitError=0, scaledError=0;
        int n=0;
        var matrices=new Matrix4x4[bones.Length];
        for(int i=0;i<matrices.Length;i++) matrices[i]=bones[i].localToWorldMatrix*bindings[i];
        for(int i=0;i<vertices.Length;i+=13)
        {
            var w=weights[i];
            var v=vertices[i];
            Vector3 p=matrices[w.boneIndex0].MultiplyPoint3x4(v)*w.weight0
                +matrices[w.boneIndex1].MultiplyPoint3x4(v)*w.weight1
                +matrices[w.boneIndex2].MultiplyPoint3x4(v)*w.weight2
                +matrices[w.boneIndex3].MultiplyPoint3x4(v)*w.weight3;
            unitError+=Vector3.Distance(p,m.MultiplyPoint3x4(points[i]));
            scaledError+=Vector3.Distance(p,r.transform.TransformPoint(points[i]));
            n++;
        }
        basisLog.AppendLine($"{r.name} vertex samples={n} mean error (m) rotation+translation={unitError/n:F6} scaled={scaledError/n:F6}");
        if(unitError/n>.001f)throw new System.Exception("Inconsistent BakeMesh coordinate basis "+r.name);
    }
    int Build(int index,int count)
    {
        int id=used++;
        var n=new Node{first=index,count=count};
        if(count>6)
        {
            Vector3 lo=Vector3.positiveInfinity,hi=Vector3.negativeInfinity;
            for(int i=index;i<index+count;i++)
            {
                var f=faces[order[i]];
                lo=Vector3.Min(lo,f.lo);hi=Vector3.Max(hi,f.hi);
            }
            var extent=hi-lo;
            int k=extent.x>extent.y ? 0 : 1;
            if(extent.z>extent[k])k=2;
            Array.Sort(order,index,count,Comparer<int>.Create((a,b)=>
                (faces[a].lo[k]+faces[a].hi[k]).CompareTo(faces[b].lo[k]+faces[b].hi[k])));
            n.count=0;
            n.l=Build(index,count/2);n.r=Build(index+count/2,count-count/2);
        }
        nodes[id]=n;
        return id;
    }
    void Refit()
    {
        for(int i=used-1;i>=0;i--)
        {
            ref Node n=ref nodes[i];
            if(n.count==0)
            {
                n.lo=Vector3.Min(nodes[n.l].lo,nodes[n.r].lo);
                n.hi=Vector3.Max(nodes[n.l].hi,nodes[n.r].hi);
                continue;
            }
            n.lo=Vector3.positiveInfinity;n.hi=Vector3.negativeInfinity;
            for(int j=n.first;j<n.first+n.count;j++)
            {
                ref Tri f=ref faces[order[j]];
                n.lo=Vector3.Min(n.lo,f.lo);n.hi=Vector3.Max(n.hi,f.hi);
            }
        }
    }
    static bool Overlap(in Tri t,Vector3 a,Vector3 b) =>
        t.hi.x>=a.x && t.lo.x<=b.x && t.hi.z>=a.z && t.lo.z<=b.z && t.hi.y>=a.y && t.lo.y<=b.y;
    void Visit(int id,in Tri t,int region)
    {
        ref Node n=ref nodes[id];
        if(!Overlap(t,n.lo,n.hi))return;
        if(n.count==0){Visit(n.l,t,region);Visit(n.r,t,region);return;}
        for(int j=n.first;j<n.first+n.count;j++)
        {
            ref Tri p=ref faces[order[j]];
            if(!Overlap(t,p.lo,p.hi)||!Crosses(t,p,out var mid))continue;
            int bucket=region;
            if(region==ThighOrTrunk && mid.sqrMagnitude<=.18f*.18f)bucket=Core;
            if(region==Shin && Mathf.Min((mid-left).sqrMagnitude,(mid-right).sqrMagnitude)<=.14f*.14f)bucket=Ankle;
            counts[bucket]++;
        }
    }
    public void Sample(int frame)
    {
        Array.Clear(counts,0,N);
        left=lf.position-hips.position;right=rf.position-hips.position;
        Bake(pants);
        for(int i=0,k=0;i<faces.Length;i++,k+=3)
            faces[i]=new Tri(points[pantsIndices[k]],points[pantsIndices[k+1]],points[pantsIndices[k+2]]);
        if(used==0)Build(0,faces.Length);
        Refit();
        Bake(skin);
        for(int i=0,k=0;i<regions.Length;i++,k+=3)
        {
            var a=points[skinIndices[k]];var b=points[skinIndices[k+1]];var c=points[skinIndices[k+2]];
            ref Node root=ref nodes[0];
            if((a.y>root.hi.y&&b.y>root.hi.y&&c.y>root.hi.y)||(a.y<root.lo.y&&b.y<root.lo.y&&c.y<root.lo.y))continue;
            var t=new Tri(a,b,c);
            Visit(0,t,regions[i]);
        }
        samples++;
        report.Append(frame);
        int total=0;
        for(int i=0;i<N;i++)
        {
            total+=counts[i];
            if(counts[i]>0)frames[i]++;
            maxima[i]=Math.Max(maxima[i],counts[i]);
            report.Append('\t').Append(counts[i]);
        }
        report.Append('\t').Append(total).AppendLine();
    }
    public void Dispose()
    {
        if(bake)UnityEngine.Object.DestroyImmediate(bake);
        File.WriteAllText(file,report.ToString());
        File.WriteAllText(file+".summary.txt",
            "Source "+skin.sharedMesh.name+" vs "+pants.sharedMesh.name+"; samples="+samples+
            "\nSkin face class = largest sum of 3 vertex weights by region. Transverse crossing pairs, 2 micrometre tolerance."+
            "\nColumns: pelvis core (hip/spine/thigh within 18 cm of Hips), other trunk/thigh, foot/toe or shin within 14 cm of ankle, other shin, shoulder/arm/hand, other."+
            "\nAffected frames: "+string.Join(",",frames)+"\nPeak pair counts: "+string.Join(",",maxima)+"\n"+basisLog);
    }
}
#endif
