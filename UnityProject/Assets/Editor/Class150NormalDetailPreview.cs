using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

// Transient model comparisons: only the selected clone materials' NORMALMAP
// keyword changes between paired images. AO/artwork, camera and light are fixed.
public static class Class150NormalDetailPreview
{
    [Serializable] sealed class Pair{public string car,finish,distance,path,off,on;public Vector3 eye,target,lightDirection;}
    [Serializable] sealed class Report{public string validation="PASS",method="Matched saved-model clone renders, selected native NORMALMAP keyword off/on; AO, paint UV/ST, tint, geometry, camera and grazing light unchanged within each pair. Perspective cameras exercise actual forward and deferred paths.";public Pair[] pairs;}
    public static void Render(Camera camera,GameObject a,GameObject b,Light sun,string output)
    {
        var original=new Dictionary<MeshRenderer,Material[]>();var copies=new Dictionary<Material,Material>();var lights=new Dictionary<Light,bool>();var pairs=new List<Pair>();string folder=Path.Combine(output,"normal-comparison");Directory.CreateDirectory(folder);
        try
        {
            foreach(var root in new[]{a,b})
            {
                foreach(var light in root.GetComponentsInChildren<Light>(true)){lights[light]=light.enabled;light.enabled=false;}
                foreach(var renderer in root.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if(!renderer.sharedMaterials.Any(m=>m&&m.HasProperty("_DetailNormalMap")&&m.GetTexture("_DetailNormalMap")))continue;
                    original[renderer]=renderer.sharedMaterials;renderer.sharedMaterials=renderer.sharedMaterials.Select(m=>{if(!m||!m.HasProperty("_DetailNormalMap")||!m.GetTexture("_DetailNormalMap"))return m;Material copy;if(!copies.TryGetValue(m,out copy)){copy=new Material(m);copy.hideFlags=HideFlags.DontSave;copies.Add(m,copy);}return copy;}).ToArray();
                }
            }
            if(copies.Count!=4)throw new InvalidOperationException("Preview normal coverage changed");
            RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.18f,.18f,.18f);sun.enabled=true;sun.intensity=1.7f;sun.shadows=LightShadows.None;camera.orthographic=false;camera.fieldOfView=52;camera.allowMSAA=false;
            foreach(var root in new[]{a,b})
            {
                a.SetActive(root==a);b.SetActive(root==b);string letter=root==a?"a":"b";var fit=root.GetComponentsInChildren<Transform>(true).Single(t=>t.name=="DriverCab");
                foreach(string finish in new[]{"paint","fabric"})foreach(string distance in new[]{"close","normal"})foreach(var path in new[]{RenderingPath.Forward,RenderingPath.DeferredShading})
                {
                    var part=root.GetComponentsInChildren<Transform>(true).Single(t=>t.name==(finish=="paint"?Class150Cab.DeskName:Class150Cab.SeatName));var target=part.GetComponent<MeshRenderer>().bounds.center;
                    var offset=finish=="paint"?(distance=="close"?new Vector3(.035f,.18f,-.23f):new Vector3(.02f,.48f,-.72f)):(distance=="close"?new Vector3(.015f,.02f,.27f):new Vector3(.10f,.15f,.72f));
                    var normal=finish=="paint"?part.up:part.forward;var ray=-normal*.18f+(finish=="paint"?fit.forward:fit.right)*.983666f;sun.transform.rotation=Quaternion.LookRotation(ray);
                    var pair=new Pair{car=letter,finish=finish,distance=distance,path=path.ToString(),eye=target+fit.TransformDirection(offset),target=target,lightDirection=ray};pairs.Add(pair);camera.renderingPath=path;camera.transform.position=pair.eye;camera.transform.rotation=Quaternion.LookRotation(target-pair.eye,fit.up);
                    string stem=letter+"-"+finish+"-"+distance+"-"+path;
                    foreach(bool enabled in new[]{false,true})
                    {
                        foreach(var material in copies.Values){if(enabled)material.EnableKeyword("_NORMALMAP");else material.DisableKeyword("_NORMALMAP");}
                        string filename=stem+(enabled?"-on.png":"-off.png");Capture(camera,Path.Combine(folder,filename));if(enabled)pair.on=filename;else pair.off=filename;
                        if(camera.actualRenderingPath!=path)throw new InvalidOperationException("Preview rendering path fell back");
                    }
                }
            }
            File.WriteAllText(Path.Combine(folder,"pairs.json"),JsonUtility.ToJson(new Report{pairs=pairs.ToArray()},true));
        }
        finally
        {
            foreach(var pair in original)if(pair.Key)pair.Key.sharedMaterials=pair.Value;
            foreach(var pair in lights)if(pair.Key)pair.Key.enabled=pair.Value;
            foreach(var copy in copies.Values)Object.DestroyImmediate(copy);
        }
    }
    static void Capture(Camera camera,string path)
    {
        var rt=new RenderTexture(1600,1000,24,RenderTextureFormat.ARGB32);rt.antiAliasing=1;rt.Create();var old=RenderTexture.active;camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;
        var image=new Texture2D(1600,1000,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1600,1000),0,0);image.Apply();File.WriteAllBytes(path,image.EncodeToPNG());RenderTexture.active=old;camera.targetTexture=null;Object.DestroyImmediate(image);Object.DestroyImmediate(rt);
    }
}
