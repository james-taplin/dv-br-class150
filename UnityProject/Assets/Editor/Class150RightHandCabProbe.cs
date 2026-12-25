using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CCL.Types.Proxies.Controls;
using CCL.Types.Proxies.Headlights;
using CCL.Types.Proxies.Indicators;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

// Saved-prefab geometric evidence only. The eye/shoulder samples are declared
// inspection positions, not a claim about live player height, reach or sight.
public static class Class150RightHandCabProbe
{
    [Serializable] public sealed class Control {public string name;public Vector3 position,grip;public float shoulderDistance;public int notches;}
    [Serializable] public sealed class Sight {public string name;public Vector3 origin,target;public bool required=true,clear;public string firstOpaqueMesh,firstOpaqueMaterial;public float firstDistance;public int firstSubmesh=-1,firstTriangle=-1;public Vector3 hitPoint,triangleA,triangleB,triangleC;}
    [Serializable] public sealed class Cab
    {
        public string car;public Vector3 outwardForward,outwardRight,driverLocal,driverVehicle,teleportLocal,eyeLocal;
        public Vector3 rightSideGlazingCentre,rightSideGlazingMin,rightSideGlazingMax;public float rightSideGlazingArea;public int rightSideGlazingTriangles;
        public float driverRightDot,controlMinimumX,controlMaximumX;public int positiveScaleTransforms,gaugeFaces,corridorWallTriangles,leftoverSourceTriangles;
        public Control[] controls;public Sight[] sightlines;
    }
    [Serializable] public sealed class Result {public string validation="FAIL",error;public bool gameTested=false;public Cab[] cabs;public string[] limits;}
    sealed class Surface {public string name;public Vector3[] vertices;public int[][] triangles;public Material[] materials;}
    public static void RunStandalone()
    {
        string output=Environment.GetEnvironmentVariable("CLASS150_RHD_PROBE_OUT")??Class150Paths.Work+"/test10-cab";
        var result=Run(output);EditorApplication.Exit(result.validation=="PASS"?0:1);
    }
    public static Result Run(string output)
    {
        var result=new Result();var records=new List<Cab>();var clones=new List<GameObject>();
        try
        {
            foreach(string letter in new[]{"a","b"})
            {
                string id="dvrt_class150_"+letter,folder="Assets/_CCL_CARS/Class 150 "+letter.ToUpperInvariant()+"/"+id;
                var exteriorAsset=AssetDatabase.LoadAssetAtPath<GameObject>(folder+"_template.prefab");var interiorAsset=AssetDatabase.LoadAssetAtPath<GameObject>(folder+"_interior.prefab");
                Need(exteriorAsset&&interiorAsset,"Missing saved car prefabs "+id);
                var exterior=Object.Instantiate(exteriorAsset);var interior=Object.Instantiate(interiorAsset);clones.Add(exterior);clones.Add(interior);
                var fit=interior.transform.Find("DriverCab");var seat=fit.Find(Class150Cab.SeatName);Need(fit&&seat,"Missing owned cab furniture "+id);
                var car=new Cab{car=id,driverLocal=seat.localPosition,driverVehicle=interior.transform.InverseTransformPoint(seat.position),outwardForward=fit.forward,outwardRight=fit.right,eyeLocal=new Vector3(.855f,2.65f,9.16f)};
                car.driverRightDot=Vector3.Dot(seat.position-fit.position,fit.right);
                Need(Mathf.Abs(car.driverLocal.x-.855f)<.0001f&&car.driverRightDot>.85f,"Driver did not move to cab-local right "+id);
                Need((letter=="a"?car.driverVehicle.x:-car.driverVehicle.x)>.85f,"A/B driver sides must have opposite vehicle X signs");
                Need(Vector3.Dot(fit.forward,letter=="a"?Vector3.forward:Vector3.back)>.999f,"Outward cab direction changed "+id);
                var destination=exterior.transform.Find("[cab]");Need(destination,"Missing native cab destination");
                car.teleportLocal=fit.InverseTransformPoint(destination.position);
                Need(Mathf.Abs(car.teleportLocal.x-.84f)<.0001f&&Mathf.Abs(car.teleportLocal.z-8.38f)<.0001f,"Native destination did not follow mirrored doorway "+id);
                var controls=new List<Control>();var shoulder=new Vector3(.855f,2.25f,9.16f);
                foreach(Transform control in fit)
                {
                    if(!control.name.StartsWith("C_",StringComparison.Ordinal))continue;
                    var grip=control.GetComponentsInChildren<Transform>(true).FirstOrDefault(t=>t.name=="Physical lever grip");
                    Vector3 point=fit.InverseTransformPoint(grip?grip.position:control.position);
                    var lever=control.GetComponent<LeverProxy>();var rotary=control.GetComponent<RotaryProxy>();
                    var record=new Control{name=control.name,position=control.localPosition,grip=point,shoulderDistance=Vector3.Distance(shoulder,point),notches=lever?lever.notches:rotary?rotary.notches:0};controls.Add(record);
                    Need(record.position.x>=.40f&&record.position.x<=1.30f,"Control origin outside right compartment "+control.name);
                    Need(record.shoulderDistance<1.05f,"Control displaced beyond sampled cab envelope "+control.name);
                    foreach(var t in control.GetComponentsInChildren<Transform>(true)){Need(t.localScale.x>0&&t.localScale.y>0&&t.localScale.z>0,"Reflected native control scale "+t.name);car.positiveScaleTransforms++;}
                }
                Need(controls.Count==17&&controls.Any(c=>c.name=="C_Dynamic brake"),"Expected 17 authored cab controls including dynamic brake "+id);car.controls=controls.ToArray();
                car.controlMinimumX=controls.Min(c=>c.position.x);car.controlMaximumX=controls.Max(c=>c.position.x);
                Need(fit.Find("C_Train brake").localPosition.x<seat.localPosition.x&&fit.Find("C_Throttle").localPosition.x>seat.localPosition.x,"Brake-left/throttle-right order reversed");
                Need(fit.Find("C_Throttle").GetComponent<LeverProxy>().notches==8,"Throttle detents changed");
                foreach(var gauge in fit.GetComponentsInChildren<IndicatorGaugeProxy>(true))
                {
                    if(!gauge.name.StartsWith("I_",StringComparison.Ordinal))continue;
                    Need(fit.InverseTransformPoint(gauge.transform.position).x>.43f,"Gauge did not follow desk");
                    foreach(var t in gauge.GetComponentsInChildren<Transform>(true))Need(t.localScale.x>0&&t.localScale.y>0&&t.localScale.z>0,"Mirrored dial text/needle scale");
                    car.gaugeFaces++;
                }
                Need(car.gaugeFaces==10,"Gauge count changed "+id);
                var body=exterior.transform.Find("Model/Class150Body");Need(body,"Missing art frame");
                var partition=exterior.transform.Find("[persistent interior]/Class150Doors/C_DoorClick_CabPartition/Door_CabPartition");
                Need(partition&&Mathf.Abs(partition.localPosition.x-.455f)<.002f,"Partition pivot is not at the right cab's inner jamb");
                // The modelled wall between corridor and driver stands where the
                // mirrored source one did, and nothing of that one is left.
                float wall=Class150EndShapes.Corridor+Class150EndShapes.WallThick;
                foreach(var source in body.GetComponentsInChildren<MeshFilter>(true).Where(m=>m.name=="LOD0_"+letter.ToUpperInvariant()+"_CabRoom"||m.name=="LOD0_"+letter.ToUpperInvariant()+"_Interior"))
                {
                    bool room=source.name.EndsWith("_CabRoom",StringComparison.Ordinal);
                    var vertices=source.sharedMesh.vertices.Select(v=>body.InverseTransformPoint(source.transform.TransformPoint(v))).ToArray();var indices=source.sharedMesh.triangles;
                    for(int i=0;i<indices.Length;i+=3)
                    {
                        Vector3 a=vertices[indices[i]],b=vertices[indices[i+1]],c=vertices[indices[i+2]];
                        if(Mathf.Min(a.z,Mathf.Min(b.z,c.z))<=8.79f)continue;
                        if(!room)car.leftoverSourceTriangles++;
                        else if(Mathf.Abs(a.x-wall)<.006f&&Mathf.Abs(b.x-wall)<.006f&&Mathf.Abs(c.x-wall)<.006f)car.corridorWallTriangles++;
                    }
                }
                Need(car.corridorWallTriangles>0&&car.leftoverSourceTriangles==0,"Driver's side wall is missing, or parts of the old one remain: "+car.corridorWallTriangles+" / "+car.leftoverSourceTriangles);
                var surfaces=Surfaces(exterior,interior,fit);
                MeasureRightGlazing(surfaces,"LOD0_"+letter.ToUpperInvariant()+"_MainBody",car);
                var targets=new[]{new Vector3(.855f,2.65f,25),new Vector3(2.6f,2.65f,25),car.eyeLocal+3*(car.rightSideGlazingCentre-car.eyeLocal),new Vector3(3f,2.65f,11.1f)};
                var names=new[]{"Forward windscreen","Distant right-side sign sample","Measured right-side glazing centre","Original diagonal sample at shaped front window edge (informational)"};var sights=new List<Sight>();
                for(int i=0;i<targets.Length;i++)
                {
                    var sight=Trace(surfaces,car.eyeLocal,targets[i],names[i]);sight.required=i<3;sights.Add(sight);
                    Need(!sight.required||sight.clear,id+" opaque sightline obstruction: "+sight.name+" by "+sight.firstOpaqueMesh+" at "+sight.firstDistance);
                }
                car.sightlines=sights.ToArray();records.Add(car);
            }
            Need(records[0].driverVehicle.x*records[1].driverVehicle.x<0,"Both cabs were incorrectly moved to the same vehicle side");result.validation="PASS";
        }
        catch(Exception error){result.error=error.ToString();Debug.LogException(error);}
        finally{foreach(var clone in clones)if(clone)Object.DestroyImmediate(clone);}
        result.cabs=records.ToArray();result.limits=new[]{"Read-only saved-prefab/transient geometry inspection; no game/player/native joint simulation.","Eye and shoulder points are declared test samples. Three required rays do not certify every sightline, player height or route sign location. The original diagonal ray is retained as informational: its measured Body triangle lies at the shaped front edge beyond the main side-glass aperture, and that body geometry is unchanged.","The near-side required ray uses the area-weighted centre of actual source right-side Glass triangles, not an arbitrary target beyond a pillar.","Native headlight Glare/Beam effect billboards are excluded from opaque geometry rays; physical lens surfaces remain included. Their runtime effect shaders are not opaque cab obstructions.","Control root/grip positions, positive scales and desk order checked. Native joint tuning/ports are preserved by construction and checked separately in bundle audits.","Door sweep and walkable floor rays are covered by CabPolish/DoorSwing probes; full world/player collision and long-consist driving need game tests."};
        Directory.CreateDirectory(output);File.WriteAllText(Path.Combine(output,"right-hand-cab-probe.json"),JsonUtility.ToJson(result,true));return result;
    }
    static List<Surface> Surfaces(GameObject exterior,GameObject interior,Transform fit)
    {
        var surfaces=new List<Surface>();
        foreach(var filter in exterior.GetComponentsInChildren<MeshFilter>(true).Concat(interior.GetComponentsInChildren<MeshFilter>(true)))
        {
            if(!filter.sharedMesh||filter.name.StartsWith("LOD1_",StringComparison.Ordinal)||filter.name.StartsWith("LOD2_",StringComparison.Ordinal)||filter.name.EndsWith("_inside",StringComparison.Ordinal))continue;
            var renderer=filter.GetComponent<MeshRenderer>();if(!renderer||!renderer.enabled)continue;
            var headlight=filter.GetComponentInParent<HeadlightProxy>();bool effect=false;
            if(headlight)for(var t=filter.transform;t&&t!=headlight.transform;t=t.parent)if(t.name=="Glare"||t.name=="Beam"){effect=true;break;}
            if(effect)continue;
            // Donor geometry is supplied at runtime. This authoring-only ray set
            // checks saved source shell and owned furnishings, not missing donors.
            var mesh=filter.sharedMesh;var slots=new int[mesh.subMeshCount][];for(int s=0;s<slots.Length;s++)slots[s]=mesh.GetTriangles(s);
            surfaces.Add(new Surface{name=filter.name,vertices=mesh.vertices.Select(v=>fit.InverseTransformPoint(filter.transform.TransformPoint(v))).ToArray(),triangles=slots,materials=renderer.sharedMaterials});
        }
        return surfaces;
    }
    static Sight Trace(List<Surface> surfaces,Vector3 origin,Vector3 target,string name)
    {
        Vector3 direction=(target-origin).normalized;float length=Vector3.Distance(origin,target),nearest=length;var result=new Sight{name=name,origin=origin,target=target};
        foreach(var surface in surfaces)for(int sub=0;sub<surface.triangles.Length;sub++)
        {
            var material=sub<surface.materials.Length?surface.materials[sub]:null;
            if(material&&(material.renderQueue>=3000||material.name.IndexOf("glass",StringComparison.OrdinalIgnoreCase)>=0))continue;
            var triangles=surface.triangles[sub];for(int i=0;i<triangles.Length;i+=3)
            {
                var a=surface.vertices[triangles[i]];var b=surface.vertices[triangles[i+1]];var c=surface.vertices[triangles[i+2]];
                float hit;if(RayTriangle(origin,direction,a,b,c,out hit)&&hit>.005f&&hit<nearest){nearest=hit;result.firstOpaqueMesh=surface.name;result.firstOpaqueMaterial=material?material.name:"missing";result.firstSubmesh=sub;result.firstTriangle=i/3;result.hitPoint=origin+direction*hit;result.triangleA=a;result.triangleB=b;result.triangleC=c;}
            }
        }
        result.clear=result.firstOpaqueMesh==null;result.firstDistance=result.clear?0:nearest;return result;
    }
    static void MeasureRightGlazing(List<Surface> surfaces,string node,Cab cab)
    {
        Vector3 weighted=Vector3.zero,min=Vector3.one*float.PositiveInfinity,max=Vector3.one*float.NegativeInfinity;float total=0;int count=0;
        foreach(var surface in surfaces.Where(s=>s.name==node||s.name==node+"_NativeCabGlass"))for(int sub=0;sub<surface.triangles.Length;sub++)
        {
            var material=sub<surface.materials.Length?surface.materials[sub]:null;if(!material||material.name.IndexOf("glass",StringComparison.OrdinalIgnoreCase)<0)continue;
            var t=surface.triangles[sub];for(int i=0;i<t.Length;i+=3)
            {
                var a=surface.vertices[t[i]];var b=surface.vertices[t[i+1]];var c=surface.vertices[t[i+2]];var centre=(a+b+c)/3;var cross=Vector3.Cross(b-a,c-a);float area=cross.magnitude*.5f;
                if(centre.x<=1.2f||Mathf.Min(a.z,Mathf.Min(b.z,c.z))<=8.75f||area<=1e-10f||Mathf.Abs(cross.normalized.x)<=.7f)continue;
                weighted+=centre*area;total+=area;count++;min=Vector3.Min(min,Vector3.Min(a,Vector3.Min(b,c)));max=Vector3.Max(max,Vector3.Max(a,Vector3.Max(b,c)));
            }
        }
        Need(total>.25f&&count>10,"Could not measure original right-side Glass aperture "+node);
        cab.rightSideGlazingArea=total;cab.rightSideGlazingTriangles=count;cab.rightSideGlazingCentre=weighted/total;cab.rightSideGlazingMin=min;cab.rightSideGlazingMax=max;
    }
    static bool RayTriangle(Vector3 origin,Vector3 direction,Vector3 a,Vector3 b,Vector3 c,out float distance)
    {
        distance=0;var e1=b-a;var e2=c-a;var cross=Vector3.Cross(direction,e2);float det=Vector3.Dot(e1,cross);if(Mathf.Abs(det)<1e-8f)return false;
        float inverse=1/det;var offset=origin-a;float u=Vector3.Dot(offset,cross)*inverse;if(u<0||u>1)return false;
        var q=Vector3.Cross(offset,e1);float v=Vector3.Dot(direction,q)*inverse;if(v<0||u+v>1)return false;distance=Vector3.Dot(e2,q)*inverse;return distance>=0;
    }
    static void Need(bool condition,string message){if(!condition)throw new InvalidOperationException(message);}
}
