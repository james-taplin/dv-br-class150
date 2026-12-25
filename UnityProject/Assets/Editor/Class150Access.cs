using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using CCL.Types;
using CCL.Types.Components;
using CCL.Types.Proxies;
using CCL.Types.Proxies.Controls;
using CCL.Types.Proxies.Indicators;
using CCL.Types.Proxies.Ports;
using CCL.Types.Proxies.Weather;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

// Editor-only authoring. The game uses supported native CCL controls and climbing.
// No Class150Access runtime code is included in a release.
public static class Class150Access
{
    const int Walkable = 11, Interactable = 13;
    static string Managed => Class150Paths.Managed;

    public static string DoorName(Class150Build.DoorRecord door)
    {
        if(door.kind=="cab-partition")return "CabPartition";
        if(door.kind=="cab-exterior")return "Cab"+door.side;
        return door.node.Replace("LOD0_"+door.car+"_","");
    }

    // Supported native motion only. The partition opens rearward into the
    // vestibule, away from the driving position. RHD uses the inner jamb and
    // a +X-extending leaf so the fully open partition clears the right entry.
    // Side doors run straight back into the cavity of the bodyside.
    public static void ConfigureDoorRecord(Class150Build.DoorRecord door)
    {
        if(door.kind=="cab-partition")
        {
            door.motion="hinge";door.slide_unity=new[]{0f,0f,0f};
            door.open_yaw=80f;
        }
        else if(door.kind=="cab-exterior"||door.kind=="passenger")
        { door.motion="slide";door.slide_unity=new[]{0f,0f,Class150Rebuild.Travel(door)};door.open_yaw=0; }
    }

    // One latched native button owns each doorway; paired passenger leaves share
    // a command, so clicking either leaf closes the same previously opened pair.
    public static Transform CreateClickDoor(Transform doorFrame,Transform sim,Class150Build.DoorRecord door)
    {
        ConfigureDoorRecord(door);
        string key=string.IsNullOrEmpty(door.group)?DoorName(door):door.group;
        string id="door"+key;
        var click=doorFrame.Find("C_DoorClick_"+key);
        if(!click)
        {
            click=Child(doorFrame,"C_DoorClick_"+key,Vector3.zero);click.gameObject.layer=Interactable;
            var button=click.gameObject.AddComponent<ButtonProxy>();
            button.isToggle=true;button.isTogglingBack=false;button.createRigidbody=false;button.useJoints=false;button.pushLocalOffset=Vector3.zero;
            button.colliderGameObjects=new GameObject[0];
            click.gameObject.AddComponent<InteractablePortFeederProxy>().portId=id+".EXT_IN";
            click.gameObject.AddComponent<OpenableControlProxy>().closedAtZero=true;
            var definition=Child(sim,id,Vector3.zero).gameObject.AddComponent<GenericControlDefinitionProxy>();
            definition.ID=id;definition.saveState=true;definition.defaultValue=0;definition.smoothTime=.30f;
        }
        bool hinged=door.motion=="hinge";
        var fixedFrame=Child(click,"Door_"+DoorName(door),Vec(door.pivot_unity));
        var motion=Child(fixedFrame,"DoorMotion",Vector3.zero);
        if(hinged)
        {
            var gauge=fixedFrame.gameObject.AddComponent<IndicatorGaugeProxy>();
            gauge.needle=motion;gauge.minValue=0;gauge.maxValue=1;
            gauge.minAngle=0;gauge.maxAngle=door.open_yaw;gauge.rotationAxis=Vector3.up;gauge.unclamped=false;
        }
        else
        {
            // One native clamped indicator reads the saved smooth command; no
            // Animator or runtime script. Closing reverses the same path.
            var slider=fixedFrame.gameObject.AddComponent<IndicatorSliderProxy>();
            slider.pointer=motion;slider.minValue=0;slider.maxValue=1;slider.startPosition=Vector3.zero;
            slider.endPosition=Vec(door.slide_unity);
        }
        fixedFrame.gameObject.AddComponent<IndicatorPortReaderProxy>().portId=id+".CONTROL";
        return motion;
    }

