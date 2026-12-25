using System;
using System.Collections.Generic;
using System.Reflection;
using DV;
using DV.ThingTypes;
using DV.Utils;
using HarmonyLib;

namespace DVRTClass150
{
    // Train lengths for Passenger Jobs: 2 or 4 cars on regional jobs, 6 or 8 on
    // intercity jobs, never the other way round.
    //
    // Passenger Jobs has one repeat limit per train and always fills up to it, so
    // the car data alone cannot say this. While it chooses a train, this picks one
    // of the lengths that fit every platform of the route and gives that as the
    // limit. A route too short for any of them does not get a Class 150. Only the
    // Class 150 is touched. If Passenger Jobs changes and these methods are gone,
    // nothing is patched and the car data still gives regional jobs of 2 or 4 cars.
    // A finished train keeps its job type, so its next job has the right length too.
    internal static class PassengerJobLengths
    {
        // PassengerJobs.Generation.RouteType, which Harmony hands over as its number.
        private const int Express = 0, Local = 1;
        private const float Separation = .3f;
        private static readonly int[] RegionalPairs = { 1, 2 }, IntercityPairs = { 3, 4 };

        // For the job Passenger Jobs is making at this moment. It chooses the route's
        // trains, one of them and its limit in a single step on the main thread.
        private static int pairs;
        private static bool intercity;
        internal static Func<int, int> Pick = count => UnityEngine.Random.Range(0, count);

        internal static bool Install(Harmony harmony)
        {
            try
            {
                Type route = AccessTools.TypeByName("PassengerJobs.Generation.RouteType");
                MethodInfo choose = Find("PassengerJobs.Generation.ConsistManager", "GetFilteredPassengerCars", route, typeof(double));
                MethodInfo enabled = Find("PassengerJobs.CCLIntegration", "IsLiveryEnabled", typeof(TrainCarLivery), route);
                MethodInfo limit = Find("PassengerJobs.CCLIntegration", "GetMaxRepeatedSpawn", typeof(TrainCarLivery));
                if (choose == null || enabled == null || limit == null || enabled.ReturnType != typeof(bool) || limit.ReturnType != typeof(int)
                    || Convert.ToInt32(Enum.Parse(route, "Express")) != Express || Convert.ToInt32(Enum.Parse(route, "Local")) != Local)
                {
                    Main.Logger.Warning("This version of Passenger Jobs chooses trains differently. Class 150 jobs stay regional, 2 or 4 cars.");
                    return false;
                }
                // The limit goes first: without it the others would offer the wrong lengths.
                harmony.Patch(limit, postfix: new HarmonyMethod(typeof(PassengerJobLengths), "LimitPostfix"));
                harmony.Patch(choose, prefix: new HarmonyMethod(typeof(PassengerJobLengths), "ChoosePrefix"));
                harmony.Patch(enabled, prefix: new HarmonyMethod(typeof(PassengerJobLengths), "EnabledPrefix"),
                    postfix: new HarmonyMethod(typeof(PassengerJobLengths), "EnabledPostfix"));
                Main.Logger.Log("Class 150 passenger jobs: 2 or 4 cars regional, 6 or 8 cars intercity.");
                return true;
            }
            catch (Exception ex)
            {
                Main.Logger.Error("Class 150 passenger job lengths are off: " + ex.Message);
                return false;
            }
        }

        private static MethodInfo Find(string type, string method, params Type[] arguments)
        {
            Type owner = AccessTools.TypeByName(type);
            if (owner == null || Array.IndexOf(arguments, null) >= 0) return null;
            return owner.GetMethod(method, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, null, arguments, null);
        }

        private static void ChoosePrefix(int route, double maxTrainsetLength)
        {
            intercity = route == Express;
            pairs = 0;
            try { pairs = Choose(intercity ? IntercityPairs : RegionalPairs, maxTrainsetLength); }
            catch (Exception ex) { Main.Logger.Error("Class 150 left out of a passenger job: " + ex.Message); }
        }

        private static int Choose(int[] lengths, double room)
        {
            TrainCarLivery a, b;
            if (!Globals.G.Types.TryGetLivery(CompleteUnitRadioSpawn.CarAId, out a) || !Globals.G.Types.TryGetLivery(CompleteUnitRadioSpawn.CarBId, out b))
                return 0;
            float pair = SingletonBehaviour<CarSpawner>.Instance.GetTotalCarLiveriesLength(new List<TrainCarLivery> { a, b }, true);
            var fitting = new List<int>();
            foreach (int count in lengths)
            {
                // The same sum Passenger Jobs does before it adds another set.
                float total = pair;
                for (int i = 1; i < count; i++) total = i == 1 ? pair + Separation + pair : total + (Separation + pair);
                if (count == 1 ? total <= room : total < room) fitting.Add(count);
            }
            return fitting.Count == 0 ? 0 : fitting[Pick(fitting.Count)];
        }

        // The car data allows regional routes only, so that it is right on its own.
        // On an intercity route, ask the same question for a regional one.
        private static void EnabledPrefix(TrainCarLivery livery, ref int route)
        {
            if (Ours(livery) && route == Express) route = Local;
        }

        private static void EnabledPostfix(TrainCarLivery livery, ref bool __result)
        {
            if (Ours(livery)) __result = __result && pairs > 0;
        }

        private static void LimitPostfix(TrainCarLivery livery, ref int __result)
        {
            if (!Ours(livery) || pairs == 0) return;
            __result = pairs;
            Main.Logger.Log("Class 150 " + (intercity ? "intercity" : "regional") + " job: " + pairs * 2 + " cars.");
        }

        private static bool Ours(TrainCarLivery livery)
        {
            return livery != null && CompleteUnitRadioSpawn.IsUnitLivery(livery.id);
        }
    }
}
