using System;
using System.IO;
using System.Linq;
using CCL.Types;
using CCL.Types.Components.Simulation;
using CCL.Types.Proxies.Ports;
using CCL.Types.Proxies.Resources;
using CCL.Types.Proxies.Simulation;
using CCL.Types.Proxies.Simulation.Diesel;
using UnityEngine;

// Editor authoring only. The exported simulation remains the supported native
// CCL/DV hydraulic graph; no proprietary game implementation is exported.
public static class Class150Physics
{
    public const float EngineRatedPowerW = 213000f;
    public const float EngineRatedRpm = 2100f;
    public const float ServiceSpeedKmh = 120.7008f;
    public const float DonorWheelRadiusM = .536f;
    public const float FinalDriveRatio = 3.34f;
    // Native-equivalent converter calibration against Powell2016 Fig37/38,
    // not a newly asserted Voith internal gear ratio/stall-factor specification.
    // Old .0275/3.2 yielded only39.2kN per pair vs published~72kN at stall.
    public const float ConverterCapacity = .035f;
    public const float ConverterStallTorqueMultiplier = 6f;
    public const float CompressorTorqueNm = 35f;
    // Native DieselEngineDirect updates RPM directly by torque/inertia*delta;
    // this is a native response parameter, not a measured SI R5 inertia. 1.5
    // gives a 2-3 s response to the lever and stays smooth from 8 to 144 FPS
    // now that the freewheel and shaped changeover remove torque reversals.
    public const float NativeRotationalInertia = 1.5f;
    // Published Class150 full-service range .7-.8m/s2; native linear/self-lap
    // behavior remains an adaptation of the real three-step EP brake system.
    public const float BrakeDecelerationTarget = .80f;
    const float RetarderKneeKmh = 50f;
    // Changeover from the converter to the direct coupling, by notch and road
    // speed as in the 1987 BR driving instructions: 47 km/h in notch 1 rising
    // to 74 km/h in notch 7, where both circuits pull equally (Powell 2016
    // shows 72). It changes back up to 8 km/h lower, so it does not hunt.
    public const float ChangeoverBaseKmh = 40f, ChangeoverRiseKmh = 34f, ChangeoverReturnKmh = 8f;
    // Wheel rpm / engine rpm that divides the two native stages. The coupling
    // slips 10% here; both native thresholds sit just either side of it.
    public const float CircuitRatio = .27f;
    const float CircuitRatioMargin = .0005f, ThresholdMargin = .0001f;
    // Notch map: 10/24/41/53/68/84/100% of full starting pull, against the
    // BR table's 8/17/41/56/68/82/100%.
    const float LowNotchRise = 1.33f, HighNotchBase = .25f;
    // Fuelling eases off while the coupling pulls the engine down after a
    // changeover, starting this many wheel rpm above the settled speed.
    const float EaseStartRpm = 40f, EaseRangeRpm = 80f;
    const float RetarderCapacity = 2.4f * (120f / RetarderKneeKmh) * (120f / RetarderKneeKmh);
    public const float IdleRpmAdaptation = 700f, GovernorCutoffRpmAdaptation = 2200f;
    // These fluid capacities are retained game settings, not established exact
    // R5/Class150 capacities: the period1500L source is ambiguous per car/unit;
    // 38.6L came from a different NT855 derivative and is not R5 sump evidence.
    public const float ProvisionalFuelCapacityLitres = 1500f;
    public const float ProvisionalOilCapacityLitres = 38.6f;
    public const float FuelInjectionAdaptation = .0155f, OilConsumptionAdaptation = .00003f;
    // Installed Bogie.Init multiplies the native per-bogie force setting by
    // this coefficient and each bogie Rigidbody mass. TrainMassController
    // assigns half the total mass to all bogies, independent of coach weight.
    public const float NativeBrakeMassFactor = 8.695652E-05f;
    public const float NativeBogieMassRatio = .5f;

