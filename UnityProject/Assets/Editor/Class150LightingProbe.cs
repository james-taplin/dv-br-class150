using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;

// Isolated installed-native output switching; never starts the world or game.
public static class Class150LightingProbe
{
    [Serializable] public class Result { public string validation="FAIL",method,error;public bool runtimeValidated;public int transitions; }
    public static Result Run(string output)
    {
        string managed=Class150Paths.Managed;
        string ccl=Class150Paths.Loader;
        var result=new Result{method="Installed CCL3.1.11 CoachLightsControllerInternal.UpdateLights(false/true/false) on isolated inactive objects. World-time and trainset-electronics condition checked separately against installed source; full world lifecycle not run."};
        GameObject root=null;Material off=null,on=null;
        ResolveEventHandler resolver=(sender,args)=>{string file=new AssemblyName(args.Name).Name+".dll";foreach(string folder in new[]{managed,ccl})if(File.Exists(Path.Combine(folder,file)))return Assembly.LoadFrom(Path.Combine(folder,file));return null;};
        AppDomain.CurrentDomain.AssemblyResolve+=resolver;
        try
        {
            root=new GameObject("TEST5 isolated coach light probe");root.SetActive(false);
            var game=Assembly.LoadFile(Path.Combine(managed,"Assembly-CSharp.dll"));
            var train=root.AddComponent(game.GetType("TrainCar",true));
            var couplers=game.GetType("TrainCar",true).GetField("couplers");
            couplers.SetValue(train,Array.CreateInstance(couplers.FieldType.GetElementType(),2));
            var type=Assembly.LoadFrom(Path.Combine(ccl,"CCL.Importer.dll")).GetType("CCL.Importer.Components.Controllers.CoachLightsControllerInternal",true);
            var control=root.AddComponent(type);const BindingFlags flags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
            type.GetField("_car",flags).SetValue(control,train);
            var light=root.AddComponent<Light>();var lamp=GameObject.CreatePrimitive(PrimitiveType.Cube);lamp.transform.SetParent(root.transform,false);
            var renderer=lamp.GetComponent<MeshRenderer>();off=new Material(Shader.Find("Standard"));off.name="ProbeOFF";on=new Material(Shader.Find("Standard"));on.name="ProbeON";
            type.GetField("InteriorLights").SetValue(control,new[]{light});type.GetField("InteriorLamps").SetValue(control,new Renderer[]{renderer});
            type.GetField("LampsOn").SetValue(control,on);type.GetField("LampsOff").SetValue(control,off);
            var update=type.GetMethod("UpdateLights",flags);
            foreach(bool state in new[]{false,true,false})
            {
                update.Invoke(control,new object[]{state,true});
                if(light.enabled!=state||renderer.sharedMaterial!=(state?on:off))throw new InvalidOperationException("Native coach output does not match "+state);
                result.transitions++;
            }
            result.validation="PASS";
        }
        catch(Exception error){result.error=error.ToString();}
        finally
        {
            if(root)UnityEngine.Object.DestroyImmediate(root);if(off)UnityEngine.Object.DestroyImmediate(off);if(on)UnityEngine.Object.DestroyImmediate(on);
            AppDomain.CurrentDomain.AssemblyResolve-=resolver;
        }
        File.WriteAllText(Path.Combine(output,"native-coach-light-probe.json"),JsonUtility.ToJson(result,true));return result;
    }
}