    public static void FinishClickDoor(Transform motion,Class150Build.DoorRecord door)
    {
        // Boxes follow the leaf's own panel, which leans with the bodyside.
        Vector3 centre,size;Quaternion lean;Class150Rebuild.Panel(door,out centre,out size,out lean);
        centre-=Vec(door.pivot_unity);bool across=size.x>size.z;
        size-=across?new Vector3(.05f,.05f,0):new Vector3(0,.05f,.05f);
        var clickSize=size;var clickCentre=centre;
        if(across)clickSize.z=.085f;
        else
        {
            // Reach past the leading edge, so a door standing open in its pocket
            // still offers a hand's width to click from inside or outside.
            const float reach=.085f;
            clickSize.x=.085f;clickSize.z+=reach;clickCentre.z-=Mathf.Sign(door.slide_unity[2])*reach*.5f;
        }
        var interactive=Child(motion,"Whole door click collider",clickCentre);interactive.localRotation=lean;
        Box(interactive,Vector3.zero,clickSize);interactive.gameObject.layer=Interactable;
        var collision=Child(motion,"Door walkable collision",centre);collision.localRotation=lean;
        Box(collision,Vector3.zero,size);collision.gameObject.layer=Walkable;
        var layer=collision.gameObject.AddComponent<InteriorNonStandardLayerProxy>();layer.Layer=DVLayer.Train_Walkable;layer.includeChildren=true;
        var button=motion.GetComponentInParent<ButtonProxy>();
        button.colliderGameObjects=button.colliderGameObjects.Concat(new[]{interactive.gameObject}).ToArray();
        button.OnValidate();
    }

    // Only the moving leaves take clicks. The button plate beside each doorway
    // is modelled trim.
    public static void FinalizeClickGroups(Transform doorFrame,Class150Build.DoorRecord[] records)
    {
        foreach(var group in records.GroupBy(d=>string.IsNullOrEmpty(d.group)?DoorName(d):d.group))
        {
            var button=doorFrame.Find("C_DoorClick_"+group.Key).GetComponent<ButtonProxy>();
            if(button.colliderGameObjects.Length!=group.Count()||button.colliderGameObjects.Any(o=>o.name!="Whole door click collider"))
                throw new InvalidOperationException("Expected leaf-only targets "+group.Key);
            button.OnValidate();
        }
    }

    public static void PreviewClickPose(Transform frame,float phase)
    {
        var motion=frame.Find("DoorMotion");var slider=frame.GetComponent<IndicatorSliderProxy>();var hinge=frame.GetComponent<IndicatorGaugeProxy>();
        if(slider)motion.localPosition=Vector3.Lerp(slider.startPosition,slider.endPosition,Mathf.InverseLerp(slider.minValue,slider.maxValue,phase));
        else if(hinge)motion.localRotation=Quaternion.AngleAxis(Mathf.Lerp(hinge.minAngle,hinge.maxAngle,phase),hinge.rotationAxis);
        else throw new InvalidOperationException("Missing native door motion "+frame.name);
    }