    public static void ConfigureType(CustomCarType type, bool backwards)
    {
        // A represents DMSL (toilet coach), B DMS. ROMIC vehicle specification.
        type.mass = backwards ? 36500f : 37500f;
        type.wheelRadius = DonorWheelRadiusM;
        // Preserve proven donor geometry and native environment adhesion.
        type.rollingResistanceCoefficient = CustomCarType.ROLLING_RESISTANCE_COEFFICIENT;
        type.wheelSlidingFrictionCoefficient = CustomCarType.WHEELSLIDE_FRICTION_COEFFICIENT;
        type.wheelslipFrictionCoefficient = CustomCarType.WHEELSLIP_FRICTION_COEFFICIENT;
        type.bogieSuspensionMultiplier = 1f;
        type.brakes.brakingForcePerBogieMultiplier = BrakeDecelerationTarget /
            (CustomCarType.BOGIE_BRAKING_FORCE * NativeBrakeMassFactor * NativeBogieMassRatio);
        type.brakes.ignoreOverheating = false;
        // Keep functional DV self-lapping train/independent brakes. Exact
        // Westcode three-step EP logic is not supplied by the DH4 template.
        type.brakes.TrainBrakeCurveType = CustomCarType.BrakesSetup.BrakeCurveType.Linear;
        type.brakes.IndBrakeCurveType = CustomCarType.BrakesSetup.BrakeCurveType.Linear;
        type.OnValidate();
    }

    static float KmhToWheelRpm(float kmh) { return kmh/3.6f*30f/(Mathf.PI*DonorWheelRadiusM); }

