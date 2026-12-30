using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
public static class B37Check
{
    const string Ritual="Assets/Scenes/Diagnostics/OpeningRitualPreview.unity";
    public static string InScene(Func<RitualOpeningPreview,Scene,string> action)
    {
        B37Import.Safe();
        var scene=EditorSceneManager.OpenPreviewScene(Ritual);
        try{
            var o=scene.GetRootGameObjects().Select(r=>r.GetComponentInChildren<RitualOpeningPreview>(true)).First(x=>x);
            return action(o,scene);
        }finally{EditorSceneManager.ClosePreviewScene(scene);}
    }
    public static string Analyze()=>InScene((o,scene)=>{
        var res="";var sb=new StringBuilder();
        foreach(var original in new[]{o.maleVisible,o.femaleVisible}){
            var model=AssetDatabase.LoadAssetAtPath<GameObject>(original==o.maleVisible?B37Import.Man:B37Import.Woman);
            var ns=model.GetComponentsInChildren<SkinnedMeshRenderer>(true).ToDictionary(q=>q.name);
            var os=original.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var r=os.First();var nr=ns[r.name];var map=r.bones.ToDictionary(x=>x.name);
            var mismatch=nr.bones.Where(x=>!map.ContainsKey(x.name)||x.parent.name!=map[x.name].parent.name).Select(x=>x.name+"("+x.parent.name+")").ToArray();
            float md=0;string names="";
            foreach(var sk in os){
                if(!ns.TryGetValue(sk.name,out var n)){names+=" "+sk.name;continue;}
                var mb=sk.sharedMesh.bindposes;var nb=n.sharedMesh.bindposes;
                float diff=0;
                for(int i=0;i<nb.Length;i++){
                    int j=Array.FindIndex(sk.bones,b=>b.name==n.bones[i].name);
                    if(j<0)continue;
                    for(int k=0;k<16;k++)diff=Mathf.Max(diff,Mathf.Abs(mb[j][k]-nb[i][k]));
                }
                md=Mathf.Max(md,diff);
                var m=sk.sharedMaterial;
                sb.AppendLine($"{sk.name}: {m.name} {m.color} tex={m.mainTexture?.name} mesh={sk.sharedMesh.vertexCount}->{n.sharedMesh.vertexCount} bs={sk.sharedMesh.blendShapeCount}/{n.sharedMesh.blendShapeCount} bindDelta={diff:G4} isRoot={n.rootBone.name}/{sk.rootBone.name} parent={n.transform.parent.name}");
            }
            sb.AppendLine(string.Join("\n",nr.bones.Select(x=>x.name+" <- "+x.parent.name)));
            res+=$"{original.name} bones {r.bones.Length}/{nr.bones.Length} missing or changed parents {string.Join(",",mismatch)} meshMissing={names} maxBindDelta={md:G6} avatarOK={original.avatar.isValid}/{model.GetComponent<Animator>().avatar.isValid}\n";
        }
        File.WriteAllText(B37Import.Cap+"rig.txt",res+sb);
        return res;
    });
}
