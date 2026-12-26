// Small test doubles for native API boundaries. No game implementation copied.
using System;
using System.Collections.Generic;
namespace UnityEngine
{
    public struct Vector3
    {
        public float x,y,z;
        public Vector3(float ax,float ay,float az) { x=ax;y=ay;z=az; }
        public static float Dot(Vector3 a,Vector3 b) { return a.x*b.x+a.y*b.y+a.z*b.z; }
        public static float SqrMagnitude(Vector3 v) { return v.x*v.x+v.y*v.y+v.z*v.z; }
        public static Vector3 operator -(Vector3 a,Vector3 b) { return new Vector3(a.x-b.x,a.y-b.y,a.z-b.z); }
    }
    public struct Vector3d
    {
        public double x,y,z;
        public Vector3d(double ax,double ay,double az) { x=ax;y=ay;z=az; }
        public static explicit operator Vector3(Vector3d v) { return new Vector3((float)v.x,(float)v.y,(float)v.z); }
    }
    public class GameObject
    {
        public TrainCar Car;
        public T GetComponent<T>() { return (T)(object)Car; }
    }
}
namespace HarmonyLib
{
    [AttributeUsage(AttributeTargets.Class)]
    public class HarmonyPatch : Attribute { public HarmonyPatch(Type type,string method) {} }
    public class Harmony { public Harmony(string id) {} public void PatchAll(System.Reflection.Assembly assembly) {} }
    public static class AccessTools
    {
        public static System.Reflection.MethodInfo Method(Type type,string name)
        {
            return type.GetMethod(name,System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.NonPublic);
        }
    }
}
namespace DVRTClass150 { internal static class TunnelCoupling { internal static bool Install(HarmonyLib.Harmony harmony) { return true; } } }
namespace DVRTClass150 { internal static class PassengerJobLengths { internal static bool Install(HarmonyLib.Harmony harmony) { return true; } } }
namespace UnityModManagerNet
{
    public class UnityModManager
    {
        public class ModEntry
        {
            public class ModLogger { public List<string> Messages=new List<string>(); public void Log(string text){Messages.Add(text);} public void Error(string text){Messages.Add(text);} public void Warning(string text){Messages.Add(text);Warnings++;} public int Warnings; }
            public ModLogger Logger=new ModLogger();
            public class ModInfo { public string Id="Test"; }
            public ModInfo Info=new ModInfo();
        }
    }
}
namespace DV.ThingTypes { public class TrainCarLivery { public string id; public UnityEngine.GameObject prefab; } }
namespace DV
{
    public class Globals
    {
        public static Globals G=new Globals(); public Registry Types=new Registry();
        public class Registry
        {
            public Dictionary<string,ThingTypes.TrainCarLivery> Liveries=new Dictionary<string,ThingTypes.TrainCarLivery>();
            public bool TryGetLivery(string id,out ThingTypes.TrainCarLivery value) { return Liveries.TryGetValue(id,out value); }
        }
    }
}
namespace DV.PointSet
{
    public class EquiPointSet
    {
        public struct Point { public UnityEngine.Vector3d position;public double span; }
        public Point[] points;
        public double span;
        public static EquiPointSet Straight(double length,double spacing)
        {
            var set=new EquiPointSet{span=length};
            int count=(int)(length/spacing)+1;
            set.points=new Point[count];
            for(int i=0;i<count;i++)
            {
                double at=i*spacing;
                set.points[i]=new Point{position=new UnityEngine.Vector3d(0,0,at),span=at};
            }
            return set;
        }
    }
}
public class Junction { public class Branch { public bool AtJunction; } }
public class RailTrack
{
    public DV.PointSet.EquiPointSet PointSet;
    public Junction.Branch inBranch=new Junction.Branch();
    public Junction.Branch outBranch=new Junction.Branch();
    public DV.PointSet.EquiPointSet GetKinkedPointSet() { return PointSet; }
}
public class TrainCar
{
    public DV.ThingTypes.TrainCarLivery carLivery;
    public object logicCar=new object();
    public bool ManualHandbrake;
    public void SetupHandbrakesOnManualSpawn() { ManualHandbrake=true; }
}
public class UnusedTrainCarDeleter
{
    public static UnusedTrainCarDeleter Instance=new UnusedTrainCarDeleter();
    public List<object> Marked=new List<object>();
    public void MarkForDelete(object logicCar) { Marked.Add(logicCar); }
}
public class CarSpawner
{
    public enum SpawnDataResult { OK, Blocked, Uninitialized, Invalid }
    public struct CarSpawnData { public UnityEngine.GameObject prefab;public UnityEngine.Vector3 forward; }
    public struct SpawnData { public SpawnDataResult result;public CarSpawnData[] carData;public string message;public RailTrack track;public float trainLength; }
    // Stand-ins for the native private statics the aimed placement reflects on.
    public static float StubTrainLength=40f;
    public static System.Collections.Generic.List<double> PopulatedSpans=new System.Collections.Generic.List<double>();
    public static System.Collections.Generic.List<double> BlockedSpans=new System.Collections.Generic.List<double>();
    public static bool UninitializedUnavailable;
    private static SpawnData GetUninitializedSpawnData(List<DV.ThingTypes.TrainCarLivery> liveries,List<bool> orientations,RailTrack track,bool flip)
    {
        if(UninitializedUnavailable)return new SpawnData{result=SpawnDataResult.Invalid,message="stub unavailable"};
        PlanFlips.Add(flip);
        return new SpawnData{result=SpawnDataResult.Uninitialized,track=track,trainLength=StubTrainLength,
            carData=new[]{new CarSpawnData{prefab=liveries[0].prefab,forward=new UnityEngine.Vector3(0,0,flip?-1:1)},
                          new CarSpawnData{prefab=liveries[1].prefab,forward=new UnityEngine.Vector3(0,0,flip?-1:1)}}};
    }
    private static void PopulateSpawnData(ref SpawnData spawnData,double startSpan,double minDistFromEndOfTrack)
    {
        PopulatedSpans.Add(startSpan);
        spawnData.result=BlockedSpans.Contains(startSpan)?SpawnDataResult.Blocked:SpawnDataResult.OK;
    }
    private static bool IsConnectedToJunctionOutBranch(Junction.Branch branch) { return branch!=null && branch.AtJunction; }
    public static SpawnDataResult NextResult;
    public static List<bool> PlanFlips=new List<bool>();
    public List<TrainCar> AllCars=new List<TrainCar>();
    public bool FailAfterFirst,ReturnSingleton,PlayerFlag,PreventEndCoupling,HandbrakeFlag;
    public int Deleted;
    public static SpawnData GetTrackMiddleBasedSpawnData(List<DV.ThingTypes.TrainCarLivery> liveries,List<bool> orientations,RailTrack track,double span=0,bool flip=false)
    {
        if(liveries.Count!=2 || liveries[0].id!="dvrt_class150_a" || liveries[1].id!="dvrt_class150_b")throw new Exception("wrong native unit order");
        if(orientations.Count!=2 || orientations[0] || orientations[1])throw new Exception("wrong native car orientation");
        PlanFlips.Add(flip);
        return new SpawnData {result=NextResult,message="stub",carData=new[] {
            new CarSpawnData {prefab=liveries[0].prefab,forward=new UnityEngine.Vector3(0,0,flip?-1:1)},
            new CarSpawnData {prefab=liveries[1].prefab,forward=new UnityEngine.Vector3(0,0,flip?-1:1)} }};
    }
    public List<TrainCar> SpawnCars(SpawnData data,bool preventAutoCoupleOnLastCars,bool applyHandbrakeOnLastCars,bool playerSpawnedCars=false,bool uniqueSpawnedCars=false)
    {
        PlayerFlag=playerSpawnedCars;PreventEndCoupling=preventAutoCoupleOnLastCars;HandbrakeFlag=applyHandbrakeOnLastCars;
        var spawned=new List<TrainCar>();
        foreach(var item in data.carData)
        {
            var car=new TrainCar {carLivery=item.prefab.Car.carLivery};AllCars.Add(car);spawned.Add(car);
            if(FailAfterFirst)throw new InvalidOperationException("simulated native partial failure");
            if(ReturnSingleton)break;
        }
        return spawned;
    }
    public void DeleteTrainCars(List<TrainCar> cars,bool instant) { foreach(var car in cars){AllCars.Remove(car);Deleted++;} }
    public TrainCar SpawnCarFromRemote(UnityEngine.GameObject prefab,RailTrack track,UnityEngine.Vector3 position,UnityEngine.Vector3 forward) { throw new Exception("original single spawn must not run in unit test"); }
}
