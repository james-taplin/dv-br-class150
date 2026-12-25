using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

// Owned authoring geometry. No third-party cab photograph, donor mesh or texture
// is saved here. Working DV instruments remain separate native runtime references.
public static class Class150Cab
{
    const string Generated="Assets/Class150/Generated";

    // The desk, console, seat and wall equipment (Class150CabShapes) are modelled in
    // the finished right-hand frame, so they go in once the controls have settled.
    // Walls, ceiling, floor and doorway belong to the exterior prefab
    // (Class150EndShapes), so the cab stays lined when seen from outside.
    public const string DeskName="Driver desk",ConsoleName="Driver console",WallName="Cab wall equipment",SeatName="Driver seat";
    public static readonly string[] Furniture={DeskName,ConsoleName,WallName,SeatName};
    public static void Build(Transform fit,string id)
    {
        foreach(string name in new[]{"DMU driver desk","DMU instrument panel","Auxiliary brake pedestal"})
        {var old=fit.Find(name);if(old)Object.DestroyImmediate(old.gameObject);}
        RefitControls(fit);
        Class150RightHandCab.ConfigureInterior(fit);
        ArrangeFinishedCab(fit);
        // No seat collider: it must not trap a teleported player in a narrow cab.
        Func<string,Material> near=name=>Class150CabFinish.Finish(id,name);
        Furnish(fit,id,0,DeskName,Class150CabShapes.Desk,Vector3.zero,near);
        Furnish(fit,id,0,ConsoleName,Class150CabShapes.Console,Vector3.zero,near);
        Furnish(fit,id,0,WallName,Class150CabShapes.Walls,Vector3.zero,near);
        Furnish(fit,id,0,SeatName,Class150CabShapes.Seat,Class150CabShapes.SeatPivot,near);
        Class150CabFinish.Plaques(fit);
        Class150Intercom.BuildAfterRightHandCab(fit,id);
    }
    static MeshRenderer Furnish(Transform parent,string id,int lod,string name,Action<Class150Kit> shape,Vector3 pivot,Func<string,Material> finish)
    {
        var kit=new Class150Kit(lod,Class150DoorShapes.BodyPaint);shape(kit);
        var go=kit.Attach(parent,name,pivot,finish,Generated,id+"_"+name);
        go.transform.localPosition=pivot;return go.GetComponent<MeshRenderer>();
    }
    // The game shows [interior LOD] while the loadable cab is absent and hides it
    // when that loads. Without these a car seen across the yard has no desk.
    public static void Distant(Transform holder,string id,bool backwards)
    {
        var frame=new GameObject("Distant cab").transform;frame.SetParent(holder,false);frame.localRotation=Quaternion.Euler(0,backwards?180:0,0);
        var parts=new[]
        {
            Furnish(frame,id,2,"Distant desk",k=>{Class150CabShapes.Desk(k);Class150CabShapes.Console(k);},Vector3.zero,Class150CabFinish.Plain),
            Furnish(frame,id,2,"Distant seat",Class150CabShapes.Seat,Class150CabShapes.SeatPivot,Class150CabFinish.Plain)
        };
        foreach(var part in parts)part.shadowCastingMode=ShadowCastingMode.Off;
        // Gone by the distance at which the body changes to its far level.
        var group=frame.gameObject.AddComponent<LODGroup>();group.SetLODs(new[]{new LOD(.0052f,parts)});group.RecalculateBounds();
    }

    // Work in the completed cab's own RHD frame. Move carries the non-VR
    // interaction area rigidly with each control. Measured on the game's meshes:
    // round pivots sit half in the panel; the reverser's dome too. The handles of
    // the two brakes lie almost flat, so those go down until the base meets the
    // desk and the grip just clears its scale. Knobs are sunk to their skirt.
    static void ArrangeFinishedCab(Transform fit)
    {
        Move(fit,"C_Train brake",new Vector3(.670f,2.040282f,9.700f));
        Move(fit,"C_Aux independent brake",new Vector3(.940f,2.042826f,9.665f));
        Move(fit,"C_Reverser",new Vector3(1.070f,2.011174f,9.645f));
        Move(fit,"C_Throttle",new Vector3(1.100f,Class150CabShapes.DeskTop,9.820f));
        Move(fit,"C_Dynamic brake",new Vector3(1.015f,Class150CabShapes.DeskTop,9.785f));
        var deck=Quaternion.Euler(90,0,0);
        Move(fit,"C_Horn",new Vector3(.820f,2.036300f,9.560f),deck);
        Move(fit,"C_Wipers",new Vector3(.530f,2.034802f,9.850f),deck);
        Move(fit,"C_Bell",new Vector3(.700f,Class150CabShapes.DeskTop,9.850f),deck);
        Move(fit,"C_Sander",new Vector3(.870f,2.034802f,9.850f),deck);
        string[] lights={"C_Cab light","C_Headlights front","C_Headlights rear"};
        for(int i=0;i<lights.Length;i++)Move(fit,lights[i],new Vector3(.580f+i*.170f,Class150CabShapes.SwitchY,Class150CabShapes.StripZ+.0077f),Quaternion.identity);
        // The stop button's head travels 10 mm, so it stays that far off its plate.
        foreach(string name in new[]{"C_Engine start","C_Engine stop"})
        {var p=fit.Find(name).localPosition;p.x=Class150CabShapes.StartPlate+(name=="C_Engine start"?.0040f:.0022f);Move(fit,name,p);}
        foreach(string name in new[]{"C_Electrics","C_Starter fuse"})
        {var p=fit.Find(name).localPosition;p.x=Class150CabShapes.CorridorPlate;Move(fit,name,p);}
        Move(fit,"C_Aux brake cutout",new Vector3(.418f,1.600f,9.260f),Quaternion.Euler(0,90,0));
        PanelGauge(fit,"I_Reservoir",.575f,.065f);
        PanelGauge(fit,"I_RPM",.725f,.065f);
        PanelGauge(fit,"I_Brake pipe",.875f,.065f);
        PanelGauge(fit,"I_Brake cylinder",.875f,.065f);
        PanelGauge(fit,"I_Speed",1.035f,.065f);
        string[] lower={"I_Aux coolant","I_Aux turbine","I_Fuel","I_Oil","I_Sand"};
        float[] lowerX={.5925f,.715f,.8325f,.9425f,1.0525f};
        for(int i=0;i<lower.Length;i++)PanelGauge(fit,lower[i],lowerX[i],-.067f);
    }
    static void PanelGauge(Transform fit,string name,float x,float tangentHeight)
    {
        var point=Class150CabShapes.Face.At(x,tangentHeight,.006f);
        var gauge=fit.GetComponentsInChildren<Transform>(true).Single(t=>t.name==name);
        gauge.position=fit.TransformPoint(point);
        gauge.rotation=fit.rotation*Quaternion.Euler(-65,0,0);
    }