    // Native hydraulic stage selection uses only wheel RPM / engine RPM, even
    // while coasting. An idling engine above 24 km/h therefore always looked
    // like "top gear", and notches 1-6 stayed there with the engine held near
    // 800 rpm. The real transmission changes over by power notch and speed.
    // Keep the native transmission and its thresholds, but hold the shaft speed
    // it reads on the converter side of the ratio below the changeover speed
    // and on the coupling side above it. All nodes are supported CCL/DV sums.
    static void ConfigureHydraulicInputs(HydraulicTransmissionDefinitionProxy transmission)
    {
        var sim=transmission.transform.parent;
        var graph=sim.GetComponent<SimConnectionsDefinitionProxy>();
        var engine=sim.GetComponentsInChildren<DieselEngineDirectDefinitionProxy>(true).Single();
        Require(graph!=null && transmission.ID=="fluidCoupler" && transmission.configs.Length==2
            && engine.ID=="de" && engine.transform.parent==sim
            && engine.transform.GetSiblingIndex()<transmission.transform.GetSiblingIndex(),
            "Expected the engine ahead of the two-stage hydraulic transmission under [sim]");
        // The importer ticks in hierarchy order: fuelling nodes sit before the
        // engine and the rest between the engine and the transmission.
        Transform before=engine.transform;
        T Node<T>(string id) where T:SimComponentDefinitionProxy
        {
            var go=new GameObject(id);
            go.transform.SetParent(sim,false);
            go.transform.SetSiblingIndex(before.GetSiblingIndex());
            var node=go.AddComponent<T>();node.ID=id;return node;
        }
        void Link(string input,string port)
        {
            graph.portReferenceConnections.Add(new PortReferenceConnectionProxy{portReferenceId=input,portId=port});
        }
        void Feed(string input,string port)
        {
            graph.portReferenceConnections.Single(p=>p.portReferenceId==input).portId=port;
        }
        string Constant(string id,float value)
        {
            var n=Node<ConfigurablePortDefinitionProxy>(id);
            n.port.ID="OUT";n.value=value;n.OnValidate();return id+".OUT";
        }
        string Scale(string id,string input,float multiplier,float offset=0f)
        {
            var n=Node<ConstantMultiplierOffsetDefinition>(id);
            n.Multiplier=multiplier;n.Offset=offset;n.OnValidate();Link(id+".IN",input);return id+".OUT";
        }
        string Product(string id,string a,string b,bool divide=false,DVPortValueType kind=DVPortValueType.GENERIC)
        {
            var n=Node<ConfigurableMultiplierDefinitionProxy>(id);
            n.invertB=divide;n.mulReadOut.valueType=kind;
            n.OnValidate();Link(id+".A",a);Link(id+".B",b);return id+".MUL_OUT";
        }
        string Difference(string id,string a,string b)
        {
            var n=Node<ConfigurableAddDefinitionProxy>(id);
            n.negativeB=true;n.OnValidate();Link(id+".A",a);Link(id+".B",b);return id+".ADD_OUT";
        }
        string Limit(string id,bool lowest,DVPortValueType kind,params string[] inputs)
        {
            var n=Node<ConfigurableFunctionDefinitionProxy>(id);
            n.type=lowest?ConfigurableFunctionDefinitionProxy.FunctionType.MIN:ConfigurableFunctionDefinitionProxy.FunctionType.MAX;
            n.readers=inputs.Select((x,i)=>new PortReferenceDefinition(DVPortValueType.GENERIC,((char)('A'+i)).ToString())).ToArray();
            n.outReadOut.valueType=kind;
            n.OnValidate();
            for(int i=0;i<inputs.Length;i++)Link(id+"."+(char)('A'+i),inputs[i]);
            return id+".OUT";
        }
        const string wheel="traction.WHEEL_RPM_EXT_IN",throttle="throttle.EXT_IN",rpm="de.RPM",stage="fluidCoupler.ACTIVE_CONFIGURATION";
        const DVPortValueType any=DVPortValueType.GENERIC;

        // Fuelling. The shift error is the previous tick's, which is what eases
        // the engine down instead of throwing its momentum at the wheels.
        var low=Scale("dmuNotchLow",throttle,LowNotchRise);
        var high=Scale("dmuNotchHigh",throttle,1f-HighNotchBase,HighNotchBase);
        var ease=Scale("dmuShiftEase","dmuShiftError.ADD_OUT",-1f/EaseRangeRpm,1f+EaseStartRpm/EaseRangeRpm);
        var fuelling=Limit("dmuFuelling",true,DVPortValueType.CONTROL,low,high,ease);

        before=transmission.transform;
        // Retarder: limit the requested fill above the knee so maximum nominal
        // torque stays at Test18's 120 km/h value.
        float kneeRpm=KmhToWheelRpm(RetarderKneeKmh);
        var one=Constant("dmuOne",1f);
        var scale=Constant("dmuSpeedScale",1f/(kneeRpm*kneeRpm));
        var squared=Product("dmuWheelSquared",wheel,wheel);
        var speed=Product("dmuSpeedSquared",squared,scale);
        var divisor=Limit("dmuRetarderLimit",false,any,one,speed);
        var brake=Product("dmuRetarder","hydroDynamicBrake.EXT_IN",divisor,true,DVPortValueType.CONTROL);

        // Road speed without its sign (wheel rpm is negative running backwards).
        // Below 1 rpm the direction term carries the value, so standstill is 0.
        var opposite=Scale("dmuWheelOpposite",wheel,-1f);
        var road=Limit("dmuRoadSpeed",false,any,wheel,opposite,one);
        var direction=Product("dmuDirection",wheel,road,true);
        Scale("dmuTurbineSpeed",road,FinalDriveRatio);
        // Far above zero past the changeover speed and far below it before.
        const float steep=5000f;
        var reach=Scale("dmuChangeoverReach",stage,-KmhToWheelRpm(ChangeoverReturnKmh),KmhToWheelRpm(ChangeoverRiseKmh));
        var rise=Product("dmuChangeoverRise",fuelling,reach);
        var above=Difference("dmuAboveRise",road,rise);
        var past=Scale("dmuPastChangeover",above,steep,-steep*KmhToWheelRpm(ChangeoverBaseKmh));
        // One side of the dividing ratio or the other; true speed otherwise.
        var converterSide=Scale("dmuConverterSide",rpm,CircuitRatio-CircuitRatioMargin);
        var couplingSide=Scale("dmuCouplingSide",rpm,CircuitRatio+CircuitRatioMargin);
        var ceiling=Limit("dmuShaftCeiling",false,any,converterSide,past);
        var floor=Limit("dmuShaftFloor",true,any,couplingSide,past);
        Difference("dmuShiftError",floor,road);
        var capped=Limit("dmuShaftCapped",true,any,road,ceiling);
        var held=Limit("dmuShaftHeld",false,any,capped,floor);
        var shaft=Product("dmuShaftSpeed",held,direction,false,DVPortValueType.RPM);

        // Levers, interlocks, MU and HUD keep the raw throttle, as does the fill.
        Feed("de.THROTTLE",fuelling);
        Feed("fluidCoupler.OUTPUT_SHAFT_RPM",shaft);
        Feed("fluidCoupler.HYDRODYNAMIC_BRAKE",brake);
        Require(graph.portReferenceConnections.Single(p=>p.portReferenceId=="fluidCoupler.THROTTLE").portId==throttle,
            "Transmission fill must follow the driver's lever");
        graph.OnValidate();
    }

