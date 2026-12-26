using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using DV;
using DV.PointSet;
using HarmonyLib;
using UnityEngine;
using UnityModManagerNet;

namespace DVRTClass150
{
    public static class Main
    {
        internal static UnityModManager.ModEntry.ModLogger Logger;
        private static Harmony harmony;

        public static bool Load(UnityModManager.ModEntry entry)
        {
            Logger = entry.Logger;
            harmony = new Harmony(entry.Info.Id + ".complete-unit-radio");
            harmony.PatchAll(typeof(Main).Assembly);
            Logger.Log("Class 150 radio spawning uses the game's complete-consist placement.");
            PassengerJobLengths.Install(harmony);
            TunnelCoupling.Install(harmony);
            return true;
        }
    }

    // CCL trainsets are expanded by Passenger Jobs, while the stock radio calls
    // SpawnCarFromRemote for one prefab. Limit this patch to that entry point
    // and these two canonical liveries; native job spawning is not intercepted.
    [HarmonyPatch(typeof(CarSpawner), "SpawnCarFromRemote")]
    internal static class CompleteUnitRadioSpawn
    {
        internal const string CarAId = "dvrt_class150_a";
        internal const string CarBId = "dvrt_class150_b";

        internal static bool Prefix(CarSpawner __instance, GameObject carToSpawn,
            RailTrack track, Vector3 absolutePosition, Vector3 forward, ref TrainCar __result)
        {
            TrainCar requested = carToSpawn != null ? carToSpawn.GetComponent<TrainCar>() : null;
            if (requested == null || requested.carLivery == null || !IsUnitLivery(requested.carLivery.id))
                return true;

            __result = null;
            HashSet<TrainCar> existing = new HashSet<TrainCar>(__instance.AllCars);
            try
            {
                DV.ThingTypes.TrainCarLivery carA;
                DV.ThingTypes.TrainCarLivery carB;
                if (track == null || !Globals.G.Types.TryGetLivery(CarAId, out carA)
                    || !Globals.G.Types.TryGetLivery(CarBId, out carB))
                    throw new InvalidOperationException("Both Class 150 car definitions and a usable track are required.");

                var liveries = new List<DV.ThingTypes.TrainCarLivery> { carA, carB };
                var orientations = new List<bool> { false, false };
                CarSpawner.SpawnData placement = GetPlacement(liveries, orientations, track, absolutePosition, false);
                if (placement.result != CarSpawner.SpawnDataResult.OK || placement.carData == null || placement.carData.Length != 2)
                    throw new InvalidOperationException("The complete unit cannot fit on this track: " + placement.result + ". " + placement.message);

                if (Vector3.Dot(placement.carData[0].forward, forward) < 0f)
                    placement = GetPlacement(liveries, orientations, track, absolutePosition, true);
                if (placement.result != CarSpawner.SpawnDataResult.OK || placement.carData == null || placement.carData.Length != 2)
                    throw new InvalidOperationException("The complete unit cannot fit in the selected direction: " + placement.result + ". " + placement.message);

                List<TrainCar> cars = __instance.SpawnCars(placement, true, true, true);
                TrainCar a = cars == null ? null : cars.FirstOrDefault(c => c != null && c.carLivery.id == CarAId);
                TrainCar b = cars == null ? null : cars.FirstOrDefault(c => c != null && c.carLivery.id == CarBId);
                if (cars == null || cars.Count != 2 || a == null || b == null)
                    throw new InvalidOperationException("Native spawning did not return both Class 150 cars.");

                foreach (TrainCar car in cars)
                {
                    UnusedTrainCarDeleter.Instance.MarkForDelete(car.logicCar);
                    car.SetupHandbrakesOnManualSpawn();
                }
                __result = requested.carLivery.id == CarBId ? b : a;
                Main.Logger.Log("Spawned complete Class 150 unit (A + B) using native track fit and coupling.");
            }
            catch (Exception ex)
            {
                __result = null;
                // SpawnCars can throw after the first car. Remove only cars
                // introduced by this request; never let the stock single spawn run.
                List<TrainCar> partial = __instance.AllCars
                    .Where(c => c != null && !existing.Contains(c) && c.carLivery != null && IsUnitLivery(c.carLivery.id)).ToList();
                if (partial.Count != 0)
                {
                    try { __instance.DeleteTrainCars(partial, true); }
                    catch (Exception cleanupError) { Main.Logger.Error("Class 150 spawn cleanup failed: " + cleanupError); }
                }
                Main.Logger.Error("Class 150 complete unit spawn refused: " + ex.Message);
            }
            return false;
        }

