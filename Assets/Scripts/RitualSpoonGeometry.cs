using System.Collections.Generic;
using UnityEngine;

// Finds the wider bowl end and the opposite grip on the original spoon mesh.
public static class RitualSpoonGeometry
{
    [System.Serializable] class Baked {public string meshName;public int vertexCount;public Vector3 tip,grip,axis;}
    static Baked cached;
    public static bool FindBaked(MeshFilter filter,Transform root,out Vector3 tip,out Vector3 grip,out Vector3 axis)
    {
        tip=grip=Vector3.zero;axis=Vector3.forward;
        if(cached==null){var asset=Resources.Load<TextAsset>("Interaction/RitualSpoonGeometry");if(!asset)return false;cached=JsonUtility.FromJson<Baked>(asset.text);}
        if(!filter||!filter.sharedMesh||filter.sharedMesh.name!=cached.meshName||filter.sharedMesh.vertexCount!=cached.vertexCount)return false;
        tip=root.InverseTransformPoint(filter.transform.TransformPoint(cached.tip));
        grip=root.InverseTransformPoint(filter.transform.TransformPoint(cached.grip));
        axis=root.InverseTransformVector(filter.transform.TransformVector(cached.axis)).normalized;
        return true;
    }
    public static bool Find(IList<Vector3> points,out Vector3 tip,out Vector3 grip,out Vector3 axis)
    {
        tip=grip=Vector3.zero;axis=Vector3.forward;if(points==null||points.Count<4)return false;
        Vector3 mean=Vector3.zero;foreach(var p in points)mean+=p;mean/=points.Count;
        var bounds=new Bounds(points[0],Vector3.zero);foreach(var p in points)bounds.Encapsulate(p);
        axis=bounds.size.x>bounds.size.z?(bounds.size.x>bounds.size.y?Vector3.right:Vector3.up):(bounds.size.z>bounds.size.y?Vector3.forward:Vector3.up);
        for(int iteration=0;iteration<20;iteration++){Vector3 next=Vector3.zero;foreach(var p in points){var d=p-mean;next+=d*Vector3.Dot(d,axis);}if(next.sqrMagnitude<1e-16f)return false;axis=next.normalized;}
        float lo=float.PositiveInfinity,hi=float.NegativeInfinity;foreach(var p in points){float along=Vector3.Dot(p-mean,axis);lo=Mathf.Min(lo,along);hi=Mathf.Max(hi,along);}float length=hi-lo;if(length<.01f)return false;
        float lowWidth=0,highWidth=0;foreach(var p in points){var d=p-mean;float along=Vector3.Dot(d,axis);float radius=(d-axis*along).sqrMagnitude;if(along<lo+length*.30f)lowWidth=Mathf.Max(lowWidth,radius);if(along>hi-length*.30f)highWidth=Mathf.Max(highWidth,radius);}
        if(lowWidth>highWidth){axis=-axis;float oldLo=lo;lo=-hi;hi=-oldLo;}
        Vector3 cap=Vector3.zero,handle=Vector3.zero;int caps=0,handles=0;
        foreach(var p in points){float along=Vector3.Dot(p-mean,axis);if(along>hi-length*.06f){cap+=p;caps++;}if(along>=lo+length*.10f&&along<=lo+length*.30f){handle+=p;handles++;}}
        if(caps==0||handles==0)return false;
        cap/=caps;tip=cap+axis*(hi-Vector3.Dot(cap-mean,axis));grip=handle/handles;return true;
    }
}