    public static void ConfigureSimulation(GameObject root)
    {
        var engine = root.GetComponentsInChildren<DieselEngineDirectDefinitionProxy>(true).Single();
        engine.engineRpmIdle = IdleRpmAdaptation;
        engine.engineRpmMax = GovernorCutoffRpmAdaptation;
        engine.rotationalInertia = NativeRotationalInertia;
        engine.viscousDampingFactor = 6f;
        engine.retarderBrakingTorque = 0f;
        // Full-throttle available power, not idle power consumption. Only the
        // 213 kW / 2100 rpm point is a Class150 rating; intermediates approximate
        // a 14 litre turbo-diesel torque envelope. Cut to zero at governor limit
        // prevents the previous nonzero post-limit curve sustaining overspeed.
        engine.rpmToPowerCurve = LinearCurve(
            new Vector2(0, 0), new Vector2(700, 50000),
            new Vector2(1100, 105000), new Vector2(1500, 160000),
            new Vector2(1800, 193000), new Vector2(2100, EngineRatedPowerW),
            new Vector2(2200, 0));
        // Native model: RPM/maxRPM * lerp(.1,1,throttle) * injection.
        // Gives53.3L/h at2100/full and1.78L/h at700/idle, modifier1.
        // Native fuel has no measured shaft-load/BSFC map; exact rail-R5 idle,
        // load consumption and oil rate remain unverified adaptations.
        engine.fuelInjection = FuelInjectionAdaptation;
        engine.oilConsumptionRate = OilConsumptionAdaptation;
        engine.OnValidate();

        var transmission = root.GetComponentsInChildren<HydraulicTransmissionDefinitionProxy>(true).Single();
        // The wheels never drive the engine: circuits run empty when coasting,
        // and a low notch at speed no longer brakes the train.
        transmission.hasFreewheel = true;
        // This soft cap is intentionally above the computed operating torque;
        // adhesion remains controlled by native powered-axle/rail conditions.
        transmission.outputTorqueLimit = 100000f;
        transmission.hydroDynamicBrakeTorqueCapacity = RetarderCapacity;
        transmission.fillCouplingAtIdle = false;
        transmission.couplingFillTime = 1f;
        // The retarder uses ten times available pump fill, even at closed
        // throttle. Give it 0.1 at idle while the drive coupling stays empty.
        // Retain the original traction fill above 738 rpm.
        transmission.pumpRpmFillCurve = LinearCurve(new Vector2(600, 0),new Vector2(685, .1f),
            new Vector2(738, .1f),new Vector2(900, 1));
        transmission.configs = new[]
        {
            new HydraulicTransmissionDefinitionProxy.HydraulicConfigDefinition
            {
                torqueCapacity = ConverterCapacity, stallTorqueMultiplier = ConverterStallTorqueMultiplier,
                couplingSpeedRatio = .85f, maxEfficiency = .9f,
                hasStatorUnlock = false, gearRatio = FinalDriveRatio,
                upshiftThreshold = CircuitRatio+ThresholdMargin, downshiftThreshold = 0f
            },
            // Supported unity-multiplier fluid coupling, as also used in native
            // CCL mechanical transmission configurations. No invented gear DLL.
            new HydraulicTransmissionDefinitionProxy.HydraulicConfigDefinition
            {
                torqueCapacity = 1.25f, stallTorqueMultiplier = 1f,
                couplingSpeedRatio = 1f, maxEfficiency = 1f,
                hasStatorUnlock = false, gearRatio = FinalDriveRatio,
                upshiftThreshold = 0f, downshiftThreshold = CircuitRatio-ThresholdMargin
            }
        };
        transmission.OnValidate();
        ConfigureHydraulicInputs(transmission);

        root.GetComponentsInChildren<ConfigurablePortDefinitionProxy>(true)
            .Single(x => x.ID == "poweredAxles").value = 2f;
        var compressor = root.GetComponentsInChildren<MechanicalCompressorDefinitionProxy>(true).Single();
        compressor.loadTorque = CompressorTorqueNm;
        compressor.maxProductionRate = 30f;
        compressor.mainReservoirVolume = 500f;
        // The native 8.3 bar activation convention is absolute, not gauge.
        compressor.activationPressureThreshold = 8.3f;
        compressor.OnValidate();
        foreach (var resource in root.GetComponentsInChildren<ResourceContainerProxy>(true))
        {
            if (resource.type == ResourceContainerType.Fuel) resource.capacity = ProvisionalFuelCapacityLitres;
            else if (resource.type == ResourceContainerType.Oil) resource.capacity = ProvisionalOilCapacityLitres;
            else if (resource.type == ResourceContainerType.Sand) resource.capacity = 250f;
            resource.defaultValue = resource.capacity;
            resource.OnValidate();
        }
        // Retain the tested native DH4 thermal, sander, damage and adhesion graph.
        // Their exact Class150 equivalents have no verified primary data here.
    }

