using UnityEngine;
using UnityEngine.Rendering;

// Refined NPCs have spherical eyes but no lid bones or morphs. Two curved
// skin patches per eye follow the skull, independently of eyeball rotation.
internal sealed class RitualHostBlink
{
    const int Columns = 28, Rows = 10, Count = (Columns+1)*(Rows+1);
    readonly Mesh mesh;
    readonly Vector3[] normals = new Vector3[2*Count];
    readonly Vector3[] vertices = new Vector3[2*Count];
    readonly MeshRenderer[] lids = new MeshRenderer[2];
    readonly System.Collections.Generic.List<Renderer> lashes = new System.Collections.Generic.List<Renderer>();
    readonly System.Random random;
    readonly Material crease;
    float remaining, elapsed = -1;
    public float Closure { get; private set; }

    public RitualHostBlink(RitualHostRigBindings rig, Quaternion basis, bool male)
    {
        random = new System.Random(rig.GetInstanceID());
        remaining = male ? 1.7f : 2.8f;
        Material skin=null;
        float radius=0;
        foreach (var r in rig.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (r.name.StartsWith("eyelashes.") && r.enabled) lashes.Add(r);
            if (r.name == (male ? "Body" : "bod")) skin=r.sharedMaterial;
            if (r.name=="Eye_L" && r.sharedMesh)
                radius=r.sharedMesh.bounds.extents.y * rig.transform.lossyScale.y;
        }
        if (!skin || radius<.01f || radius>.03f)
        {
            Debug.LogWarning("Check refined host eye dimensions and skin before enabling blinks",rig);
            return;
        }
        mesh=new Mesh {name="Runtime eyelids"};
        mesh.MarkDynamic();
        crease = new Material(skin) {name="Lid margin",color=Color.Lerp(skin.color,Color.black,.72f)};
        Build(1);
        mesh.subMeshCount=2;
        var surface=new System.Collections.Generic.List<int>();
        var edge=new System.Collections.Generic.List<int>();
        for(int half=0;half<2;half++)
        for(int row=0;row<Rows;row++)
        for(int col=0;col<Columns;col++)
        {
            int a=half*Count+row*(Columns+1)+col, b=a+Columns+1;
            var indices=half==0 && row==0 ? edge : surface;
            if (half==0) indices.AddRange(new[]{a,a+1,b,b,a+1,b+1});
            else indices.AddRange(new[]{a,b,a+1,b,b+1,a+1});
        }
        mesh.SetTriangles(surface,0);
        mesh.SetTriangles(edge,1);
        mesh.bounds=new Bounds(Vector3.zero,Vector3.one*2.1f);
        for(int i=0;i<2;i++)
        {
            var eye=i==0 ? rig.LeftEye : rig.RightEye;
            var go=new GameObject("Lids_"+eye.name){layer=eye.gameObject.layer};
            go.transform.SetPositionAndRotation(eye.position,rig.Head.rotation*basis);
            go.transform.localScale=Vector3.one*(radius+.0007f);
            go.transform.SetParent(rig.Head,true);
            go.AddComponent<MeshFilter>().sharedMesh=mesh;
            var output=lids[i]=go.AddComponent<MeshRenderer>();
            output.sharedMaterials=new[]{skin,crease};
            output.shadowCastingMode=ShadowCastingMode.Off;
            output.enabled=false;
        }
    }

    void Build(float amount)
    {
        for(int col=0;col<=Columns;col++)
        {
            float angle=(col/(float)Columns-.5f)*Mathf.PI;
            float x=Mathf.Sin(angle), arc=Mathf.Cos(angle);
            float seam=-.22f+.16f*x*x;
            for(int half=0;half<2;half++)
            {
                float pole=half==0 ? 1.57f : -1.57f;
                float start=Mathf.Lerp(pole,seam+(half==0?-.05f:.05f),amount);
                for(int row=0;row<=Rows;row++)
                {
                    float t=row==0 ? 0 : .045f+.955f*(row-1)/(Rows-1);
                    float phi=Mathf.Lerp(start,pole,t);
                    int index=half*Count+row*(Columns+1)+col;
                    normals[index]=new Vector3(x,arc*Mathf.Sin(phi),arc*Mathf.Cos(phi));
                    vertices[index]=normals[index]*(half==0?1.005f:1f);
                }
            }
        }
        mesh.vertices=vertices;
        mesh.normals=normals;
    }

    public void Tick(float dt)
    {
        if (!mesh || dt<=0) return;
        if (elapsed<0)
        {
            remaining-=dt;
            if(remaining>0) return;
            elapsed=0;
        }
        elapsed+=Mathf.Min(.045f,dt);
        Closure=elapsed<.085f ? Mathf.SmoothStep(0,1,elapsed/.085f)
            : 1-Mathf.SmoothStep(0,1,(elapsed-.125f)/.135f);
        if (Closure>0) Build(Closure);
        foreach (var lash in lashes) if (lash) lash.enabled=Closure<.63f;
        foreach(var lid in lids) lid.enabled=Closure>0;
        if (elapsed>=.26f)
        {
            elapsed=-1;
            remaining=2.4f+3.1f*(float)random.NextDouble();
        }
    }
    public void Hide()
    {
        foreach(var lid in lids) if(lid) lid.enabled=false;
        foreach(var lash in lashes) if(lash) lash.enabled=true;
    }
    public void Dispose()
    {
        foreach(var lid in lids) if(lid) Object.Destroy(lid.gameObject);
        if(mesh) Object.Destroy(mesh);
        if(crease) Object.Destroy(crease);
    }
}
