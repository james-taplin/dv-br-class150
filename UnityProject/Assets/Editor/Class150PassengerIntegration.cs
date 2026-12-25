using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CCL.Types;
using UnityEditor;
using UnityEngine;

// Editor-only configuration of existing native CCL/PJ data. No runtime assembly,
// station spawner, PJ setting mutation or DVPeople dependency is introduced.
public static class Class150PassengerIntegration
{
    public const int MaximumCompletePairs = 2;
    static readonly string[] OrderedPair = { "dvrt_class150_a", "dvrt_class150_b" };

    [Serializable] public class CarReport
    {
        public string typeId, liveryId;
        public string[] trainsetLiveries;
        public int maxRepeatedSpawn;
        public bool regional, express, poweredPassengerKind;
        public float passengerCargoUnits;
    }
    [Serializable] public class IntegrationReport
    {
        public string result = "PASS";
        public string[] errors = new string[0];
        public string method = "Native CCL complete ordered trainset; native Passenger Jobs random eligible-livery selection and full-set repetition bounded by route platform length.";
        public string observedInstalledCCL = "3.1.11", observedInstalledPassengerJobs = "5.3.1";
        public int minimumCarsWhenSelected = 2, maximumCarsWhenSelected = 4;
        public string lengthRule = "usable=min(startPlatformLength,allDestinationPlatformLengths)*0.95-4; second set only when 2*nativeSetLength+0.3<usable. Native set length/coupling slack is authoritative.";
        public string selection = "Random chance among enabled eligible passenger liveries on regional routes. Native repeat fills to two complete pairs if room permits; there is no independent 50/50 length draw.";
        public string playerSettings = "Keep PassengerJobs AllowCCLTrainsetAlone=false. PreferCCL remains the player's setting. No settings are changed by this helper.";
        public string stationScope = "Native Passenger Jobs terminus/platform job generation, not freight locomotive spawn tracks. LocoSpawnGroups remain empty.";
        public string dvPeople = "Optional separately supplied JSON profiles; DV_People is not required or installed by this helper.";
        public bool runtimeValidated;
        public CarReport[] cars;
    }

    // Call after Pack.Cars and canonical liveries/cargo are assigned, before the
    // final pack validation/export. The builder retains ownership of its pack.
    public static IntegrationReport Configure(CustomCarPack pack, string outputDirectory)
    {
        if (!pack || pack.Cars == null) throw new ArgumentNullException("pack");
        foreach (var type in pack.Cars)
        {
            if (!type || !OrderedPair.Contains(type.id))
                throw new InvalidOperationException("Class150 passenger integration requires only its two canonical car types.");
            if (type.liveries == null || type.liveries.Count != 1 || type.liveries[0].id != type.id)
                throw new InvalidOperationException("Class150 needs one canonical livery per powered car: " + type.id);
            var livery = type.liveries[0];
            livery.TrainsetLiveries = (string[])OrderedPair.Clone();
            livery.MaxRepeatedSpawn = MaximumCompletePairs;
            livery.AllowOnRegionalRoutes = true;
            livery.AllowOnExpressRoutes = false;
            // The supported enum describes freight/loco spawn tracks, not PJ
            // passenger platforms. Do not add yard spawns as a substitute.
            livery.LocoSpawnGroups = new LocoSpawnGroup[0];
            EditorUtility.SetDirty(livery); // Builder calls owning type.ForceValidation before export.
        }
        Validate(pack);
        var report = new IntegrationReport { cars = pack.Cars.OrderBy(t => t.id).Select(t => {
            var v = t.liveries.Single();
            return new CarReport { typeId = t.id, liveryId = v.id,
                trainsetLiveries = v.TrainsetLiveries, maxRepeatedSpawn = v.MaxRepeatedSpawn,
                regional = v.AllowOnRegionalRoutes, express = v.AllowOnExpressRoutes,
                poweredPassengerKind = (int)t.KindSelection == 2,
                passengerCargoUnits = t.CargoSetup.Entries.Single(c => c.CargoId == "Passengers").AmountPerCar };
        }).ToArray() };
        if (!string.IsNullOrEmpty(outputDirectory))
        {
            Directory.CreateDirectory(outputDirectory);
            File.WriteAllText(Path.Combine(outputDirectory, "passenger-integration.json"), JsonUtility.ToJson(report, true));
        }
        return report;
    }

    // Positive checks deliberately fail a future identity, singleton or
    // cargo-kind regression rather than silently weakening the complete unit.
    public static void Validate(CustomCarPack pack)
    {
        if (!pack || pack.Cars == null || pack.Cars.Length != 2 ||
            !new HashSet<string>(pack.Cars.Where(t => t).Select(t => t.id)).SetEquals(OrderedPair))
            throw new InvalidOperationException("Expected exactly the canonical Class150 A and B car types.");
        if (pack.AdditionalDependencies != null && pack.AdditionalDependencies.Any(d =>
            string.Equals(d, "DV_People", StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException("DVPeople must remain optional.");
        foreach (var type in pack.Cars)
        {
            if ((int)type.KindSelection != 2 || type.liveries == null || type.liveries.Count != 1)
                throw new InvalidOperationException(type.id + " must remain an independently powered car with one canonical livery.");
            var livery = type.liveries[0];
            if (livery.id != type.id || livery.TrainsetLiveries == null ||
                !livery.TrainsetLiveries.SequenceEqual(OrderedPair) ||
                livery.MaxRepeatedSpawn != MaximumCompletePairs || !livery.AllowOnRegionalRoutes ||
                livery.AllowOnExpressRoutes || livery.LocoSpawnGroups == null || livery.LocoSpawnGroups.Length != 0)
                throw new InvalidOperationException(type.id + " has an invalid native complete-pair passenger spawn contract.");
            if (!type.CargoSetup || type.CargoSetup.Entries == null ||
                type.CargoSetup.Entries.Count(c => c.CargoId == "Passengers") != 1 ||
                type.CargoSetup.Entries.Single(c => c.CargoId == "Passengers").AmountPerCar != 1)
                throw new InvalidOperationException(type.id + " needs exactly one native Passengers cargo unit; this is not a seated-person count.");
        }
    }
}