    [Serializable] public class OperatingPoint
    {
        public float speedKmh, engineRpm, wheelRpm, enginePowerKw, wheelPowerKw;
        public float forcePerCarN, shaftLoadNm, auxiliaryLoadNm, speedRatio;
        public int nativeConfig;
    }

    [Serializable] public class ValidationRecord
    {
        public string carId;
        public bool nativePhysicsOnly = true, numericalChecksPassed, gameplayValidated = false;
        public float massKg, ratedPowerW, serviceSpeedKmh, wheelRadiusM, finalDriveRatio;
        public float idealFullBrakeDeceleration, fullBrakeForceN, ratedFuelLitresPerHour;
        public float nativeBrakeMassFactor, nativeBogieMassRatio, brakingForceMultiplier;
        public float stallEngineRpm, stallForceN, idealStartingAcceleration;
        public float oldConverterDemandKwAt1600Rpm, newConverterDemandKwAt1600Rpm;
        public float pairTareMassKg, pairRatedPowerKw, tareSpecificPowerKwPerTonne;
        public float pairStallForceN, pairLevelStartingAcceleration, oneEngineLevelStartingAcceleration;
        public float oneHandbrakeLevelStartingAcceleration, fullFillDelaySeconds;
        public float inputShaftUpshiftRatio, inputShaftDownshiftRatio, turbineUpshiftRatio;
        public float optimisticStoppingDistanceFrom80m, optimisticStoppingDistanceFromServiceSpeedM;
        public float provisionalFuelCapacityLitres, provisionalOilCapacityLitres;
        public float nominalIdleFuelLitresPerHour, nominalIdleOilLitresPerHour, ratedOilLitresPerHour;
        public float equivalentConverterCapacity, equivalentStallTorqueMultiplier;
        public float nativeRotationalInertia, idleRpmAdaptation, governorCutoffRpmAdaptation;
        public OperatingPoint[] points;
        public string limitations;
    }

