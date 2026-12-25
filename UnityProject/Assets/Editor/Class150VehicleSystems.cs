using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using CCL.Types.Proxies.Controllers;
using CCL.Types.Proxies.Controls;
using CCL.Types.Proxies.Headlights;
using CCL.Types.Proxies.Indicators;
using CCL.Types.Proxies.Ports;
using CCL.Types.Proxies.Resources;
using CCL.Types.Proxies.Simulation;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

// Editor-only native vehicle authoring. No custom runtime component is exported.
public static class Class150VehicleSystems
{
    const string Generated="Assets/Class150/Generated";
    const BindingFlags Flags=BindingFlags.Instance|BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic;
    public static readonly string[] Modes={"Red tail + glare","Red tail marker","Off","White markers","Dipped white + markers","Full white + markers"};

    [Serializable] public class LensRecord { public string role,source; public Vector3 centre,min,max; public int triangles; }
    [Serializable] public class LightRecord { public string name;public Vector3 carLocalPosition,carLocalForward; }
    [Serializable] public class ResourceRecord {public string name,port;public float capacity,min,max;}
    [Serializable] public class Report {public string car,method;public string[] modes;public LensRecord[] lenses;public LightRecord[] lightSources;public ResourceRecord[] resources;public bool runtimeValidated;}

    public static void ConfigureResourceIndicators(GameObject interior,GameObject template)
    {
        var indicators=interior.GetComponent<LocoIndicatorReaderProxy>();
        if(!indicators)throw new InvalidOperationException("Missing native vehicle indicator reader.");
        var records=new List<ResourceRecord>();
        foreach(string resource in new[]{"fuel","oil","sand"})
        {
            var container=template.GetComponentsInChildren<ResourceContainerProxy>(true).Single(x=>x.ID==resource);
            var indicator=(IndicatorProxy)typeof(LocoIndicatorReaderProxy).GetField(resource).GetValue(indicators);
            if(!indicator || !(container.capacity>0))throw new InvalidOperationException("Invalid resource indicator/capacity "+resource);
            var reader=indicator.GetComponent<IndicatorPortReaderProxy>();
            if(!reader)throw new InvalidOperationException("Missing resource port reader "+resource);
            reader.portId=resource+".AMOUNT";reader.valueMultiplier=1;reader.valueOffset=0;reader.useAbsoluteValue=false;
            reader.indicatorRangeScalerPortId="";reader.fuseId="fusebox.ELECTRONICS_MAIN";
            indicator.minValue=0;indicator.maxValue=container.capacity;
            // IndicatorGauge normalizes Value with this range; the existing E/F
            // dial keeps its geometry/angles while exposing the native amount.
            records.Add(new ResourceRecord{name=resource,port=reader.portId,capacity=container.capacity,min=indicator.minValue,max=indicator.maxValue});
        }
        Write(template.name+"_resource-indicators.json",new Report{car=template.name,method="Existing native IndicatorGauge Value reads resource.AMOUNT with actual template capacity; unchanged physical E/F dial remains normalized by native Indicator range.",resources=records.ToArray()});
    }

    public static void ConfigureCabHeadlightControls(GameObject interior,bool backwards)
    {
        var reader=interior.GetComponent<LocoControlsReaderProxy>();
        if(!reader||!reader.headlightsFront||!reader.headlightsRear)throw new InvalidOperationException("Both native cab headlight controls are required.");
        var localFront=reader.headlightsFront;var localRear=reader.headlightsRear;
        localFront.GetComponent<InteractablePortFeederProxy>().portId=backwards?"headlightsControlRear.EXT_IN":"headlightsControlFront.EXT_IN";
        localRear.GetComponent<InteractablePortFeederProxy>().portId=backwards?"headlightsControlFront.EXT_IN":"headlightsControlRear.EXT_IN";
        // Reader references remain in the global native car frame, while the
        // two physical knob labels are interpreted from this cab's direction.
        if(!backwards)return;
        reader.headlightsFront=localRear;reader.headlightsRear=localFront;
        // The game ties each headlight key to the port its control feeds: front
        // is always the car's own front, and MU carries it along the train. Keys
        // that disagreed with the port left the HUD and keys crossed in this cab,
        // and made Dad's Toolbox add the "missing" key so one key moved both.
        KeysFollowPort(localFront,"Rear");KeysFollowPort(localRear,"Front");
    }

