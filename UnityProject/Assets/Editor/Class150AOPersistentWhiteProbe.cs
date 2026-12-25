using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

// Authoring-only persisted texture reference repair plus save/reload validation.
public static class Class150AOPersistentWhiteProbe
{
    const string Generated="Assets/Class150/Generated";
    [Serializable] public sealed class TextureState{public string name,path,graphicsFormat,activeTextureColorSpace,format;public bool sRGB;public int width,height;}
    [Serializable] public sealed class Report{public string validation="FAIL",error,whitePath,whiteGuid;public int materials,mainReferencesFixed,detailFallbacksFixed,reloadedReferencesVerified;public TextureState[] textures;public bool geometryTouched=false;}
    static void Need(bool v,string m){if(!v)throw new InvalidOperationException(m);}
    public static Report Run(string output)
    {
        Directory.CreateDirectory(output);var r=new Report();
        try
        {
            var white=Class150AmbientOcclusion.PersistentWhite();r.whitePath=AssetDatabase.GetAssetPath(white);r.whiteGuid=AssetDatabase.AssetPathToGUID(r.whitePath);Need(!String.IsNullOrEmpty(r.whiteGuid),"Missing persistent white GUID");Need(white.GetPixels().All(c=>c.Equals(Color.white)),"Persistent white contains a nonwhite texel");
            var paths=AssetDatabase.FindAssets("t:Material",new[]{Generated}).Select(AssetDatabase.GUIDToAssetPath).Where(p=>Path.GetFileName(p).StartsWith("AO_a_",StringComparison.Ordinal)||Path.GetFileName(p).StartsWith("AO_b_",StringComparison.Ordinal)).ToArray();var colors=new Dictionary<string,Color>();
            foreach(string path in paths)
            {
                var mat=AssetDatabase.LoadAssetAtPath<Material>(path);Need(mat&&mat.shader.name=="Standard"&&mat.IsKeywordEnabled("_DETAIL_MULX2")&&mat.GetFloat("_UVSec")==1,"Unexpected converted material "+path);colors[path]=mat.color;
                var main=mat.GetTexture("_OcclusionMap")?mat.GetTexture("_OcclusionMap"):white;if(mat.GetTexture("_MainTex")!=main){mat.SetTexture("_MainTex",main);r.mainReferencesFixed++;}if(!mat.GetTexture("_DetailAlbedoMap")){mat.SetTexture("_DetailAlbedoMap",white);r.detailFallbacksFixed++;}EditorUtility.SetDirty(mat);
            }
            r.materials=paths.Length;Need(r.materials>0,"No converted materials found");AssetDatabase.SaveAssets();AssetDatabase.ImportAsset(r.whitePath,ImportAssetOptions.ForceUpdate);
            foreach(string path in paths)
            {
                AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceUpdate);var mat=AssetDatabase.LoadAssetAtPath<Material>(path);Need(AssetDatabase.GetAssetPath(mat.GetTexture("_MainTex"))==(mat.GetTexture("_OcclusionMap")?AssetDatabase.GetAssetPath(mat.GetTexture("_OcclusionMap")):r.whitePath),"Shading or white MainTex did not survive save/reload "+path);Need(mat.GetTexture("_DetailAlbedoMap"),"Detail fallback did not survive save/reload "+path);Need(mat.color.Equals(colors[path]),"White reference repair changed tint "+path);r.reloadedReferencesVerified++;
            }
            var textureNames=new[]{"Class150_a_geometric_AO_4K","Class150_b_geometric_AO_4K","DVRT_paint_2K","DVRT_fabric_2K","DVRT_floor_2K","Class150_AO_PersistentWhite2x2"};var states=new List<TextureState>();
            foreach(string name in textureNames)
            {
                string path=Generated+"/"+name+".asset";var t=AssetDatabase.LoadAssetAtPath<Texture2D>(path);Need(t,"Missing texture "+path);states.Add(new TextureState{name=t.name,path=path,graphicsFormat=t.graphicsFormat.ToString(),activeTextureColorSpace="Not exposed by Unity2019; graphicsFormat is authoritative",format=t.format.ToString(),sRGB=GraphicsFormatUtility.IsSRGBFormat(t.graphicsFormat),width=t.width,height=t.height});
            }
            r.textures=states.ToArray();Need(states.Where(t=>t.name.Contains("_geometric_AO_")).All(t=>!t.sRGB),"AO map is incorrectly sRGB sampled");Need(states.Where(t=>t.name.StartsWith("DVRT_",StringComparison.Ordinal)).All(t=>t.sRGB),"Original color tile is not sRGB sampled");r.validation="PASS";
        }
        catch(Exception e){r.error=e.ToString();Debug.LogException(e);}
        File.WriteAllText(Path.Combine(output,"native-AO-persistent-white.json"),JsonUtility.ToJson(r,true));return r;
    }
    public static void RunStandalone()
    {
        string output=Environment.GetEnvironmentVariable("CLASS150_AO_WHITE_OUT")??Class150Paths.Work+"/test10-ao/persistent-white";EditorApplication.Exit(Run(output).validation=="PASS"?0:1);
    }
}
