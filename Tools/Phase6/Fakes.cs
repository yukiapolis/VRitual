using System;
using System.Collections;
using UnityEngine;
using UnityEngine.XR;
namespace UnityEngine.XR { public enum XRNode { LeftHand, RightHand, Head } }
namespace UnityEngine {
public class DefaultExecutionOrderAttribute:Attribute { public DefaultExecutionOrderAttribute(int x) {} }
public class Object { public static implicit operator bool(Object o)=>o!=null;
 public string name;
 public static T Instantiate<T>(T prefab,Transform parent) => prefab;
 public static void Destroy(Object o){} }
public class MonoBehaviour:Object {
 public bool isActiveAndEnabled=true, enabled=true;
 public Transform transform=new Transform();
 protected T FindFirstObjectByType<T>() where T:new()=>new T();
 protected T GetComponent<T>() where T:new()=>new T();
 protected void StartCoroutine(IEnumerator e){while(e.MoveNext()){}}
}
public class Transform:Object {
 public Vector3 position,forward,up; public int rotation;
 public void SetParent(Transform t,bool r){}
 public void SetPositionAndRotation(Vector3 p,int r){}
 public Transform Find(string name)=>this;
 public GameObject gameObject;
 public T[] GetComponentsInChildren<T>(bool active)=>new T[0];
}
public class Renderer:MonoBehaviour {}
public class RectTransform:Transform { public Vector2 sizeDelta; public Vector3 localScale; }
public struct Vector2 { public Vector2(float x,float y){}}
public struct Vector3 {
 public float x; public static Vector3 one=>new Vector3{x=1};
 public static float Distance(Vector3 v,Vector3 w)=>Math.Abs(v.x-w.x);
 public static Vector3 ClampMagnitude(Vector3 v,float r)=>v;
 public static Vector3 operator*(Vector3 v,float k)=>new Vector3{x=v.x*k};
 public static Vector3 operator+(Vector3 v,Vector3 w)=>new Vector3{x=v.x+w.x};
 public static Vector3 operator-(Vector3 v,Vector3 w)=>new Vector3{x=v.x-w.x};
}
public enum HumanBodyBones { LeftThumbDistal,RightThumbDistal,LeftIndexDistal,RightIndexDistal }
public class Animator:Object { public Transform GetBoneTransform(HumanBodyBones b)=>null; }
public class GameObject:Object {
 public RectTransform transform=new RectTransform();
 public bool activeInHierarchy, activeSelf; public void SetActive(bool a){activeSelf=activeInHierarchy=a;}
 public GameObject(string n){name=n;transform.gameObject=this;}
 public T AddComponent<T>() where T:new()=>new T();
 public T GetComponent<T>() where T:new()=>new T();
}
public enum RenderMode { WorldSpace }
public class Canvas:Object { public RenderMode renderMode; }
public static class Mathf { public static float Max(float x,float y)=>Math.Max(x,y);
 public static int Max(int x,int y)=>Math.Max(x,y);public static float Min(float x,float y)=>Math.Min(x,y);
 public static float Sqrt(float x)=>(float)Math.Sqrt(x);}
public static class Time { public static float realtimeSinceStartup,unscaledDeltaTime=.02f; }
public static class Debug { public static void Log(string text,Object o){} }
public class AudioClip:Object {
 public int frequency=48000, channels=1, samples=96000;
 public bool GetData(float[] f,int cursor){for(int i=0;i<f.Length;i++) f[i]=Microphone.rms;return true;}
}
public static class Microphone {
 public static int calls,start,end,cursor;
 public static bool running,fail,noDevice;
 public static float rms;
 public static string[] devices{get{calls++;return noDevice?new string[0]:new[]{"Fake"};}}
 public static bool IsRecording(string d){return running;}
 public static int GetPosition(string d){if(fail)throw new System.Exception();return cursor;}
 public static AudioClip Start(string d,bool loop,int len,int rate){start++;running=true;return new AudioClip();}
 public static void End(string d){running=false;end++;}
}
public enum UserAuthorization { Microphone }
public static class Application {
 public static bool approved=true;
 public static bool HasUserAuthorization(UserAuthorization req)=>approved;
 public static object RequestUserAuthorization(UserAuthorization req)=>null;
}
}
namespace TMPro {
public enum TextAlignmentOptions { Center }
public class TMP_Text:MonoBehaviour { public RectTransform rectTransform=new RectTransform(); public float fontSize; public bool raycastTarget; public TextAlignmentOptions alignment; public string text="";}
public class TextMeshProUGUI:TMP_Text {}
}
public class PlayerController:MonoBehaviour { public Transform controlledCamera=new Transform(); }
public class RitualHostMealPreview:MonoBehaviour {}
public static class RitualXRInput {
 public static bool[] tracked=new bool[]{true,true,true},down=new bool[3];
 public static bool IsTracked(XRNode n)=>tracked[(int)n];
 public static bool PrimaryPressed(XRNode n)=>down[(int)n];
 public static bool PinchPressed(XRNode n)=>down[(int)n];
 public static bool TryGripPose(XRNode n,out int p,out int q){p=q=0;return IsTracked(n);}
 public static bool UsesViveControllers=false;
}
public static class RitualWatchAgain { public static bool SuppressInput,Playing; }
public static class RitualSession { public static string MealMicrophone; }
public class RitualDelayedHint:MonoBehaviour {
 TMPro.TMP_Text t;
 public void Bind(TMPro.TMP_Text t)=>this.t=t;
 public float delaySeconds;
 public void Clear(){t.text="";}
 public void Request(string text,bool immediate){}
}
public class RitualPropSet:MonoBehaviour {
 public Transform bowl=new Transform(),NutPick=new Transform();
 public GameObject nutPrefab=new GameObject("Nut");
}
public class FemaleHandTrackingPreview:MonoBehaviour {
 public bool TracksLeftWrist=true,TracksRightWrist=true;
 public Transform LeftTarget=new Transform(),RightTarget=new Transform();
}
