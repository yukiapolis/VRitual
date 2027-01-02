using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class CourtyardCast : MonoBehaviour
{
    public RuntimeAnimatorController guide,female,male,elder,gazer;
    public GameObject stool;
    public float approach=1.85f, release=2.65f;
    public Vector3 grassCenter=new Vector3(-3f,.21f,4.2f);
    Transform viewer, destination;
    Animator seatedActor, lyingActor;
    readonly List<GameObject> lids=new List<GameObject>();
    readonly List<Renderer> eyes=new List<Renderer>();
    readonly List<Object> owned=new List<Object>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Register()
    {
        SceneManager.sceneLoaded-=Attach;
        SceneManager.sceneLoaded+=Attach;
    }
    static void Attach(Scene scene,LoadSceneMode mode)
    {
        if(scene.name!="OpeningCourtyardPreview")return;
        foreach(var root in scene.GetRootGameObjects())
            if(root.GetComponentInChildren<CourtyardCast>(true))return;
        var prefab=Resources.Load<CourtyardCast>("CourtyardCast");
        if(prefab)SceneManager.MoveGameObjectToScene(Instantiate(prefab).gameObject,scene);
    }
    Animator Bind(string name,RuntimeAnimatorController controller)
    {
        var go=GameObject.Find(name);
        var a=go?go.GetComponent<Animator>():null;
        if(!a||!a.avatar||!a.avatar.isHuman){Debug.LogWarning("Check courtyard actor: "+name);return null;}
        a.runtimeAnimatorController=controller;a.applyRootMotion=false;
        a.cullingMode=AnimatorCullingMode.AlwaysAnimate;
        return a;
    }
    IEnumerator Start()
    {
        var g=Bind("Lobby_Unisex_Test",guide);
        if(!g)yield break;
        destination=g.transform;
        var behavior=g.GetComponent<LobbyGuideBehavior>();
        viewer=behavior?behavior.viewer:null;
        if(!viewer&&Camera.main)viewer=Camera.main.transform;
        if(!viewer){Debug.LogWarning("No courtyard viewer");yield break;}
        // The current guide uses a procedural wave. Leave the Wave trigger available
        // to the guide script without applying two simultaneous arm poses.
        var f=Bind("Villager_CompanionA",female);
        var m=Bind("Villager_CompanionB",male);
        var e=Bind("Villager_Elder",elder);
        var chatter=FindFirstObjectByType<LobbyVillagerChatter>();
        if(f&&m)
        {
            if(chatter){chatter.StopAllCoroutines();chatter.enabled=false;}
            StartCoroutine(Conversation(f,m,chatter));
        }
        if(e)
        {
            if(!GameObject.Find("Elder_SeatStool")&&stool)
                Instantiate(stool,e.transform.position,e.transform.rotation,e.transform.parent).name="Elder_SeatStool";
            var seat=GameObject.Find("Elder_SeatStool");
            if(seat)
            {
                // The stool FBX uses local +Z for the cushion normal.
                var cushion=seat.transform.Find("StoolCushion");
                if(cushion && Mathf.Abs(Vector3.Dot(seat.transform.forward,Vector3.up))<.2f)
                {
                    seat.transform.rotation=e.transform.rotation*Quaternion.Euler(-90,0,0);
                    seat.transform.localScale=new Vector3(1,1,1.21f);
                    seat.transform.position=e.transform.position+e.transform.forward*.035f;
                }
            }
            seatedActor=e;
            PrepareEyes(e); Closed(true);
            StartCoroutine(Rest(e,true));
        }
        if(m)
        {
            var anchor=GameObject.Find("Courtyard_GrassAnchor");
            Vector3 spot=anchor?anchor.transform.position:grassCenter;
            bool found=false;
            for(int i=0;i<12&&!found;i++)
            {
                var candidate=spot+Quaternion.Euler(0,i*137.5f,0)*Vector3.forward*(i*.21f);
                if(!Physics.Raycast(candidate+Vector3.up*1.25f,Vector3.down,out var hit,1.65f,~0,QueryTriggerInteraction.Ignore)
                    ||hit.normal.y<.96f||Mathf.Abs(hit.point.y-spot.y)>.25f)continue;
                if(Physics.CheckBox(hit.point+Vector3.up*.83f,new Vector3(.65f,.75f,1.22f),Quaternion.identity,~0,QueryTriggerInteraction.Ignore))continue;
                spot=hit.point;found=true;
            }
            if(!found){Debug.LogWarning("Place Courtyard_GrassAnchor at a clear floor location.");yield break;}
            if(GameObject.Find("Villager_Stargazer"))yield break;
            var clone=Instantiate(m.gameObject,spot,Quaternion.identity,m.transform.parent);
            clone.name="Villager_Stargazer";
            foreach(var s in clone.GetComponentsInChildren<AudioSource>()){s.Stop();s.enabled=false;}
            var a=clone.GetComponent<Animator>();a.runtimeAnimatorController=gazer;a.applyRootMotion=false;a.speed=1f;
            lyingActor=a;
            Grass(spot);
            StartCoroutine(Rest(a,false));
        }
        yield break;
    }
    static Vector3 Flat(Vector3 v)=>Vector3.ProjectOnPlane(v,Vector3.up);
    float Distance(Animator a)=>Flat(viewer.position-a.transform.position).magnitude;
    static void Play(Animator a,string id,float seconds=.25f)
        =>a.CrossFadeInFixedTime("Base Layer."+id,seconds,0,0);
    IEnumerator Turn(Animator a,Quaternion target)
    {
        while(Quaternion.Angle(a.transform.rotation,target)>1f)
        {
            a.transform.rotation=Quaternion.RotateTowards(a.transform.rotation,target,135*Time.deltaTime);
            yield return null;
        }
        a.transform.rotation=target;
    }
    IEnumerator Indicate(Animator a)
    {
        if(!actors.Contains(a))actors.Add(a);
        var dir=Flat(destination.position-a.transform.position);
        if(dir.sqrMagnitude<.01f){a.speed=1f;yield break;}
        yield return Turn(a,Quaternion.LookRotation(dir));
        a.speed=1f;
        Play(a,"Point");
        yield return new WaitForSeconds(.3f);
        while(a.GetCurrentAnimatorStateInfo(0).IsName("Point")&&a.GetCurrentAnimatorStateInfo(0).normalizedTime<.97f)
            yield return null;
        // Hold the final relaxed pose until the visitor leaves.
    }
    static float FindPointEnd(Animator a)
    {
        foreach(var clip in a.runtimeAnimatorController.animationClips)
            if(clip.name=="Villager_Point")return clip.length-.05f;
        return 0f;
    }
    IEnumerator Rest(Animator a,bool seated)
    {
        var home=a.transform.rotation;
        var origin=a.transform.position;
        var capsule=a.GetComponent<CapsuleCollider>();
        Vector3 center=capsule?capsule.center:Vector3.zero;
        float height=capsule?capsule.height:0;
        float dwellNeeded=seated?1.5f:2.2f;
        float leaveDist=Mathf.Max(release,3.8f);
        float retriggerDist=Mathf.Max(leaveDist+1.0f,4.8f);
        while(a&&viewer)
        {
            if(!seated&&capsule){capsule.direction=2;capsule.center=new Vector3(0,.22f,-.12f);capsule.height=1.83f;}
            // Wait until player genuinely lingers nearby (just walking past won't make them jump up!)
            float dwell=0f;
            while(a&&viewer&&dwell<dwellNeeded)
            {
                if(Distance(a)<=approach) dwell+=Time.deltaTime;
                else dwell=0f;
                yield return null;
            }
            if(!a||!viewer)yield break;
            if(seated){Closed(false);yield return new WaitForSeconds(.55f);}
            if(!seated&&capsule){capsule.direction=1;capsule.center=center;capsule.height=height;}
            Play(a,"Rise",.4f);
            yield return new WaitForSeconds(.46f);
            float deadline=Time.time+8f;
            while(a.GetCurrentAnimatorStateInfo(0).normalizedTime<.98f&&Time.time<deadline)yield return null;
            if(seated)
            {
                // Preserve the forward step baked into the sit-to-stand clip during turning.
                var hips=a.GetBoneTransform(HumanBodyBones.Hips);
                var from=a.transform.position;
                var standing=from+Flat(hips.position-from);
                a.CrossFadeInFixedTime("Base Layer.Point",.32f,0,Mathf.Max(0, FindPointEnd(a)));
                for(float t=0;t<.32f;t+=Time.deltaTime)
                {
                    a.transform.position=Vector3.Lerp(from,standing,t/.32f);
                    yield return null;
                }
                a.transform.position=standing;
            }
            // First turn to look at the player briefly before pointing the way
            var toPlayer=Flat(viewer.position-a.transform.position);
            if(toPlayer.sqrMagnitude>.01f)
            {
                yield return Turn(a,Quaternion.LookRotation(toPlayer));
                yield return new WaitForSeconds(.85f);
            }
            yield return Indicate(a);
            // Hold relaxed standing pose until player actually leaves the area (prevents jittery sit/stand loops)
            while(a&&viewer&&Distance(a)<leaveDist)yield return null;
            if(!a||!viewer)yield break;
            yield return Turn(a,home);
            Play(a,"Return",.36f);
            if(seated)
            {
                var from=a.transform.position;
                for(float t=0;t<.36f;t+=Time.deltaTime)
                {
                    a.transform.position=Vector3.Lerp(from,origin,t/.36f);
                    yield return null;
                }
                a.transform.position=origin;
            }
            yield return new WaitForSeconds(seated?.09f:.45f);
            deadline=Time.time+8f;
            while(Time.time<deadline&&a.GetCurrentAnimatorStateInfo(0).normalizedTime<.98f)yield return null;
            Play(a,"Loop",.42f);
            if(seated){yield return new WaitForSeconds(.45f);Closed(true);}
            // Cooldown: stay seated/lying until player walks well away AND at least 20s pass
            float cooldownUntil=Time.time+20f;
            while(a&&viewer&&(Time.time<cooldownUntil||Distance(a)<retriggerDist))yield return null;
        }
    }
    AudioSource Voice(Animator a)
    {
        var s=a.gameObject.AddComponent<AudioSource>();s.spatialBlend=1;s.minDistance=1.2f;s.maxDistance=5.2f;
        s.rolloffMode=AudioRolloffMode.Linear;s.volume=.55f;s.playOnAwake=false;return s;
    }
    IEnumerator Conversation(Animator a,Animator b,LobbyVillagerChatter chat)
    {
        var sa=Voice(a);var sb=Voice(b);bool first=true;
        var qa=a.transform.rotation;var qb=b.transform.rotation;
        float listenApproach=Mathf.Max(approach,2.5f);
        float leaveDist=Mathf.Max(release,3.8f);
        float playerListenTimer=0f;
        float pointCooldownUntil=0f;
        while(a&&b&&viewer)
        {
            float dist=Mathf.Min(Distance(a),Distance(b));
            // Only transition to looking at player & pointing AFTER player has listened to them talk for ~4 seconds!
            if(dist<listenApproach&&Time.time>=pointCooldownUntil&&playerListenTimer>=4.0f)
            {
                sa.Stop();sb.Stop();
                // Step 1: Both turn to look at the player first and acknowledge them
                var lookA=Flat(viewer.position-a.transform.position);
                var lookB=Flat(viewer.position-b.transform.position);
                Coroutine tB=lookB.sqrMagnitude>.01f?StartCoroutine(Turn(b,Quaternion.LookRotation(lookB))):null;
                if(lookA.sqrMagnitude>.01f)yield return Turn(a,Quaternion.LookRotation(lookA));
                if(tB!=null)yield return tB;
                yield return new WaitForSeconds(1.1f);

                // Step 2: Then point toward the Guide & Jade Mirror
                a.speed=b.speed=0f;
                var other=StartCoroutine(Indicate(b));yield return Indicate(a);yield return other;
                while(Mathf.Min(Distance(a),Distance(b))<leaveDist)yield return null;
                other=StartCoroutine(Turn(b,qb));yield return Turn(a,qa);yield return other;
                playerListenTimer=0f;
                pointCooldownUntil=Time.time+22f;
                continue;
            }
            Play(a,first?"Loop":"Nod");Play(b,first?"Nod":"Loop");
            var pool=chat?(first?chat.clipsA:chat.clipsB):null;
            if(chat&&(pool==null||pool.Length==0))pool=chat.voiceClips;
            var clip=pool!=null&&pool.Length>0?pool[Random.Range(0,pool.Length)]:null;
            var source=first?sa:sb;
            if(clip){source.clip=clip;source.Play();}
            float until=Time.time+(clip?clip.length+.35f:3.1f);
            while(Time.time<until)
            {
                float d=Mathf.Min(Distance(a),Distance(b));
                if(d<listenApproach&&Time.time>=pointCooldownUntil)
                {
                    playerListenTimer+=Time.deltaTime;
                    if(playerListenTimer>=4.0f&&!source.isPlaying)break;
                }
                else if(d>leaveDist)
                {
                    playerListenTimer=0f;
                }
                yield return null;
            }
            first=!first;
        }
    }
    // Measured on the two refined rigs, relative to their floor-level roots.
    // Offset only the evaluated pose. Never accumulate changes on the actor transform.
    static float Lift(AnimatorStateInfo state,bool seated)
    {
        if(state.IsName("Loop"))return seated?.037f:.119f;
        bool rise=state.IsName("Rise");
        if(!rise&&!state.IsName("Return"))return 0;
        float t=Mathf.Clamp01(state.normalizedTime);
        if(!rise)t=1f-t;
        if(seated)return Mathf.Lerp(.063f,-.04f,Mathf.SmoothStep(0,1,(t-.23f)/.22f));
        return Mathf.Lerp(.04f,.008f,t);
    }
    static void Ground(Animator a,bool seated)
    {
        if(!a||!a.isInitialized)return;
        float lift=Lift(a.GetCurrentAnimatorStateInfo(0),seated);
        if(a.IsInTransition(0))
            lift=Mathf.Lerp(lift,Lift(a.GetNextAnimatorStateInfo(0),seated),a.GetAnimatorTransitionInfo(0).normalizedTime);
        var pelvis=a.GetBoneTransform(HumanBodyBones.Hips);
        if(pelvis)pelvis.position+=Vector3.up*lift;
    }
    void LateUpdate()
    {
        if(!destination)return;
        Ground(seatedActor,true);
        Ground(lyingActor,false);
        foreach(var a in actors)
        {
            if(!a)continue;
            var state=a.GetCurrentAnimatorStateInfo(0);
            if(!state.IsName("Point"))continue;
            float t=state.normalizedTime;
            float weight=Mathf.SmoothStep(0,1,Mathf.Min((t-.15f)*5,(.88f-t)*5));
            if(weight<=0)continue;
            var shoulder=a.GetBoneTransform(HumanBodyBones.RightUpperArm);
            var hand=a.GetBoneTransform(HumanBodyBones.RightHand);
            if(!shoulder||!hand)continue;
            var delta=Quaternion.FromToRotation(hand.position-shoulder.position,destination.position+Vector3.up*1.18f-shoulder.position);
            shoulder.rotation=Quaternion.Slerp(Quaternion.identity,delta,weight)*shoulder.rotation;
        }
    }
    readonly List<Animator> actors=new List<Animator>();
    void Closed(bool value)
    {
        foreach(var r in eyes)if(r)r.enabled=!value;
        foreach(var l in lids)if(l)l.SetActive(value);
    }
    void PrepareEyes(Animator a)
    {
        var head=a.GetBoneTransform(HumanBodyBones.Head);
        Color skin=new Color(.49f,.355f,.39f);
        foreach(var r in a.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            if(!r.enabled)continue;
            if(r.name.StartsWith("eyelashes.")){eyes.Add(r);continue;}
            if(r.name!="Eye_L"&&r.name!="Eye_R")continue;
            var mesh=new Mesh();r.BakeMesh(mesh);var bounds=mesh.bounds;
            var p=r.transform.TransformPoint(bounds.center);
            Destroy(mesh);
            eyes.Add(r);
            var lid=GameObject.CreatePrimitive(PrimitiveType.Sphere);
            lid.name="Closed eyelid";Destroy(lid.GetComponent<Collider>());
            lid.transform.position=p;lid.transform.rotation=head.rotation;
            lid.transform.localScale=Vector3.one*.031f;
            lid.transform.SetParent(head,true);
            var mat=lid.GetComponent<Renderer>().material;
            mat.color=skin;owned.Add(mat);lids.Add(lid);
            var seam=lid.AddComponent<LineRenderer>();
            seam.useWorldSpace=false;seam.positionCount=11;
            seam.widthMultiplier=.0012f;
            var dark=new Material(mat);dark.color=new Color(.095f,.075f,.065f);
            owned.Add(dark);seam.sharedMaterial=dark;
            for(int i=0;i<11;i++)
            {
                float x=(i-5)*.084f, y=-.07f+.44f*x*x;
                seam.SetPosition(i,new Vector3(x,y,Mathf.Sqrt(.255f-x*x-y*y)));
            }
        }
        if(lids.Count!=2)Debug.LogWarning("Verify elder eyelid meshes on the current avatar.");
    }
    void Grass(Vector3 center)
    {
        var patch=new GameObject("Stargazer grass");patch.transform.SetParent(transform,false);
        patch.transform.position=center;
        var vertices=new List<Vector3>();var indices=new List<int>();var rng=new System.Random(87);
        for(int i=0;i<950;i++)
        {
            float angle=(float)rng.NextDouble()*6.283f;
            float rad=Mathf.Sqrt((float)rng.NextDouble());
            Vector3 p=new Vector3(Mathf.Cos(angle)*rad*1.1f,0,Mathf.Sin(angle)*rad*1.55f);
            if(Mathf.Abs(p.x)<.45f&&Mathf.Abs(p.z)<1f)continue;
            var side=Quaternion.Euler(0,(float)rng.NextDouble()*360,0)*Vector3.right*.013f;
            int k=vertices.Count;
            vertices.Add(p-side);vertices.Add(p+side);
            vertices.Add(p+Vector3.up*(.08f+(float)rng.NextDouble()*.13f)+Vector3.Cross(side,Vector3.up)*4);
            indices.AddRange(new[]{k,k+1,k+2,k+2,k+1,k});
        }
        var mesh=new Mesh();mesh.SetVertices(vertices);mesh.SetTriangles(indices,0);var normals=new Vector3[vertices.Count];
        for(int i=0;i<normals.Length;i++)normals[i]=Vector3.up;
        mesh.normals=normals;
        patch.AddComponent<MeshFilter>().sharedMesh=mesh;owned.Add(mesh);
        var mat=new Material(Shader.Find("Standard"));mat.color=new Color(.19f,.32f,.22f);owned.Add(mat);
        patch.AddComponent<MeshRenderer>().sharedMaterial=mat;
    }
    void OnDestroy(){foreach(var item in owned)if(item)Destroy(item);}
}