    public static ValidationRecord ValidateAndWrite(CustomCarType type, GameObject root, string output)
    {
        var engine = root.GetComponentsInChildren<DieselEngineDirectDefinitionProxy>(true).Single();
        var transmission = root.GetComponentsInChildren<HydraulicTransmissionDefinitionProxy>(true).Single();
        var points = new[] { 0f, 20f, 40f, 60f, 80f, 100f, ServiceSpeedKmh }
            .Select(v => SolveSteadyPoint(engine, transmission, v, v >= 80f ? 1 : 0)).ToArray();
        var record = new ValidationRecord
        {
            carId = type.id, massKg = type.mass, ratedPowerW = engine.rpmToPowerCurve.Evaluate(EngineRatedRpm),
            serviceSpeedKmh = ServiceSpeedKmh, wheelRadiusM = type.wheelRadius, finalDriveRatio = FinalDriveRatio,
            fullBrakeForceN = type.brakes.ForcePerBogie * NativeBrakeMassFactor * NativeBogieMassRatio * type.mass,
            idealFullBrakeDeceleration = type.brakes.ForcePerBogie * NativeBrakeMassFactor * NativeBogieMassRatio,
            nativeBrakeMassFactor = NativeBrakeMassFactor, nativeBogieMassRatio = NativeBogieMassRatio,
            brakingForceMultiplier = type.brakes.brakingForcePerBogieMultiplier,
            ratedFuelLitresPerHour = engine.fuelInjection * EngineRatedRpm / engine.engineRpmMax * 3600f,
            stallEngineRpm = points[0].engineRpm, stallForceN = points[0].forcePerCarN,
            idealStartingAcceleration = points[0].forcePerCarN / type.mass,
            oldConverterDemandKwAt1600Rpm = PumpLoad(.5f, 1600, 0) * RpmToRadians(1600) / 1000f,
            newConverterDemandKwAt1600Rpm = PumpLoad(ConverterCapacity, 1600, 0) * RpmToRadians(1600) / 1000f,
            pairTareMassKg = 74000f, pairRatedPowerKw = EngineRatedPowerW*2f/1000f,
            tareSpecificPowerKwPerTonne = EngineRatedPowerW*2f/74000f,
            pairStallForceN = points[0].forcePerCarN*2f,
            pairLevelStartingAcceleration = points[0].forcePerCarN*2f/74000f - type.rollingResistanceCoefficient*NativeBogieMassRatio*9.81f,
            oneEngineLevelStartingAcceleration = points[0].forcePerCarN/74000f - type.rollingResistanceCoefficient*NativeBogieMassRatio*9.81f,
            oneHandbrakeLevelStartingAcceleration = points[0].forcePerCarN*2f/74000f - type.rollingResistanceCoefficient*NativeBogieMassRatio*9.81f - BrakeDecelerationTarget*.5f,
            fullFillDelaySeconds = transmission.couplingFillTime,
            inputShaftUpshiftRatio = transmission.configs[0].upshiftThreshold,
            inputShaftDownshiftRatio = transmission.configs[1].downshiftThreshold,
            turbineUpshiftRatio = transmission.configs[0].upshiftThreshold*transmission.configs[0].gearRatio,
            optimisticStoppingDistanceFrom80m = Mathf.Pow(80f/3.6f,2)/(2*BrakeDecelerationTarget),
            optimisticStoppingDistanceFromServiceSpeedM = Mathf.Pow(ServiceSpeedKmh/3.6f,2)/(2*BrakeDecelerationTarget),
            provisionalFuelCapacityLitres=ProvisionalFuelCapacityLitres, provisionalOilCapacityLitres=ProvisionalOilCapacityLitres,
            nominalIdleFuelLitresPerHour=engine.fuelInjection*engine.engineRpmIdle/engine.engineRpmMax*.1f*3600f,
            nominalIdleOilLitresPerHour=engine.oilConsumptionRate*engine.engineRpmIdle/engine.engineRpmMax*3600f,
            ratedOilLitresPerHour=engine.oilConsumptionRate*EngineRatedRpm/engine.engineRpmMax*3600f,
            equivalentConverterCapacity=transmission.configs[0].torqueCapacity,
            equivalentStallTorqueMultiplier=transmission.configs[0].stallTorqueMultiplier,
            nativeRotationalInertia=engine.rotationalInertia,idleRpmAdaptation=engine.engineRpmIdle,governorCutoffRpmAdaptation=engine.engineRpmMax,
            points = points,
            limitations = "Steady-state native-equation balance with full fill, throttle 1 and compressor engaged; not DV runtime validation. Stage sampling is explicit, not a dynamic shift simulation. Starting pair sensitivities include only native zero-stress rolling resistance and stated held-handbrake case; grade, weather adhesion, passenger/resource load and thermal/air/engine/MU transients excluded. Stopping distances are instantaneous-full-force lower bounds with no reaction or pneumatic delay. Brake force uses installed Bogie force-per-mass and TrainMassController half-mass allocation at brakingFactor1, before slide/fade/grade effects. Nominal 75 mph is a service rating, not a new speed limiter. Fuel/sand capacity, oil sump surrogate and brake/auxiliary/transmission parameters include declared adaptations. Neither engine start nor handbrake is propagated by the installed native MU."
        };
        Require(Mathf.Abs(record.ratedPowerW - EngineRatedPowerW) < 1, "Rated engine output changed");
        Require(record.stallEngineRpm > 1550f && record.stallEngineRpm < 1850f, "Converter differs from calibrated stall balance");
        Require(record.stallForceN > 35000f && record.stallForceN < 38000f, "Starting force differs from published pair envelope");
        Require(Mathf.Abs(record.idealFullBrakeDeceleration-BrakeDecelerationTarget)<.0001f, "Brake force/mass mismatch");
        Require(record.ratedFuelLitresPerHour > 45f && record.ratedFuelLitresPerHour < 60f, "Fuel rate unit mismatch");
        Require(transmission.configs[1].downshiftThreshold < transmission.configs[0].upshiftThreshold, "Hydraulic shift hysteresis inverted");
        Require(CircuitRatioMargin > ThresholdMargin*2f && CircuitRatio+CircuitRatioMargin < 1f/FinalDriveRatio, "Changeover ratio cannot select both circuits");
        Require(record.pairLevelStartingAcceleration > .9f && record.pairLevelStartingAcceleration < 1.05f, "Pair launch analytical envelope changed");
        Require(record.oneEngineLevelStartingAcceleration < record.pairLevelStartingAcceleration*.51f, "One-engine sensitivity omitted");
        foreach (var point in points)
        {
            Require(!float.IsNaN(point.engineRpm) && !float.IsInfinity(point.forcePerCarN), "Non-finite powertrain balance");
            Require(point.engineRpm < engine.engineRpmMax && point.forcePerCarN >= 0f, "Invalid forward powertrain point");
            Require(point.wheelPowerKw <= point.enginePowerKw + .1f, "Transmission creates power");
        }
        record.numericalChecksPassed = true;
        Directory.CreateDirectory(output);
        File.WriteAllText(Path.Combine(output, type.id + "_physics.json"), JsonUtility.ToJson(record, true));
        return record;
    }

