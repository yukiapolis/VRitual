using System;using System.Linq;using UnityEditor;using UnityEditor.Animations;using UnityEditor.SceneManagement;using UnityEngine;using UnityEngine.SceneManagement;

public static class LobbyOrientationSetup
{
 [MenuItem("Tools/VRitual/Onboarding/Install Courtyard Orientation")]
 public static void Install()
 {
  if(Application.isPlaying)throw new Exception("Stop Play first");
  const string courtyard="Assets/Scenes/Diagnostics/OpeningCourtyardPreview.unity",ritual="Assets/Scenes/Diagnostics/OpeningRitualPreview.unity";
  var scene=SceneManager.GetSceneByPath(courtyard);if(!scene.isLoaded)scene=EditorSceneManager.OpenScene(courtyard,OpenSceneMode.Additive);
  var all=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Transform>(true)).ToArray();
  var rig=scene.GetRootGameObjects().First(g=>g.name.StartsWith("XR Origin"));var camera=rig.GetComponentInChildren<Camera>(true);var guide=scene.GetRootGameObjects().First(g=>g.name=="Lobby_Unisex_Test");var gate=all.Select(t=>t.GetComponent<LobbyRolePanelProximity>()).First(x=>x);
  if(!AssetDatabase.IsValidFolder("Assets/Lobby"))AssetDatabase.CreateFolder("Assets","Lobby");
  const string path="Assets/Lobby/LobbyPlayerBody.controller";var controller=AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
  if(!controller){controller=AnimatorController.CreateAnimatorControllerAtPath(path);controller.AddParameter("Walking",AnimatorControllerParameterType.Bool);var layer=controller.layers;layer[0].iKPass=true;controller.layers=layer;var sm=controller.layers[0].stateMachine;var idle=sm.AddState("Idle");idle.motion=Clip("Assets/Models/Human/Idle.fbx");var walk=sm.AddState("Walking");walk.motion=Clip("Assets/Models/Human/Walking.fbx");sm.defaultState=idle;var a=idle.AddTransition(walk);a.hasExitTime=false;a.duration=.2f;a.AddCondition(AnimatorConditionMode.If,0,"Walking");var b=walk.AddTransition(idle);b.hasExitTime=false;b.duration=.2f;b.AddCondition(AnimatorConditionMode.IfNot,0,"Walking");}
  var body=scene.GetRootGameObjects().FirstOrDefault(g=>g.name=="LobbyPlayerBody");
  if(!body){body=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/albatross/unisex-walking.fbx"),scene);body.name="LobbyPlayerBody";body.transform.localScale=Vector3.one*.1f;}
  var animator=body.GetComponent<Animator>();if(!animator||!animator.isHuman)throw new Exception("Unisex avatar must be Humanoid");animator.runtimeAnimatorController=controller;animator.applyRootMotion=false;animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
  var ik=body.GetComponent<UniversalIKController>();if(!ik)ik=body.AddComponent<UniversalIKController>();ik.enableHeadIK=false;
  var hands=body.GetComponent<FemaleHandTrackingPreview>();if(!hands)hands=body.AddComponent<FemaleHandTrackingPreview>();hands.ik=ik;hands.leftController=all.First(t=>t.name=="Left Controller");hands.rightController=all.First(t=>t.name=="Right Controller");
  var follow=body.GetComponent<LobbyPlayerBody>();if(!follow)follow=body.AddComponent<LobbyPlayerBody>();follow.viewer=camera.transform;follow.rig=rig.transform;follow.animator=animator;
  foreach(var r in body.GetComponentsInChildren<SkinnedMeshRenderer>(true))if(r.bones.Length>0&&r.bones.All(b=>b&&(b.name.Contains("Head")||b.name.Contains("Neck"))))r.enabled=false;
  var orientation=scene.GetRootGameObjects().FirstOrDefault(g=>g.name=="CourtyardOrientation");if(!orientation){orientation=new GameObject("CourtyardOrientation");SceneManager.MoveGameObjectToScene(orientation,scene);}var flow=orientation.GetComponent<LobbyOrientation>();if(!flow)flow=orientation.AddComponent<LobbyOrientation>();flow.viewer=camera;flow.rig=rig.transform;flow.guide=guide.transform;flow.rolePanel=gate;flow.playerBody=follow;
  foreach(var visual in rig.GetComponentsInChildren<Transform>(true).Where(t=>t.name=="Left Controller Visual"||t.name=="Right Controller Visual"))foreach(var renderer in visual.GetComponentsInChildren<Renderer>(true))if(!(renderer is LineRenderer))renderer.enabled=false;
  var toward=guide.transform.position-camera.transform.position;toward.y=0;rig.transform.rotation=Quaternion.LookRotation(toward);
  EditorUtility.SetDirty(controller);EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
  var ceremony=SceneManager.GetSceneByPath(ritual);if(!ceremony.isLoaded)ceremony=EditorSceneManager.OpenScene(ritual,OpenSceneMode.Additive);var opening=ceremony.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<RitualOpeningPreview>(true)).First();if(!opening.GetComponent<RitualArrivalOrientation>())opening.gameObject.AddComponent<RitualArrivalOrientation>();EditorSceneManager.MarkSceneDirty(ceremony);EditorSceneManager.SaveScene(ceremony);AssetDatabase.SaveAssets();
  Debug.Log("[Onboarding] Installed courtyard orientation, Unisex standing body and ritual arrival notice in diagnostic scenes.");
 }
 static AnimationClip Clip(string path)=>AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().First(c=>!c.name.StartsWith("__preview__"));
}
