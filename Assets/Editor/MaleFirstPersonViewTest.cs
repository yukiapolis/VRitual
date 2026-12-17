using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

public static class MaleFirstPersonViewTest
{
    [MenuItem("Tools/VRitual/Validation/Inspect Male First Person View")]
    public static void Inspect()
    {
        if (Application.isPlaying) throw new System.Exception("Stop Play first.");
        var scene = SceneManager.GetSceneByPath("Assets/Scenes/Diagnostics/MaleHandsTest.unity");
        if (!scene.isLoaded) throw new System.Exception("Open the hand-test scene first.");
        var all = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).ToArray();
        var body = all.First(t => t.name == "MaleHandsPreviewBody").gameObject;
        var main = all.Select(t => t.GetComponent<Camera>()).First(c => c && c.CompareTag("MainCamera"));
        var animator = body.GetComponent<Animator>();
        var head = animator.GetBoneTransform(HumanBodyBones.Head);
        var renderers = body.GetComponentsInChildren<SkinnedMeshRenderer>();
        if (!AssetDatabase.IsValidFolder("Assets/Scenes/Diagnostics/MaleViewMeshes")) AssetDatabase.CreateFolder("Assets/Scenes/Diagnostics", "MaleViewMeshes");
        AnimationMode.StartAnimationMode();
        try
        {
            var idle = AssetDatabase.LoadAllAssetsAtPath("Assets/Models/Human/Idle.fbx").OfType<AnimationClip>().First(c => !c.name.StartsWith("__preview__"));
            AnimationMode.BeginSampling(); AnimationMode.SampleAnimationClip(body,idle,1); AnimationMode.EndSampling();
            Capture(main,scene,60,"male-lookdown-before.png");
            int hidden = 0, trimmed = 0, removed = 0;
            foreach (var renderer in renderers)
            {
                var mesh = renderer.sharedMesh;
                if (!mesh || !head) continue;
                var bones = renderer.bones;
                var headBones = bones.Select(b => b && (b == head || b.IsChildOf(head))).ToArray();
                var weights = mesh.boneWeights;
                if (weights.Length != mesh.vertexCount) continue;
                var mask = weights.Select(w => HeadWeight(w,headBones) >= 0.5f).ToArray();
                if (!mask.Any(v=>v)) continue;
                if (mask.All(v=>v))
                {
                    renderer.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                    hidden++;
                    Debug.Log("[MaleFirstPersonView] Head-only renderer hidden: " + renderer.name);
                    continue;
                }
                var clone = Object.Instantiate(mesh); clone.name = mesh.name + "_FirstPersonPreview";
                int removedHere = 0;
                for (int sub = 0; sub < mesh.subMeshCount; sub++)
                {
                    var original = mesh.GetTriangles(sub); var keep = new List<int>();
                    for (int i=0;i<original.Length;i+=3)
                    {
                        if (mask[original[i]] || mask[original[i+1]] || mask[original[i+2]]) { removedHere++; continue; }
                        keep.Add(original[i]); keep.Add(original[i+1]); keep.Add(original[i+2]);
                    }
                    clone.SetTriangles(keep,sub);
                }
                if (removedHere==0) { Object.DestroyImmediate(clone); continue; }
                var path = AssetDatabase.GenerateUniqueAssetPath("Assets/Scenes/Diagnostics/MaleViewMeshes/" + renderer.name.Replace('/','_') + ".asset");
                AssetDatabase.CreateAsset(clone,path); renderer.sharedMesh = clone;
                trimmed++; removed += removedHere;
                Debug.Log($"[MaleFirstPersonView] Mixed renderer {renderer.name}: removed {removedHere} head triangles; body retained.");
            }
            Capture(main,scene,60,"male-lookdown-after-60.png");
            Capture(main,scene,80,"male-lookdown-after-80.png");
            Debug.Log($"[MaleFirstPersonView] hiddenHeadRenderers={hidden}; trimmedMeshes={trimmed}; removedHeadTriangles={removed}; camera={main.transform.position:F3}; head={head.position:F3}");
        }
        finally { AnimationMode.StopAnimationMode(); }
        AssetDatabase.SaveAssets();
        EditorSceneManager.SaveScene(scene);
    }
    [MenuItem("Tools/VRitual/Validation/Align Male Preview Body To Eye Height")]
    public static void AlignPreview()
    {
        var scene=SceneManager.GetSceneByPath("Assets/Scenes/Diagnostics/MaleHandsTest.unity");
        if (!scene.isLoaded || Application.isPlaying) throw new System.Exception("Open test in edit mode.");
        var all=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Transform>(true)).ToArray();
        var body=all.First(t=>t.name=="MaleHandsPreviewBody");
        var camera=all.Select(t=>t.GetComponent<Camera>()).First(c=>c && c.CompareTag("MainCamera"));
        var animator=body.GetComponent<Animator>();
        var clip=AssetDatabase.LoadAllAssetsAtPath("Assets/Models/Human/Idle.fbx").OfType<AnimationClip>().First(c=>!c.name.StartsWith("__preview__"));
        AnimationMode.StartAnimationMode();
        Vector3 scale,position;
        try
        {
            AnimationMode.BeginSampling(); AnimationMode.SampleAnimationClip(body.gameObject,clip,1); AnimationMode.EndSampling();
            var head=animator.GetBoneTransform(HumanBodyBones.Head);
            float floor=body.parent.position.y;
            float ratio=(camera.transform.position.y-floor)/(head.position.y-body.position.y+0.07f);
            scale=body.localScale*ratio;
            var scaledHead=body.position+(head.position-body.position)*ratio;
            var estimatedEyes=scaledHead+Vector3.up*0.07f*ratio+body.forward*0.08f*ratio;
            position=body.position+new Vector3(camera.transform.position.x-estimatedEyes.x,0,camera.transform.position.z-estimatedEyes.z);
            position.y=floor;
            Debug.Log($"[MaleFirstPersonView] Test body eye calibration: scale={scale:F3}; position={position:F3}; floor={floor:F3}. Camera unchanged.");
        }
        finally { AnimationMode.StopAnimationMode(); }
        body.localScale=scale; body.position=position;
        animator.Rebind(); animator.Update(0);
        EditorSceneManager.SaveScene(scene);
    }
    [MenuItem("Tools/VRitual/Validation/Start Male First Person Test")]
    public static void StartTest()
    {
        SessionState.SetString("VRitual.MaleHandsTest.PriorEntry",EditorSceneManager.playModeStartScene ? AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene) : "");
        EditorSceneManager.playModeStartScene=AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/Scenes/Diagnostics/MaleHandsTest.unity");
    }
    [MenuItem("Tools/VRitual/Validation/Show Male Preview Hands In View")]
    public static void ShowHands()
    {
        if (!Application.isPlaying || SceneManager.GetActiveScene().path!="Assets/Scenes/Diagnostics/MaleHandsTest.unity") throw new System.Exception("Play diagnostic scene first.");
        var b=Object.FindFirstObjectByType<FemaleHandTrackingPreview>();
        var a=b.GetComponent<Animator>(); var c=Camera.main;
        foreach(var t in new[]{b.leftController,b.rightController})
            foreach(var driver in t.GetComponents<Behaviour>().Where(d=>d.GetType().Name=="TrackedPoseDriver")) driver.enabled=false;
        var center=c.transform.position+b.transform.forward*0.38f-Vector3.up*0.45f;
        b.leftController.SetPositionAndRotation(center-b.transform.right*0.18f,a.GetBoneTransform(HumanBodyBones.LeftHand).rotation);
        b.rightController.SetPositionAndRotation(center+b.transform.right*0.18f,a.GetBoneTransform(HumanBodyBones.RightHand).rotation);
        b.ApplyTargets();
        for(int i=0;i<100;i++){a.Update(1f/60);b.ApplyWristRotations();}
        Debug.Log($"[MaleFirstPersonView] Simulated hands positioned; camera={c.transform.position:F3}; yaw={c.transform.eulerAngles.y:F2}. Real controller check pending.");
    }
    private static float HeadWeight(BoneWeight w,bool[] bones)
    {
        float v=0;
        if (w.boneIndex0<bones.Length && bones[w.boneIndex0]) v+=w.weight0;
        if (w.boneIndex1<bones.Length && bones[w.boneIndex1]) v+=w.weight1;
        if (w.boneIndex2<bones.Length && bones[w.boneIndex2]) v+=w.weight2;
        if (w.boneIndex3<bones.Length && bones[w.boneIndex3]) v+=w.weight3;
        return v;
    }
    private static void Capture(Camera source, Scene scene,float pitch,string name)
    {
        var go=new GameObject("TemporaryInspectionCamera"); SceneManager.MoveGameObjectToScene(go,scene);
        var camera=go.AddComponent<Camera>(); camera.CopyFrom(source); camera.enabled=false;
        go.transform.SetPositionAndRotation(source.transform.position,Quaternion.Euler(pitch,source.transform.eulerAngles.y,0));
        var rt=new RenderTexture(1000,800,24); var previous=RenderTexture.active;
        var texture=new Texture2D(1000,800,TextureFormat.RGB24,false);
        try
        {
            camera.targetTexture=rt; camera.Render(); RenderTexture.active=rt;
            texture.ReadPixels(new Rect(0,0,1000,800),0,0); texture.Apply();
            Directory.CreateDirectory("Captures"); File.WriteAllBytes("Captures/"+name,texture.EncodeToPNG());
        }
        finally { camera.targetTexture=null; RenderTexture.active=previous; Object.DestroyImmediate(texture); Object.DestroyImmediate(rt); Object.DestroyImmediate(go); }
    }
}
