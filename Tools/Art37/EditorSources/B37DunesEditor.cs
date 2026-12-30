using System;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

// Art-only checks. The new terrain is previewed beside the original asset in memory.
// Never save the scene or alter the original mesh/material.
public static class B37DunesEditor
{
    const string Folder = "Assets/Resources/Art37/Dunes/";
    const string Model = Folder + "Dunes_Moonlight.fbx";
    const string Albedo = Folder + "Moonlit.png";
    const string MaterialPath = Folder + "MoonlitDunes.mat";
    const string Output = "Captures/Art37/";
    static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("[Art37] " + message);
    }
    static void EditOnly() => Check(!EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling,
        "Dune authoring requires Edit Mode.");

    public static string Prepare()
    {
        EditOnly();
        var model = (ModelImporter)AssetImporter.GetAtPath(Model);
        var tex = (TextureImporter)AssetImporter.GetAtPath(Albedo);
        Check(model && tex, "Import both certified sources before preparing dunes.");
        if (model.globalScale != 1f || !model.useFileScale || model.importAnimation || model.isReadable ||
            model.materialImportMode != ModelImporterMaterialImportMode.None ||
            model.meshCompression != ModelImporterMeshCompression.Off || model.addCollider)
        {
            model.globalScale = 1f;
            model.useFileScale = true;
            model.importAnimation = false;
            model.addCollider = false;
            model.meshCompression = ModelImporterMeshCompression.Off;
            model.isReadable = false;
            model.materialImportMode = ModelImporterMaterialImportMode.None;
            model.SaveAndReimport();
        }
        bool update = tex.textureType != TextureImporterType.Default || !tex.sRGBTexture ||
            tex.wrapMode != TextureWrapMode.Clamp || !tex.mipmapEnabled || tex.maxTextureSize != 1024 ||
            tex.isReadable || tex.filterMode != FilterMode.Trilinear || tex.alphaSource != TextureImporterAlphaSource.None;
        bool SetPlatform(string platform, TextureImporterFormat format)
        {
            var setting = tex.GetPlatformTextureSettings(platform);
            if (setting.overridden && setting.maxTextureSize == 1024 && setting.format == format) return false;
            setting.overridden = true;
            setting.maxTextureSize = 1024;
            setting.format = format;
            tex.SetPlatformTextureSettings(setting);
            return true;
        }
        update |= SetPlatform("Standalone", TextureImporterFormat.BC7);
        update |= SetPlatform("Android", TextureImporterFormat.ASTC_6x6);
        if (update)
        {
            tex.textureType = TextureImporterType.Default;
            tex.alphaSource = TextureImporterAlphaSource.None;
            tex.sRGBTexture = true;
            tex.isReadable = false;
            tex.maxTextureSize = 1024;
            tex.mipmapEnabled = true;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Trilinear;
            tex.SaveAndReimport();
        }
        var original = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/EnvironmentStudy/Dunes.asset");
        var imported = AssetDatabase.LoadAssetAtPath<GameObject>(Model).GetComponentInChildren<MeshFilter>(true);
        Check(original && imported && imported.sharedMesh, "Missing source mesh.");
        var mesh = imported.sharedMesh;
        var compare = MatchGrid(original, mesh);
        var shader = Shader.Find("Unlit/Texture");
        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(Albedo);
        Check(shader && shader.isSupported && texture && texture.width==1024 && texture.height==1024, "Shader or texture unavailable.");
        var mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (!mat)
        {
            Check(!File.Exists(MaterialPath), "Refuse to replace an unexpected existing file.");
            mat = new Material(shader) {name="MoonlitDunes",mainTexture=texture};
            AssetDatabase.CreateAsset(mat, MaterialPath);
        }
        else Check(mat.shader == shader && mat.mainTexture == texture, "Unexpected material already present.");
        AssetDatabase.SaveAssetIfDirty(mat);
        Check(B37Dunes.GetVisual(out var loadedMesh,out var loadedMat) && loadedMesh == mesh && loadedMat == mat,
            "The runtime resources did not resolve to the authored dune model and material.");
        string report = $"Unity {Application.unityVersion}\n{compare}\nModel {AssetDatabase.AssetPathToGUID(Model)} {mesh.bounds} " +
            $"material {AssetDatabase.AssetPathToGUID(MaterialPath)} {shader.name} albedo {AssetDatabase.AssetPathToGUID(Albedo)} " +
            $"{texture.width}x{texture.height} {texture.format} {texture.wrapMode} sRGB={tex.sRGBTexture} mipLevels={texture.mipmapCount}";
        Directory.CreateDirectory(Output);
        File.WriteAllText(Output+"dunes-import.txt",report);
        return report;
    }

    // Different importers may reorder vertices. Compare unique XZ grid points, not buffer order.
    static string MatchGrid(Mesh oldMesh, Mesh baked)
    {
        const int N = 193;
        var old = oldMesh.vertices;
        var vertices = baked.vertices;
        Check(old.Length == N*N && baked.subMeshCount==1 && baked.GetIndexCount(0)==221184 && baked.uv.Length == vertices.Length,
            "Unexpected topology in the source or baked dune model.");
        bool[] found = new bool[old.Length];
        int unique = 0;
        float maxError = 0;
        foreach (var p in vertices)
        {
            int x = Mathf.RoundToInt(p.x*192/200);
            int z = Mathf.RoundToInt(p.z*192/200);
            Check(x>=0 && x<N && z>=0 && z<N, "Baked XZ coordinates outside the 200 m reference grid.");
            int i = z*N+x;
            var expected = old[i];
            expected.y *= .62f;
            maxError = Mathf.Max(maxError, Vector3.Distance(expected,p));
            if (!found[i]) unique++;
            found[i] = true;
        }
        string data = $"Grid points={unique} triangles={baked.GetIndexCount(0)/3} maxError={maxError:F7}m size={baked.bounds.size:F4} center={baked.bounds.center:F4}";
        Check(unique == old.Length && maxError<.001f, "Axis, origin, scale or height differs from approved bake. " + data);
        return data;
    }

    static Transform Actor(string name)
    {
        var obj = GameObject.Find(name);
        Check(obj, "Missing observation point " + name);
        return obj.transform;
    }

    static void Save(RenderTexture target, string path)
    {
        var previous = RenderTexture.active;
        var buffer = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
        try
        {
            RenderTexture.active = target;
            buffer.ReadPixels(new Rect(0,0,target.width,target.height),0,0);
            File.WriteAllBytes(path, buffer.EncodeToPNG());
        }
        finally
        {
            RenderTexture.active = previous;
            Object.DestroyImmediate(buffer);
        }
    }

    // Mesh triangles, not a physics collider. The visual shell need not have a collider.
    static bool Blocked(Vector3 from, Vector3 to, Vector3[] vertices, int[] indices)
    {
        var d = to-from;
        for (int i=0; i<indices.Length; i+=3)
        {
            Vector3 a = vertices[indices[i]];
            Vector3 u = vertices[indices[i+1]]-a, v = vertices[indices[i+2]]-a;
            Vector3 p = Vector3.Cross(d,v);
            float det = Vector3.Dot(u,p);
            if (Mathf.Abs(det)<.000001f) continue;
            Vector3 s = from-a;
            float b = Vector3.Dot(s,p)/det;
            if (b<0 || b>1) continue;
            Vector3 q = Vector3.Cross(s,u);
            float c = Vector3.Dot(d,q)/det;
            if (c<0 || b+c>1) continue;
            float t = Vector3.Dot(v,q)/det;
            if (t>.00001f && t<1f) return true;
        }
        return false;
    }

    // Capture("Before") renders the current authored terrain. Capture("After") uses a transient
    // renderer with the identical transform. Play Mode uses the normal scene bootstrap instead.
    public static string Capture(string label)
    {
        EditOnly();
        Check(label=="Before" || label=="After", "Use Before or After.");
        var scene = SceneManager.GetActiveScene();
        Check(scene.path == B37Dunes.Courtyard && !scene.isDirty, "Open the saved courtyard in Edit Mode.");
        var mf = B37Dunes.Original(scene);
        Check(mf && AssetDatabase.GetAssetPath(mf.sharedMesh)=="Assets/EnvironmentStudy/Dunes.asset", "Unexpected original environment mesh.");
        var mr = mf.GetComponent<MeshRenderer>();
        Check(mr.sharedMaterial && AssetDatabase.GetAssetPath(mr.sharedMaterial)=="Assets/EnvironmentStudy/NightSand.mat", "Unexpected original environment material.");
        var lobby = Object.FindFirstObjectByType<LobbyOrientation>();
        var mirror = Object.FindFirstObjectByType<LobbyPlanarMirror>();
        Check(lobby && lobby.guide && mirror && mirror.mirrorSurface, "Missing guide or mirror.");
        var chat = Actor("Villager_CompanionA");
        var elder = Actor("Villager_Elder");
        var star = Actor("Villager_Stargazer");
        var targets = star.GetComponent<LobbyStargazerBehavior>().targets;
        var spawn = new Vector3(20f,1.7f,0f);
        var dir = Output + label + "/";
        Directory.CreateDirectory(dir);
        var log = new StringBuilder();
        var hidden = mr.forceRenderingOff;
        GameObject temp = null, view = null;
        RenderTexture rt = null;
        try
        {
            var mesh = mf.sharedMesh;
            if (label=="After")
            {
                Check(B37Dunes.GetVisual(out var next, out var mat), "Run Prepare before the after photographs.");
                mesh = next;
                temp = new GameObject("Moonlit dunes preview"){hideFlags=HideFlags.HideAndDontSave, layer=mf.gameObject.layer};
                temp.transform.SetPositionAndRotation(mf.transform.position,mf.transform.rotation);
                temp.transform.localScale=mf.transform.lossyScale;
                temp.AddComponent<MeshFilter>().sharedMesh=mesh;
                temp.AddComponent<MeshRenderer>().sharedMaterial=mat;
                mr.forceRenderingOff=true;
            }
            Vector3[] verts = mesh.vertices;
            for (int i=0;i<verts.Length;i++) verts[i]=mf.transform.TransformPoint(verts[i]);
            int[] tris=mesh.triangles;
            log.AppendLine($"{Application.unityVersion} {label} {scene.path} mesh={AssetDatabase.GetAssetPath(mesh)} " +
                $"localScale={mf.transform.localScale:F3} pos={mf.transform.position:F3} localSize={mesh.bounds.size:F3} center={mf.transform.TransformPoint(mesh.bounds.center):F3}");
            view=new GameObject("Dune diagnostic camera"){hideFlags=HideFlags.HideAndDontSave};
            var cam=view.AddComponent<Camera>();
            cam.enabled=false;
            cam.stereoTargetEye=StereoTargetEyeMask.None;
            cam.clearFlags=CameraClearFlags.Skybox;
            cam.nearClipPlane=.35f; // Environment camera, outside the local avatar.
            cam.farClipPlane=500f;
            cam.fieldOfView=66f;
            cam.cullingMask &= ~(1<<5);
            rt=RenderTexture.GetTemporary(1440,810,24,RenderTextureFormat.ARGB32);
            cam.targetTexture=rt;
            void Shot(string file,Vector3 eye,Vector3 point)
            {
                view.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(point-eye));
                cam.Render();
                Save(rt,dir+file+".png");
                log.AppendLine(file+" eye="+eye.ToString("F3")+" focus="+point.ToString("F3"));
                foreach (var target in targets)
                    if(target) log.AppendLine("  "+target.name+" duneBlocked="+Blocked(eye,target.transform.position,verts,tris));
            }
            Vector3 Eye(Transform t,float depth)
            {
                var point=t.position+Vector3.ProjectOnPlane(t.forward,Vector3.up).normalized*depth;
                point.y=1.7f;
                return point;
            }
            Shot("Dunes-01-Spawn",spawn,lobby.guide.position + Vector3.up*4.5f);
            Shot("Dunes-02-Chat",chat.position+new Vector3(.4f,1.7f-chat.position.y,-1.65f),chat.position+Vector3.up*1.72f);
            Shot("Dunes-03-Elder",Eye(elder,1.65f),elder.position+Vector3.up*1.65f);
            var gaze=Eye(star,1.85f);
            Shot("Dunes-04-Stargazer",gaze,star.position+Vector3.up*1.62f);
            foreach (var t in targets) if (t) Shot("Dunes-04-"+t.name,gaze,t.transform.position);
            var m = mirror.mirrorSurface.transform;
            var surface = m.GetComponent<MeshFilter>();
            var size=surface.sharedMesh.bounds.size;
            Vector3 normal=m.TransformDirection(size.x<=size.y && size.x<=size.z ? Vector3.right : size.y<=size.z ? Vector3.up : Vector3.forward);
            normal=Vector3.ProjectOnPlane(normal,Vector3.up).normalized;
            if (normal.sqrMagnitude<.1f) normal=mirror.mirrorSurface.bounds.size.x<mirror.mirrorSurface.bounds.size.z ? Vector3.right : Vector3.forward;
            if (Vector3.Dot(normal,spawn-mirror.Center)<0) normal=-normal;
            var side=Vector3.Cross(Vector3.up, normal);
            for (int i=-1;i<=1;i++)
            {
                var near = mirror.Center+normal*2.7f+side*(i*1.1f);
                near.y=1.70f;
                Shot("Dunes-05-Mirror"+(i==-1?"Left":i==1?"Right":""),near,mirror.Center+Vector3.up*.39f);
            }
            Shot("Dunes-06-Horizon",spawn,spawn+Vector3.right*10+Vector3.up*1.7f);
            File.WriteAllText(dir+"dunes.txt", log.ToString());
        }
        finally
        {
            mr.forceRenderingOff=hidden;
            if(view) Object.DestroyImmediate(view);
            if(temp) Object.DestroyImmediate(temp);
            if(rt) RenderTexture.ReleaseTemporary(rt);
        }
        return log.ToString().Split('\n')[0]+" dirty="+scene.isDirty+" anyDuneOcclusion="+log.ToString().Contains("duneBlocked=True");
    }

    // Call while the in-game HMD is near the mirror. No substitute reflection camera.
    public static string Reflection(string dir = Output+"After/", string name = "Dunes-07-Reflection")
    {
        Check(Application.isPlaying && SceneManager.GetActiveScene().path==B37Dunes.Courtyard, "Run close to the active mirror in Play Mode.");
        var mirror=Object.FindFirstObjectByType<LobbyPlanarMirror>();
        var cam=Camera.main;
        Check(mirror && cam && Vector3.Distance(cam.transform.position,mirror.Center)<mirror.maxRenderDistance,"Outside mirror view.");
        var texture=typeof(LobbyPlanarMirror).GetField("reflectionRT",BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(mirror) as RenderTexture;
        if(!texture || !texture.IsCreated()) return "Mirror reflection not ready";

        Directory.CreateDirectory(dir);
        Save(texture,dir+name+".png");
        return "Mirror RT "+texture.width+"x"+texture.height+" HMD="+cam.transform.position;
    }
}
