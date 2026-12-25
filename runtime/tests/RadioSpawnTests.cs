using System;
using UnityEngine;
using DV;
using DV.ThingTypes;
using DVRTClass150;
using UnityModManagerNet;
class RadioSpawnTests
{
    static int assertions;
    static void Assert(bool value,string message) { assertions++;if(!value)throw new Exception(message); }
    static TrainCarLivery AddLivery(string id)
    {
        var livery=new TrainCarLivery {id=id}; livery.prefab=new GameObject {Car=new TrainCar {carLivery=livery}};
        Globals.G.Types.Liveries[id]=livery; return livery;
    }
    static CarSpawner Reset()
    {
        Globals.G=new Globals();AddLivery(CompleteUnitRadioSpawn.CarAId);AddLivery(CompleteUnitRadioSpawn.CarBId);
        DVRTClass150.Main.Logger=new UnityModManager.ModEntry.ModLogger();CarSpawner.NextResult=CarSpawner.SpawnDataResult.OK;CarSpawner.PlanFlips.Clear();UnusedTrainCarDeleter.Instance.Marked.Clear();
        CarSpawner.PopulatedSpans.Clear();CarSpawner.BlockedSpans.Clear();CarSpawner.UninitializedUnavailable=false;CarSpawner.StubTrainLength=40f;
        return new CarSpawner();
    }
    static bool Invoke(CarSpawner spawner,string id,Vector3 forward,out TrainCar result)
    {
        result=null;return CompleteUnitRadioSpawn.Prefix(spawner,Globals.G.Types.Liveries[id].prefab,new RailTrack(),new Vector3(),forward,ref result);
    }
    static RailTrack Track(double length,bool junctionAtStart)
    {
        var track=new RailTrack {PointSet=DV.PointSet.EquiPointSet.Straight(length,1.0)};
        track.inBranch.AtJunction=junctionAtStart;
        return track;
    }
    static bool InvokeAt(CarSpawner spawner,RailTrack track,Vector3 aim,out TrainCar result)
    {
        result=null;return CompleteUnitRadioSpawn.Prefix(spawner,Globals.G.Types.Liveries[CompleteUnitRadioSpawn.CarAId].prefab,track,aim,new Vector3(0,0,1),ref result);
    }
    static void Main()
    {
        var spawner=Reset();TrainCar result;
        Assert(!Invoke(spawner,CompleteUnitRadioSpawn.CarAId,new Vector3(0,0,1),out result),"A must suppress original single spawn");
        Assert(result!=null && result.carLivery.id==CompleteUnitRadioSpawn.CarAId,"A requested car result");
        Assert(spawner.AllCars.Count==2 && spawner.PlayerFlag && spawner.PreventEndCoupling && spawner.HandbrakeFlag,"native pair and spawn flags");
        Assert(UnusedTrainCarDeleter.Instance.Marked.Count==2 && spawner.AllCars.TrueForAll(c=>c.ManualHandbrake),"manual spawn state for both cars");
        spawner=Reset();Assert(!Invoke(spawner,CompleteUnitRadioSpawn.CarBId,new Vector3(0,0,-1),out result),"B must suppress original");
        Assert(result!=null && result.carLivery.id==CompleteUnitRadioSpawn.CarBId,"B selected return");
        Assert(CarSpawner.PlanFlips.Count==2 && CarSpawner.PlanFlips[1],"native direction flip");
        spawner=Reset();AddLivery("other_locomotive");Assert(Invoke(spawner,"other_locomotive",new Vector3(0,0,1),out result),"unrelated radio original unchanged");Assert(spawner.AllCars.Count==0 && CarSpawner.PlanFlips.Count==0,"no unrelated mutations");
        spawner=Reset();CarSpawner.NextResult=CarSpawner.SpawnDataResult.Blocked;Assert(!Invoke(spawner,CompleteUnitRadioSpawn.CarAId,new Vector3(0,0,1),out result),"blocked unit fail closed");Assert(result==null && spawner.AllCars.Count==0,"blocked unit no singleton");
        spawner=Reset();Globals.G.Types.Liveries.Remove(CompleteUnitRadioSpawn.CarBId);Assert(!Invoke(spawner,CompleteUnitRadioSpawn.CarAId,new Vector3(0,0,1),out result),"missing car fail closed");Assert(result==null && spawner.AllCars.Count==0,"missing car no spawn");
        spawner=Reset();var existing=new TrainCar {carLivery=Globals.G.Types.Liveries[CompleteUnitRadioSpawn.CarAId]};spawner.AllCars.Add(existing);spawner.FailAfterFirst=true;
        Assert(!Invoke(spawner,CompleteUnitRadioSpawn.CarAId,new Vector3(0,0,1),out result),"exception suppresses original");Assert(result==null && spawner.AllCars.Count==1 && spawner.AllCars[0]==existing && spawner.Deleted==1,"partial failure rollback preserves existing car");
        spawner=Reset();spawner.ReturnSingleton=true;Assert(!Invoke(spawner,CompleteUnitRadioSpawn.CarAId,new Vector3(0,0,1),out result),"incomplete native return suppresses original");Assert(result==null && spawner.AllCars.Count==0 && spawner.Deleted==1,"singleton return rolled back");
        // Aimed placement: the unit is centred on the point the radio laser hit,
        // not on the middle of the track segment.
        spawner=Reset();var track=Track(200,false);
        Assert(!InvokeAt(spawner,track,new Vector3(0,0,120),out result),"aimed spawn suppresses original");
        Assert(spawner.AllCars.Count==2 && result!=null,"aimed spawn still produces the complete pair");
        Assert(CarSpawner.PopulatedSpans.Count>0 && Math.Abs(CarSpawner.PopulatedSpans[0]-100.0)<1e-6,"unit start span centres on the aimed point");
        Assert(DVRTClass150.Main.Logger.Warnings==0,"aimed placement does not fall back");
        spawner=Reset();track=Track(200,false);
        Assert(!InvokeAt(spawner,track,new Vector3(0,0,60),out result),"second aim suppresses original");
        Assert(Math.Abs(CarSpawner.PopulatedSpans[0]-40.0)<1e-6,"a different aim gives a different start span");
        // Clamping to the native end clearances.
        spawner=Reset();track=Track(200,false);
        Assert(!InvokeAt(spawner,track,new Vector3(0,0,1),out result),"aim at the very start suppresses original");
        Assert(Math.Abs(CarSpawner.PopulatedSpans[0]-2.5)<1e-6,"plain track end clearance is 2.5 m");
        spawner=Reset();track=Track(200,true);
        Assert(!InvokeAt(spawner,track,new Vector3(0,0,1),out result),"aim next to a junction suppresses original");
        Assert(Math.Abs(CarSpawner.PopulatedSpans[0]-15.0)<1e-6,"junction out-branch clearance is 15 m");
        spawner=Reset();track=Track(200,false);
        Assert(!InvokeAt(spawner,track,new Vector3(0,0,199),out result),"aim at the very end suppresses original");
        Assert(Math.Abs(CarSpawner.PopulatedSpans[0]-157.5)<1e-6,"start span clamped so the unit fits before the end");
        // A blocked slot walks outwards in the native 3.75 m increments.
        spawner=Reset();track=Track(200,false);CarSpawner.BlockedSpans.Add(100.0);
        Assert(!InvokeAt(spawner,track,new Vector3(0,0,120),out result),"blocked seed suppresses original");
        Assert(CarSpawner.PopulatedSpans.Count==2 && Math.Abs(CarSpawner.PopulatedSpans[1]-103.75)<1e-6,"blocked seed steps one native increment");
        // Without the native private helpers the middle-based fit still runs.
        spawner=Reset();track=Track(200,false);CarSpawner.UninitializedUnavailable=true;
        Assert(!InvokeAt(spawner,track,new Vector3(0,0,120),out result),"fallback suppresses original");
        Assert(spawner.AllCars.Count==2 && DVRTClass150.Main.Logger.Warnings==1,"fallback uses the native middle fit and says so");
        Console.WriteLine("PASS: "+assertions+" radio boundary assertions (A/B, direction, unrelated car, blocked/missing pair, partial exception, singleton rollback, aimed placement, clearances, blocked step, fallback).");
    }
}
