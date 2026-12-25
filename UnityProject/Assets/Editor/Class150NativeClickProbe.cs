using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

// Offline experiment only. This class is not a release runtime assembly.
public static class Class150NativeClickProbe
{
    static string Managed => Class150Paths.Managed;
    const BindingFlags Fields=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
    [Serializable] public class Step { public string name; public float button,target,smoothed,position,hingeYaw; public bool open; }
    [Serializable] public class Result { public string validation,method,error; public bool runtimeValidated; public Step[] steps; }

    public static void RunStandalone()
    {
        var output=Environment.GetEnvironmentVariable("CLASS150_NATIVE_CLICK_PROBE_OUT")??Class150Paths.Work+"/test4-native-click-experiment";
        var result=Run(output); EditorApplication.Exit(result.validation=="PASS"?0:1);
    }

    public static Result Run(string output)
    {
        var steps=new List<Step>(); var result=new Result {validation="FAIL",runtimeValidated=false,
            method="Actual installed GrabHandlerButton.StartInteraction/EndInteraction -> ButtonNonVR.OnPress/OnRelease -> ButtonBase.Use -> InteractablePortFeeder -> GenericControl.Tick -> IndicatorPortReader -> IndicatorSlider0..0.8m and IndicatorGauge0..105degrees. Isolated inactive offline Editor objects; full game/player raycast/lifecycle not run."};
        GameObject buttonObject=null,motion=null; Component feeder=null,reader=null,hingeReader=null; MethodInfo feederDeinit=null,readerDeinit=null;
        var disposable=new List<Object>();
        ResolveEventHandler resolve=(sender,args)=> { string path=Path.Combine(Managed,new AssemblyName(args.Name).Name+".dll"); return File.Exists(path)?Assembly.LoadFrom(path):null; };
        AppDomain.CurrentDomain.AssemblyResolve+=resolve;
        try
        {
            var game=Assembly.LoadFile(Path.GetFullPath(Path.Combine(Managed,"Assembly-CSharp.dll")));
            var specs=Assembly.LoadFrom(Path.Combine(Managed,"DV.CabControls.Spec.dll"));
            var simulation=Assembly.LoadFrom(Path.Combine(Managed,"DV.Simulation.dll"));
            var interaction=Assembly.LoadFrom(Path.Combine(Managed,"DV.Interaction.dll"));
            var buttonType=game.GetType("DV.CabControls.NonVR.ButtonNonVR",true);
            var buttonBase=game.GetType("DV.CabControls.ButtonBase",true);
            var controlType=game.GetType("DV.CabControls.ControlImplBase",true);
            var specType=specs.GetType("DV.CabControls.Spec.Button",true);
            var definitionType=simulation.GetType("LocoSim.Definitions.GenericControlDefinition",true);
            var feederType=game.GetType("DV.Simulation.Ports.InteractablePortFeeder",true);
            var readerType=game.GetType("DV.Simulation.Ports.IndicatorPortReader",true);
            var sliderType=game.GetType("IndicatorSlider",true); var gaugeType=game.GetType("IndicatorGauge",true);
            var openType=game.GetType("DV.Openables.OpenableControl",true);
            var grabType=interaction.GetType("DV.Interaction.GrabHandlerButton",true);

            buttonObject=new GameObject("TEST4 native one-click input"); buttonObject.SetActive(false);
            buttonObject.layer=13;
            var spec=buttonObject.AddComponent(specType);
            Set(specType,spec,"isToggle",true); Set(specType,spec,"isTogglingBack",false);
            Set(specType,spec,"createRigidbody",false); Set(specType,spec,"useJoints",false);
            Set(specType,spec,"pushLocalOffset",Vector3.zero);
            var colliderObject=new GameObject("Whole leaf interaction collider"); colliderObject.transform.SetParent(buttonObject.transform,false);
            colliderObject.AddComponent<BoxCollider>().size=new Vector3(.8f,1.9f,.075f); colliderObject.layer=13;
            Set(specType.BaseType,spec,"colliderGameObjects",new[]{colliderObject});
            var button=buttonObject.AddComponent(buttonType);
            Set(buttonBase,button,"spec",spec); Set(buttonBase,button,"isInitialized",true); Set(buttonBase,button,"defaultLocalPos",Vector3.zero);
            var definition=buttonObject.AddComponent(definitionType);
            Set(definitionType.BaseType,definition,"ID","test4Door"); Set(definitionType,definition,"smoothTime",.30f); Set(definitionType,definition,"saveState",true);
            object generic=definitionType.GetMethod("InstantiateImplementation").Invoke(definition,null);
            Type genericType=generic.GetType(); object input=genericType.GetField("controlExtIn").GetValue(generic),smooth=genericType.GetField("controlReadOut").GetValue(generic);
            feeder=buttonObject.AddComponent(feederType); feederType.GetMethod("Init").Invoke(feeder,new[]{input,null}); feederType.GetMethod("SetupControlChangedListeners").Invoke(feeder,null); feederDeinit=feederType.GetMethod("Deinit");
            var open=buttonObject.AddComponent(openType); openType.GetMethod("Init").Invoke(open,null);

            var grab=buttonObject.AddComponent(grabType);
            var pressed=grabType.GetEvent("Pressed"); var released=grabType.GetEvent("Released");
            pressed.AddEventHandler(grab,Delegate.CreateDelegate(pressed.EventHandlerType,button,buttonType.GetMethod("OnPress",Fields)));
            released.AddEventHandler(grab,Delegate.CreateDelegate(released.EventHandlerType,button,buttonType.GetMethod("OnRelease",Fields)));
            MethodInfo press=grabType.GetMethod("StartInteraction"), release=grabType.GetMethod("EndInteraction"),feedPosition=grabType.GetMethod("FeedPosition");

            motion=new GameObject("TEST4 native indicator slider host"); motion.SetActive(false);
            var pointer=new GameObject("Motion").transform; pointer.SetParent(motion.transform,false);
            buttonObject.transform.SetParent(pointer,false);
            var slider=motion.AddComponent(sliderType); Set(sliderType,slider,"pointer",pointer); Set(sliderType,slider,"startPosition",Vector3.zero); Set(sliderType,slider,"endPosition",new Vector3(.8f,0,0));
            Set(sliderType.BaseType,slider,"minValue",0f); Set(sliderType.BaseType,slider,"maxValue",1f);
            reader=motion.AddComponent(readerType); readerType.GetMethod("Init").Invoke(reader,new[]{smooth,null,null}); readerDeinit=readerType.GetMethod("Deinit");
            var hinge=new GameObject("TEST4 native indicator hinge host"); hinge.SetActive(false); disposable.Add(hinge);
            var hingePointer=new GameObject("Motion").transform; hingePointer.SetParent(hinge.transform,false);
            var gauge=hinge.AddComponent(gaugeType); Set(gaugeType,gauge,"needle",hingePointer); Set(gaugeType,gauge,"minAngle",0f); Set(gaugeType,gauge,"maxAngle",105f); Set(gaugeType,gauge,"rotationAxis",Vector3.up);
            Set(gaugeType.BaseType,gauge,"minValue",0f); Set(gaugeType.BaseType,gauge,"maxValue",1f);
            hingeReader=hinge.AddComponent(readerType); readerType.GetMethod("Init").Invoke(hingeReader,new[]{smooth,null,null});
            Action<string> record=name=>steps.Add(new Step {name=name,button=Value(controlType,button),target=PortValue(input),smoothed=PortValue(smooth),position=pointer.localPosition.x,hingeYaw=hingePointer.localEulerAngles.y,open=(bool)openType.GetProperty("IsOpen").GetValue(open,null)});
            Action tick=()=> { genericType.GetMethod("Tick").Invoke(generic,new object[]{.02f}); };
            Action settle=()=> { for(int n=0;n<200;n++)tick(); };
            record("initial closed");
            press.Invoke(grab,new object[]{Vector3.zero,null}); record("press once requests open");
            Require(PortValue(input)==1 && Value(controlType,button)==1,"First native press must toggle target to1");
            release.Invoke(grab,null); Require(PortValue(input)==1,"Release must leave toggle open");
            feedPosition.Invoke(grab,new object[]{new Vector3(100,50,-100)}); Require(PortValue(input)==1,"Pointer travel must not drag or retoggle");
            tick(); record("first smoothed opening step"); Require(pointer.localPosition.x>0&&pointer.localPosition.x<.799f&&hingePointer.localEulerAngles.y>0&&hingePointer.localEulerAngles.y<105,"Opening must animate through intermediate position/rotation");
            settle(); record("settled open"); Require(Mathf.Abs(pointer.localPosition.x-.8f)<.0002f&&Quaternion.Angle(hingePointer.localRotation,Quaternion.Euler(0,105,0))<.05f,"Open slider/hinge endpoints must be exact");
            object saved=genericType.GetMethod("GetSaveStateData").Invoke(generic,null);
            press.Invoke(grab,new object[]{Vector3.zero,null}); release.Invoke(grab,null); settle(); record("second click settled closed");
            Require(PortValue(input)==0 && Mathf.Abs(pointer.localPosition.x)<.0002f&&Quaternion.Angle(hingePointer.localRotation,Quaternion.identity)<.05f,"Second native click must close slider/hinge");

            feederDeinit.Invoke(feeder,null); readerDeinit.Invoke(reader,null); readerDeinit.Invoke(hingeReader,null);
            generic=definitionType.GetMethod("InstantiateImplementation").Invoke(definition,null); genericType=generic.GetType(); genericType.GetMethod("SetSaveStateData").Invoke(generic,new[]{saved});
            input=genericType.GetField("controlExtIn").GetValue(generic); smooth=genericType.GetField("controlReadOut").GetValue(generic);
            feederType.GetMethod("Init").Invoke(feeder,new[]{input,null}); feederType.GetMethod("SetupControlChangedListeners").Invoke(feeder,null); readerType.GetMethod("Init").Invoke(reader,new[]{smooth,null,null}); readerType.GetMethod("Init").Invoke(hingeReader,new[]{smooth,null,null}); record("reload saved open target");
            Require(PortValue(input)==1&&Value(controlType,button)==1&&Mathf.Abs(pointer.localPosition.x-.8f)<.0002f&&Quaternion.Angle(hingePointer.localRotation,Quaternion.Euler(0,105,0))<.05f,"Reload must restore target, button and slider/hinge endpoints");
            press.Invoke(grab,new object[]{Vector3.zero,null}); release.Invoke(grab,null); settle(); record("click after reload closes");
            Require(PortValue(input)==0&&Mathf.Abs(pointer.localPosition.x)<.0002f&&Quaternion.Angle(hingePointer.localRotation,Quaternion.identity)<.05f,"Reloaded open target must close slider/hinge on next single click");
            result.validation="PASS";
        }
        catch(Exception error) { result.error=error.ToString(); }
        finally
        {
            if(feeder&&feederDeinit!=null)feederDeinit.Invoke(feeder,null);
            if(reader&&readerDeinit!=null)readerDeinit.Invoke(reader,null);
            if(hingeReader&&readerDeinit!=null)readerDeinit.Invoke(hingeReader,null);
            if(buttonObject)Object.DestroyImmediate(buttonObject); if(motion)Object.DestroyImmediate(motion);
            foreach(var item in disposable)if(item)Object.DestroyImmediate(item);
            AppDomain.CurrentDomain.AssemblyResolve-=resolve;
        }
        result.steps=steps.ToArray(); Directory.CreateDirectory(output); File.WriteAllText(Path.Combine(output,"native-click-slide-probe.json"),JsonUtility.ToJson(result,true)); return result;
    }
    static float Value(Type type,object obj) { return (float)type.GetProperty("Value").GetValue(obj,null); }
    static float PortValue(object obj) { return (float)obj.GetType().GetProperty("Value").GetValue(obj,null); }
    static void Require(bool condition,string message) { if(!condition)throw new InvalidOperationException(message); }
    static void Set(Type type,object obj,string field,object value) { var info=type.GetField(field,Fields); if(info==null)throw new MissingFieldException(type.FullName,field); info.SetValue(obj,value); }
}
