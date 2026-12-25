using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using CCL.Types.Components;
using CCL.Types.Proxies.Controls;
using CCL.Types.Proxies.Indicators;
using CCL.Types.Proxies.Ports;
using CCL.Types.Proxies.Weather;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

public static class Class150Test11Probe
{
    static string Managed => Class150Paths.Managed;
    const BindingFlags Flags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
    [Serializable] public sealed class Phase{public float value;public int fixedWallIntersections;public string[] conflicts;}
    [Serializable] public sealed class Door{public string car,name;public int lods,wallTriangles;public float clearance;public Vector3 travel,closedMin,closedMax;public Phase[] phases;}
    [Serializable] public sealed class Report{public string validation="FAIL",error;public string[] issues;public int doors,motionGroups,nativeSliderSamples,pairedEndPoses,windingMeshes,windingTriangles;public float minimumPairedEndEnvelopeGap;public Door[] leaves;public string method="All 20 sliding leaves, 3 LODs, opening and closing in 61 samples. Leaf and fixed surfaces are compared with the lean of the bodyside taken out (x becomes depth in from the outer skin), so the leaf is an upright box; no fixed triangle may enter it at any phase, closed included. The installed native IndicatorSlider/PortReader reproduces every sampled pose. Coupled inward-hinged end leaves keep longitudinal separation over 101 poses.";public bool runtimeValidated=false;}
    sealed class Tri{public string node;public Vector3 a,b,c,min,max;}
    static void Need(bool ok,string message){if(!ok)throw new InvalidOperationException(message);}
    public static void RunStandalone(){string output=Environment.GetEnvironmentVariable("CLASS150_GATE_OUT");try{CheckSavedPair(output);EditorApplication.Exit(0);}catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}}
    public static void CheckSavedPair(string output)
    {
        Directory.CreateDirectory(output);var report=new Report();var doors=new List<Door>();var issues=new List<string>();var rearLimits=new List<float[]>();
        try
        {
            foreach(string car in new[]{"A","B"})
            {
                string prefix="Assets/_CCL_CARS/Class 150 "+car+"/dvrt_class150_"+car.ToLowerInvariant();
                var ext=PrefabUtility.LoadPrefabContents(prefix+"_template.prefab");var interior=PrefabUtility.LoadPrefabContents(prefix+"_interior.prefab");
                try
                {
                    CheckWinding(ext,interior,report);
                    var registry=new Class150AOMotionGroups.Registry(ext,interior);report.motionGroups+=registry.groups.Count;
                    Need(registry.groups.Count(g=>g.kind.StartsWith("door-"))==13,"Expected13 independently moving leaf groups "+car);
                    Need(registry.groups.Count(g=>g.kind=="wiper")==2,"Expected2 wiper groups "+car);
                    CheckWiperReferences(ext,car);
                    var frame=ext.transform.Find("[persistent interior]/Class150Doors");
                    rearLimits.Add(RearHingeOutwardLimits(frame,car));
                    var triangles=FixedWalls(ext,interior,frame,registry);
                    foreach(var slider in ext.GetComponentsInChildren<IndicatorSliderProxy>(true).Where(s=>s.name.StartsWith("Door_",StringComparison.Ordinal)))
                    {
                        var holder=slider.transform;int side=holder.name.Contains("Right")?1:-1;
                        Need(slider.minValue==0&&slider.maxValue==1&&slider.startPosition==Vector3.zero&&slider.endPosition.x==0&&slider.endPosition.y==0,"Leaf must run straight along the bodyside "+holder.name);
                        var r=new Door{car=car,name=holder.name,travel=slider.endPosition,clearance=float.PositiveInfinity};
                        var native=NativePoseSampler(slider);
                        try
                        {
                            var lodFilters=slider.pointer.GetComponentsInChildren<MeshFilter>(true).Where(f=>f.sharedMesh&&f.name.StartsWith("LOD")&&!f.name.EndsWith("_inside")).ToArray();
                            r.lods=lodFilters.Select(f=>f.name.Substring(0,4)).Distinct().Count();Need(r.lods==3,"Expected three leaf LODs "+holder.name);
                            var local=lodFilters.SelectMany(f=>f.sharedMesh.vertices.Select(v=>Upright(frame.InverseTransformPoint(f.transform.TransformPoint(v)),side))).ToArray();
                            r.closedMin=local.Aggregate(Vector3.Min);r.closedMax=local.Aggregate(Vector3.Max);
                            Need(r.closedMin.x>.030f&&r.closedMax.x<Class150DoorShapes.Lining,"Leaf does not sit inside the bodyside "+holder.name+" "+r.closedMin.x+" to "+r.closedMax.x);
                            var sweptMin=Vector3.Min(r.closedMin,r.closedMin+r.travel)-Vector3.one*.02f;var sweptMax=Vector3.Max(r.closedMax,r.closedMax+r.travel)+Vector3.one*.02f;
                            var walls=new List<Tri>();foreach(var t in triangles)Straighten(walls,t,side,sweptMin,sweptMax);r.wallTriangles=walls.Count;
                            Need(walls.Count>50,"No surroundings found beside "+holder.name);
                            var phases=new List<Phase>();
                            foreach(float value in Enumerable.Range(0,31).Select(i=>i/30f).Concat(Enumerable.Range(0,30).Select(i=>(29-i)/30f)))
                            {
                                Class150Access.PreviewClickPose(holder,value);native(value,slider.pointer.position);report.nativeSliderSamples++;
                                var min=r.closedMin+r.travel*value;var max=r.closedMax+r.travel*value;var centre=(min+max)*.5f;var half=(max-min)*.5f-Vector3.one*.0002f;
                                var conflicts=new List<string>();
                                foreach(var t in walls)
                                {
                                    var gap=Vector3.Max(Vector3.zero,Vector3.Max(t.min-max,min-t.max));r.clearance=Mathf.Min(r.clearance,gap.magnitude);
                                    if(Overlap(t.min,t.max,min,max)&&Class150DoorSwingProbe.TriangleBox(t.a-centre,t.b-centre,t.c-centre,half))conflicts.Add(t.node+" "+t.a.ToString("F5")+" "+t.b.ToString("F5")+" "+t.c.ToString("F5"));
                                }
                                phases.Add(new Phase{value=value,fixedWallIntersections=conflicts.Count,conflicts=conflicts.Take(12).ToArray()});
                                if(conflicts.Count>0)issues.Add(car+" "+holder.name+" phase "+value+" meets "+conflicts.Count+" fixed triangles, first "+conflicts[0]);
                            }
                            r.phases=phases.ToArray();doors.Add(r);Class150Access.PreviewClickPose(holder,0);
                        }
                        finally{native(-1,Vector3.zero);}
                    }
                }
                finally{PrefabUtility.UnloadPrefabContents(interior);PrefabUtility.UnloadPrefabContents(ext);}
            }
            Need(doors.Count==20,"Expected 20 sliding leaves");report.doors=doors.Count;report.issues=issues.ToArray();Need(issues.Count==0,string.Join("; ",issues.Take(5).ToArray()));
            report.minimumPairedEndEnvelopeGap=float.PositiveInfinity;
            for(int i=0;i<101;i++)
            {
                float gap=21.3913f+rearLimits[0][i]+rearLimits[1][i];
                report.minimumPairedEndEnvelopeGap=Mathf.Min(report.minimumPairedEndEnvelopeGap,gap);
                report.pairedEndPoses++;
                Need(gap>=.025f,"Coupled inward door leaves approach each other at pose "+i+" gap "+gap);
            }
            report.validation="PASS";
        }
        catch(Exception e){report.error=e.ToString();throw;}
        finally{report.leaves=doors.ToArray();File.WriteAllText(Path.Combine(output,"native-sliding-clearance.json"),JsonUtility.ToJson(report,true));}
    }
    static void CheckWiperReferences(GameObject exterior,string car)
    {
        var body=exterior.transform.Find("Model/Class150Body");
        var controller=exterior.GetComponent<WiperControllerProxy>();
        Need(controller&&controller.wiperDrivers.Length==2,"Missing native wiper controller "+car);
        foreach(string side in new[]{"Left","Right"})
        {
            var rotor=body.Find("Wiper_"+side);
            var motor=body.Find("Wiper motor "+side);
            Need(rotor&&motor&&rotor!=motor,"Wiper motor must be a fixed sibling of the rotor "+car+" "+side);
            var driver=motor.GetComponent<RotaryWiperDriverProxy>();
            Need(driver&&controller.wiperDrivers.Contains(driver)&&driver.rotationaryTransforms.SequenceEqual(new[]{rotor})
                &&driver.wiper&&driver.wiper.transform==rotor,"Native controller/rotor linkage is incomplete "+car+" "+side);
            float expected=side=="Left"?Class150Build.WiperSweepDegrees:-Class150Build.WiperSweepDegrees;
            Need(Mathf.Abs(driver.maxAngle-expected)<.001f,"Native wiper sweep must move inward "+car+" "+side);
            Need(Vector3.Distance(motor.localPosition,rotor.localPosition)<.001f
                &&Quaternion.Angle(motor.localRotation,rotor.localRotation)<.01f,"Wiper does not start in its parked pose "+car+" "+side);
            Need(driver.wiper.start&&driver.wiper.end
                &&body.InverseTransformPoint(driver.wiper.start.position).y<rotor.localPosition.y-.1f
                &&body.InverseTransformPoint(driver.wiper.end.position).y<rotor.localPosition.y-.5f,
                "Wiper must rotate about the spindle above the blade "+car+" "+side);
            foreach(int level in new[]{0,1})
                Need(rotor.Find("LOD"+level+"_"+car+"_Wiper"+side),"Wiper LOD must follow the rotor "+car+" "+side);
        }
    }

    static float[] RearHingeOutwardLimits(Transform frame,string car)
    {
        var holder=frame.Find("C_DoorClick_GangwayEnd/Door_GangwayEnd");
        var gauge=holder.GetComponent<IndicatorGaugeProxy>();
        Need(gauge&&gauge.needle,"Missing native rear hinge "+car);
        var leaves=gauge.needle.GetComponentsInChildren<MeshFilter>(true)
            .Where(f=>f.name.EndsWith("_GangwayEnd",StringComparison.Ordinal)).ToArray();
        Need(leaves.Length==3,"Expected all three rear leaf LODs "+car);
        var closed=leaves.SelectMany(f=>f.sharedMesh.vertices.Select(v=>holder.InverseTransformPoint(f.transform.TransformPoint(v)))).ToArray();
        float rest=holder.localPosition.z+closed.Min(v=>v.z);
        var limits=new float[101];
        for(int i=0;i<limits.Length;i++)
        {
            var rotation=Quaternion.AngleAxis(Mathf.Lerp(gauge.minAngle,gauge.maxAngle,i/100f),gauge.rotationAxis);
            limits[i]=holder.localPosition.z+closed.Min(v=>(rotation*v).z);
            Need(limits[i]>=rest-.001f,"Rear leaf extends into coupled tunnel at pose "+i+" "+car);
        }
        return limits;
    }
    static bool Overlap(Vector3 a,Vector3 b,Vector3 c,Vector3 d){return a.x<=d.x&&b.x>=c.x&&a.y<=d.y&&b.y>=c.y&&a.z<=d.z&&b.z>=c.z;}
    // Purpose-made parts and rubber seals must wind the way their normals face,
    // or they render inside out.
    static void CheckWinding(GameObject ext,GameObject interior,Report report)
    {
        int meshes=0;
        foreach(var root in new[]{ext,interior})foreach(var f in root.GetComponentsInChildren<MeshFilter>(true))
        {
            var renderer=f.GetComponent<MeshRenderer>();if(!f.sharedMesh||!renderer||f.name.EndsWith("_inside"))continue;
            var mesh=f.sharedMesh;var materials=renderer.sharedMaterials;bool own=mesh.name.EndsWith(Class150Kit.ClosedSuffix),any=false;var p=mesh.vertices;var n=mesh.normals;
            for(int s=0;s<Math.Min(mesh.subMeshCount,materials.Length);s++)
            {
                if(!own&&!(materials[s]&&materials[s].name=="Class150_SealRubber"))continue;
                Need(n.Length==p.Length,"Missing normals "+f.name);any=true;var t=mesh.GetTriangles(s);
                for(int j=0;j<t.Length;j+=3)
                {
                    var face=Class150Kit.Unit(Vector3.Cross(p[t[j+1]]-p[t[j]],p[t[j+2]]-p[t[j]]));if(face==Vector3.zero)continue;
                    Need(Vector3.Dot(face,n[t[j]]+n[t[j+1]]+n[t[j+2]])>0,"Winding opposes normals "+f.name+" sub "+s+" triangle "+j/3+" at "+p[t[j]].ToString("F5"));report.windingTriangles++;
                }
            }
            if(any)meshes++;
        }
        report.windingMeshes+=meshes;Need(meshes>=60,"Missing purpose-made parts or seals: "+meshes);
    }
    // Depth in from the leaning outer skin instead of x.
    static Vector3 Upright(Vector3 p,int side){return new Vector3(Class150DoorShapes.Skin(p.y)-side*p.x,p.y,p.z);}
    static void Straighten(List<Tri> into,Tri t,int side,Vector3 min,Vector3 max)
    {
        if(t.max.z<min.z||t.min.z>max.z||t.max.y<min.y||t.min.y>max.y||side*t.a.x<.9f&&side*t.b.x<.9f&&side*t.c.x<.9f)return;
        // Straight between the skin's own bends, so cut there first.
        var whole=new List<Vector3>{t.a,t.b,t.c};float low=float.NegativeInfinity;
        foreach(float high in Class150DoorShapes.SkinY.Concat(new[]{float.PositiveInfinity}))
        {
            var band=Clip(Clip(whole,low,1),high,-1);low=high;
            for(int i=2;i<band.Count;i++)
            {
                var r=new Tri{node=t.node,a=Upright(band[0],side),b=Upright(band[i-1],side),c=Upright(band[i],side)};
                r.min=Vector3.Min(r.a,Vector3.Min(r.b,r.c));r.max=Vector3.Max(r.a,Vector3.Max(r.b,r.c));if(Overlap(r.min,r.max,min,max))into.Add(r);
            }
        }
    }
    static List<Vector3> Clip(List<Vector3> p,float y,int keep)
    {
        if(float.IsInfinity(y))return p;var r=new List<Vector3>();
        for(int i=0;i<p.Count;i++)
        {
            var a=p[i];var b=p[(i+1)%p.Count];float da=(a.y-y)*keep,db=(b.y-y)*keep;if(da>=0)r.Add(a);
            if(da>0&&db<0||da<0&&db>0)r.Add(Vector3.Lerp(a,b,da/(da-db)));
        }
        return r;
    }
    static List<Tri> FixedWalls(GameObject ext,GameObject interior,Transform frame,Class150AOMotionGroups.Registry registry)
    {
        var rows=new List<Tri>();
        foreach(var root in new[]{ext,interior})foreach(var f in root.GetComponentsInChildren<MeshFilter>(true))
        {
            var renderer=f.GetComponent<MeshRenderer>();if(!f.sharedMesh||!renderer||!renderer.enabled||!f.gameObject.activeInHierarchy||registry.Group(f.transform)!=0||f.name.EndsWith("_inside")||f.GetComponent<MeshGrabberFilter>())continue;
            var p=f.sharedMesh.vertices.Select(v=>frame.InverseTransformPoint(f.transform.TransformPoint(v))).ToArray();var mats=renderer.sharedMaterials;
            for(int s=0;s<Math.Min(mats.Length,f.sharedMesh.subMeshCount);s++)
            {
                if(!mats[s]||mats[s].GetFloat("_Mode")!=0)continue;var t=f.sharedMesh.GetTriangles(s);
                for(int i=0;i<t.Length;i+=3){var a=p[t[i]];var b=p[t[i+1]];var c=p[t[i+2]];if(Vector3.Cross(b-a,c-a).sqrMagnitude<1e-16f)continue;rows.Add(new Tri{node=f.name+" sub"+s+" tri"+i/3,a=a,b=b,c=c,min=Vector3.Min(a,Vector3.Min(b,c)),max=Vector3.Max(a,Vector3.Max(b,c))});}
            }
        }
        return rows;
    }
    static Action<float,Vector3> NativePoseSampler(IndicatorSliderProxy travel)
    {
        var game=Assembly.LoadFrom(Path.Combine(Managed,"Assembly-CSharp.dll"));var sim=Assembly.LoadFrom(Path.Combine(Managed,"DV.Simulation.dll"));var sliderType=game.GetType("IndicatorSlider",true);var readerType=game.GetType("DV.Simulation.Ports.IndicatorPortReader",true);
        var at=travel.transform.parent;var root=new GameObject("Private native door fixture");root.SetActive(false);root.transform.SetPositionAndRotation(at.position,at.rotation);root.transform.localScale=at.lossyScale;
        var holder=new GameObject("Door");holder.transform.SetParent(root.transform,false);holder.transform.localPosition=travel.transform.localPosition;holder.transform.localRotation=travel.transform.localRotation;
        var pointer=new GameObject("DoorMotion");pointer.transform.SetParent(holder.transform,false);
        var portType=sim.GetType("LocoSim.Implementations.Port",true);var ctor=portType.GetConstructors().Single();var def=ctor.GetParameters()[1].ParameterType.GetConstructors().Single();var pars=def.GetParameters();
        var definition=def.Invoke(new[]{Enum.Parse(pars[0].ParameterType,"OUT"),Enum.Parse(pars[1].ParameterType,"CONTROL"),(object)"CONTROL"});var port=ctor.Invoke(new[]{(object)"door",definition,(object)0f});
        var indicator=holder.AddComponent(sliderType);Set(indicator,"pointer",pointer.transform);Set(indicator,"minValue",travel.minValue);Set(indicator,"maxValue",travel.maxValue);Set(indicator,"startPosition",travel.startPosition);Set(indicator,"endPosition",travel.endPosition);
        var reader=holder.AddComponent(readerType);readerType.GetMethod("Init").Invoke(reader,new[]{port,null,null});
        return (value,expected)=>
        {
            if(value<0){readerType.GetMethod("Deinit").Invoke(reader,null);Object.DestroyImmediate(root);return;}
            portType.GetProperty("Value").SetValue(port,value,null);
            Need(Vector3.Distance(pointer.transform.position,expected)<.00001f,"Actual native slider differs from authored pose at "+value+": "+pointer.transform.position+" versus "+expected);
        };
    }
    static void Set(object obj,string name,object value){for(var t=obj.GetType();t!=null;t=t.BaseType){var f=t.GetField(name,Flags);if(f!=null){f.SetValue(obj,value);return;}}throw new MissingFieldException(name);}
}
