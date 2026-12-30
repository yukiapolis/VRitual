#if UNITY_EDITOR
using System;
using System.IO;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

// R3 QA: bake the live meshes under their existing animated skeleton. No scene writes.
// Count transverse triangle-pair crossings, not exposed pixels or penetration depth.
// Cut / Crosses adapted from the project's CourtyardClothProbe (units: metres).
public sealed class B38Fit : IDisposable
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


    const int Core=0, ThighOrTrunk=1, Ankle=2, Shin=3, Arm=4, Palm=5, Finger=6, Other=7, N=8;
    static int Region(string name)
    {
        if(name.Contains("Hand"))return name.EndsWith("Hand")?Palm:Finger;
        if(name.Contains("Arm") || name.Contains("Shoulder")) return Arm;
        if(name.Contains("Foot") || name.Contains("Toe")) return Ankle;
        if(name.Contains("UpLeg") || name.Contains("Hips") || name.Contains("Spine")) return ThighOrTrunk;
        if(name.Contains("Leg")) return Shin;
        return Other;
    }
    static int Side(string name)=>name.Contains("Left")?1:name.Contains("Right")?2:0;
    sealed class Surface
    {
        public readonly SkinnedMeshRenderer smr;
        public readonly int[] indices,regions,flags,thighSide,feet;
        public readonly bool[] hem,seat;
        public Surface(SkinnedMeshRenderer r,float threshold=0)
        {
            smr=r;
            var mesh=r.sharedMesh;
            indices=mesh.triangles;
            var w=mesh.boneWeights;
            var bones=r.bones;
            if(w.Length!=mesh.vertexCount || indices.Length==0) throw new Exception("Missing R3 geometry or weights on "+r.name);
            var names=Array.ConvertAll(bones,b=>b?b.name:"");
            var groups=Array.ConvertAll(names,Region);
            int count=indices.Length/3;
            regions=new int[count];flags=new int[count];thighSide=new int[count];
            feet=new int[w.Length];seat=new bool[w.Length];hem=new bool[count];
            var low=new bool[w.Length];
            if(threshold>0)
            {
                var bind=mesh.bindposes;
                int h=Array.FindIndex(names,s=>s.EndsWith("Hips")),u=Array.FindIndex(names,s=>s.EndsWith("Head"));
                if(h>=0 && u>=0)
                {
                    Vector3 hip=bind[h].inverse.MultiplyPoint3x4(Vector3.zero);
                    var up=bind[u].inverse.MultiplyPoint3x4(Vector3.zero)-hip;
                    int axis=Mathf.Abs(up.x)>Mathf.Abs(up.y)?0:1;
                    if(Mathf.Abs(up.z)>Mathf.Abs(up[axis]))axis=2;
                    float scale=Mathf.Sign(up[axis])*(up.magnitude>10 ? .01f : up.magnitude<.04f ? 100f : 1f);
                    var rest=mesh.vertices;
                    if(hip[axis]*scale>.55f && hip[axis]*scale<1.4f)
                        for(int i=0;i<low.Length;i++)low[i]=rest[i][axis]*scale<threshold;
                }
            }
            for(int i=0;i<w.Length;i++)
            {
                var b=w[i].boneIndex0;
                feet[i]=groups[b]==Ankle?Side(names[b]):0;
                seat[i]=names[b].Contains("Hips");
            }
            var scores=new float[N];
            var sides=new float[3];
            for(int i=0;i<count;i++)
            {
                Array.Clear(scores,0,N);Array.Clear(sides,0,3);
                hem[i]=true;
                for(int j=0;j<3;j++)
                {
                    int vi=indices[3*i+j];var k=w[vi];
                    var b=k.boneIndex0;
                    flags[i]|=1<<groups[b]; hem[i]&=low[vi];
                    if(names[b].Contains("UpLeg"))sides[Side(names[b])]+=k.weight0;
                    if(k.weight0>0)scores[groups[b]]+=k.weight0;
                    if(k.weight1>0)scores[groups[k.boneIndex1]]+=k.weight1;
                    if(k.weight2>0)scores[groups[k.boneIndex2]]+=k.weight2;
                    if(k.weight3>0)scores[groups[k.boneIndex3]]+=k.weight3;
                }
                int pick=Other;
                for(int j=1;j<N;j++)if(scores[j]>scores[pick])pick=j;
                regions[i]=pick;
                thighSide[i]=sides[1]>sides[2]?1:sides[2]>0?2:0;
            }
        }
        public Tri Face(List<Vector3> vs,int i)
        {
            int k=3*i;
            return new Tri(vs[indices[k]],vs[indices[k+1]],vs[indices[k+2]]);
        }
    }

    sealed class Tree
    {
        public Surface mesh;
        readonly Node[] nodes;
        public readonly Tri[] faces;
        readonly int[] order;
        int used;
        public Tree(Surface s)
        {
            mesh=s;
            faces=new Tri[s.regions.Length];
            nodes=new Node[faces.Length*2];
            order=new int[faces.Length];
            for(int i=0;i<order.Length;i++)order[i]=i;
        }
        public void Update(List<Vector3> vs)
        {
            for(int i=0;i<faces.Length;i++)faces[i]=mesh.Face(vs,i);
            if(used==0)Build(0,faces.Length);
            Refit();
        }
        struct Node { public Vector3 lo,hi; public int first,count,l,r; }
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

        public void Visit(int id,in Tri t,B38Fit owner,int region,int flags,bool fromRobe=false,bool hem=false)
        {
            ref Node n=ref nodes[id];
            if(!Overlap(t,n.lo,n.hi))return;
            if(n.count==0)
            {
                Visit(n.l,t,owner,region,flags,fromRobe,hem);
                Visit(n.r,t,owner,region,flags,fromRobe,hem);
                return;
            }
            for(int j=n.first;j<n.first+n.count;j++)
            {
                int i=order[j];
                ref Tri p=ref faces[i];
                if(!Overlap(t,p.lo,p.hi)||!Crosses(t,p,out var mid))continue;
                var c=owner.counts;
                if(fromRobe){ c[9]++; if(hem)c[10]++; continue; }
                bool isFinger=(flags&(1<<Finger))!=0, isPalm=(flags&(1<<Palm))!=0;
                bool isArm=(flags&(1<<Arm))!=0||isFinger||isPalm;
                if(this==owner.robe)
                {
                    if(isArm){c[11]++;if(mesh.hem[i])c[12]++;}
                    if(isFinger)c[13]++;
                    if(isPalm)c[14]++;
                    continue;
                }
                int bucket=region;
                if(region==ThighOrTrunk && mid.sqrMagnitude<=.18f*.18f)bucket=Core;
                if(region==Shin && Mathf.Min((mid-owner.left).sqrMagnitude,(mid-owner.right).sqrMagnitude)<=.14f*.14f)bucket=Ankle;
                c[bucket]++;
                c[8]++;
                if(isArm)c[15]++;
                if(isFinger)c[16]++;
                if(isPalm)c[17]++;
            }
        }
    }

    readonly Surface skin;
    readonly Tree pants,robe;
    readonly Animator actor;
    readonly Transform hips,lf,rf;
    readonly Transform[] wrist=new Transform[2],index=new Transform[2],little=new Transform[2],knee=new Transform[2],upper=new Transform[2];
    readonly List<SkinnedMeshRenderer> shoes=new List<SkinnedMeshRenderer>();
    readonly SkinnedMeshRenderer bracelet;
    readonly Mesh bake;
    readonly List<Vector3> points=new List<Vector3>();
    readonly string file;
    int samples;
    Vector3 left,right;
    const string Columns="pelvisCore\totherTrunkThigh\tfootAnkle\tshin\tarm\tpalm\tfinger\tother\tbody_pants\trobe_pants\them_pants\tarms_robe\tarms_hem\tfingers_robe\tpalms_robe\tarms_pants\tfingers_pants\tpalms_pants";
    readonly int[] counts=new int[18],frames=new int[18],maxima=new int[18],totals=new int[18];
    readonly StringBuilder report=new StringBuilder("frame\t"+Columns+"\trootY\tfloorY\thipsY\tseatMinY\tsoleLY\tsoleRY\tsoleLGap\tsoleRGap\tseatGap\tobject67ToLWrist\tobject67ToRWrist");
    public float FloorY=float.NaN;
    public float SeatY=float.NaN;
    public B38Fit(Animator body,string outputFile)
    {
        actor=body;
        file=outputFile;
        SkinnedMeshRenderer bod=null,pant=null,top=null;
        foreach(var r in body.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if(!r.sharedMesh)continue;
            switch(r.name)
            {
                case "Body":case "bod":bod=r;break;
                case "Object_29":case "pants.001":pant=r;break;
                case "clothePadme":top=r;break;
                case "Object_11.124":case "Object_11.126":if(r.enabled)shoes.Add(r);break;
                case "Object_67":bracelet=r;break;
            }
        }
        hips=body.GetBoneTransform(HumanBodyBones.Hips);
        lf=body.GetBoneTransform(HumanBodyBones.LeftFoot);
        rf=body.GetBoneTransform(HumanBodyBones.RightFoot);
        if(!bod || !pant || !top || !hips || !lf || !rf)throw new Exception("Missing R3 body/garments/humanoid on "+body.name);
        skin=new Surface(bod);
        pants=new Tree(new Surface(pant));
        robe=new Tree(new Surface(top,pant.name=="Object_29"?1.1455f:1.18637f));
        basisLog.AppendLine("Actor "+body.name+"; "+bod.sharedMesh.name+" vs "+pant.sharedMesh.name+" and "+top.sharedMesh.name+"; hem triangles="+Array.FindAll(robe.mesh.hem,v=>v).Length+"/"+robe.faces.Length+"; shoe parts="+shoes.Count);
        for(int i=0;i<2;i++)
        {
            wrist[i]=actor.GetBoneTransform(i==0?HumanBodyBones.LeftHand:HumanBodyBones.RightHand);
            index[i]=actor.GetBoneTransform(i==0?HumanBodyBones.LeftIndexProximal:HumanBodyBones.RightIndexProximal);
            little[i]=actor.GetBoneTransform(i==0?HumanBodyBones.LeftLittleProximal:HumanBodyBones.RightLittleProximal);
            knee[i]=actor.GetBoneTransform(i==0?HumanBodyBones.LeftLowerLeg:HumanBodyBones.RightLowerLeg);
            upper[i]=actor.GetBoneTransform(i==0?HumanBodyBones.LeftUpperLeg:HumanBodyBones.RightUpperLeg);
            foreach(string k in new[]{"palmX","palmY","palmZ","kneeX","kneeY","kneeZ","wristX","wristY","wristZ","thighY","robeY","palmSkinY","palmToThigh","skinToThigh","skinToCloth","thighFraction","axisDistance"})
                report.Append('\t').Append(i==0?"L_":"R_").Append(k);
        }
        report.AppendLine();
        bake=new Mesh{hideFlags=HideFlags.HideAndDontSave};
    }
    void Bake(SkinnedMeshRenderer r)
    {
        bake.Clear();
        r.BakeMesh(bake,false);
        bake.GetVertices(points);
        if(points.Count!=r.sharedMesh.vertexCount)throw new Exception("Art38: count mismatch on "+r.name);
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

    static float Min(float a,float b)=>float.IsNaN(a)?b:float.IsNaN(b)?a:Mathf.Min(a,b);
    static float Max(float a,float b)=>float.IsNaN(a)?b:float.IsNaN(b)?a:Mathf.Max(a,b);
    static float AtXZ(in Tri t,Vector3 p)
    {
        if(p.x<t.lo.x||p.x>t.hi.x||p.z<t.lo.z||p.z>t.hi.z)return float.NaN;
        var u=t.b-t.a;var v=t.c-t.a;var w=p-t.a;
        float det=u.x*v.z-u.z*v.x;
        if(Mathf.Abs(det)<1e-10f)return float.NaN;
        float a=(w.x*v.z-w.z*v.x)/det,b=(u.x*w.z-u.z*w.x)/det;
        if(a<0||b<0||a+b>1)return float.NaN;
        return t.a.y+a*u.y+b*v.y;
    }
    void Value(float y)=>report.Append('\t').Append(y.ToString("F6",System.Globalization.CultureInfo.InvariantCulture));
    void XYZ(Vector3 v){Value(v.x);Value(v.y);Value(v.z);}
    Vector3 Rel(Transform t)=>t?t.position-hips.position:Vector3.one*float.NaN;
    readonly float[] sole=new float[2],underside=new float[2];
    readonly Vector3[] palm=new Vector3[2];
    void Measure(int side)
    {
        var p=palm[side];
        var k=Rel(knee[side]);var u=Rel(upper[side]);
        XYZ(p);XYZ(k);XYZ(Rel(wrist[side]));
        float thigh=float.NaN,cloth=float.NaN;
        for(int i=0;i<pants.faces.Length;i++)if(pants.mesh.thighSide[i]==side+1)
            thigh=Max(thigh,AtXZ(pants.faces[i],p));
        for(int i=0;i<robe.faces.Length;i++)if(robe.mesh.hem[i])
            cloth=Max(cloth,AtXZ(robe.faces[i],p));
        Value(thigh);Value(cloth);Value(underside[side]);
        Value(p.y-thigh);Value(underside[side]-thigh);Value(underside[side]-Max(thigh,cloth));
        var axis=k-u;axis.y=0;var delta=p-u;delta.y=0;
        var t=axis.sqrMagnitude>1e-8f?Vector3.Dot(delta,axis)/axis.sqrMagnitude:float.NaN;
        Value(t);Value((delta-axis*Mathf.Clamp01(t)).magnitude);
    }
    public void Sample(int frame)
    {
        Array.Clear(counts,0,counts.Length);
        left=Rel(lf);right=Rel(rf);
        for(int i=0;i<2;i++)
        {
            sole[i]=underside[i]=float.NaN;
            palm[i]=(Rel(index[i])+Rel(little[i]))*.5f;
        }
        float seat=float.NaN;
        Bake(pants.mesh.smr);
        pants.Update(points);
        for(int i=0;i<points.Count;i++)if(pants.mesh.seat[i])seat=Min(seat,points[i].y);
        Bake(robe.mesh.smr);
        robe.Update(points);
        for(int i=0;i<robe.faces.Length;i++)
            pants.Visit(0,robe.faces[i],this,Other,0,true,robe.mesh.hem[i]);
        Bake(skin.smr);
        for(int i=0;i<points.Count;i++)if(skin.feet[i]>0)
        {
            int s=skin.feet[i]-1;
            sole[s]=Min(sole[s],points[i].y);
        }
        for(int i=0;i<skin.regions.Length;i++)
        {
            var t=skin.Face(points,i);
            var flags=skin.flags[i];
            pants.Visit(0,t,this,skin.regions[i],flags);
            if((flags&((1<<Arm)|(1<<Palm)|(1<<Finger)))!=0)
            {
                robe.Visit(0,t,this,skin.regions[i],flags);
                if((flags&((1<<Palm)|(1<<Finger)))!=0)
                for(int s=0;s<2;s++)
                {
                    float y=AtXZ(t,palm[s]);
                    if(Mathf.Abs(y-palm[s].y)<.065f)underside[s]=Min(underside[s],y);
                }
            }
        }
        foreach(var r in shoes)
        {
            Bake(r);
            Vector3 center=Vector3.zero;
            foreach(var p in points)center+=p;
            center/=points.Count;
            int side=(center-left).sqrMagnitude<(center-right).sqrMagnitude?0:1;
            foreach(var p in points)sole[side]=Min(sole[side],p.y);
        }
        Vector3 gold=Vector3.one*float.NaN;
        if(bracelet)
        {
            Bake(bracelet);gold=Vector3.zero;
            foreach(var p in points)gold+=p;
            gold/=points.Count;
        }
        report.Append(frame);
        for(int i=0;i<counts.Length;i++)
        {
            if(counts[i]>0)frames[i]++;
            maxima[i]=Math.Max(maxima[i],counts[i]);
            totals[i]+=counts[i];
            report.Append('\t').Append(counts[i]);
        }
        float h=hips.position.y;
        Value(actor.transform.position.y);Value(FloorY);Value(h);Value(seat+h);
        Value(sole[0]+h);Value(sole[1]+h);Value(sole[0]+h-FloorY);Value(sole[1]+h-FloorY);Value(seat+h-SeatY);
        Value(Vector3.Distance(gold,Rel(wrist[0])));Value(Vector3.Distance(gold,Rel(wrist[1])));
        Measure(0);Measure(1);
        report.AppendLine();
        samples++;
    }
    public void Dispose()
    {
        if(bake)UnityEngine.Object.DestroyImmediate(bake);
        var dir=Path.GetDirectoryName(file);
        if(!string.IsNullOrEmpty(dir))Directory.CreateDirectory(dir);
        File.WriteAllText(file,report.ToString());
        File.WriteAllText(file+".summary.txt",
            "Samples="+samples+"\n"+basisLog+
            "Strict transverse triangle pairs, 2 micrometre tolerance, not visible holes or depth. First eight categories partition body_pants by summed weights. Pelvis core = trunk/thigh within 18 cm of Hips. Foot/ankle includes shin within 14 cm of ankle.\n"+
            "Arm/palm/finger diagnostics overlap, any vertex dominant weight. Arms include shoulder, palm and fingers. Hem = all three bind vertices below female 1.1455 or male 1.18637 metres using inferred upright axis. Check nonzero hem count before interpreting hem subsets.\n"+
            "Metres. Root/hips/sole/seat heights in world Y. Sole minimum of foot/toe vertices and enabled shoes. Seat minimum of hips-dominant trousers vertices. Ground and seat gaps require explicit FloorY and SeatY. Object_67 vertex centroid to wrists, identity not assumed.\n"+
            "L/R coordinates relative to hips in world axes. Palm = midpoint index/little proximal. Vertical surface projections take topmost ipsilateral thigh-weighted trousers, topmost hem and bottom hand skin within 65 mm of palm. Signed gap + above, NaN unavailable. Thigh fraction along top leg XZ from hip joint to knee, axis distance to segment in XZ.\n"+
            Columns+"\nAffected frames: "+string.Join(",",frames)+"\nPeak pair counts: "+string.Join(",",maxima)+"\nTotal pair counts: "+string.Join(",",totals)+"\n");
    }
}
#endif