    static void KeysFollowPort(GameObject control,string end)
    {
        var scroll=control.GetComponent<MouseScrollKeyboardInputProxy>();
        var joystick=control.GetComponent<AnalogSetValueJoystickInputProxy>();
        if(!scroll||!joystick)throw new InvalidOperationException(control.name+" needs its native headlight inputs.");
        scroll.scrollAction=new AKeyboardInputProxy.ActionReference("Headlight"+end+"Incremental");scroll.OnValidate();
        joystick.action=new AKeyboardInputProxy.ActionReference("Headlight"+end+"Absolute");joystick.OnValidate();
    }

    public static void ConfigureExteriorLights(GameObject root,Transform body,bool backwards)
    {
        // Keep the CCL wizard's native optimizer, six positions and outward-end
        // controller conventions; replace only its placeholder fixture layout.
        var wizardType=Type.GetType("CCL.Creator.Wizards.HeadlightWizard, CCL.Creator",true);
        var wizard=ScriptableObject.CreateInstance(wizardType);
        var settingsType=wizardType.GetNestedType("Settings",Flags);
        var outer=Activator.CreateInstance(settingsType);Set(outer,"WhiteNames",new[]{"Left","Right"});Set(outer,"RedNames",new[]{"Left","Right"});
        var inner=Activator.CreateInstance(settingsType);
        Set(wizard,"TargetObject",root);Set(wizard,"_settingsF",backwards?inner:outer);Set(wizard,"_settingsR",backwards?outer:inner);
        wizardType.GetMethod("CreateTemplate",Flags).Invoke(wizard,null);Object.DestroyImmediate(wizard);
        var main=root.GetComponentInChildren<HeadlightsMainControllerProxy>(true);
        main.headlightControlFrontId="headlightsControlFront.EXT_IN";main.headlightControlRearId="headlightsControlRear.EXT_IN";main.powerFuseId="fusebox.ELECTRONICS_MAIN";
        var end=main.transform.Find(backwards?"RearSide":"FrontSide");
        // One measured artwork frame: body already carries B's180degree turn.
        end.position=body.position;end.rotation=body.rotation;end.localScale=Vector3.one;
        var whiteOff=LensMaterial(root.name+"_white_lens_off",new Color(.24f,.25f,.23f),Color.black);
        var innerOff=LensMaterial(root.name+"_marker_lens_off",new Color(.14f,.035f,.03f),Color.black);
        var whiteLow=LensMaterial(root.name+"_white_dip_on",new Color(.85f,.84f,.77f),new Color(1,.94f,.80f)*1.7f);
        var whiteHigh=LensMaterial(root.name+"_white_full_on",new Color(.90f,.89f,.83f),new Color(1,.96f,.86f)*2.6f);
        var whiteMarker=LensMaterial(root.name+"_white_marker_on",new Color(.80f,.80f,.75f),new Color(1,.96f,.88f)*.85f);
        var redOn=LensMaterial(root.name+"_red_tail_on",new Color(.6f,.015f,.012f),new Color(1,.012f,.005f)*1.5f);
        var whiteRenderers=new Dictionary<string,Renderer>();var markerRenderers=new Dictionary<string,Renderer>();var lenses=new List<LensRecord>();
        foreach(string side in new[]{"Left","Right"})
        {
            float sign=side=="Left"?-1:1;
            var white=MeasureLens(body,false,sign);var marker=MeasureLens(body,true,sign);lenses.Add(white);lenses.Add(marker);
            whiteRenderers.Add(side,CreateLens(end,side+" headlamp lens",white,whiteOff,root.name+"_"+side+"_white"));
            markerRenderers.Add(side,CreateLens(end,side+" marker/tail lens",marker,innerOff,root.name+"_"+side+"_marker"));
        }
        var subs=end.GetComponentsInChildren<HeadlightsSubControllerStandardProxy>(true);
        var high=subs.Single(x=>x.name=="WhiteHigh");var low=subs.Single(x=>x.name=="WhiteLow");var red=subs.Single(x=>x.name=="Red");
        foreach(var head in end.GetComponentsInChildren<HeadlightProxy>(true))
        {
            string side=head.name.Contains("Left")?"Left":"Right";bool isRed=head.name.EndsWith("Red");
            Renderer renderer=isRed?markerRenderers[side]:whiteRenderers[side];
            head.transform.SetParent(renderer.transform.parent,false);head.transform.localPosition=renderer.transform.localPosition;head.transform.localRotation=Quaternion.identity;
            head.headlightRenderer=renderer;head.emissionMaterialUnlit=isRed?innerOff:whiteOff;head.emissionMaterialLit=isRed?redOn:head.name.EndsWith("High")?whiteHigh:whiteLow;
            typeof(HeadlightProxy).GetMethod("CreateDefaultGlare",Flags).Invoke(head,null);
            if(!isRed)typeof(HeadlightProxy).GetMethod("CreateDefaultBeam",Flags).Invoke(head,null);
            head.OnValidate();
        }
        // Marker white and tail red share each inner physical lens. Native main
        // controller turns all states off before applying the selected preset.
        var markerControl=New(end.Find("SubControllers"),"WhiteMarkers",Vector3.zero).gameObject.AddComponent<HeadlightsSubControllerStandardProxy>();
        markerControl.isFront=!backwards;markerControl.multipleUnityDependent=red.multipleUnityDependent;
        var markers=new List<HeadlightProxy>();
        foreach(var pair in markerRenderers)
        {
            var marker=New(end,"Headlights"+pair.Key+"MarkerWhite",pair.Value.transform.localPosition).gameObject.AddComponent<HeadlightProxy>();
            marker.headlightRenderer=pair.Value;marker.emissionMaterialUnlit=innerOff;marker.emissionMaterialLit=whiteMarker;
            typeof(HeadlightProxy).GetMethod("CreateDefaultGlare",Flags).Invoke(marker,null);marker.glare.transform.localScale=new Vector3(1.2f,1.2f,1);
            marker.OnValidate();markers.Add(marker);
        }
        markerControl.headlights=markers.ToArray();markerControl.lightSources=new Light[0];
        // Default wizard LightHigh/LightLow sit at the end frame centre. Replace
        // each with two local emitters at the actual outer headlamp lenses.
        var actualLights=new List<Light>();
        foreach(var sub in new[]{low,high})
        {
            var original=sub.lightSources.Single();var replacements=new List<Light>();
            foreach(var pair in whiteRenderers)
            {
                var copy=Object.Instantiate(original.gameObject,end,false);copy.name=sub.name+" illumination "+pair.Key;
                copy.transform.localPosition=pair.Value.transform.localPosition;
                copy.transform.localRotation=Quaternion.Euler(sub==high?1:8,0,0);
                var light=copy.GetComponent<Light>();light.intensity=original.intensity*.5f;light.enabled=false;replacements.Add(light);actualLights.Add(light);
            }
            sub.lightSources=replacements.ToArray();Object.DestroyImmediate(original.gameObject);
        }
        var setups=backwards?main.headlightSetupsRear:main.headlightSetupsFront;
        setups[3].subControllers=new CCL.Types.Proxies.Headlights.HeadlightsSubControllerBaseProxy[]{markerControl};
        setups[4].subControllers=new CCL.Types.Proxies.Headlights.HeadlightsSubControllerBaseProxy[]{low,markerControl};
        setups[5].subControllers=new CCL.Types.Proxies.Headlights.HeadlightsSubControllerBaseProxy[]{high,markerControl};
        foreach(var control in root.GetComponentsInChildren<ExternalControlDefinitionProxy>(true).Where(x=>x.ID.StartsWith("headlightsControl")))control.defaultValue=.4f;
        Write(root.name+"_vehicle-lights.json",new Report{car=root.name,method="Measured source glass planes; local outward frame carries B rotation. Native six-mode presets, lens emission, per-fixture glare/beam and paired half-intensity standard lights.",modes=Modes,lenses=lenses.ToArray(),lightSources=actualLights.Select(x=>new LightRecord{name=x.name,carLocalPosition=root.transform.InverseTransformPoint(x.transform.position),carLocalForward=root.transform.InverseTransformDirection(x.transform.forward)}).ToArray()});
    }