    public static void ConfigureExterior(Transform root, bool backwards, float floorY)
    {
        foreach (var old in root.GetComponentsInChildren<Transform>(true).Where(t => t.name == "Cab entry ladder").ToArray())
            Object.DestroyImmediate(old.gameObject);
        var walk = root.Find("[colliders]/[walkable]");
        if (!walk) throw new InvalidOperationException("Class150 native ladder requires walkable collider root");
        // The old slab ended at z10.15 despite the visible cab reaching10.35m.
        // Extend the existing floor to the source end-door region; add a broad
        // cab support just below the fitted finish, on native walkable/items.
        foreach(string container in new[]{"[walkable]","[items]"})
        {
            var frame=root.Find("[colliders]/"+container);if(!frame)continue;
            foreach(var floor in frame.GetComponents<BoxCollider>().Where(c=>c.size.x>2.6f&&c.size.y<.2f&&c.center.y<2&&c.size.z>20))
            { var size=floor.size;size.z=20.86f;floor.size=size; }
            var support=Child(frame,"Continuous cab floor support",new Vector3(0,floorY-.045f,9.215f));
            Box(support,Vector3.zero,new Vector3(2.72f,.13f,2.43f));support.gameObject.layer=container=="[walkable]"?Walkable:frame.gameObject.layer;
        }
        // The visual side lining starts at8.86. The old broad collider started at
        //8.75, only20mm ahead of the door hinge, obstructing its outward sweep.
        foreach (string container in new[] { "[walkable]", "[items]" })
        {
            var frame = root.Find("[colliders]/" + container);
            if (!frame) continue;
            foreach (var wall in frame.GetComponents<BoxCollider>().Where(c => Mathf.Abs(Mathf.Abs(c.center.x) - 1.38f) < .001f && Mathf.Abs(c.center.z - 9.5f) < .001f))
            { var centre = wall.center; centre.z = 9.555f; wall.center = centre; var size = wall.size; size.z = 1.39f; wall.size = size; }
        }
        var ladders = Child(walk, "Class150 invisible cab ladders", Vector3.zero);
        // walk's frame is already rotated for B. Ladder.forward must face INTO the
        // side doorway: native CustomFirstPersonController rejects dot < .9.
        foreach (float side in new[] { -1f, 1f })
        {
            var frame = Child(ladders, side < 0 ? "Left entry" : "Right entry", new Vector3(side * 1.46f, .69f, 8.32f));
            frame.localRotation = Quaternion.Euler(0, side < 0 ? 90f : -90f, 0);
            var trigger = Child(frame, "ClimbingTrigger", new Vector3(0, 0, -.105f));
            var box = Box(trigger, Vector3.zero, new Vector3(.70f, 1.85f, .28f));
            box.isTrigger = true; trigger.gameObject.layer = Walkable;
            trigger.gameObject.AddComponent<Ladder>();
            // Native stock ladders pair a climbing trigger with a solid backing.
            var backing = Child(frame, "Collision", new Vector3(0, -.17f, .105f));
            Box(backing, Vector3.zero, new Vector3(.70f, 1.51f, .11f));
            backing.gameObject.layer = Walkable;
            var landing = Child(walk, side < 0 ? "Left entry sill" : "Right entry sill", new Vector3(side * 1.37f, floorY - .06f, 8.32f));
            Box(landing, Vector3.zero, new Vector3(.22f, .12f, .70f)); landing.gameObject.layer = Walkable;
        }
        var cab = root.Find("[cab]");
        if (!cab) throw new InvalidOperationException("Missing native cab teleport destination");
        var orientation = Quaternion.Euler(0, backwards ? 180f : 0, 0);
        // Spawn on clear vestibule floor, away from chair and desk. The destination
        // still belongs to this car and faces through the driver's partition door.
        cab.localPosition = orientation * new Vector3(-.84f, floorY + .015f, 8.38f);
        cab.localRotation = orientation;
        var room = cab.Find("RoomscalePosition"); if (room) room.localPosition = Vector3.zero;
        var glow = cab.Find("CabHighlightGlow"); if (glow) glow.localPosition = new Vector3(.84f, 1.05f, .70f);
        foreach (var collider in cab.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(collider);
        var volume = cab.Find("teleport_indicator") ?? Child(cab, "teleport_indicator", Vector3.zero);
        volume.localPosition = new Vector3(.84f, 1.02f, .76f);
        volume.localRotation = Quaternion.identity; volume.localScale = Vector3.one;
        // The stock DH4 exposes a broad child trigger encompassing its entire cab.
        // A child collider is native-supported; the old small volume was behind the
        // driver seat/partition and hard to acquire from outside the shell.
        Box(volume, Vector3.zero, new Vector3(3.08f, 2.62f, 2.84f)).isTrigger = true;
        if (!volume.GetComponent<GrabberRaycastPassThroughProxy>()) volume.gameObject.AddComponent<GrabberRaycastPassThroughProxy>();
    }

    static Vector3 Vec(float[] a) { return new Vector3(a[0], a[1], a[2]); }
    static Transform Child(Transform parent, string name, Vector3 position)
    { var go = new GameObject(name); go.transform.SetParent(parent, false); go.transform.localPosition = position; return go.transform; }
    static BoxCollider Box(Transform target, Vector3 centre, Vector3 size)
    { var box = target.gameObject.AddComponent<BoxCollider>(); box.center = centre; box.size = size; return box; }
}