        // The stock single-car radio spawn places its car at absolutePosition.
        // Native GetTrackMiddleBasedSpawnData instead seeds its search at the
        // middle of the whole RailTrack, so a complete unit requested on a long
        // siding appeared far from the aiming point. Seed the same native search
        // at the aimed span, and keep the middle-based call as a logged fallback.
        private const double SearchStep = 3.75;

        private static CarSpawner.SpawnData GetPlacement(List<DV.ThingTypes.TrainCarLivery> liveries,
            List<bool> orientations, RailTrack track, Vector3 absolutePosition, bool flipTrainConsist)
        {
            CarSpawner.SpawnData aimed;
            if (TryGetAimedPlacement(liveries, orientations, track, absolutePosition, flipTrainConsist, out aimed))
                return aimed;
            Main.Logger.Warning("Class 150 could not place the unit at the aimed point; using the native track-middle fit.");
            return CarSpawner.GetTrackMiddleBasedSpawnData(liveries, orientations, track, 0.0, flipTrainConsist);
        }

        private static bool TryGetAimedPlacement(List<DV.ThingTypes.TrainCarLivery> liveries,
            List<bool> orientations, RailTrack track, Vector3 absolutePosition, bool flipTrainConsist,
            out CarSpawner.SpawnData placement)
        {
            placement = default(CarSpawner.SpawnData);
            try
            {
                MethodInfo uninitialized = AccessTools.Method(typeof(CarSpawner), "GetUninitializedSpawnData");
                MethodInfo populate = AccessTools.Method(typeof(CarSpawner), "PopulateSpawnData");
                if (uninitialized == null || populate == null || track == null)
                    return false;

                EquiPointSet points = track.GetKinkedPointSet();
                if (points == null || points.points == null || points.points.Length == 0)
                    return false;

                object boxed = uninitialized.Invoke(null, new object[] { liveries, orientations, track, flipTrainConsist });
                placement = (CarSpawner.SpawnData)boxed;
                if (placement.result != CarSpawner.SpawnDataResult.Uninitialized)
                    return false;

                // Native end clearances: a branch meeting a junction out-branch
                // needs 15 m, any other track end 2.5 m.
                double startClearance = EndClearance(track.inBranch);
                double endClearance = EndClearance(track.outBranch);
                double lastStart = points.span - endClearance - placement.trainLength;
                if (lastStart < startClearance)
                    return false;

                double aimedSpan = ClosestSpan(points, absolutePosition);
                if (aimedSpan < 0.0)
                    return false;

                // Centre the unit on the aimed point, then walk outwards in the
                // same increments the native search uses until a slot is free.
                double seed = Clamp(aimedSpan - placement.trainLength / 2.0, startClearance, lastStart);
                for (double offset = 0.0; offset <= points.span; offset += SearchStep)
                {
                    for (int direction = 0; direction < 2; direction++)
                    {
                        if (offset == 0.0 && direction == 1)
                            continue;
                        double candidate = direction == 0 ? seed + offset : seed - offset;
                        if (candidate < startClearance || candidate > lastStart)
                            continue;
                        object[] arguments = new object[] { boxed, candidate, endClearance };
                        populate.Invoke(null, arguments);
                        boxed = arguments[0];
                        placement = (CarSpawner.SpawnData)boxed;
                        if (placement.result == CarSpawner.SpawnDataResult.OK)
                            return placement.carData != null && placement.carData.Length == liveries.Count;
                        if (placement.result != CarSpawner.SpawnDataResult.Blocked)
                            return false;
                    }
                }
                return false;
            }
            catch (Exception ex)
            {
                Main.Logger.Error("Class 150 aimed placement failed: " + ex.Message);
                return false;
            }
        }

        private static double ClosestSpan(EquiPointSet points, Vector3 absolutePosition)
        {
            double span = -1.0;
            float best = float.PositiveInfinity;
            for (int i = 0; i < points.points.Length; i++)
            {
                EquiPointSet.Point point = points.points[i];
                float distance = Vector3.SqrMagnitude((Vector3)point.position - absolutePosition);
                if (distance < best)
                {
                    best = distance;
                    span = point.span;
                }
            }
            return span;
        }

        private static double EndClearance(Junction.Branch branch)
        {
            try
            {
                MethodInfo check = AccessTools.Method(typeof(CarSpawner), "IsConnectedToJunctionOutBranch");
                if (check != null)
                    return (bool)check.Invoke(null, new object[] { branch }) ? 15.0 : 2.5;
            }
            catch (Exception ex)
            {
                Main.Logger.Error("Class 150 end clearance check failed: " + ex.Message);
            }
            return 15.0;
        }

        private static double Clamp(double value, double minimum, double maximum)
        {
            if (value < minimum) return minimum;
            if (value > maximum) return maximum;
            return value;
        }

        internal static bool IsUnitLivery(string id)
        {
            return id == CarAId || id == CarBId;
        }
    }
}
