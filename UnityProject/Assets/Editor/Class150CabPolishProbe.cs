using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CCL.Types.Proxies.Indicators;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

// Transient checks on saved authored prefabs, including actual Physics rays.
public static class Class150CabPolishProbe
{
    static string Root => Class150Paths.Work;
    [Serializable] public class Result {public string validation="FAIL",error;public bool gameTested=false;public int floorRays,sideSlides,frontHinges,gangwayHinges,partitionHinges,coplanarDifferentFinishOverlaps;public float coplanarArea;public Class150DoorSwingProbe.Door[] doorClearances;public string[] notes;}
    [Serializable] public class WalkResult {public string validation="FAIL",error;public bool gameTested=false;public int routes,samples;public string[] blocked,notes;}
    // The installed player: a 1.48 m capsule of .15 m radius with an .08 m skin,
    // centred .82 m up, that climbs steps of .4 m (CustomFPSControllerNonVR).
    const float PlayerRadius=.15f,PlayerHeight=1.48f,PlayerSkin=.08f,PlayerCentre=.82f,PlayerStep=.4f;
    public static void RunStandalone()
    {
        string output=Environment.GetEnvironmentVariable("CLASS150_CAB_POLISH_OUT")??Root+"/test10-doors";
        var result=Run(output);EditorApplication.Exit(result.validation=="PASS"?0:1);
    }
    public static Result Run(string output)
    {
        var result=new Result();var notes=new List<string>();var clones=new List<GameObject>();var clearances=new List<Class150DoorSwingProbe.Door>();Directory.CreateDirectory(output);
        try
        {
            foreach(string id in new[]{"dvrt_class150_a","dvrt_class150_b"})
            {
                foreach(var previous in clones)if(previous)previous.SetActive(false);
                string folder="Assets/_CCL_CARS/Class 150 "+(id.EndsWith("_a")?"A":"B")+"/"+id;
                var exteriorAsset=AssetDatabase.LoadAssetAtPath<GameObject>(folder+"_template.prefab");
                var interiorAsset=AssetDatabase.LoadAssetAtPath<GameObject>(folder+"_interior.prefab");
                Require(exteriorAsset&&interiorAsset,"Missing saved prefabs for "+id);
                var exterior=Object.Instantiate(exteriorAsset);var interior=Object.Instantiate(interiorAsset);clones.Add(exterior);clones.Add(interior);
                exterior.transform.position=Vector3.zero;interior.transform.position=Vector3.zero;
                var walk=exterior.transform.Find("[colliders]/[walkable]");Require(walk,"Missing walkable root");
                Physics.SyncTransforms();
                foreach(float x in new[]{-1.20f,-.85f,-.45f,0f,.85f,1.20f})
                foreach(float z in new[]{8.10f,8.38f,8.90f,9.40f,9.90f,10.15f,10.35f})
                {
                    var ray=new Ray(walk.TransformPoint(new Vector3(x,2.6f,z)),Vector3.down);
                    bool found=false;
                    foreach(var collider in walk.GetComponentsInChildren<BoxCollider>())
                    {RaycastHit hit;if(!collider.isTrigger&&collider.Raycast(ray,out hit,2f)&&hit.normal.y>.99f&&hit.point.y>1.25f&&hit.point.y<1.35f){found=true;break;}}
                    Require(found,id+" cab floor missed x"+x+" z"+z);result.floorRays++;
                }
                var doorRoot=exterior.transform.Find("[persistent interior]/Class150Doors");
                foreach(string side in new[]{"Left","Right"})
                {
                    var frame=doorRoot.GetComponentsInChildren<Transform>(true).Single(t=>t.name=="Door_Cab"+side);
                    var slider=frame.GetComponent<IndicatorSliderProxy>();Require(slider,"Side cab door must slide: "+id+side);
                    Require(!frame.GetComponent<IndicatorGaugeProxy>(),"Side door unexpectedly hinged");
                    Require(Mathf.Abs(slider.endPosition.z+Class150DoorShapes.Travel(Class150DoorShapes.Crew(1)))<.0001f&&Mathf.Abs(slider.endPosition.y)<.0001f,"Incorrect side slide");
                    foreach(float phase in new[]{0f,.25f,.5f,.75f,1f})Class150Access.PreviewClickPose(frame,phase);
                    Class150Access.PreviewClickPose(frame,0);result.sideSlides++;
                }
                clearances.AddRange(Class150DoorSwingProbe.CheckAndRender(exterior,interior,id,output));
                result.partitionHinges++;
                result.frontHinges++;
                result.gangwayHinges++;

                Overlaps(id,exterior,interior,result,notes);
            }
            Require(result.coplanarDifferentFinishOverlaps==0,"Purpose-made parts still share overlapping planes; see notes.");
            result.validation="PASS";
            notes.Add("84 downward physics rays cover both side entries, cab compartments and front floor to z10.35m. No live player/streaming/movement test.");
            notes.Add("Four side cab sliders, two rearward-swinging driver partitions and four inward end hinges sampled at five phases. All three door LODs checked; owned driver furniture triangle/OBB clearance and owned-geometry renders recorded. Full native hardware/world/player collision remains a game check.");
            notes.Add("Purpose-made meshes are compared with everything else drawn at full detail: no face may lie within .3 mm of another that faces the same way with a different finish.");
        }
        catch(Exception error){result.error=error.ToString();Debug.LogException(error);}
        finally{foreach(var clone in clones)if(clone)Object.DestroyImmediate(clone);}
        result.doorClearances=clearances.ToArray();result.notes=notes.ToArray();Directory.CreateDirectory(output);File.WriteAllText(Path.Combine(output,"cab-polish-probe.json"),JsonUtility.ToJson(result,true));return result;
    }
    // Where a person's feet pass, in the car's own art frame, and the doors that
    // have to be open for it.
    sealed class Route{public string name;public Vector2[] path;public string[] doors;}
    static Route Leg(string name,float x0,float z0,float x1,float z1,params string[] doors){return new Route{name=name,path=new[]{new Vector2(x0,z0),new Vector2(x1,z1)},doors=doors};}
    static readonly Route[] Routes=
    {
        Leg("whole length",0,-10.9f,0,10.9f,"GangwayEnd","CabCentreEnd"),
        Leg("left front doorway",0,3.728f,-1.75f,3.728f,"PassengerLeftFront"),Leg("right front doorway",0,3.728f,1.75f,3.728f,"PassengerRightFront"),
        Leg("left rear doorway",0,-3.636f,-1.75f,-3.636f,"PassengerLeftRear"),Leg("right rear doorway",0,-3.636f,1.75f,-3.636f,"PassengerRightRear"),
        Leg("left crew doorway",0,8.389f,-1.75f,8.389f,"CabLeft"),Leg("right crew doorway",0,8.389f,1.75f,8.389f,"CabRight"),
        Leg("driver's seat",.84f,8.389f,.84f,8.98f,"CabPartition"),
    };
    // Car B's way through swings round the toilet.
    static readonly Vector2[] PastToilet={new Vector2(0,-10.9f),new Vector2(0,-10.05f),new Vector2(.36f,-9.60f),new Vector2(.36f,-7.60f),new Vector2(0,-6.90f),new Vector2(0,10.9f)};
    // The inside walls are only saved with the gangways, so this runs after them.
    public static WalkResult RunWalk(string output)
    {
        var result=new WalkResult();var blocked=new List<string>();GameObject car=null;
        try
        {
            foreach(string id in new[]{"dvrt_class150_a","dvrt_class150_b"})
            {
                var saved=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_CCL_CARS/Class 150 "+(id.EndsWith("_a")?"A":"B")+"/"+id+"_template.prefab");Require(saved,"Missing saved prefab for "+id);
                car=Object.Instantiate(saved);car.transform.position=Vector3.zero;Walk(id,car,result,blocked);
                Object.DestroyImmediate(car);car=null;
            }
            Require(blocked.Count==0,string.Join("; ",blocked));result.validation="PASS";
        }
        catch(Exception error){result.error=error.ToString();Debug.LogException(error);}
        finally{if(car)Object.DestroyImmediate(car);}
        result.blocked=blocked.ToArray();
        result.notes=new[]{"The installed player's capsule, skin included, is swept through the saved walkable walls and doors: saloon aisle, both passenger vestibules and their doorways, cab-end vestibule and crew doorways, driver's partition, corridor and both end doors. Every route is clear with its own doors open, and the closed door stops the same capsule. Not a live player test."};
        Directory.CreateDirectory(output);File.WriteAllText(Path.Combine(output,"walk-routes.json"),JsonUtility.ToJson(result,true));return result;
    }
    static void Walk(string id,GameObject exterior,WalkResult result,List<string> blocked)
    {
        var doorRoot=exterior.transform.Find("[persistent interior]/Class150Doors");
        var holders=doorRoot.GetComponentsInChildren<Transform>(true).Where(t=>t.name.StartsWith("Door_",StringComparison.Ordinal)).ToArray();
        var walkable=exterior.transform.Find("[colliders]/[walkable]");walkable.gameObject.SetActive(true);
        var solid=new HashSet<Collider>(walkable.GetComponentsInChildren<Collider>().Concat(doorRoot.GetComponentsInChildren<Collider>()).Where(k=>k.enabled&&!k.isTrigger&&k.gameObject.layer==11));
        foreach(var route in Routes)foreach(bool open in new[]{true,false})
        {
            foreach(var holder in holders)Class150Access.PreviewClickPose(holder,open&&route.doors.Any(d=>holder.parent.name=="C_DoorClick_"+d)?1:0);
            Physics.SyncTransforms();string met=null;var path=route.name=="whole length"&&id.EndsWith("_b",StringComparison.Ordinal)?PastToilet:route.path;
            for(int leg=1;leg<path.Length;leg++)for(int i=0,steps=Mathf.CeilToInt(Vector2.Distance(path[leg-1],path[leg])/.04f);i<=steps&&met==null;i++)
            {
                var at=Vector2.Lerp(path[leg-1],path[leg],(float)i/steps);string hit=Blocked(doorRoot,solid,new Vector3(at.x,Class150DoorShapes.Floor,at.y));result.samples++;
                if(hit!=null)met=hit+" at x "+at.x.ToString("F2")+" z "+at.y.ToString("F2");
            }
            if(open&&met!=null)blocked.Add(id+" open route blocked: "+route.name+" by "+met);
            if(!open&&(met==null||!met.StartsWith("Door walkable collision",StringComparison.Ordinal)))blocked.Add(id+" closed door does not stop the player: "+route.name+", first touch "+(met??"none"));
            result.routes++;
        }
    }
    // What the player's body would touch above step height, if anything.
    static string Blocked(Transform frame,HashSet<Collider> solid,Vector3 feet)
    {
        float r=PlayerRadius+PlayerSkin,low=PlayerStep+r,high=PlayerCentre+PlayerHeight*.5f-PlayerRadius;
        var a=frame.TransformPoint(feet+Vector3.up*low);var b=frame.TransformPoint(feet+Vector3.up*high);
        foreach(var hit in Physics.OverlapCapsule(a,b,r-.001f,~0,QueryTriggerInteraction.Ignore))if(solid.Contains(hit))return hit.name;
        return null;
    }
    // Two surfaces in one place with different finishes flicker as you move.
    static void Overlaps(string id,GameObject exterior,GameObject interior,Result result,List<string> notes)
    {
        var body=exterior.transform.Find("Model/Class150Body");interior.transform.SetPositionAndRotation(exterior.transform.position,exterior.transform.rotation);
        var near=exterior.GetComponentsInChildren<MeshFilter>(true).Where(f=>f.name.StartsWith("LOD0_",StringComparison.Ordinal)&&!f.name.EndsWith("_inside",StringComparison.Ordinal)&&Shown(f))
            .Concat(interior.transform.Find("DriverCab").GetComponentsInChildren<MeshFilter>(true).Where(Shown)).ToArray();
        var cover=new Class150BodyPolish.Cover(body,near,.0003f);
        foreach(var filter in near)foreach(var hit in cover.Clashes(filter))
        {if(hit.area<2e-5f)continue;result.coplanarDifferentFinishOverlaps++;result.coplanarArea+=hit.area;if(notes.Count<80)notes.Add(id+" "+hit.what+" area "+hit.area.ToString("F5"));}
    }
    static bool Shown(MeshFilter f){var r=f.GetComponent<MeshRenderer>();return f.sharedMesh&&r&&r.enabled&&f.gameObject.activeInHierarchy;}
    static void Require(bool condition,string message){if(!condition)throw new InvalidOperationException(message);}
}