    static OperatingPoint SolveSteadyPoint(DieselEngineDirectDefinitionProxy engine,
        HydraulicTransmissionDefinitionProxy transmission, float speed, int configIndex)
    {
        var config = transmission.configs[configIndex];
        float wheelRpm = speed / 3.6f / (2f * Mathf.PI * DonorWheelRadiusM) * 60f;
        float turbineRpm = wheelRpm * config.gearRatio;
        float lo = Mathf.Max(engine.engineRpmIdle, turbineRpm), hi = engine.engineRpmMax;
        Require(lo < hi, "Requested point exceeds geared governor speed");
        for (int i = 0; i < 60; i++)
        {
            float rpm = (lo + hi) * .5f;
            float balance = engine.rpmToPowerCurve.Evaluate(rpm) / RpmToRadians(rpm)
                - PumpLoad(config.torqueCapacity, rpm, turbineRpm) - CompressorTorqueNm;
            if (balance > 0f) lo = rpm; else hi = rpm;
        }
        float engineRpm = (lo + hi) * .5f;
        float load = PumpLoad(config.torqueCapacity, engineRpm, turbineRpm);
        float ratio = turbineRpm / engineRpm;
        float multiplier = TorqueMultiplier(config, ratio);
        float rawTorque = load * multiplier * config.gearRatio;
        float torque = transmission.outputTorqueLimit * (float)Math.Tanh(rawTorque / transmission.outputTorqueLimit);
        float force = torque / DonorWheelRadiusM;
        return new OperatingPoint
        {
            speedKmh = speed, engineRpm = engineRpm, wheelRpm = wheelRpm,
            enginePowerKw = engine.rpmToPowerCurve.Evaluate(engineRpm) / 1000f,
            wheelPowerKw = force * speed / 3.6f / 1000f, forcePerCarN = force,
            shaftLoadNm = load, auxiliaryLoadNm = CompressorTorqueNm,
            speedRatio = ratio, nativeConfig = configIndex
        };
    }

