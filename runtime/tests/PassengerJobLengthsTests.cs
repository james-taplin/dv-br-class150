// Runs PassengerJobLengths through the real Harmony against small stand-ins for
// Passenger Jobs 5.3.1 that follow the same steps as its job generator.
using System;
using System.Collections.Generic;
using System.Linq;
using DV.ThingTypes;
using HarmonyLib;
using PassengerJobs;
using PassengerJobs.Generation;

namespace DV.ThingTypes { public class TrainCarLivery { public string id; public bool AllowOnRegionalRoutes=true,AllowOnExpressRoutes; public int MaxRepeatedSpawn; public bool Enabled=true; } }
namespace DV.Utils { public static class SingletonBehaviour<T> where T:new() { public static T Instance=new T(); } }
namespace UnityEngine { public static class Random { public static int Range(int a,int b) { return a; } } }
namespace DV
{
    public class Globals
    {
        public static Globals G=new Globals(); public Registry Types=new Registry();
        public class Registry { public List<TrainCarLivery> All=new List<TrainCarLivery>(); public bool TryGetLivery(string id,out TrainCarLivery v) { v=All.FirstOrDefault(l=>l.id==id); return v!=null; } }
    }
}
public class CarSpawner
{
    public const float Car=21.4f;
    public float GetTotalCarLiveriesLength(List<TrainCarLivery> l,bool includeSeparationBetweenCars=false) { return l.Count*Car+(includeSeparationBetweenCars?.3f*(l.Count-1):0); }
}
namespace DVRTClass150
{
    internal static class Main { internal static Logger_ Logger=new Logger_(); internal class Logger_ { public int Bad; public List<string> Lines=new List<string>(); public void Log(string t) { Lines.Add(t); } public void Warning(string t) { Bad++; } public void Error(string t) { Bad++; Lines.Add(t); } } }
    internal static class CompleteUnitRadioSpawn { internal const string CarAId="dvrt_class150_a",CarBId="dvrt_class150_b"; internal static bool IsUnitLivery(string id) { return id==CarAId||id==CarBId; } }
}
namespace PassengerJobs
{
    internal static class CCLIntegration
    {
        public static bool PreferCCL,TrainsetAlone;
        public static bool TryGetTrainset(TrainCarLivery l,out TrainCarLivery[] r)
        { r=l.id.StartsWith("dvrt")?DV.Globals.G.Types.All.Where(x=>x.id.StartsWith("dvrt")).ToArray():l.id=="other_set"?new[]{l,l}:new TrainCarLivery[0]; return r.Length!=0; }
        public static bool IsLiveryEnabled(TrainCarLivery livery,RouteType route) { return livery.Enabled&&(route==RouteType.Express?livery.AllowOnExpressRoutes:livery.AllowOnRegionalRoutes); }
        public static int GetMaxRepeatedSpawn(TrainCarLivery livery) { return livery.MaxRepeatedSpawn<=0?int.MaxValue:livery.MaxRepeatedSpawn; }
    }
}
namespace PassengerJobs.Generation
{
    public enum RouteType { Express,Local }
    public static class ConsistManager
    {
        public static IEnumerable<TrainCarLivery> GetFilteredPassengerCars(RouteType route,double maxTrainsetLength=double.PositiveInfinity)
        {
            var e=DV.Globals.G.Types.All.Where(l=>CCLIntegration.IsLiveryEnabled(l,route)&&Check(l,maxTrainsetLength));
            return CCLIntegration.PreferCCL&&e.Count()>3?e.Where(l=>!l.id.StartsWith("Passenger")):e;
        }
        static bool Check(TrainCarLivery l,double max)
        { TrainCarLivery[] r; return CCLIntegration.TrainsetAlone||!CCLIntegration.TryGetTrainset(l,out r)||DV.Utils.SingletonBehaviour<CarSpawner>.Instance.GetTotalCarLiveriesLength(r.ToList(),true)<=max; }
    }
}
internal static class Tests
{
    static int assertions; static readonly System.Random random=new System.Random(150);
    static void Assert(bool ok,string what) { assertions++; if(!ok) throw new Exception("FAILED: "+what); }
    // The generator's own steps for one job: choose, repeat, count. Null is no train at all.
    static string Job(RouteType route,double platform,out int cars,string only=null)
    {
        double num=platform*0.949999988079071-4.0; cars=0;
        var pool=ConsistManager.GetFilteredPassengerCars(route,num).ToList(); if(only!=null) pool=pool.Where(l=>l.id.StartsWith(only)).ToList();
        if(pool.Count==0) return null;
        var pick=pool[random.Next(pool.Count)]; TrainCarLivery[] set;
        if(!CCLIntegration.TryGetTrainset(pick,out set)) { cars=Math.Min((int)(num/(24.0+.3)),CCLIntegration.GetMaxRepeatedSpawn(pick)); return pick.id; }
        int max=CCLIntegration.GetMaxRepeatedSpawn(pick),n=1; float length=DV.Utils.SingletonBehaviour<CarSpawner>.Instance.GetTotalCarLiveriesLength(set.ToList(),true);
        for(float t=length+.3f+length;(double)t<num&&n<max;t+=.3f+length) n++;
        cars=n*set.Length; return pick.id;
    }
    static string Lengths(RouteType route,double platform)
    {
        var seen=new SortedSet<int>(); for(int i=0;i<400;i++) { int n; if(Job(route,platform,out n,"dvrt")!=null) seen.Add(n); } return string.Join(",",seen);
    }
    static void Main()
    {
        var all=DV.Globals.G.Types.All;
        foreach(var id in new[]{"PassengerRed","PassengerBlue","PassengerGreen"}) all.Add(new TrainCarLivery{id=id,AllowOnExpressRoutes=true});
        all.Add(new TrainCarLivery{id="other_set",AllowOnExpressRoutes=true,MaxRepeatedSpawn=5});
        foreach(var id in new[]{"dvrt_class150_a","dvrt_class150_b"}) all.Add(new TrainCarLivery{id=id,MaxRepeatedSpawn=2});
        Assert(Lengths(RouteType.Local,240)=="4"&&Lengths(RouteType.Express,400)=="","without the patch: regional always 4, never intercity");
        DVRTClass150.PassengerJobLengths.Pick=n=>random.Next(n);
        Assert(DVRTClass150.PassengerJobLengths.Install(new Harmony("test"))&&DVRTClass150.Main.Logger.Bad==0,"all three patches go in");
        // A pair is 43.1 m; 2, 4, 6 and 8 cars need platforms of 49.6, 95.3, 141 and 186.7 m.
        Assert(Lengths(RouteType.Local,240)=="2,4","regional is 2 or 4"); Assert(Lengths(RouteType.Local,1000)=="2,4","regional never longer on a long platform");
        Assert(Lengths(RouteType.Local,90)=="2","regional short platform is 2"); Assert(Lengths(RouteType.Local,45)=="","regional too short is none");
        Assert(Lengths(RouteType.Express,400)=="6,8","intercity is 6 or 8"); Assert(Lengths(RouteType.Express,1000)=="6,8","intercity never longer");
        Assert(Lengths(RouteType.Express,160)=="6","intercity medium platform is 6"); Assert(Lengths(RouteType.Express,130)=="","intercity too short is none, not 2 or 4");
        for(double p=40;p<220;p+=.05) foreach(RouteType r in new[]{RouteType.Local,RouteType.Express})
        { int n; if(Job(r,p,out n,"dvrt")!=null) { if(!(r==RouteType.Local?n==2||n==4:n==6||n==8)) Assert(false,r+" gave "+n+" cars at "+p); } }
        Assert(true,"no other length at any platform from 40 to 220 m");
        int four=0; for(int i=0;i<4000;i++) { int n; Job(RouteType.Local,240,out n,"dvrt"); if(n==4) four++; } Assert(four>1800&&four<2200,"2 and 4 come up equally often");
        foreach(bool alone in new[]{false,true}) foreach(bool prefer in new[]{false,true})
        {
            CCLIntegration.TrainsetAlone=alone; CCLIntegration.PreferCCL=prefer; string t="settings "+alone+prefer;
            Assert(Lengths(RouteType.Local,240)=="2,4"&&Lengths(RouteType.Express,400)=="6,8",t); int n;
            for(int i=0;i<200;i++) Assert(Job(RouteType.Express,130,out n)!=null&&n>0,t+": others still run where we do not fit");
        }
        CCLIntegration.TrainsetAlone=CCLIntegration.PreferCCL=false;
        var other=all.First(l=>l.id=="other_set"); Assert(CCLIntegration.GetMaxRepeatedSpawn(other)==5&&CCLIntegration.GetMaxRepeatedSpawn(all[0])==int.MaxValue,"other trains keep their limit");
        other.AllowOnExpressRoutes=false; Assert(!CCLIntegration.IsLiveryEnabled(other,RouteType.Express)&&CCLIntegration.IsLiveryEnabled(other,RouteType.Local),"other trains keep their routes");
        foreach(var l in all.Where(l=>l.id.StartsWith("dvrt"))) l.Enabled=false; Assert(Lengths(RouteType.Express,400)==""&&Lengths(RouteType.Local,240)=="","switched off in Custom Car Loader stays off");
        Assert(DVRTClass150.Main.Logger.Bad==0,"no errors logged");
        Console.WriteLine("PASS: "+assertions+" passenger job length assertions (2/4 regional, 6/8 intercity, short platforms, settings, other trains untouched).");
    }
}
