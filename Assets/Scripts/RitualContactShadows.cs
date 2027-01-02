using UnityEngine;
using UnityEngine.Rendering;
using System.Collections.Generic;

// Small soft occlusion pads supplement the existing realtime shadows.
// Batch the three people into one mesh, split along the stone step.
[DefaultExecutionOrder(500)]
public sealed class RitualContactShadows : MonoBehaviour
{
    const float Edge=11.2655f;
    readonly List<Vector3> vertices=new List<Vector3>(144);
    readonly List<Vector3> coords=new List<Vector3>(144);
    readonly List<int> indices=new List<int>(216);
    readonly List<Transform> joints=new List<Transform>(15);
    Light key;
    Mesh mesh;
    Material material;
    Transform floor;
    Vector3 direction;

    public static void Bind(RitualOpeningPreview opening)
    {
        if(opening.GetComponentInChildren<RitualContactShadows>()) return;
        var shader=Resources.Load<Shader>("RitualContact");
        if(!shader) return;
        var go=new GameObject("Ritual contact shadows");
        go.transform.SetParent(opening.transform,false);
        var shadows=go.AddComponent<RitualContactShadows>();
        shadows.floor=opening.femaleSeat;
        foreach(var light in FindObjectsByType<Light>(FindObjectsSortMode.None))
            if(light.isActiveAndEnabled && light.type==LightType.Directional &&
               (!shadows.key || shadows.key.intensity<light.intensity)) shadows.key=light;
        foreach(var body in new[]{opening.maleVisible,opening.femaleVisible,opening.Space.player.playerAnimator})
        {
            if(!body || !body.isHuman) continue;
            foreach(var bone in new[]{HumanBodyBones.Hips,HumanBodyBones.LeftFoot,HumanBodyBones.LeftToes,
                HumanBodyBones.RightFoot,HumanBodyBones.RightToes})
                shadows.joints.Add(body.GetBoneTransform(bone));
        }
        shadows.mesh=new Mesh {name="Ritual contact pads"};
        shadows.mesh.MarkDynamic();
        go.AddComponent<MeshFilter>().sharedMesh=shadows.mesh;
        var display=go.AddComponent<MeshRenderer>();
        display.shadowCastingMode=ShadowCastingMode.Off;
        display.receiveShadows=false;
        display.sharedMaterial=shadows.material=new Material(shader);
    }

    void LateUpdate()
    {
        vertices.Clear();coords.Clear();indices.Clear();
        var ray=key && key.isActiveAndEnabled ? key.transform.forward : Vector3.down;
        direction=Vector3.ClampMagnitude(Vector3.ProjectOnPlane(ray,Vector3.up)/Mathf.Max(.2f,-ray.y),2);
        for(int i=0;i<joints.Count;i+=5)
        {
            var hips=joints[i];
            if(!hips || !hips.gameObject.activeInHierarchy) continue;
            float height=Mathf.Clamp(hips.position.y-Ground(hips.position.x),0,1.2f);
            Pad(hips.position+direction*(height*.11f),.49f,.43f,.23f-height*.07f);
            for(int j=i+1;j<i+5;j+=2)
            {
                var ankle=joints[j];
                if(!ankle) continue;
                var toe=joints[j+1];
                var p=toe ? Vector3.Lerp(ankle.position,toe.position,.45f) : ankle.position;
                float air=Mathf.Max(0,p.y-Ground(p.x)-.08f);
                float alpha=.33f*(1-Mathf.SmoothStep(0,1,air/.25f));
                if(alpha<.005f) continue;
                var offset=direction*(.014f+air*.32f);
                Pad(ankle.position+offset,.17f+air,.16f+air,alpha);
                if(toe) Pad(toe.position+offset,.15f+air,.14f+air,alpha*.8f);
            }
        }
        mesh.Clear();
        mesh.SetVertices(vertices);mesh.SetUVs(0,coords);mesh.SetTriangles(indices,0);
    }

    float Ground(float x) => floor.position.y+(x<Edge?RitualSpaceBindings.FrontTile:RitualSpaceBindings.RearTile);

    void Pad(Vector3 center,float rx,float rz,float opacity)
    {
        float a=center.x-rx,b=center.x+rx;
        if(a<Edge) Strip(a,Mathf.Min(Edge,b));
        if(b>Edge) Strip(Mathf.Max(Edge,a),b);
        void Strip(float x0,float x1)
        {
            int n=vertices.Count;
            float y=Ground((x0+x1)*.5f)+.004f;
            Corner(x0,-1);Corner(x0,1);Corner(x1,1);Corner(x1,-1);
            indices.Add(n);indices.Add(n+1);indices.Add(n+2);
            indices.Add(n);indices.Add(n+2);indices.Add(n+3);
            void Corner(float x,float v)
            {
                vertices.Add(transform.InverseTransformPoint(new Vector3(x,y,center.z+v*rz)));
                coords.Add(new Vector3((x-center.x)/rx,v,opacity));
            }
        }
    }

    void OnDestroy()
    {
        if(mesh) Destroy(mesh);
        if(material) Destroy(material);
    }
}
