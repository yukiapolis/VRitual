using UnityEngine;
using UnityEditor;
using System.IO;
using System;
// First-import defaults only. No settings are written to original or shared assets.
public sealed class CourtPolishDefaults : AssetPostprocessor
{
    const string Root="Assets/Lobby/Phase5/Polished/";
    bool In(string sub)=>assetPath.StartsWith(Root+sub+"/",StringComparison.Ordinal) && assetImporter.importSettingsMissing;
    void OnPreprocessModel(){
        if(!In("Characters"))return;
        var m=(ModelImporter)assetImporter;
        // The _Court exports use centimeters. Retain the original avatar and skin bind units.
        m.globalScale=100; m.useFileScale=true;
        m.importAnimation=false;m.importBlendShapes=true;m.optimizeGameObjects=false;
        m.animationType=ModelImporterAnimationType.Human;
        m.avatarSetup=ModelImporterAvatarSetup.CreateFromThisModel;
        m.materialImportMode=ModelImporterMaterialImportMode.None;
        m.isReadable=false; m.skinWeights=ModelImporterSkinWeights.Standard;
    }
    void OnPreprocessAudio(){
        if(!In("Audio"))return;
        var a=(AudioImporter)assetImporter;var s=a.defaultSampleSettings;
        s.loadType=AudioClipLoadType.DecompressOnLoad;s.compressionFormat=AudioCompressionFormat.PCM;
        s.sampleRateSetting=AudioSampleRateSetting.PreserveSampleRate;s.preloadAudioData=true;
        a.defaultSampleSettings=s; a.forceToMono=false;a.loadInBackground=false;
    }
    void OnPreprocessTexture(){
        bool ui=In("UI"); if(!ui&&!In("Textures"))return;
        var t=(TextureImporter)assetImporter;var n=Path.GetFileNameWithoutExtension(assetPath);
        t.isReadable=false;t.mipmapEnabled=true;t.filterMode=FilterMode.Trilinear;t.npotScale=TextureImporterNPOTScale.None;
        if(ui){
            t.textureType=TextureImporterType.Sprite;t.spriteImportMode=SpriteImportMode.Single;
            t.wrapMode=TextureWrapMode.Clamp;t.sRGBTexture=true;t.alphaIsTransparency=true;
            t.spritePixelsPerUnit=100;t.maxTextureSize=2048;t.textureCompression=TextureImporterCompression.CompressedHQ;
            t.mipmapEnabled=true;
            foreach(string platform in new[]{"Standalone","Android"}){
                var build=t.GetPlatformTextureSettings(platform);build.name=platform;build.overridden=true;
                build.maxTextureSize=2048;build.format=platform=="Standalone"?TextureImporterFormat.BC7:TextureImporterFormat.ASTC_6x6;
                build.compressionQuality=80;t.SetPlatformTextureSettings(build);
            }
            var settings=new TextureImporterSettings();t.ReadTextureSettings(settings);
            settings.spriteMeshType=SpriteMeshType.FullRect;t.SetTextureSettings(settings);
            t.spriteBorder=n.EndsWith("Panel")?Vector4.one*168:n.StartsWith("Button_")?new Vector4(96,52,96,52):Vector4.zero;
            return;
        }
        bool sky=n=="NightGalaxy_Court2K", normal=n.Contains("_normal_");
        t.textureType=normal?TextureImporterType.NormalMap:TextureImporterType.Default;
        t.sRGBTexture=!sky&&!normal; t.anisoLevel=4;
        t.maxTextureSize=sky?512:n.EndsWith("Court2K")?2048:1024;
        t.wrapMode=sky?TextureWrapMode.Clamp:TextureWrapMode.Repeat;
        if(sky){ t.textureShape=TextureImporterShape.TextureCube;t.generateCubemap=TextureImporterGenerateCubemap.Cylindrical;}
        foreach(string target in new[]{"Standalone","Android"}){
            var p=t.GetPlatformTextureSettings(target);p.name=target;p.overridden=true;p.maxTextureSize=t.maxTextureSize;
            p.format=target=="Standalone"?(sky?TextureImporterFormat.BC6H:normal?TextureImporterFormat.BC5:TextureImporterFormat.BC7):
                sky?TextureImporterFormat.RGBAHalf:TextureImporterFormat.ASTC_6x6;
            p.compressionQuality=80;t.SetPlatformTextureSettings(p);
        }
    }
}