    static void RefitControls(Transform fit)
    {
        Move(fit,"C_Train brake",new Vector3(-1.045f,2.055f,9.72f));
        Move(fit,"C_Throttle",new Vector3(-.54f,2.055f,9.71f));
        Move(fit,"C_Reverser",new Vector3(-.54f,2.055f,9.52f));
        Move(fit,"C_Horn",new Vector3(-.83f,2.06f,9.71f));
        TurnButton(fit,"C_Engine start",new Vector3(-1.28f,2.75f,8.99f));
        TurnButton(fit,"C_Engine stop",new Vector3(-1.28f,2.53f,8.99f));
        Turn(fit,"C_Electrics",new Vector3(-.43f,2.79f,9.10f),-90);
        Turn(fit,"C_Starter fuse",new Vector3(-.43f,2.57f,9.10f),-90);
        Move(fit,"C_Aux independent brake",new Vector3(-.47f,2.06f,9.87f));
        Move(fit,"C_Cab light",new Vector3(-1.13f,2.41f,9.985f));
        Move(fit,"C_Headlights front",new Vector3(-.96f,2.41f,9.985f));
        Move(fit,"C_Headlights rear",new Vector3(-.79f,2.41f,9.985f));
        Move(fit,"C_Sander",new Vector3(-.68f,2.06f,9.84f));
        Move(fit,"C_Wipers",new Vector3(-.96f,2.06f,9.84f));
        Move(fit,"C_Bell",new Vector3(-.82f,2.06f,9.84f));
        Move(fit,"C_Aux brake cutout",new Vector3(-.43f,1.60f,9.33f));
        Gauge(fit,"I_Speed",new Vector3(-.58f,2.225f,9.945f));
        Gauge(fit,"I_RPM",new Vector3(-.925f,2.225f,9.945f));
        Gauge(fit,"I_Brake pipe",new Vector3(-.78f,2.225f,9.945f));
        Gauge(fit,"I_Brake cylinder",new Vector3(-.78f,2.225f,9.945f));
        Gauge(fit,"I_Reservoir",new Vector3(-1.08f,2.225f,9.945f));
        Gauge(fit,"I_Aux coolant",new Vector3(-1.10f,2.10f,9.875f));
        Gauge(fit,"I_Aux turbine",new Vector3(-.97f,2.10f,9.875f));
        Gauge(fit,"I_Fuel",new Vector3(-.84f,2.10f,9.875f));
        Gauge(fit,"I_Oil",new Vector3(-.71f,2.10f,9.875f));
        Gauge(fit,"I_Sand",new Vector3(-.58f,2.10f,9.875f));
    }
    static void Gauge(Transform fit,string name,Vector3 position)
    {var t=fit.GetComponentsInChildren<Transform>(true).Single(x=>x.name==name);t.localPosition=position;}
    static void Turn(Transform fit,string name,Vector3 position,float yaw)
    { Move(fit,name,position,Quaternion.Euler(0,yaw,0)*fit.Find(name).localRotation); }
    static void TurnButton(Transform fit,string name,Vector3 position)
    { Move(fit,name,position,Quaternion.Euler(0,0,-90)*fit.Find(name).localRotation); }
    static void Move(Transform fit,string name,Vector3 position,Quaternion? rotation=null)
    {
        var control=fit.Find(name);if(!control)throw new InvalidOperationException("Missing cab control "+name);
        var oldPosition=control.localPosition;var oldRotation=control.localRotation;
        control.localPosition=position;if(rotation.HasValue)control.localRotation=rotation.Value;
        var area=fit.Find("IA_"+name);
        if(area)
        {var q=control.localRotation*Quaternion.Inverse(oldRotation);area.localPosition=position+q*(area.localPosition-oldPosition);area.localRotation=q*area.localRotation;}
    }
}
