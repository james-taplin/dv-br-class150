using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CCL.Types.Components.Controllers;
using UnityEditor;
using UnityEngine;

// Supported CCL coach controller follows streetlight/night state and electronics
// on any locomotive in the consist. Cab/headlight controls remain independent.
public static class Class150PassengerLighting
{
    const string Generated="Assets/Class150/Generated";
    [Serializable] public class Report {public int lights,fixtures;public string controller,condition;public bool shadows,customRuntimeScript;public float height,range,intensity;}
    public static void Configure(GameObject root,Transform body)
    {
        var lights=new List<Light>();var fixtures=new List<Renderer>();
        var frame=new GameObject("Passenger saloon lighting").transform;frame.SetParent(body,false);
        var housing=Class150SurfaceMaterials.Finish("saloon_lamp_housing",new Color(.31f,.35f,.36f),.28f,0);
        var off=Class150Rebuild.Finish("CabLamp");var on=Lit();
        foreach(float z in new[]{-8.0f,-4.6f,-1.2f,2.2f,5.6f})
        {
            var anchor=new GameObject("Saloon fixture "+z).transform;anchor.SetParent(frame,false);anchor.localPosition=new Vector3(0,3.637f,z);
            Part(anchor,"Lamp housing",new Vector3(0,.012f,0),new Vector3(.22f,.055f,.90f),housing);
            fixtures.Add(Part(anchor,"Saloon lamp diffuser",new Vector3(0,-.018f,0),new Vector3(.17f,.023f,.83f),off));
            lights.Add(Lamp(anchor,new Vector3(0,-.15f,0),1.25f,4.5f));
        }
        // The cab-end vestibule has its own lamp in the new ceiling. A shorter
        // reach keeps it from shining through the bulkhead on to the desk.
        var end=new GameObject("Vestibule fixture").transform;end.SetParent(frame,false);
        string car=root.name.Contains("_b")?"b":"a";
        fixtures.Add(Cover(end,Class150EndShapes.VestibuleLamp,car+"_vestibule_cover",0));fixtures.Add(Cover(end,Class150EndShapes.CorridorLamp,car+"_corridor_cover",0));
        lights.Add(Lamp(end,new Vector3(0,3.30f,Class150EndShapes.VestibuleLamp.y),1.4f,3.2f));
        var coach=root.AddComponent<CoachLightsController>();coach.InteriorLights=lights.ToArray();coach.InteriorLamps=fixtures.ToArray();
        coach.LampsOn=on;coach.LampsOff=off;
        // No coach taillight output: the DMU's DH4 headlight/tail presets own it.
        coach.TaillightOn=on;coach.TaillightOff=off;
        string output=Environment.GetEnvironmentVariable("CLASS150_BUILD_OUT");
        if(!string.IsNullOrEmpty(output))File.WriteAllText(Path.Combine(output,root.name+"_lighting.json"),JsonUtility.ToJson(new Report{lights=lights.Count,fixtures=fixtures.Count,controller="CCL CoachLightsController -> installed CoachLightsControllerInternal",condition="StreetlightState AND electronics fuse powered on at least one locomotive in this trainset",shadows=false,customRuntimeScript=false,height=3.637f,range=4.5f,intensity=1.25f},true));
    }
    static Material Lit()
    {
        var on=Class150SurfaceMaterials.Finish("saloon_diffuser_on",new Color(1.10f,1.08f,1f),.16f,0);
        on.EnableKeyword("_EMISSION");on.SetColor("_EmissionColor",new Color(.95f,.91f,.76f)*.8f);
        on.globalIlluminationFlags=MaterialGlobalIlluminationFlags.None;EditorUtility.SetDirty(on);return on;
    }
    static Light Lamp(Transform parent,Vector3 at,float intensity,float range)
    {
        var go=new GameObject("Saloon illumination");go.transform.SetParent(parent,false);go.transform.localPosition=at;
        var light=go.AddComponent<Light>();light.type=LightType.Point;light.color=new Color(1,.95f,.84f);light.intensity=intensity;light.range=range;
        light.shadows=LightShadows.None;light.renderMode=LightRenderMode.ForcePixel;light.enabled=false;return light;
    }
    static Renderer Cover(Transform parent,Vector4 lamp,string asset,float proud)
    {
        var kit=new Class150Kit(0,null);Class150EndShapes.LampCover(kit,lamp,proud);
        var renderer=kit.Attach(parent,"Saloon lamp diffuser",Vector3.zero,Class150Rebuild.Finish,Generated,asset).GetComponent<MeshRenderer>();
        renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;return renderer;
    }
    // A glowing cover carried by the cab lamp itself, so the ceiling light shows
    // whether the lamp is on. It sits just proud of the unlit one.
    public static void LitCover(Transform lamp,Transform body,string car)
    {
        var holder=new GameObject("Cab lamp lens").transform;holder.SetParent(lamp,false);
        holder.position=body.position;holder.rotation=body.rotation;
        var cover=Cover(holder,Class150EndShapes.DriverLamp,car+"_cab_lamp_lens",.0006f);cover.name="Cab lamp lens cover";cover.sharedMaterial=Lit();
    }
    static Renderer Part(Transform parent,string name,Vector3 p,Vector3 size,Material material)
    {
        var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=name;go.transform.SetParent(parent,false);go.transform.localPosition=p;go.transform.localScale=size;
        UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());go.GetComponent<Renderer>().sharedMaterial=material;Class150SurfaceMaterials.MapBoxUV(go.transform,size);return go.GetComponent<Renderer>();
    }
}
