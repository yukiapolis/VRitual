using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
public static class B37Import
{
    const string Folder="Assets/Art37/Models/";
    public const string Man=Folder+"RitualHost_Man_B.fbx";
    public const string Woman=Folder+"Woman_R2.fbx";
    public const string Seat=Folder+"Woman_CrossSeat.fbx";
    public const string Anim="Assets/Art37/Animation/";
    public const string Tex="Assets/Art37/Textures/";
    public const string Mat="Assets/Art37/Materials/";
    public const string Cap="Captures/Art37/";
    public static void Safe()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling ||
            UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty)
            throw new InvalidOperationException("Art integration requires saved edit mode");
        Directory.CreateDirectory(Cap);
    }
    public static string Prepare()
    {
        Safe();
        foreach(var path in new[]{Man,Woman,Seat})
        {
            var a=(ModelImporter)AssetImporter.GetAtPath(path);
            bool anim=path==Seat;
            a.animationType=ModelImporterAnimationType.Human;
            a.avatarSetup=ModelImporterAvatarSetup.CreateFromThisModel;
            a.importAnimation=anim;
            a.materialImportMode=ModelImporterMaterialImportMode.None;
            a.importBlendShapes=true;
            a.optimizeGameObjects=false;
            a.isReadable=false;
            a.importCameras=false;a.importLights=false;
            a.importNormals=ModelImporterNormals.Import;
            a.importTangents=ModelImporterTangents.CalculateMikk;
            if(anim) a.animationCompression=ModelImporterAnimationCompression.Off;
            a.SaveAndReimport();
        }
        return Inspect();
    }
    public static string Inspect()
    {
        var sb=new StringBuilder();
        foreach(var path in new[]{Man,Woman,Seat}){
            var obj=AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var anim=obj.GetComponent<Animator>();
            var av=anim?anim.avatar:null;
            sb.AppendLine($"{path} human={av && av.isHuman} valid={av && av.isValid} size={anim?.humanScale} avatar={av?.name} bones={obj.GetComponentsInChildren<Transform>().Count(x=>x.name.StartsWith("mixamorig"))}");
            foreach(var r in obj.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                sb.AppendLine($"  {r.name} {r.sharedMesh.vertexCount} bone={r.bones.Length} root={r.rootBone?.name} bind={r.sharedMesh.bindposes.Length} bounds={r.bounds} bs={r.sharedMesh.blendShapeCount}");
            foreach(var c in AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>())sb.AppendLine($"  clip={c.name} {c.humanMotion} {c.frameRate} {c.length}");
            foreach(var c in ((ModelImporter)AssetImporter.GetAtPath(path)).defaultClipAnimations) sb.AppendLine($"  take={c.takeName} {c.firstFrame}..{c.lastFrame}");
        }
        File.WriteAllText(Cap+"import.txt",sb.ToString());
        return string.Join("\n",sb.ToString().Split('\n').Where(l=>l.StartsWith("Assets")||l.Contains("take=")||l.Contains("clip=")));
    }
    public static string Split()
    {
        Safe();
        var a=(ModelImporter)AssetImporter.GetAtPath(Seat);
        var take=a.defaultClipAnimations.Single();
        if(Mathf.Abs(take.lastFrame-take.firstFrame-264)>.1f)throw new Exception("Unexpected range");
        ModelImporterClipAnimation Piece(string name,int start,int end,bool loop)
        {
            var c=a.defaultClipAnimations.Single();
            c.name="Woman_CrossSeat_"+name;
            c.firstFrame=take.firstFrame+start;c.lastFrame=take.firstFrame+end;
            c.loopTime=loop;c.loopPose=false;
            c.lockRootHeightY=true;c.keepOriginalPositionY=true;c.heightFromFeet=false;
            c.lockRootPositionXZ=true;c.keepOriginalPositionXZ=true;
            c.lockRootRotation=true;c.keepOriginalOrientation=true;
            return c;
        }
        a.clipAnimations=new[]{Piece("Down",0,108,false),Piece("Idle",108,156,true),Piece("Up",156,264,false)};
        a.SaveAndReimport();
        return Inspect();
    }
    public static string Textures()
    {
        Safe();
        int n=0;
        foreach(var file in Directory.GetFiles(Tex,"*.png")){
            bool normal=file.EndsWith("_N.png");
            var a=(TextureImporter)AssetImporter.GetAtPath(file);
            a.textureType=normal?TextureImporterType.NormalMap:TextureImporterType.Default;
            a.sRGBTexture=!normal; a.isReadable=false;a.mipmapEnabled=true;
            a.maxTextureSize=file.Contains("Iris")||file.Contains("Fibre")?1024:2048;
            a.textureCompression=TextureImporterCompression.Compressed;
            foreach(string plat in new[]{"Android","Standalone"}){
                var p=a.GetPlatformTextureSettings(plat);
                p.overridden=true;p.maxTextureSize=a.maxTextureSize;
                p.format=plat=="Android"?TextureImporterFormat.ASTC_6x6:normal?TextureImporterFormat.BC5:TextureImporterFormat.BC7;
                a.SetPlatformTextureSettings(p);
            }
            a.SaveAndReimport();++n;
        }
        return n+" configured";
    }
}
