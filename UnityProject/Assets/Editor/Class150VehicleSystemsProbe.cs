using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using CCL.Types.Proxies.Controls;
using CCL.Types.Proxies.Headlights;
using CCL.Types.Proxies.Indicators;
using CCL.Types.Proxies.Ports;
using UnityEngine;
using Object=UnityEngine.Object;

// Actual installed native methods on inactive temporary objects. Editor-only.
public static class Class150VehicleSystemsProbe
{
    static string Managed => Class150Paths.Managed;
    const BindingFlags Flags=BindingFlags.Instance|BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic;
    [Serializable] public class ModeStep{public string car,end,mode;public float control;public int selectedIndex,whiteHeadlampsLit,whiteMarkersLit,redTailsLit,glareOn,beamOn,lightSourcesOn;}
    [Serializable] public class ResourceStep{public string car,resource,port;public float fraction,amount,indicatorValue,normalized;}
    [Serializable] public class Result{public string validation="FAIL",method,error;public bool runtimeValidated;public ModeStep[] modes;public ResourceStep[] resources;public int fixtureChecks,cabDirectionChecks;}
    static Assembly game,sim;static readonly List<Object> Disposable=new List<Object>();
    public static Result Run(GameObject[] templates,GameObject[] interiors,string output)
    {
        var result=new Result{method="Actual installed HeadlightsMainController port-index/UpdateHeadlights -> Standard subcontroller -> Headlight emission/glare/beam/light outputs for both physical ends at all six values. Actual IndicatorPortReader.Init -> native IndicatorGauge at0/.25/1amount. Isolated inactive clones, explicit optimizer groups/manual headlight gameparams, no world/MU/auto-hose lifecycle."};
        var modes=new List<ModeStep>();var resources=new List<ResourceStep>();
        ResolveEventHandler resolver=(sender,args)=>{string p=Path.Combine(Managed,new AssemblyName(args.Name).Name+".dll");return File.Exists(p)?Assembly.LoadFrom(p):null;};AppDomain.CurrentDomain.AssemblyResolve+=resolver;
        try
        {
            game=Assembly.LoadFile(Path.Combine(Managed,"Assembly-CSharp.dll"));sim=Assembly.LoadFrom(Path.Combine(Managed,"DV.Simulation.dll"));
            foreach(var template in templates)
            {
                CheckFixtureFrames(template,result);
                RunLights(template,modes);
            }
            foreach(var interior in interiors){CheckCabDirection(interior,result);RunResources(interior,resources);}
            Require(modes.Count==24&&resources.Count==18,"Expected24mode cases and18resource cases acrossA/B.");result.validation="PASS";
        }
        catch(Exception error){result.error=error.ToString();}
        finally{foreach(var obj in Disposable)if(obj)Object.DestroyImmediate(obj);Disposable.Clear();AppDomain.CurrentDomain.AssemblyResolve-=resolver;}
        result.modes=modes.ToArray();result.resources=resources.ToArray();File.WriteAllText(Path.Combine(output,"native-vehicle-systems-probe.json"),JsonUtility.ToJson(result,true));return result;
    }
    static void CheckFixtureFrames(GameObject template,Result result)
    {
        var main=template.GetComponentInChildren<HeadlightsMainControllerProxy>(true);Require(main,"Missing headlights controller.");
        bool backwards=IsB(template.name);
        var heads=main.GetComponentsInChildren<HeadlightProxy>(true);Require(heads.Length==8,"Expectedfourrole-pairs of native lamps.");
        foreach(var head in heads)
        {
            Require(head.headlightRenderer&&head.emissionMaterialLit&&head.emissionMaterialUnlit,"Every native lamp must own a measured emission lens.");
            Require(Vector3.Distance(head.transform.position,head.headlightRenderer.transform.position)<.0001f,"Headlight/lens origins differ.");
            var local=template.transform.InverseTransformPoint(head.transform.position);Require(Mathf.Abs(local.y-1.70648f)<.001f&&Mathf.Abs(local.z) >10.36f&&Mathf.Abs(local.z)<10.38f,"Lampnotatmeasuredphysicalfixture.");
            Require(Vector3.Dot(head.transform.forward,template.transform.TransformDirection(backwards?Vector3.back:Vector3.forward))>.999f,"Lampoutwarddirectionwrong.");
            Require(head.glare&&head.glare.transform.localPosition.sqrMagnitude<.000001f,"Glaremustbe localtomeasuredlamp.");
            if(head.beamData.beam)Require(head.beamData.beam.transform.localPosition.sqrMagnitude<.000001f,"Beammuststartatitsactualheadlamp.");
            result.fixtureChecks++;
        }
        var sources=main.GetComponentsInChildren<Light>(true);Require(sources.Length==4,"Expectedtwoilluminatorsforeachhigh/lowpair.");
        foreach(var light in sources)
        {
            var local=template.transform.InverseTransformPoint(light.transform.position);Require(Mathf.Abs(Mathf.Abs(local.x)-.90249f)<.001f&&Mathf.Abs(local.y-1.70648f)<.001f&&Mathf.Abs(Mathf.Abs(local.z)-10.36728f)<.001f,"Illuminationoriginmustmatchouterlensnotcabcentre.");result.fixtureChecks++;
        }
    }
    static void RunLights(GameObject template,List<ModeStep> rows)
    {
        var root=new GameObject("Test10 installed native lights "+template.name);root.SetActive(false);Disposable.Add(root);
        var mainProxy=template.GetComponentInChildren<HeadlightsMainControllerProxy>(true);
        Type mainType=game.GetType("DV.Simulation.Cars.HeadlightsMainController",true),subType=game.GetType("DV.Simulation.Cars.HeadlightsSubControllerStandard",true),headType=game.GetType("DV.Simulation.Cars.Headlight",true),optimizerType=game.GetType("DV.Simulation.Cars.CarLightsOptimizer",true);
        var nativeMain=root.AddComponent(mainType);var optimizer=root.AddComponent(optimizerType);
        Set(optimizer,"headLightGlass",new[]{root});optimizerType.GetMethod("Initialize").Invoke(optimizer,null);
        foreach(string property in new[]{"HeadlightsOptimizationGroup","GlaresOptimizationGroup","BeamsOptimizationGroup"})Set(optimizerType.GetProperty(property).GetValue(optimizer,null),"enabled",true);
        var settingsType=game.GetType("GameParams",true);object settings=typeof(ScriptableObject).IsAssignableFrom(settingsType)?(object)ScriptableObject.CreateInstance(settingsType):Activator.CreateInstance(settingsType);if(settings is Object)Disposable.Add((Object)settings);Set(settings,"autoHeadlightsDirectionAllowed",false);Set(settings,"autoHeadlightsOnOffAllowed",false);
        var subMap=new Dictionary<HeadlightsSubControllerBaseProxy,Component>();var nativeHeads=new Dictionary<HeadlightProxy,Component>();var renderers=new Dictionary<Renderer,Renderer>();var lights=new List<Light>();
        foreach(var proxy in mainProxy.GetComponentsInChildren<HeadlightsSubControllerStandardProxy>(true))
        {
            var go=new GameObject(proxy.name);go.transform.SetParent(root.transform,false);var sub=go.AddComponent(subType);subMap.Add(proxy,sub);Set(sub,"isFront",proxy.isFront);Set(sub,"optimizer",optimizer);Set(sub,"gameParams",settings);
            var array=Array.CreateInstance(headType,proxy.headlights.Length);
            for(int i=0;i<proxy.headlights.Length;i++)
            {
                var p=proxy.headlights[i];var hgo=new GameObject(p.name);hgo.transform.SetParent(root.transform,false);var h=hgo.AddComponent(headType);nativeHeads.Add(p,h);
                Renderer renderer;if(!renderers.TryGetValue(p.headlightRenderer,out renderer)){renderer=hgo.AddComponent<MeshRenderer>();renderers.Add(p.headlightRenderer,renderer);}Set(h,"headlightRenderer",renderer);Set(h,"emissionMaterialLit",p.emissionMaterialLit);Set(h,"emissionMaterialUnlit",p.emissionMaterialUnlit);
                var glare=new GameObject("nativeglare");glare.transform.SetParent(hgo.transform,false);Set(h,"glare",glare);
                if(p.beamData.beam)
                {
                    var data=Get(h,"beamData")??Activator.CreateInstance(Field(headType,"beamData").FieldType);var beamType=data.GetType().GetField("beam").FieldType;var beam=new GameObject("nativebeam");beam.transform.SetParent(hgo.transform,false);var component=beam.AddComponent(beamType);Set(data,"beam",component);Set(h,"beamData",data);
                }
                array.SetValue(h,i);
            }
            Set(sub,"headlights",array);var sources=new List<Light>();
            foreach(var source in proxy.lightSources??new Light[0]){var l=new GameObject(source.name).AddComponent<Light>();l.transform.SetParent(root.transform,false);sources.Add(l);lights.Add(l);}Set(sub,"lightSources",sources.ToArray());
        }
        var setType=mainType.GetNestedType("HeadlightSetup");var setArrays=new Dictionary<bool,Array>();
        foreach(bool front in new[]{true,false})
        {
            var proxies=front?mainProxy.headlightSetupsFront:mainProxy.headlightSetupsRear;var sets=Array.CreateInstance(setType,proxies.Length);
            for(int i=0;i<proxies.Length;i++)
            {
                var setup=Activator.CreateInstance(setType);Set(setup,"setting",Enum.ToObject(setType.GetField("setting").FieldType,(int)proxies[i].setting));Set(setup,"mainOffSetup",proxies[i].mainOffSetup);
                var subs=proxies[i].subControllers??new HeadlightsSubControllerBaseProxy[0];var arr=Array.CreateInstance(subType.BaseType,subs.Length);for(int n=0;n<subs.Length;n++)arr.SetValue(subMap[subs[n]],n);Set(setup,"subControllers",arr);sets.SetValue(setup,i);
            }
            Set(nativeMain,front?"headlightSetupsFront":"headlightSetupsRear",sets);Set(nativeMain,front?"mainOffSetupFront":"mainOffSetupRear",sets.GetValue(2));setArrays[front]=sets;
        }
        var allSubs=Get(nativeMain,"allSubControllers");foreach(var sub in subMap.Values)allSubs.GetType().GetMethod("Add").Invoke(allSubs,new object[]{sub});
        object frontPort=Port("headlightsFront"),rearPort=Port("headlightsRear");Set(nativeMain,"headlightControlFront",frontPort);Set(nativeMain,"headlightControlRear",rearPort);
        foreach(bool front in new[]{true,false})for(int index=0;index<6;index++)
        {
            // Resetbothendsfirst,thenfeedexactphysicaldetentportvalue.
            mainType.GetMethod("UpdateHeadlights",Flags).Invoke(nativeMain,new object[]{2,true,true});mainType.GetMethod("UpdateHeadlights",Flags).Invoke(nativeMain,new object[]{2,false,true});
            object port=front?frontPort:rearPort;float value=index/5f;port.GetType().GetProperty("Value").SetValue(port,value,null);
            int nativeIndex=(int)mainType.GetMethod("IndexFromControlValue",Flags,null,new[]{typeof(float),typeof(bool)},null).Invoke(nativeMain,new object[]{value,front});Require(nativeIndex==index,"Nativeportindexmismatch.");
            mainType.GetMethod("OnControlChanged",Flags).Invoke(nativeMain,new object[]{value,front});
            var row=new ModeStep{car=template.name,end=front?"Front":"Rear",mode=Class150VehicleSystems.Modes[index],control=value,selectedIndex=nativeIndex};
            foreach(var renderer in renderers.Values)
            {
                if(!renderer.sharedMaterial||!renderer.sharedMaterial.IsKeywordEnabled("_EMISSION"))continue;
                string material=renderer.sharedMaterial.name;
                if(material.Contains("_red_tail_on"))row.redTailsLit++;else if(material.Contains("_white_marker_on"))row.whiteMarkersLit++;else row.whiteHeadlampsLit++;
            }
            foreach(var pair in nativeHeads)
            {
                var native=pair.Value;
                if(((GameObject)Get(native,"glare")).activeSelf)row.glareOn++;
                if((bool)headType.GetProperty("BeamsOn").GetValue(native,null))row.beamOn++;
            }
            row.lightSourcesOn=lights.Count(x=>x.enabled);bool outward=front!=IsB(template.name);
            Require(row.redTailsLit==(outward&&index<2?2:0),"Redtailmodemismatch.");Require(row.whiteMarkersLit==(outward&&index>=3?2:0),"Whitemarkermodemismatch.");Require(row.whiteHeadlampsLit==(outward&&index>=4?2:0),"Whiteheadlampmodemismatch.");Require(row.lightSourcesOn==(outward&&index>=4?2:0),"Whitespotlightmodemismatch.");Require(row.beamOn==(outward&&index>=4?2:0),"Nativebeamlogicmismatch.");Require(row.glareOn==(outward?(index==0?2:index>=4?4:0):0),"Glaremodemismatch.");rows.Add(row);
        }
    }
    static void CheckCabDirection(GameObject interior,Result result)
    {
        bool backwards=IsB(interior.name);var refs=interior.GetComponent<LocoControlsReaderProxy>();
        var localFront=interior.GetComponentsInChildren<InteractablePortFeederProxy>(true).Single(x=>x.name=="C_Headlights front");
        var localRear=interior.GetComponentsInChildren<InteractablePortFeederProxy>(true).Single(x=>x.name=="C_Headlights rear");
        Require(localFront.portId==(backwards?"headlightsControlRear.EXT_IN":"headlightsControlFront.EXT_IN"),"Cab front knob must command its outward end.");
        Require(localRear.portId==(backwards?"headlightsControlFront.EXT_IN":"headlightsControlRear.EXT_IN"),"Cab rear knob must command the opposite end.");
        Require(refs.headlightsFront.GetComponent<InteractablePortFeederProxy>().portId=="headlightsControlFront.EXT_IN"&&refs.headlightsRear.GetComponent<InteractablePortFeederProxy>().portId=="headlightsControlRear.EXT_IN","Native reader references must retain global car direction.");result.cabDirectionChecks++;
    }
    static void RunResources(GameObject interior,List<ResourceStep> rows)
    {
        var references=interior.GetComponent<LocoIndicatorReaderProxy>();Type gaugeType=game.GetType("IndicatorGauge",true),readerType=game.GetType("DV.Simulation.Ports.IndicatorPortReader",true);
        foreach(string name in new[]{"fuel","oil","sand"})
        {
            var proxy=(IndicatorGaugeProxy)typeof(LocoIndicatorReaderProxy).GetField(name).GetValue(references);var proxyReader=proxy.GetComponent<IndicatorPortReaderProxy>();Require(proxyReader.portId==name+".AMOUNT","ResourceAMOUNTmappingmissing.");
            var go=new GameObject("Test10 actualnative "+name);go.SetActive(false);Disposable.Add(go);var gauge=go.AddComponent(gaugeType);var needle=new GameObject("needle").transform;needle.SetParent(go.transform,false);
            Set(gauge,"needle",needle);Set(gauge,"minValue",proxy.minValue);Set(gauge,"maxValue",proxy.maxValue);Set(gauge,"minAngle",proxy.minAngle);Set(gauge,"maxAngle",proxy.maxAngle);Set(gauge,"rotationAxis",proxy.rotationAxis);
            var reader=go.AddComponent(readerType);Set(reader,"valueMultiplier",proxyReader.valueMultiplier);Set(reader,"valueOffset",proxyReader.valueOffset);Set(reader,"useAbsoluteValue",proxyReader.useAbsoluteValue);
            object port=Port(name);readerType.GetMethod("Init").Invoke(reader,new[]{port,null,null});
            foreach(float fraction in new[]{0f,.25f,1f})
            {
                float amount=proxy.maxValue*fraction;port.GetType().GetProperty("Value").SetValue(port,amount,null);float actual=(float)gaugeType.GetProperty("Value").GetValue(gauge,null);float normalized=(float)gaugeType.GetProperty("NormalizedValue").GetValue(gauge,null);
                Require(Mathf.Abs(actual-amount)<.0002f&&Mathf.Abs(normalized-fraction)<.00001f,"Nativeresourceamount/normalizedgaugeincorrect.");rows.Add(new ResourceStep{car=interior.name,resource=name,port=proxyReader.portId,fraction=fraction,amount=amount,indicatorValue=actual,normalized=normalized});
            }
            readerType.GetMethod("Deinit").Invoke(reader,null);
        }
    }
    static object Port(string name)
    {
        var type=sim.GetType("LocoSim.Implementations.Port",true);var ctor=type.GetConstructors().Single();var defType=ctor.GetParameters()[1].ParameterType;
        // Installed PortDefinition(PortType, PortValueType, string) has no
        // parameterless constructor. Use its real native API and typed enums.
        var defCtor=defType.GetConstructors().Single();var args=defCtor.GetParameters();bool control=name.StartsWith("headlights",StringComparison.Ordinal);
        object definition=defCtor.Invoke(new[]{Enum.Parse(args[0].ParameterType,"OUT"),Enum.Parse(args[1].ParameterType,control?"CONTROL":name.ToUpperInvariant()),(object)(control?"CONTROL":"AMOUNT")});
        return ctor.Invoke(new[]{name,definition,(object)0f});
    }
    static bool IsB(string name){return name.EndsWith("_b",StringComparison.Ordinal)||name.Contains("_b_");}
    static FieldInfo Field(Type type,string name){while(type!=null){var f=type.GetField(name,Flags);if(f!=null)return f;type=type.BaseType;}throw new MissingFieldException(name);}
    static void Set(object o,string name,object v){Field(o.GetType(),name).SetValue(o,v);}
    static object Get(object o,string name){return Field(o.GetType(),name).GetValue(o);}
    static void Require(bool pass,string message){if(!pass)throw new InvalidOperationException(message);}
}
