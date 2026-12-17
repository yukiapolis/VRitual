using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Recorder;
using UnityEditor.Recorder.Encoder;
using UnityEditor.Recorder.Input;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

[InitializeOnLoad]
public static class ProgressVideoCapture
{
    public const string Output="/Users/yuki/Downloads/VRitual_screenshots";
    private const string Active="VRitual.Video.Active";
    public static readonly string[] Scenes={"Assets/Scenes/Select.unity","Assets/Scenes/Diagnostics/FemaleHandsTest.unity","Assets/Scenes/Diagnostics/MaleHandsTest.unity","Assets/Scenes/Diagnostics/ShoulderReachTest.unity","Assets/Scenes/Diagnostics/WoodenChairInspection.unity"};
    public static readonly string[] Names={"01_courtyard_panel","02_female_body_hands","03_male_body_hands","04_shoulder_markers","05_wooden_chair_test"};
    static ProgressVideoCapture()
    {
        EditorApplication.playModeStateChanged+=state=>
        {
            if(state==PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Active,false))EditorApplication.delayCall+=RunNext;
        };
        SceneManager.sceneLoaded+=(scene,mode)=>
        {
            if(!SessionState.GetBool(Active,false))return;
            foreach(var root in scene.GetRootGameObjects())
            {
                foreach(var flow in root.GetComponentsInChildren<StepController>(true))flow.enabled=false;
                foreach(var nav in root.GetComponentsInChildren<NPCNavController>(true))nav.enabled=false;
            }
        };
    }
    [MenuItem("Tools/VRitual/Recording/Record Changed Features")]
    public static void Begin()
    {
        if(Application.isPlaying)throw new Exception("Stop Play before recording.");
        Directory.CreateDirectory(Output);
        SessionState.SetBool(Active,true);SessionState.SetInt("VRitual.Video.Index",0);
        SessionState.SetString("VRitual.Video.PriorEntry",EditorSceneManager.playModeStartScene?AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene):"");
        EditorSceneManager.playModeStartScene=AssetDatabase.LoadAssetAtPath<SceneAsset>(Scenes[0]);
        EditorApplication.EnterPlaymode();
    }
    private static void RunNext()
    {
        if(!Application.isPlaying || !SessionState.GetBool(Active,false))return;
        int index=SessionState.GetInt("VRitual.Video.Index",0);
        if(index>=Scenes.Length)
        {
            SessionState.SetBool(Active,false);
            string prior=SessionState.GetString("VRitual.Video.PriorEntry","Assets/Scenes/Select.unity");
            EditorSceneManager.playModeStartScene=string.IsNullOrEmpty(prior)?null:AssetDatabase.LoadAssetAtPath<SceneAsset>(prior);
            File.WriteAllText(System.IO.Path.Combine(Output,"recording_complete.txt"),"Recorded actual Unity Game View. Controller input and camera movement were scripted desktop demonstrations. Test scenes are not a completed ritual or headset validation.");
            Debug.Log("[ProgressVideo] ALL CLIPS COMPLETE: "+Output);
            EditorApplication.ExitPlaymode();return;
        }
        try
        {
            if(SceneManager.GetActiveScene().path!=Scenes[index])EditorSceneManager.LoadSceneInPlayMode(Scenes[index],new LoadSceneParameters(LoadSceneMode.Single));
            EditorApplication.delayCall+=()=>
            {
                var go=new GameObject("TemporaryProgressRecordingDriver");
                var driver=go.AddComponent<ProgressRecordingDriver>();driver.Mode=index;
            };
        }
        catch(Exception e){Abort(e.ToString());}
    }
    public static void Finished()
    {
        SessionState.SetInt("VRitual.Video.Index",SessionState.GetInt("VRitual.Video.Index",0)+1);
        EditorApplication.delayCall+=RunNext;
    }
    public static void Abort(string reason)
    {
        SessionState.SetBool(Active,false);Debug.LogError("[ProgressVideo] STOPPED: "+reason);
        File.WriteAllText(System.IO.Path.Combine(Output,"recording_error.txt"),reason);
        EditorApplication.ExitPlaymode();
    }
}