    // Dimensional/native equation checks independently reproduce the installed
    // hydraulic component's steady balance. These do not implement runtime physics.
    static float PumpLoad(float capacity, float pumpRpm, float turbineRpm)
    {
        float difference = RpmToRadians(Mathf.Abs(pumpRpm - turbineRpm));
        float sum = RpmToRadians(Mathf.Abs(pumpRpm + turbineRpm));
        return Mathf.Sign(pumpRpm - turbineRpm) * capacity * Mathf.Sqrt(difference * difference * difference * sum);
    }

    static float TorqueMultiplier(HydraulicTransmissionDefinitionProxy.HydraulicConfigDefinition config, float ratio)
    {
        double m = config.stallTorqueMultiplier, c = config.couplingSpeedRatio, e = config.maxEfficiency;
        if (m == 1) return 1f;
        double a = (c * ((2 - m) * e - m * m * (e - c))
            - 2 * (m - 1) * (m - 1) * Math.Sqrt(c * e * e * (e - c) / (m - 1)))
            / (c * (m * m * c + (4 - 4 * m) * e));
        double d = c * (a - 1) / (1 - m);
        return Mathf.Clamp((float)((a * ratio + d * m) / (ratio + d)), 0, (float)m);
    }

    static float RpmToRadians(float rpm) { return Mathf.PI * rpm / 30f; }
    static void Require(bool ok, string message) { if (!ok) throw new InvalidOperationException("Class150 physics: " + message); }

    static AnimationCurve LinearCurve(params Vector2[] points)
    {
        var keys = new Keyframe[points.Length];
        for (int i = 0; i < points.Length; i++)
        {
            float incoming = i == 0 ? 0 : (points[i].y - points[i-1].y) / (points[i].x - points[i-1].x);
            float outgoing = i == points.Length-1 ? 0 : (points[i+1].y - points[i].y) / (points[i+1].x - points[i].x);
            keys[i] = new Keyframe(points[i].x, points[i].y, incoming, outgoing);
        }
        return new AnimationCurve(keys) { preWrapMode = WrapMode.ClampForever, postWrapMode = WrapMode.ClampForever };
    }
}