    static LensRecord MeasureLens(Transform body,bool marker,float sign)
    {
        bool found=false;Bounds bounds=new Bounds();int triangles=0;string node="";
        foreach(var filter in body.GetComponentsInChildren<MeshFilter>(true).Where(x=>x.name.StartsWith("LOD0_")&&x.name.EndsWith("_ExternalBits")))
        {
            var mesh=filter.sharedMesh;var materials=filter.GetComponent<Renderer>().sharedMaterials;var vertices=mesh.vertices;
            for(int slot=0;slot<mesh.subMeshCount;slot++)
            {
                if(materials[slot].name!="Glass"&&materials[slot].name!="Red Glass")continue;
                var indices=mesh.GetTriangles(slot);
                for(int i=0;i<indices.Length;i+=3)
                {
                    var pts=new[]{vertices[indices[i]],vertices[indices[i+1]],vertices[indices[i+2]]}.Select(p=>body.InverseTransformPoint(filter.transform.TransformPoint(p))).ToArray();
                    var c=(pts[0]+pts[1]+pts[2])/3;
                    if(c.z<10.34f||c.y<1.5f||c.y>1.9f||c.x*sign<=0||(marker?(Mathf.Abs(c.x)<.55f||Mathf.Abs(c.x)>.8f):(Mathf.Abs(c.x)<.8f||Mathf.Abs(c.x)>1.05f)))continue;
                    foreach(var p in pts){if(!found){bounds=new Bounds(p,Vector3.zero);found=true;}else bounds.Encapsulate(p);}triangles++;node=filter.name;
                }
            }
        }
        if(!found||triangles!=30||bounds.size.x<.15f||bounds.size.y<.15f||bounds.size.z>.002f)throw new InvalidOperationException("Expected one measured front lens plane: "+body.name+" marker="+marker+" side="+sign+" triangles="+triangles);
        return new LensRecord{role=(sign<0?"Left ":"Right ")+(marker?"marker/tail":"headlamp"),source=node,centre=bounds.center,min=bounds.min,max=bounds.max,triangles=triangles};
    }
    static Renderer CreateLens(Transform parent,string name,LensRecord measured,Material off,string assetName)
    {
        var holder=New(parent,name,measured.centre+Vector3.forward*.0015f);const int count=48;
        var vertices=new Vector3[count+1];var normals=Enumerable.Repeat(Vector3.forward,count+1).ToArray();var uv=new Vector2[count+1];var triangles=new int[count*3];
        uv[0]=Vector2.one*.5f;float radius=Mathf.Min(measured.max.x-measured.min.x,measured.max.y-measured.min.y)*.49f;
        for(int i=0;i<count;i++){float a=i*2*Mathf.PI/count;vertices[i+1]=new Vector3(Mathf.Cos(a)*radius,Mathf.Sin(a)*radius,0);uv[i+1]=new Vector2(Mathf.Cos(a),Mathf.Sin(a))*.5f+Vector2.one*.5f;triangles[i*3]=0;triangles[i*3+1]=i+1;triangles[i*3+2]=(i+1)%count+1;}
        var mesh=new Mesh{name=assetName+"_emission_lens"};mesh.vertices=vertices;mesh.normals=normals;mesh.uv=uv;mesh.triangles=triangles;mesh.RecalculateBounds();AssetDatabase.CreateAsset(mesh,Generated+"/"+mesh.name+".asset");
        holder.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;var renderer=holder.gameObject.AddComponent<MeshRenderer>();renderer.sharedMaterial=off;renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;renderer.receiveShadows=false;return renderer;
    }
    static Material LensMaterial(string name,Color color,Color emission)
    {
        var material=new Material(Shader.Find("Standard")){name=name,color=color};material.SetFloat("_Glossiness",.32f);material.SetFloat("_Metallic",.05f);
        if(emission.maxColorComponent>0){material.EnableKeyword("_EMISSION");material.SetColor("_EmissionColor",emission);}material.globalIlluminationFlags=MaterialGlobalIlluminationFlags.None;
        AssetDatabase.CreateAsset(material,Generated+"/"+name+".mat");return material;
    }
    static Transform New(Transform parent,string name,Vector3 local){var go=new GameObject(name);go.transform.SetParent(parent,false);go.transform.localPosition=local;return go.transform;}
    static void Set(object instance,string name,object value){instance.GetType().GetField(name,Flags).SetValue(instance,value);}
    static void Write(string name,Report report){string output=Environment.GetEnvironmentVariable("CLASS150_BUILD_OUT");if(!string.IsNullOrEmpty(output))File.WriteAllText(Path.Combine(output,name),JsonUtility.ToJson(report,true));}
}