[DefaultExecutionOrder(1000)]
public sealed class ProgressRecordingDriver:MonoBehaviour
{
    public int Mode;
    private RecorderController recorder;
    private Camera camera;
    private float time;
    private bool running,finishing;
    private Transform rig;
    private FemaleHandTrackingPreview hands;
    private ShoulderReachPreview shoulder;
    private Vector3 leftRest,rightRest;
    private Quaternion leftRotation,rightRotation;
    private string detail="";
    private float Duration=>Mode==0?10:Mode==4?6:11;
    private readonly string[] titles={"COURTYARD / approach-triggered role panel","FEMALE BODY / tracked hands and first-person view","MALE BODY / tracked hands and first-person view","SHOULDER MARKERS / voluntary hand placement","WOODEN CHAIR / imported asset preview"};
    private IEnumerator Start()
    {
        yield return null;yield return null;
        try
        {
            camera=Camera.main;
            if(!camera)throw new Exception("No recording camera.");
            foreach(var driver in camera.GetComponents<Behaviour>().Where(b=>b.GetType().Name=="TrackedPoseDriver"))driver.enabled=false;
            if(Mode==0)
            {
                rig=GameObject.Find("XR Origin (XR Rig)1").transform;
                camera.transform.SetPositionAndRotation(new Vector3(0,1.48644f,1),Quaternion.LookRotation(new Vector3(2.2f,0,-4)));
            }
            else if(Mode==4)
            {
                camera.transform.SetPositionAndRotation(new Vector3(10.6f,1.35f,9.5f),Quaternion.LookRotation(new Vector3(9.28f,0.6f,8.03f)-new Vector3(10.6f,1.35f,9.5f)));
            }
            else
            {
                hands=Object.FindFirstObjectByType<FemaleHandTrackingPreview>();
                if(!hands || !hands.LeftTarget)throw new Exception("Hands not initialized.");
                foreach(var controller in new[]{hands.leftController,hands.rightController})
                    foreach(var driver in controller.GetComponents<Behaviour>().Where(b=>b.GetType().Name=="TrackedPoseDriver"))driver.enabled=false;
                var a=hands.GetComponent<Animator>();
                leftRotation=a.GetBoneTransform(HumanBodyBones.LeftHand).rotation;
                rightRotation=a.GetBoneTransform(HumanBodyBones.RightHand).rotation;
                camera.transform.rotation=Quaternion.Euler(Mode==3?12:55,camera.transform.eulerAngles.y,0);
                leftRest=a.GetBoneTransform(HumanBodyBones.LeftUpperArm).position+hands.transform.forward*0.2f-Vector3.up*0.25f;
                rightRest=a.GetBoneTransform(HumanBodyBones.RightUpperArm).position+hands.transform.forward*0.2f-Vector3.up*0.25f;
                if(Mode==3){shoulder=Object.FindFirstObjectByType<ShoulderReachPreview>();shoulder.enabled=false;shoulder.ResetAttempt();}
            }
            var settings=ScriptableObject.CreateInstance<RecorderControllerSettings>();
            var movie=ScriptableObject.CreateInstance<MovieRecorderSettings>();movie.name="ChangedFeatures";movie.Enabled=true;
            movie.EncoderSettings=new CoreEncoderSettings{Codec=CoreEncoderSettings.OutputCodec.MP4,EncodingQuality=CoreEncoderSettings.VideoEncodingQuality.High};
            movie.ImageInputSettings=new GameViewInputSettings{OutputWidth=1280,OutputHeight=720};
            movie.CaptureAudio=false;movie.OutputFile=System.IO.Path.Combine(ProgressVideoCapture.Output,ProgressVideoCapture.Names[Mode]);
            settings.AddRecorderSettings(movie);settings.FrameRate=30;settings.SetRecordModeToManual();
            recorder=new RecorderController(settings);recorder.PrepareRecording();
            if(!recorder.StartRecording())throw new Exception("Recorder refused to start.");
            running=true;time=0;Debug.Log("[ProgressVideo] START "+ProgressVideoCapture.Names[Mode]);
        }
        catch(Exception e){ProgressVideoCapture.Abort(e.ToString());}
    }
    private void Update()
    {
        if(!running)return;
        time+=Time.deltaTime;
        if(Mode==0)
        {
            float approach=Mathf.SmoothStep(0,1,Mathf.Clamp01((time-2)/4));
            rig.position=new Vector3(Mathf.Lerp(0,1.4f,approach),0.125f,Mathf.Lerp(1,-1.6f,approach));
            var lookAt=time<5?new Vector3(2.2f,1.5f,-3):new Vector3(0.95f,1.55f,-2.6f);
            camera.transform.rotation=Quaternion.Slerp(camera.transform.rotation,Quaternion.LookRotation(lookAt-camera.transform.position),Time.deltaTime*2);
            detail=time<2?"Panel starts hidden":time<6?"Walking toward the guide":"Nearby panel appears: I am a boy / I am a girl";
        }
        else if(Mode==1 || Mode==2)
        {
            float lift=0.14f*(0.5f+0.5f*Mathf.Sin(time*1.2f));
            hands.leftController.SetPositionAndRotation(leftRest+Vector3.up*lift+hands.transform.forward*(0.05f*Mathf.Sin(time)),Quaternion.AngleAxis(25*Mathf.Sin(time),hands.transform.forward)*leftRotation);
            hands.rightController.SetPositionAndRotation(rightRest+Vector3.up*(0.14f-lift)+hands.transform.forward*(0.05f*Mathf.Cos(time)),Quaternion.AngleAxis(-25*Mathf.Sin(time),hands.transform.forward)*rightRotation);
            hands.ApplyTargets();detail="Independent left/right motion and wrist rotation; controller models hidden";
        }
        else if(Mode==3)
        {
            float l=Mathf.SmoothStep(0,1,Mathf.Clamp01((time-1.5f)/2));
            float r=Mathf.SmoothStep(0,1,Mathf.Clamp01((time-4)/2));
            hands.leftController.SetPositionAndRotation(Vector3.Lerp(leftRest,shoulder.leftGoal.position,l),leftRotation);
            hands.rightController.SetPositionAndRotation(Vector3.Lerp(rightRest,shoulder.rightGoal.position,r),rightRotation);
            hands.ApplyTargets();
            detail=shoulder.Completed?"Both hands held for 1 second: complete (no ritual advance)":time<4?"Left hand approaches its marker; right hand stays free":"Both hands approach the markers; keep holding";
        }
        else detail="New wooden chair material and model; placement and sitting alignment pending";
        if(time>=Duration && !finishing){finishing=true;StartCoroutine(Finish());}
    }
    private void LateUpdate()
    {
        if(!running || Mode!=3)return;
        var a=hands.GetComponent<Animator>();
        shoulder.Evaluate(Time.deltaTime,true,hands.LeftTarget.position,hands.RightTarget.position,a.GetBoneTransform(HumanBodyBones.LeftHand).position,a.GetBoneTransform(HumanBodyBones.RightHand).position);
    }
    private IEnumerator Finish()
    {
        yield return new WaitForEndOfFrame();running=false;
        recorder.StopRecording();Debug.Log("[ProgressVideo] DONE "+ProgressVideoCapture.Names[Mode]);
        ProgressVideoCapture.Finished();
    }
    private void OnGUI()
    {
        if(!running)return;
        float scale=Screen.width/1280f;
        GUI.color=new Color(0,0,0,0.8f);GUI.DrawTexture(new Rect(0,0,Screen.width,100*scale),Texture2D.whiteTexture);
        GUI.color=Color.white;
        GUI.Label(new Rect(24*scale,12*scale,Screen.width-48*scale,35*scale),titles[Mode],new GUIStyle(GUI.skin.label){fontSize=Mathf.RoundToInt(25*scale),fontStyle=FontStyle.Bold});
        GUI.Label(new Rect(24*scale,52*scale,Screen.width-48*scale,35*scale),"Actual Unity capture | Desktop simulated input | Test scene / not headset validated",new GUIStyle(GUI.skin.label){fontSize=Mathf.RoundToInt(18*scale)});
        GUI.color=new Color(0,0,0,0.8f);GUI.DrawTexture(new Rect(0,Screen.height-58*scale,Screen.width,58*scale),Texture2D.whiteTexture);GUI.color=Color.white;
        GUI.Label(new Rect(24*scale,Screen.height-48*scale,Screen.width-48*scale,40*scale),detail,new GUIStyle(GUI.skin.label){fontSize=Mathf.RoundToInt(20*scale),wordWrap=true});
    }
    private void OnDisable(){if(recorder!=null && recorder.IsRecording())recorder.StopRecording();}
}
