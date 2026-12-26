// Runs TunnelCoupling through the real Harmony against stand-ins that follow the
// steps of CCL 3.1.12's CoupledAttachmentInternal and the game's couplers.
using System;
using System.Collections.Generic;
using System.Linq;
using CCL.Importer.Components;
using CCL.Types;
using HarmonyLib;

public class CoupleEventArgs { public Coupler otherCoupler; }
public class Coupler
{
    public TrainCar train; public Coupler coupledTo; public event Action<CoupleEventArgs> Coupled,Uncoupled;
    public void CoupleTo(Coupler o) { coupledTo=o; o.coupledTo=this; if(Coupled!=null) Coupled(new CoupleEventArgs{otherCoupler=o}); if(o.Coupled!=null) o.Coupled(new CoupleEventArgs{otherCoupler=this}); }
    public void Uncouple() { var o=coupledTo; coupledTo=null; o.coupledTo=null; if(o.Uncoupled!=null) o.Uncoupled(new CoupleEventArgs{otherCoupler=this}); if(Uncoupled!=null) Uncoupled(new CoupleEventArgs{otherCoupler=o}); }
}
public class TrainCar
{
    public Coupler frontCoupler,rearCoupler; public List<CoupledAttachmentInternal> Sets=new List<CoupledAttachmentInternal>();
    public TrainCar(string prefix="dvrt_class150_tunnel_")
    {
        frontCoupler=new Coupler{train=this}; rearCoupler=new Coupler{train=this};
        foreach(var here in new[]{CouplerDirection.Front,CouplerDirection.Rear}) foreach(var there in new[]{CouplerDirection.Front,CouplerDirection.Rear})
            Sets.Add(new CoupledAttachmentInternal{Car=this,Direction=here,OtherDirection=there,ConnectionTag=prefix+there.ToString().ToLower()});
    }
    public Coupler End(CouplerDirection d) { return d==CouplerDirection.Front?frontCoupler:rearCoupler; }
    public void Load() { foreach(var s in Sets) s.Start(); }
}
namespace CCL.Types { public enum CouplerDirection { Front,Rear } }
namespace CCL.Importer.Components
{
    public class CoupledAttachmentInternal
    {
        public TrainCar Car; public Coupler Met; public string Target; public string ConnectionTag; public CouplerDirection Direction,OtherDirection;
        public void Start()
        {
            var c=Car.End(Direction); c.Coupled+=OnCouple; c.Uncoupled+=OnUncouple;
            if(c.coupledTo!=null) SuccessfulCouple(c.coupledTo);      // no test of the end here
        }
        void OnCouple(CoupleEventArgs e) { if(Met==null&&e.otherCoupler==e.otherCoupler.train.End(OtherDirection)) SuccessfulCouple(e.otherCoupler); }
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)] // the game's Mono does not inline the real one
        void SuccessfulCouple(Coupler other) { Met=other; Target=ConnectionTag; }
        void OnUncouple(CoupleEventArgs e) { if(Met==e.otherCoupler) { Met=null; Target=null; } }
        public bool Right { get { return Met!=null&&Met==Met.train.End(OtherDirection); } }
    }
}
namespace DVRTClass150
{
    internal static class Main { internal static Log_ Logger=new Log_(); internal class Log_ { public int Bad; public void Log(string t) {} public void Warning(string t) { Bad++; } public void Error(string t) { Bad++; Console.WriteLine(t); } } }
}
internal static class Tests
{
    static int assertions;
    static void Assert(bool ok,string what) { assertions++; if(!ok) throw new Exception("FAILED: "+what); }
    static readonly CouplerDirection[] Ends={CouplerDirection.Front,CouplerDirection.Rear};
    static CoupledAttachmentInternal[] On(TrainCar c,CouplerDirection end) { return c.Sets.Where(s=>s.Direction==end&&s.Target!=null).ToArray(); }
    static void One(TrainCar c,CouplerDirection end,string what) { var on=On(c,end); Assert(on.Length==1&&on[0].Right,what+": "+on.Length+" sets on"); }
    static void Main()
    {
        var a=new TrainCar(); var b=new TrainCar(); a.rearCoupler.CoupleTo(b.frontCoupler); a.Load(); b.Load();
        Assert(On(a,CouplerDirection.Rear).Length==2&&On(b,CouplerDirection.Front).Length==2,"without the patch both sets come on: the wedge");
        Assert(DVRTClass150.TunnelCoupling.Install(new Harmony("test"))&&DVRTClass150.Main.Logger.Bad==0,"the patch goes in");
        foreach(var here in Ends) foreach(var there in Ends) foreach(int loads in new[]{0,1,2})
        {
            // Coupled before either car loads, between the two, and in play.
            string what=here+" to "+there+", "+loads+" loaded first";
            a=new TrainCar(); b=new TrainCar(); if(loads>0) a.Load(); if(loads>1) b.Load();
            a.End(here).CoupleTo(b.End(there)); if(loads<1) a.Load(); if(loads<2) b.Load();
            One(a,here,what); One(b,there,what);
            Assert(a.Sets.Concat(b.Sets).Count(s=>s.Target!=null)==2,what+": free ends stay hidden");
            a.End(here).Uncouple(); Assert(a.Sets.Concat(b.Sets).All(s=>s.Target==null),what+": hidden once parted");
            foreach(var other in Ends) { a.End(here).CoupleTo(b.End(other)); One(a,here,what+", then "+other); One(b,other,what+", then "+other); a.End(here).Uncouple(); }
        }
        foreach(int cars in new[]{2,4,6,8})
        {
            var train=Enumerable.Range(0,cars).Select(i=>new TrainCar()).ToArray(); for(int i=1;i<cars;i++) train[i-1].rearCoupler.CoupleTo(train[i].frontCoupler);
            foreach(var c in train) c.Load();
            for(int i=0;i<cars;i++) { if(i>0) One(train[i],CouplerDirection.Front,cars+" cars"); if(i<cars-1) One(train[i],CouplerDirection.Rear,cars+" cars"); }
            Assert(train.Sum(c=>c.Sets.Count(s=>s.Target!=null))==2*(cars-1),cars+" cars: one half on each side of every join");
        }
        a=new TrainCar("another_mod_"); b=new TrainCar("another_mod_"); a.rearCoupler.CoupleTo(b.frontCoupler); a.Load();
        Assert(On(a,CouplerDirection.Rear).Length==2,"other mods' attachments are left alone");
        Assert(DVRTClass150.Main.Logger.Bad==0,"no errors logged");
        Console.WriteLine("PASS: "+assertions+" tunnel coupling assertions (wedge reproduced without the fix, every pairing, loaded before and after coupling, 2 to 8 cars, other mods untouched).");
    }
}
