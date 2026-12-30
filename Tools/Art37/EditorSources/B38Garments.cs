using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

// A partial FBX is only a skin donor, never an Animator or an Avatar.
public static class B38Garments
{
    const string Dir="Assets/Art37/ContactR3/";
    static string Source(string id)=>Dir+id+"_Garment_R3.fbx";
    static string[] Names(string id)=>new[]{"clothePadme",id=="F"?"Object_29":"pants.001"};
    static string Data(string id,string name)=>Dir+id+"_"+name+".asset";
    static Mesh MeshFor(string id,string name)=>AssetDatabase.LoadAssetAtPath<Mesh>(Data(id,name));

    public static string Build()
    {
        B37Import.Safe();
        var report=new StringBuilder();
        foreach(var id in new[]{"M","F","S"}){
            string path=Source(id);
            var imp=(ModelImporter)AssetImporter.GetAtPath(path);
            if(!imp) throw new Exception(path);
            if(imp.importAnimation||imp.animationType!=ModelImporterAnimationType.Generic ||
                imp.materialImportMode!=ModelImporterMaterialImportMode.None || !imp.isReadable){
                imp.importAnimation=false;
                imp.avatarSetup=ModelImporterAvatarSetup.NoAvatar;
                imp.animationType=ModelImporterAnimationType.Generic;
                imp.materialImportMode=ModelImporterMaterialImportMode.None;
                imp.isReadable=true;
                imp.SaveAndReimport();
            }
            var input=AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var donors=input.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            report.AppendLine(id+" "+string.Join(", ",donors.Select(x=>x.name+":"+x.bones.Length)));
            if(donors.Length!=2)throw new Exception(report.ToString());
            var parts=id=="F"?B37Build.Look.woman:B37Build.Look.man;
            var old=AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GetAssetPath(parts[0].expected));
            foreach(string name in Names(id)){
                var donor=donors.Single(x=>x.name==name);
                var basis=old.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single(x=>x.name==name);
                var bones=basis.bones.ToDictionary(b=>b.name);
                foreach(var b in donor.bones){
                    if(!bones.TryGetValue(b.name,out var oldBone) || b.parent.name!=oldBone.parent.name)
                        throw new Exception(id+" bone hierarchy mismatch: "+b.name+" / "+b.parent.name);
                }
                var mesh=B37Build.ConvertSkin(old,input,basis,basis,donor,id+"_R3_"+name,out var matrix);
                var saved=MeshFor(id,name);
                if(!saved)AssetDatabase.CreateAsset(mesh,Data(id,name));
                else{
                    if(mesh.vertexCount!=saved.vertexCount || !mesh.vertices.SequenceEqual(saved.vertices))throw new Exception("Different existing garment "+name);
                    UnityEngine.Object.DestroyImmediate(mesh);mesh=saved;
                }
                report.AppendLine($"{name} basis={matrix.lossyScale} vertices={mesh.vertexCount} triangles={mesh.GetIndexCount(0)/3} bind={mesh.bindposeCount} relative={mesh.bounds.size.magnitude/basis.sharedMesh.bounds.size.magnitude:F4}");
            }
        }
        File.WriteAllText(B37Import.Cap+"r3.txt",report.ToString());
        return report.ToString();
    }

    public static void Apply(Animator a,string id)
    {
        if(Application.isPlaying)throw new Exception("Preview only");
        foreach(var name in Names(id)){
            var r=a.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single(x=>x.name==name);
            var m=MeshFor(id,name);
            if(!m || m.bindposeCount!=r.bones.Length)throw new Exception("R3 skin not prepared: "+name);
            var bounds=r.localBounds;
            r.sharedMesh=m;
            r.localBounds=bounds;
        }
    }

    public static string Activate(bool male,bool female)
    {
        B37Import.Safe();
        var look=B37Build.Look;
        foreach(var id in new[]{"M","F"}){
            var parts=id=="F"?look.woman:look.man;
            foreach(string name in Names(id)){
                int i=Array.FindIndex(parts,p=>p.rendererName==name);
                var m=MeshFor(id,name);
                if(i<0||!m||m.bindposeCount!=parts[i].replacement.bindposeCount)throw new Exception(name);
                parts[i].garmentR3=m;
            }
        }
        look.manClothesR3=male;
        look.womanClothesR3=female;
        EditorUtility.SetDirty(look);
        AssetDatabase.SaveAssetIfDirty(look);
        return "Clothes R3 male="+male+" female="+female;
    }
}
