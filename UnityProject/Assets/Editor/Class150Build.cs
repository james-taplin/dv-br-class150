using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using CCL.Types;
using CCL.Types.Components;
using CCL.Types.HUD;
using CCL.Types.Proxies;
using CCL.Types.Proxies.Controls;
using CCL.Types.Proxies.Controllers;
using CCL.Types.Proxies.Headlights;
using CCL.Types.Proxies.Indicators;
using CCL.Types.Proxies.Ports;
using CCL.Types.Proxies.Resources;
using CCL.Types.Proxies.Simulation;
using CCL.Types.Proxies.Simulation.Diesel;
using CCL.Types.Proxies.Wheels;
using CCL.Types.Proxies.Weather;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

// Editor-only CCL 3.1.9 authoring. The exported pack contains native CCL proxies/data,
// never this class or a custom runtime assembly. Passenger Jobs expands the complete
// A+B trainset on platform tracks; its non-random root orientation is why B's artwork
// and cab face -Z inside an otherwise identically oriented physics root.
public static class Class150Build
{
    public const string PackVersion = "1.0.0";
    static string Root => Class150Paths.Work;
    const string Generated = "Assets/Class150/Generated";
    const float BogieZ = 7.4379835f, WheelRadius = .536f;
    const float HalfCoupler = 10.69565f, FloorY = 1.29643f;
    const BindingFlags BF = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static readonly StringBuilder Report = new StringBuilder();
    static string Output;
    static Material Placeholder;
    static CustomCarPack Pack;
    static readonly List<CustomCarType> Types = new List<CustomCarType>();
    static readonly List<DoorRecord> BuiltDoors = new List<DoorRecord>();
    static readonly Dictionary<string,Material> SourceMaterials = new Dictionary<string,Material>();

    [Serializable] public class DoorRecord { public string car, kind, side, node,group,motion; public float[] pivot_unity, bounds_unity_min, bounds_unity_max,slide_unity; public float open_yaw; }
    [Serializable] public class ArtMaterial { public string name,texture; public float[] color_srgb; public float metallic,smoothness; public bool transparent,cutout; }
    [Serializable] public class ArtManifest { public DoorRecord[] doors; public ArtMaterial[] materials; public string[] removeNodes; }
    [Serializable] public class DH4Mesh { public string name,material; public float[] position,rotation,scale; }
    [Serializable] public class DH4Collider { public string kind; public float[] position,rotation,center,size; public float radius,height; public int direction; }
    [Serializable] public class DH4Control { public string path,name,kind; public float[] rotation,axis,grip,pushLocalOffset; public float min,max,pushStrength,linearLimit; public bool createRigidbody,useJoints,isToggle,isTogglingBack; public int notches; public DH4Mesh mesh; public DH4Collider[] colliders; }
    [Serializable] public class DH4Template { public string donor; public DH4Control[] controls; }
    static DH4Template CabTemplate;
    static ArtManifest Art;

    [MenuItem("DVRT/Class 150/Build Complete Two-Car Pack")]
    public static void RunFromMenu(){Run();}
    // Both cars with doors and cabs in place, rendered at once. No baked
    // shading, checks, weathering or bundle: for looking at shapes only.
    public static void RunDraft(){Draft=true;Run();}
    static bool Draft;
    public static void Run()
    {
        int exit = 0;
        Output = Environment.GetEnvironmentVariable("CLASS150_BUILD_OUT") ?? Root + "/export";
        Directory.CreateDirectory(Output); Report.Clear(); Types.Clear(); SourceMaterials.Clear();BuiltDoors.Clear();
        try
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Folder("Assets/Class150");
            if (AssetDatabase.IsValidFolder(Generated)) AssetDatabase.DeleteAsset(Generated);
            Folder(Generated);
            Placeholder = MaterialAsset("runtime-donor-placeholder", new Color(.22f,.24f,.24f));
            Class150SurfaceMaterials.Prepare();
            string manifestPath = Application.dataPath + "/Class150/Art/class150-art-manifest.json";
            Art = File.Exists(manifestPath) ? JsonUtility.FromJson<ArtManifest>(File.ReadAllText(manifestPath)) : new ArtManifest();
            CabTemplate=JsonUtility.FromJson<DH4Template>(File.ReadAllText(Application.dataPath+"/Class150/Art/dh4-cab-template.json"));
            foreach(string car in new[]{"A","B"})
            { var importer=AssetImporter.GetAtPath("Assets/Class150/Art/Class150_"+car+".fbx") as ModelImporter; if(importer && !importer.isReadable) { importer.isReadable=true; importer.SaveAndReimport(); } }
            foreach(var source in Art.materials ?? new ArtMaterial[0])
            {
                var material=MaterialAsset(source.name,source.color_srgb!=null?new Color(source.color_srgb[0],source.color_srgb[1],source.color_srgb[2],source.color_srgb[3]):Color.gray);
                material.SetFloat("_Metallic",source.metallic); material.SetFloat("_Glossiness",source.smoothness);
                if(source.transparent && (source.name=="Glass" || source.name=="Faded Glass"))
                { var clear=material.color; clear.a=source.name=="Glass"?.10f:.18f; material.color=clear; material.SetFloat("_Glossiness",.35f); }
                if(!string.IsNullOrEmpty(source.texture)) material.mainTexture=AssetDatabase.LoadAssetAtPath<Texture2D>(source.texture);
                if(source.cutout) { material.SetFloat("_Mode",1); material.SetInt("_SrcBlend",1); material.SetInt("_DstBlend",0); material.SetInt("_ZWrite",1); material.EnableKeyword("_ALPHATEST_ON"); material.renderQueue=2450; }
                else if(source.transparent) { material.SetFloat("_Mode",3); material.SetInt("_SrcBlend",1); material.SetInt("_DstBlend",10); material.SetInt("_ZWrite",0); material.EnableKeyword("_ALPHAPREMULTIPLY_ON"); material.renderQueue=3000; }
                Class150SurfaceMaterials.ConfigureSource(material);
                SourceMaterials[source.name]=material;
            }
            BuildCar("a", false); BuildCar("b", true);
            Class150NativeRepair.WriteAnchorReport(Output);
            File.WriteAllText(Generated+"/door-motion-manifest.json",JsonUtility.ToJson(new ArtManifest{doors=BuiltDoors.ToArray()},true));
            File.WriteAllText(Output+"/door-motion-manifest.json",JsonUtility.ToJson(new ArtManifest{doors=BuiltDoors.ToArray()},true));
            if(Draft)
            {
                AssetDatabase.SaveAssets();File.WriteAllText(Output+"/build_report.txt",Report.ToString());
                // The pictures close the editor when they are done, so it is one or the other.
                if(Environment.GetEnvironmentVariable("CLASS150_DRAFT_CHECKS")!="1"){Class150Preview.RenderStatic();return;}
                DraftChecks();File.WriteAllText(Output+"/build_report.txt",Report.ToString());EditorApplication.Exit(0);return;
            }
            var motionProbe=Class150AmbientOcclusion.ProbeMotionIsolation(Output);
            if(motionProbe.validation!="PASS")throw new InvalidOperationException(motionProbe.error);
            Class150Test11Probe.CheckSavedPair(Output);
            Class150AmbientOcclusion.BakeSavedPair(Output);
            Class150NormalDetail.CheckSavedPair(Output);
            var aoWhiteProbe=Class150AOPersistentWhiteProbe.Run(Output);
            if(aoWhiteProbe.validation!="PASS")throw new InvalidOperationException("Saved AO texture proof failed: "+aoWhiteProbe.error);
            var rightHandProbe=Class150RightHandCabProbe.Run(Output);
            if(rightHandProbe.validation!="PASS")throw new InvalidOperationException("Right-hand cab probe failed: "+rightHandProbe.error);
            var cabPolishProbe=Class150CabPolishProbe.Run(Output);
            if(cabPolishProbe.validation!="PASS")throw new InvalidOperationException("Cab geometry/access polish probe failed: "+cabPolishProbe.error);
            var accessProbe=Class150NativeClickProbe.Run(Output);
            if(accessProbe.validation!="PASS")throw new InvalidOperationException("Native click/motion probe failed: "+accessProbe.error);
            var lightingProbe=Class150LightingProbe.Run(Output);
            if(lightingProbe.validation!="PASS")throw new InvalidOperationException("Installed native coach light probe failed: "+lightingProbe.error);
            var systemsProbe=Class150VehicleSystemsProbe.Run(Types.Select(t=>t.liveries.Single().prefab).ToArray(),Types.Select(t=>t.liveries.Single().interiorPrefab).ToArray(),Output);
            if(systemsProbe.validation!="PASS")throw new InvalidOperationException("Installed native vehicle systems probe failed: "+systemsProbe.error);
            Line("Installed native click/release/no-drag/restore probe: PASS; full player raycast remains a game test.");
            ConfigurePack();
            BuildGangway();CheckWalk();ValidatePair(); RenderPair(); Class150Weather.ExportThemes(Pack);
            Line("Complete two-car pack exported. Runtime operation remains subject to in-game verification.");
        }
        catch (Exception e) { exit = 1; Line((e is TargetInvocationException && e.InnerException != null ? e.InnerException : e).ToString()); Debug.LogException(e); }
        File.WriteAllText(Output + "/build_report.txt", Report.ToString());
        File.WriteAllText(Output + "/result.json", "{\"exported\":" + (exit == 0 ? "true" : "false") + ",\"cars\":2,\"runtimeValidated\":false}");
        EditorApplication.Exit(exit);
    }

    static void ConfigurePack()
    {
        Pack.Cars = Types.ToArray(); Pack.PackId = "dvrt_class150"; Pack.PackName = "DVRT Class 150 DMU";
        Pack.Author = "DVRT"; Pack.Version = PackVersion;
        Class150Catalogue.ConfigureTranslations(Pack);
        Class150PassengerIntegration.Configure(Pack,Output);
        var catalogueProbe=Class150CatalogueProbe.Run(Pack,Output);
        if(catalogueProbe.validation!="PASS")throw new InvalidOperationException("Catalogue/icon probe failed: "+catalogueProbe.error);
        foreach (var type in Types)
        {
            var variant = type.liveries.Single();
            type.ForceValidation(); EditorUtility.SetDirty(type); EditorUtility.SetDirty(variant);
        }
        EditorUtility.SetDirty(Pack); AssetDatabase.SaveAssets();
    }
    static void CheckWalk()
    {
        var walk=Class150CabPolishProbe.RunWalk(Output);
        if(walk.validation!="PASS")throw new InvalidOperationException("Walk-through check failed: "+walk.error);
    }
    // Every check that needs no baked shading, all reported from one run.
    static void DraftChecks()
    {
        var failed=new List<string>();
        void Check(string name,Func<string> run)
        {
            string error;try{error=run();}catch(Exception e){error=e.ToString();}
            Line("Draft check, "+name+": "+(error??"PASS"));if(error!=null)failed.Add(name);
        }
        Check("shading layout",()=>{Class150ShadingLayout.Check();return null;});
        Check("motion groups",()=>{var r=Class150AmbientOcclusion.ProbeMotionIsolation(Output);return r.validation=="PASS"?null:r.error;});
        Check("door leaves",()=>{Class150Test11Probe.CheckSavedPair(Output);return null;});
        Check("right-hand cab",()=>{var r=Class150RightHandCabProbe.Run(Output);return r.validation=="PASS"?null:r.error;});
        Check("cab finish",()=>{var r=Class150CabPolishProbe.Run(Output);return r.validation=="PASS"?null:r.error;});
        Check("native clicks",()=>{var r=Class150NativeClickProbe.Run(Output);return r.validation=="PASS"?null:r.error;});
        Check("coach lights",()=>{var r=Class150LightingProbe.Run(Output);return r.validation=="PASS"?null:r.error;});
        Check("vehicle systems",()=>{var r=Class150VehicleSystemsProbe.Run(Types.Select(t=>t.liveries.Single().prefab).ToArray(),Types.Select(t=>t.liveries.Single().interiorPrefab).ToArray(),Output);return r.validation=="PASS"?null:r.error;});
        Check("pack",()=>{ConfigurePack();return null;});
        Check("gangway",()=>{BuildGangway();return null;});
        Check("walk-through",()=>{CheckWalk();return null;});
        Check("pair",()=>{ValidatePair();return null;});
        if(failed.Count>0)throw new InvalidOperationException("Draft checks failed: "+string.Join(", ",failed));
    }

    static void BuildCar(string letter, bool backwards)
    {
        string id = "dvrt_class150_" + letter, name = "Class 150 " + letter.ToUpperInvariant();
        string folder = "Assets/_CCL_CARS/" + name;
        if (AssetDatabase.IsValidFolder(folder)) AssetDatabase.DeleteAsset(folder);
        var wizard = T("CCL.Creator.Wizards.CarWizard");
        object settings = Activator.CreateInstance(T("CCL.Creator.Wizards.CarWizard+CarSettings"));
        Field(settings,"Kind",2); Field(settings,"ID",id); Field(settings,"Name",name); Field(settings,"BaseCarType",(int)BaseTrainCarType.LocoDH4); Field(settings,"Role",0);
        object packSettings = null;
        if (!backwards) { packSettings=Activator.CreateInstance(T("CCL.Creator.Wizards.CarWizard+PackSettings")); Field(packSettings,"Author","DVRT"); }
        wizard.GetMethod("CreateNewCar", BF).Invoke(null,new[]{settings,packSettings});
        AssetDatabase.Refresh();
        var type = Find<CustomCarType>(folder); var variant = Find<CustomCarVariant>(folder);
        if (!backwards) Pack = Find<CustomCarPack>(folder);
        type.mass = 38000; type.wheelRadius = WheelRadius; type.useDefaultWheelRotation = true;
        type.GeneralLicense = "DH4"; type.carIdPrefix = "150"; type.damage.mechanicalPowertrainHP = 500;
        type.brakes.hasCompressor = true; type.brakes.hasIndependentBrake = true;
        type.brakes.hasHandbrake = true; type.brakes.hasMainResConnections=true; type.brakes.brakeValveType = CustomCarType.BrakesSetup.TrainBrakeType.SelfLap;
        Class150Physics.ConfigureType(type,backwards);
        Class150NativeRepair.ConfigureType(type);
        variant.id = id; variant.FrontBogie = BogieType.DH4; variant.RearBogie = BogieType.DH4;
        Class150NativeRepair.ConfigureVariant(variant,backwards);
        variant.BufferType = BufferType.Custom; variant.HasMUCable = true; variant.HideHookPlates=true;
        variant.prefab = BuildExterior(folder,id,variant.id,backwards);
        variant.interiorPrefab = BuildInterior(folder,id,backwards,variant.prefab);
        variant.externalInteractablesPrefab = BuildExternalInteractables(folder,id,backwards);
        type.SimAudioPrefab = BuildAudio(folder,id,backwards);
        Class150Physics.ValidateAndWrite(type,variant.prefab,Output);
        var hud = ScriptableObject.CreateInstance<VanillaHUDLayout>(); hud.HUDType = VanillaHUDLayout.BaseHUD.DH4;
        AssetDatabase.CreateAsset(hud,folder + "/" + id + "_hud.asset"); type.HUDLayout = hud;
        var cargo = ScriptableObject.CreateInstance<CargoSetup>();
        cargo.Entries.Add(new CargoEntry { CargoId="Passengers", AmountPerCar=1, OverrideLoadedIcon=false, Models=new GameObject[0] });
        cargo.OnValidate(); AssetDatabase.CreateAsset(cargo,folder + "/" + id + "_passengers.asset"); type.CargoSetup=cargo;
        Class150Catalogue.Configure(type,variant,folder,backwards);
        type.OnValidate(); Types.Add(type); EditorUtility.SetDirty(type); EditorUtility.SetDirty(variant); AssetDatabase.SaveAssets();
        Line(name + ": powered hydraulic passenger car, 213 kW, stock DH4 two-axle bogies, two powered axles in sim, " + (backwards ? "cab -Z" : "cab +Z"));
    }

    static GameObject BuildExterior(string folder,string id,string prefabName,bool backwards)
    {
        string path=folder + "/" + id + "_template.prefab";
        var root=PrefabUtility.LoadPrefabContents(path); root.name=prefabName;
        var model=root.transform.Find("Model"); Clear(model);
        var body=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Class150/Art/Class150_" + (backwards?"B":"A") + ".fbx"));
        if (!body) throw new InvalidOperationException("Missing Class150 FBX");
        body.name="Class150Body"; body.transform.SetParent(model,false);
        body.transform.localRotation=Quaternion.Euler(0,backwards?180:0,0);
        foreach(int lod in new[]{1,2})
        {
            string lodPath="Assets/Class150/Art/Class150_"+(backwards?"B":"A")+"_LOD"+lod+".fbx";
            var lodAsset=AssetDatabase.LoadAssetAtPath<GameObject>(lodPath);
            if(!lodAsset) throw new InvalidOperationException("Missing prepared model "+lodPath);
            var lodBody=Object.Instantiate(lodAsset); lodBody.name="Class150 LOD"+lod; lodBody.transform.SetParent(body.transform,false);
            lodBody.transform.localPosition=Vector3.zero; lodBody.transform.localRotation=Quaternion.identity; lodBody.transform.localScale=Vector3.one;
        }
        foreach(var script in body.GetComponentsInChildren<MonoBehaviour>(true)) Object.DestroyImmediate(script);
        foreach(var col in body.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(col);
        foreach(var remove in Art.removeNodes ?? new string[0]) { var hit=Descendant(body.transform,remove); if(hit) Object.DestroyImmediate(hit.gameObject); }
        Class150MeshPolish.Configure(body.transform,backwards?"B":"A",Generated);
        Class150RightHandCab.ConfigureSource(body.transform,backwards?"B":"A",Generated,Art.doors);
        Class150VisualRepair.PrepareBody(body.transform,backwards?"B":"A",Generated);
        foreach(var rend in body.GetComponentsInChildren<Renderer>(true))
            rend.sharedMaterials=rend.sharedMaterials.Select(m=>m && SourceMaterials.ContainsKey(m.name)?SourceMaterials[m.name]:
                m && m.name=="No Name"?Class150SurfaceMaterials.Finish(rend.name.Contains("Placename")?"destination_board_finish":"car_marker_finish",rend.name.Contains("Placename")?new Color(.045f,.055f,.06f):new Color(1.30f,1.28f,1.20f),.18f,0):m).ToArray();
        var floorFinish=Class150SurfaceMaterials.Finish(id+"_visible_floor",Color.white,.16f,2);
        BoxVisual(body.transform,"Visible passenger floor",new Vector3(0,FloorY-.019f,-.6f),new Vector3(2.58f,.025f,18.85f),floorFinish);
        // CCL adds +/-0.249 m to the rig to place the actual coupler. The original
        // build treated the rig as the coupler, shifting hardware and pair spacing.
        foreach(int sign in new[]{1,-1})
        {
            var rig=root.transform.Find(sign>0?"[coupler_rig_front]":"[coupler_rig_rear]");
            rig.localPosition=new Vector3(0,1.05f,sign*(HalfCoupler-.249f));
            foreach(var renderer in rig.GetComponentsInChildren<MeshRenderer>(true)) renderer.enabled=false;
            foreach(var anchor in rig.GetComponentsInChildren<Transform>(true).Where(t=>t.name.StartsWith("buffer anchor")))
                anchor.localPosition=new Vector3(anchor.name.EndsWith("left")?-1.03f:1.03f,0,.249f);
        }
        foreach(var markerName in new[]{"BogieF","BogieR"})
        { var marker=root.transform.Find(markerName); Clear(marker); marker.localPosition=new Vector3(0,0,markerName=="BogieF"?BogieZ:-BogieZ); }
        root.AddComponent<PoweredWheelsManagerProxy>().GetWheelsFromDefaultBogies=true;
        BuildColliders(root.transform,backwards);
        var creator=Activator.CreateInstance(T("CCL.Creator.Wizards.SimSetup.DieselHydraulicSimCreator"),BF,null,new object[]{root},null);
        creator.GetType().GetMethod("CreateSimForBasis",BF).Invoke(creator,new object[]{0});
        var engine=root.GetComponentInChildren<DieselEngineDirectDefinitionProxy>();
        Class150Physics.ConfigureSimulation(root);
        // Both ends keep only the game's own coupler: chain, hoses and MU cable. The
        // pair spawns coupled natively and can be parted for a turntable or roundhouse.
        // An auto-coupler here re-joined the cars seconds after every uncoupling.
        var sim=root.transform.Find("[sim]"); var baseControls=sim.GetComponent<BaseControlsOverriderProxy>();
        baseControls.propagateNeutralStateToFront=true; baseControls.propagateNeutralStateToRear=true;
        var wiperControl=Child(sim,"wipers",Vector3.zero).gameObject.AddComponent<ExternalControlDefinitionProxy>(); wiperControl.ID="wipers"; wiperControl.saveState=true;
        var wiperOverrider=wiperControl.gameObject.AddComponent<OverridableControlProxy>(); wiperOverrider.ControlType=OverridableControlType.Wipers; wiperOverrider.portId="wipers.EXT_IN";
        // Keep animated doors in the native interior physics container. Their
        // spec Awake binds interaction, and the control root must use layer 13.
        var persistent=Child(root.transform,"[persistent interior]",Vector3.zero);
        var doorFrame=Child(persistent,"Class150Doors",Vector3.zero); doorFrame.localRotation=body.transform.localRotation;
        BuildDoors(body.transform,sim,backwards?"B":"A",doorFrame);
        foreach(var filter in body.GetComponentsInChildren<MeshFilter>(true).ToArray())
            if(filter.sharedMesh && !filter.sharedMesh.name.EndsWith("_two_sided") && !filter.sharedMesh.name.EndsWith(Class150Kit.ClosedSuffix)) AddBackFaces(filter.transform,id+"_shell_"+filter.name);
        BuildLights(root,body.transform,backwards);
        BuildWipers(root,body.transform,backwards?"B":"A");
        Class150VisualRepair.FinishBody(root,body.transform,backwards?"B":"A",Generated);
        Class150BodyPolish.WriteReport(Output,backwards?"B":"A");
        var renderers=body.GetComponentsInChildren<Renderer>(true).Concat(doorFrame.GetComponentsInChildren<Renderer>(true)).ToArray();
        var lods=Enumerable.Range(0,3).Select(i=>new LOD(new[]{.22f,.08f,.025f}[i],renderers.Where(r=>r.name.StartsWith("LOD"+i+"_")).ToArray())).ToArray();
        if(lods.All(x=>x.renderers.Length>0)) { var group=body.AddComponent<LODGroup>(); group.SetLODs(lods); group.RecalculateBounds(); }
        Class150VisualRepair.IncludePersistentRenderers(body.transform);
        var connection=sim.GetComponent<SimConnectionsDefinitionProxy>(); connection.executionOrder=sim.GetComponentsInChildren<SimComponentDefinitionProxy>(true).ToList();
        T("CCL.Creator.Wizards.ParticleWizards").GetMethod("CreateDieselParticles",BF).Invoke(null,new object[]{new MenuCommand(root)});
        var particles=root.transform.Find("[particles]");
        var exhaust=particles.GetComponentsInChildren<CopyVanillaParticleSystem>(true)
            .Single(copy=>copy.SystemToCopy==VanillaParticleSystem.DieselExhaustSmoke1);
        foreach(Transform child in particles)
            if(child!=exhaust.transform) child.localPosition=new Vector3(.95f,1.1f,0);

        // One outlet per car, at the gangway end. The pipe axis is 30 degrees
        // outward from vertical; the cut lip itself is at a different angle.
        // CCL instantiates the DE2 cone with local +Z at this reference.
        var exhaustMouth=new Vector3(-1.19984f,3.71696f,-10.43085f);
        var exhaustAxis=new Vector3(-.5f,.8660254f,0f);
        exhaust.transform.SetPositionAndRotation(body.transform.TransformPoint(exhaustMouth+exhaustAxis*.010f),
            body.transform.rotation*Quaternion.LookRotation(exhaustAxis));
        Class150Cab.Distant(Child(root.transform,"[interior LOD]",Vector3.zero),id,backwards);
        var cab=Child(root.transform,"[cab]",CabPoint(backwards,new Vector3(-.84f,FloorY,9.25f)));
        cab.localRotation=Quaternion.Euler(0,backwards?180:0,0);
        var glow=Child(cab,"CabHighlightGlow",Vector3.up); var room=Child(cab,"RoomscalePosition",Vector3.zero);
        var teleportVolume=Child(cab,"teleport_indicator",new Vector3(0,1.1f,0));
        Box(teleportVolume,Vector3.zero,new Vector3(.8f,2.2f,1.2f)).isTrigger=true;
        teleportVolume.gameObject.AddComponent<GrabberRaycastPassThroughProxy>();
        var teleport=cab.gameObject.AddComponent<CabTeleportDestinationProxy>(); teleport.hoverGlow=glow.gameObject.AddComponent<TeleportHoverGlowProxy>(); teleport.roomscaleTeleportPosition=room;
        Class150Access.ConfigureExterior(root.transform,backwards,FloorY);
        Class150RightHandCab.ConfigureExterior(root.transform,backwards);
        Class150PassengerDoors.ConfigurePassengerApertures(root.transform,backwards);
        var ao=root.transform.Find("AOShadow"); if(ao) ao.localScale=new Vector3(2.8f,.01f,21.4f);
        PlaceInfoBoards(root.transform,backwards);
        // CCL processes fuel sockets from the main car prefab. The separate
        // external-interactables prefab is used for brake-release controls.
        foreach(float side in new[]{-1.18f,1.18f})
        {
            // The game's fuel point opens along its own up axis and is 58 mm deep about
            // its centre. Its foot sits 3 mm into the flat outer face of the fuel tank.
            var cap=Child(root.transform,"[fuel de2]",CabPoint(backwards,new Vector3(side,.85f,4.05f)));
            cap.localRotation=Quaternion.Euler(0,backwards?180:0,0)*Quaternion.Euler(270,side<0?90:270,0);
        }
        Class150NativeRepair.ConfigureExterior(root,backwards,Placeholder);
        ValidateNativeComponents(root); PrefabUtility.SaveAsPrefabAsset(root,path); PrefabUtility.UnloadPrefabContents(root);
        return AssetDatabase.LoadAssetAtPath<GameObject>(path);
    }

    // The game hangs its information board (car number, weight, load and job) on
    // these two anchors: 1.30 m long, .32 m high, .01 m thick, facing their +X.
    // It lies on the lower bodyside under the window behind the rear passenger
    // doors, mirroring the company name at the cab end. That keeps it off every
    // door and window, and above platform height.
    static void PlaceInfoBoards(Transform root,bool backwards)
    {
        foreach(string name in new[]{"[car plate anchor1]","[car plate anchor2]"})
        {
            var anchor=root.Find(name);if(!anchor)throw new InvalidOperationException("Missing "+name);
            // The bodyside there leans in towards the roof and, slightly, towards the end.
            float side=Mathf.Sign(anchor.localPosition.x)*(backwards?-1:1);var outward=new Vector3(side,.0596f,-.0017f).normalized;
            anchor.localPosition=CabPoint(backwards,new Vector3(side*1.4306f,1.665f,-6.255f)+outward*.0060f);
            var facing=CabPoint(backwards,outward);var along=Vector3.Cross(facing,Vector3.up).normalized;
            anchor.localRotation=Quaternion.LookRotation(along,Vector3.Cross(along,facing));
        }
    }

    static void BuildColliders(Transform root,bool backwards)
    {
        var colliderRoot=root.Find("[colliders]"); Clear(colliderRoot);
        var collision=Child(colliderRoot,"[collision]",Vector3.zero); Box(collision,Vector3.up*2.1f,new Vector3(2.89f,3.9f,20.6f));
        collision.gameObject.AddComponent<ServiceCollider>(); // Tags the body box as every native loco does, so service bays detect this car.
        var walk=Child(colliderRoot,"[walkable]",Vector3.zero);
        // Floor spans the vestibules and both small cab compartments; side walls leave
        // the model's cab access doors clear. No solid bounding box blocks the cabin.
        Box(walk,new Vector3(0,FloorY-.075f,0),new Vector3(2.72f,.15f,20.3f));
        foreach(float side in new[]{-1.38f,1.38f})
        { Box(walk,new Vector3(side,2.6f,-1.4f),new Vector3(.1f,2.6f,17.2f)); Box(walk,new Vector3(side,2.6f,9.5f),new Vector3(.1f,2.6f,1.5f)); }
        Box(walk,new Vector3(0,4.02f,0),new Vector3(2.72f,.12f,20.3f));
        if(backwards) walk.localRotation=Quaternion.Euler(0,180,0);
        Child(colliderRoot,"[bogies]",Vector3.zero);
        var items=Object.Instantiate(walk.gameObject,colliderRoot).transform; items.name="[items]";
        var damp=Child(colliderRoot,"[camera dampening]",Vector3.zero); Box(damp,new Vector3(0,2.5f,0),new Vector3(2.8f,2.7f,20.4f)).isTrigger=true;
        foreach(float side in new[]{-1.5f,1.5f})
        {
            var ladder=Child(root,"Cab entry ladder",CabPoint(backwards,new Vector3(side,.8f,8.35f)));
            Box(ladder,Vector3.zero,new Vector3(.3f,1.5f,.65f)).isTrigger=true; ladder.gameObject.AddComponent<Ladder>();
        }
    }

    static GameObject BuildInterior(string folder,string id,bool backwards,GameObject template)
    {
        var interior=new GameObject(id+"_interior");
        var fit=Child(interior.transform,"DriverCab",Vector3.zero); fit.localRotation=Quaternion.Euler(0,backwards?180:0,0);
        var indicatorReader=interior.AddComponent<LocoIndicatorReaderProxy>(); var manager=interior.AddComponent<InteriorControlsManagerProxy>();
        if(backwards) manager.reverseDirectionList.Add(DVControlType.Reverser);
        var controlReader=interior.AddComponent<LocoControlsReaderProxy>();
        var fuses=interior.AddComponent<LocoFuseBoxReferenceProxy>();
        var deskMaterial=MaterialAsset(id+"_desk",new Color(.15f,.19f,.19f)); deskMaterial.SetFloat("_Metallic",.15f); deskMaterial.SetFloat("_Glossiness",.28f);
        // New mounting surfaces use a subtle painted finish. Donor handles and
        // instruments keep their own meshes, UVs and runtime-resolved textures.
        var paint = new Texture2D(256,256,TextureFormat.RGB24,true); paint.name=id+"_cab_paint_grain";
        paint.wrapMode=TextureWrapMode.Repeat;
        var pixels=new Color[256*256];
        for(int y=0;y<256;y++) for(int x=0;x<256;x++)
        { float grain=.97f+.035f*Mathf.PerlinNoise(x*.73f,y*.73f)+.015f*Mathf.PerlinNoise(x*.081f,y*.081f); pixels[y*256+x]=new Color(grain,grain,grain); }
        paint.SetPixels(pixels); paint.Apply(); AssetDatabase.CreateAsset(paint,Generated+"/"+paint.name+".asset"); deskMaterial.mainTexture=paint;
        BoxVisual(fit,"DMU driver desk",new Vector3(-.79f,1.74f,9.73f),new Vector3(.91f,.64f,.44f),deskMaterial);
        BoxVisual(fit,"DMU instrument panel",new Vector3(-.79f,2.31f,10f),new Vector3(.91f,.55f,.055f),deskMaterial);
        // Class 150 desk order: brake at the driver's left, OFF plus seven power steps at
        // right, reverser ahead of power, horn below centre-left; donor parts retain
        // their real pivots/materials while the layout follows the DMU cabin.
        DH4(fit,"Train brake","dh4_lever_train_brake",new Vector3(-1.03f,2.08f,9.73f),"brake.EXT_IN",null,2,false,12);
        var dynamicBrake=DH4(fit,"Dynamic brake","dh4_lever_dynamic_brake",new Vector3(-.70f,2.06652f,9.785f),
            "hydroDynamicBrake.EXT_IN",null,4).GetComponent<LeverProxy>();
        var dynamicBrakeArea=dynamicBrake.nonVrStaticInteractionArea.GetComponent<BoxCollider>();
        dynamicBrakeArea.center=new Vector3(-.0126f,0f,0f);
        dynamicBrakeArea.size=new Vector3(.04f,.10f,.085f);
        DH4(fit,"Throttle","dh4_lever_throttle",new Vector3(-.53f,2.03f,9.64f),"throttle.EXT_IN",null,0,false,8);
        DH4(fit,"Reverser","dh4_lever_reverser",new Vector3(-.54f,2.12f,9.48f),"reverser.CONTROL_EXT_IN",null,1,backwards,3);
        DH4(fit,"Horn","dh4_button_horn",new Vector3(-.9f,2.08f,9.72f),"hornControl.EXT_IN",null,14);
        fuses.starterControl=DH4(fit,"Engine start","dh4_button_starter",new Vector3(-1.18f,2.3f,9.95f),"de.IGNITION_EXT_IN",null,26);
        controlReader.fuelCutoff=DH4(fit,"Engine stop","dh4_button_engine_stop",new Vector3(-1.18f,2.42f,9.95f),"de.EMERGENCY_ENGINE_OFF_EXT_IN",null,27);
        fuses.electricsFuse=DH4(fit,"Electrics","dh4_switch_electrics",new Vector3(-1.13f,1.96f,9.47f),null,"fusebox.ELECTRONICS_MAIN",30);
        fuses.starterFuse=DH4(fit,"Starter fuse","dh4_switch_starter",new Vector3(-1.13f,1.84f,9.47f),null,"fusebox.ENGINE_STARTER",28);
        BoxVisual(fit,"Auxiliary brake pedestal",new Vector3(-.80f,2.09f,9.47f),new Vector3(.10f,.06f,.10f),deskMaterial);
        var independent=DH4(fit,"Aux independent brake","dh4_lever_ind_brake",new Vector3(-.80f,2.13f,9.47f),"indBrake.EXT_IN",null,3,false,8).GetComponent<LeverProxy>();
        // Fit the grip to the native handle. Keeping it on the handle's left end
        // clears the open partition-door plane.
        var independentArea=independent.nonVrStaticInteractionArea.GetComponent<BoxCollider>();
        independentArea.size=new Vector3(.14f,.14f,.14f); independent.OnValidate();
        controlReader.cabLight=DH4(fit,"Cab light","dh4_switch_cab_lights",new Vector3(-1.2f,2.57f,9.97f),"cabLight.EXT_IN",null,12);
        controlReader.headlightsFront=DH4(fit,"Headlights front","dh4_switch_headlights_F",new Vector3(-1.08f,2.57f,9.97f),"headlightsControlFront.EXT_IN",null,10);
        controlReader.headlightsRear=DH4(fit,"Headlights rear","dh4_switch_headlights_R",new Vector3(-.94f,2.57f,9.97f),"headlightsControlRear.EXT_IN",null,11);
        DH4(fit,"Sander","dh4_switch_sand",new Vector3(-.85f,2.1f,9.75f),"sander.CONTROL_EXT_IN",null,13);
        controlReader.wipers=DH4(fit,"Wipers","dh4_switch_wipers",new Vector3(-1.08f,2.1f,9.75f),"wipers.EXT_IN",null,16);
        controlReader.bell=DH4(fit,"Bell","dh4_switch_bell",new Vector3(-.72f,2.1f,9.75f),"bellControl.EXT_IN",null,15);
        Rotary(fit,"Aux brake cutout","rotary_starter",new Vector3(-.49f,1.53f,9.47f),"brakeCutout.EXT_IN",5);
        // Individual native atlas regions avoid unused printed instruments. Larger
        // faces and matched needle scales keep the useful DV readings clear.
        var gauges=Child(fit,"DVGaugeCluster",Vector3.zero);
        indicatorReader.speed=DonorGauge(gauges,"Speed","needle_speedometer (213)",new Vector3(-.52f,2.39f,9.91f),.16f,"speed","traction.WHEEL_SPEED_KMH_EXT_IN",null);
        indicatorReader.engineRpm=DonorGauge(gauges,"RPM","needle_rpm (174)",new Vector3(-.79f,2.39f,9.91f),.14f,"rpm","de.RPM",null);
        indicatorReader.brakePipe=DonorGauge(gauges,"Brake pipe","needle_brake_pipe",new Vector3(-1f,2.39f,9.91f),.10f,"brake",null,"CCL.Types.Proxies.Indicators.IndicatorBrakePipeReaderProxy");
        indicatorReader.brakeCylinder=DonorGauge(gauges,"Brake cylinder","needle_brake_pipe",new Vector3(-1f,2.39f,9.91f),.10f,"brake",null,"CCL.Types.Proxies.Indicators.IndicatorBrakeCylinderReaderProxy");
        indicatorReader.mainReservoir=DonorGauge(gauges,"Reservoir","needle_brake_pipe",new Vector3(-1.14f,2.39f,9.91f),.10f,"reservoir",null,"CCL.Types.Proxies.Indicators.IndicatorBrakeReservoirReaderProxy");
        indicatorReader.oilTemp=SimpleGauge(fit,"Aux coolant",new Vector3(-1.16f,2.17f,9.91f),.085f,"temperature","coolant.TEMPERATURE");
        indicatorReader.turbineRpmMeter=SimpleGauge(fit,"Aux turbine",new Vector3(-1.03f,2.17f,9.91f),.09f,"rpm","dmuTurbineSpeed.OUT");
        indicatorReader.fuel=SimpleGauge(fit,"Fuel",new Vector3(-.86f,2.17f,9.91f),.075f,"fuel","fuel.NORMALIZED");
        indicatorReader.oil=SimpleGauge(fit,"Oil",new Vector3(-.73f,2.17f,9.91f),.075f,"oil","oil.NORMALIZED");
        indicatorReader.sand=SimpleGauge(fit,"Sand",new Vector3(-.60f,2.17f,9.91f),.075f,"sand","sand.NORMALIZED");
        Class150Cab.Build(fit,id);
        Class150DeskSupport.Configure(template,interior,Output,id);
        Class150VehicleSystems.ConfigureResourceIndicators(interior,template);
        Class150VehicleSystems.ConfigureCabHeadlightControls(interior,backwards);
        ValidateBrakeWiring(template,interior);
        ValidateControlsAndWrite(interior,id);
        ValidateNativeComponents(interior); string path=folder+"/"+id+"_interior.prefab"; PrefabUtility.SaveAsPrefabAsset(interior,path); Object.DestroyImmediate(interior);
        return AssetDatabase.LoadAssetAtPath<GameObject>(path);
    }

    // Native LeverBase/RotaryBase already multiply this coefficient by the
    // SingleNotchAngle. A normalized 1/(notches-1) here divides the step twice.
    // Current installed DH4 uses magnitude 1 on all surveyed stepped controls.
    static float NotchScroll(int notches){ return 1f; }

    [Serializable] public class ControlFeelRecord
    {
        public string name,kind;
        public int notches;
        public bool invertDirection;
        public float minAngle,maxAngle,scrollCoefficient,scrollAnglePerTick;
        public float mass,drag,angularDrag,blockDrag,blockAngularDrag,spring,damper,scrollSpring;
    }
    [Serializable] public class ControlFeelReport
    {
        public string carId,method;
        public bool gameplayValidated;
        public ControlFeelRecord[] controls;
    }
    static void ValidateBrakeWiring(GameObject exterior,GameObject interior)
    {
        const string command="hydroDynamicBrake.EXT_IN";
        var sim=exterior.transform.Find("[sim]");
        var controller=sim.GetComponentsInChildren<OverridableControlProxy>(true)
            .Single(c=>c.ControlType==OverridableControlType.DynamicBrake);
        var graph=sim.GetComponent<SimConnectionsDefinitionProxy>();
        var transmission=sim.GetComponentInChildren<HydraulicTransmissionDefinitionProxy>(true);
        var brake=interior.transform.Find("DriverCab/C_Dynamic brake");
        if(controller.portId!=command || brake.GetComponent<InteractablePortFeederProxy>().portId!=command
            || brake.GetComponent<MouseScrollKeyboardInputProxy>().scrollAction.name!="DynamicBrakeIncremental"
            || brake.GetComponent<AnalogSetValueJoystickInputProxy>().action.name!="DynamicBrakeAbsolute"
            || !graph.portReferenceConnections.Any(p=>p.portReferenceId=="dmuRetarder.A"&&p.portId==command)
            || !graph.portReferenceConnections.Any(p=>p.portReferenceId=="fluidCoupler.HYDRODYNAMIC_BRAKE"&&p.portId=="dmuRetarder.MUL_OUT")
            || !graph.portReferenceConnections.Any(p=>p.portReferenceId=="fluidCoupler.THROTTLE"&&p.portId=="throttle.EXT_IN")
            || !graph.portReferenceConnections.Any(p=>p.portReferenceId=="fluidCoupler.OUTPUT_SHAFT_RPM"&&p.portId=="dmuShaftSpeed.MUL_OUT")
            || !graph.portReferenceConnections.Any(p=>p.portReferenceId=="de.THROTTLE"&&p.portId=="dmuFuelling.OUT")
            || transmission.hydroDynamicBrakeTorqueCapacity<=0
            || transmission.pumpRpmFillCurve.Evaluate(Class150Physics.IdleRpmAdaptation)<.1f)
            throw new InvalidOperationException("Dynamic brake requires the native cab, controller and transmission path.");
        if(interior.GetComponentInChildren<HandbrakeFeederProxy>(true))
            throw new InvalidOperationException("The handbrake belongs to external interactables.");
    }

    static void ValidateControlsAndWrite(GameObject interior,string id)
    {
        var records=new List<ControlFeelRecord>();
        foreach(var lever in interior.GetComponentsInChildren<LeverProxy>(true))
        {
            if(lever.notches<2 || Mathf.Abs(Mathf.Abs(lever.scrollWheelHoverScroll)-1f)>.00001f)
                throw new InvalidOperationException("Class150 stepped lever must move one native notch per scroll tick: "+lever.name);
            records.Add(new ControlFeelRecord { name=lever.name,kind="Lever",notches=lever.notches,invertDirection=lever.invertDirection,
                minAngle=lever.jointLimitMin,maxAngle=lever.jointLimitMax,scrollCoefficient=lever.scrollWheelHoverScroll,
                scrollAnglePerTick=(lever.jointLimitMax-lever.jointLimitMin)/(lever.notches-1)*lever.scrollWheelHoverScroll,
                mass=lever.rigidbodyMass,drag=lever.rigidbodyDrag,angularDrag=lever.rigidbodyAngularDrag,
                blockDrag=lever.blockDrag,blockAngularDrag=lever.blockAngularDrag,spring=lever.jointSpring,damper=lever.jointDamper,scrollSpring=lever.scrollWheelSpring });
        }
        foreach(var rotary in interior.GetComponentsInChildren<RotaryProxy>(true))
        {
            if(rotary.notches<2 || Mathf.Abs(Mathf.Abs(rotary.scrollWheelHoverScroll)-1f)>.00001f)
                throw new InvalidOperationException("Class150 stepped rotary must move one native notch per scroll tick: "+rotary.name);
            records.Add(new ControlFeelRecord { name=rotary.name,kind="Rotary",notches=rotary.notches,invertDirection=rotary.invertDirection,
                minAngle=rotary.jointLimitMin,maxAngle=rotary.jointLimitMax,scrollCoefficient=rotary.scrollWheelHoverScroll,
                scrollAnglePerTick=(rotary.jointLimitMax-rotary.jointLimitMin)/(rotary.notches-1)*rotary.scrollWheelHoverScroll,
                mass=rotary.rigidbodyMass,angularDrag=rotary.rigidbodyAngularDrag,blockAngularDrag=rotary.blockAngularDrag,spring=rotary.jointSpring,damper=rotary.jointDamper });
        }
        if(records.Count(x=>x.kind=="Lever")!=5) throw new InvalidOperationException("Expected five driving levers per cab");
        var report=new ControlFeelReport { carId=id,gameplayValidated=false,
            method="Current installed DH4 spec fields and native LeverBase/RotaryBase SingleNotchAngle multiplication; serialized authoring assertions, not an in-game input measurement.",controls=records.ToArray() };
        File.WriteAllText(Path.Combine(Output,id+"_controls.json"),JsonUtility.ToJson(report,true));
    }

    static GameObject DH4(Transform parent,string name,string meshName,Vector3 position,string port,string fuse,int input,bool flip=false,int notches=0)
    {
        var source=CabTemplate.controls.Single(x=>x.mesh!=null && x.mesh.name==meshName);
        var control=Child(parent,"C_"+name,position); control.localRotation=Q(source.rotation);
        ControlSpecProxy spec;
        if(source.kind=="Lever")
        {
            var lever=control.gameObject.AddComponent<LeverProxy>(); spec=lever;
            lever.jointAxis=V(source.axis); lever.jointLimitMin=source.min; lever.jointLimitMax=source.max;
            lever.notches=notches>0?notches:source.notches;
            bool throttle=meshName=="dh4_lever_throttle", reverser=meshName=="dh4_lever_reverser";
            // Measured from the current installed DH4 serialized specs, not the
            // ControlTemplate demo. Native drag/scroll direction also determines
            // NonVR GrabHandlerHingeJoint.invertFeedValueDirection.
            lever.invertDirection=reverser^flip;
            lever.scrollWheelHoverScroll=throttle?-1f:1f;
            lever.rigidbodyMass=30; lever.rigidbodyDrag=throttle?16f:reverser?3f:8f;
            lever.rigidbodyAngularDrag=0; lever.blockDrag=90; lever.blockAngularDrag=1150;
            lever.jointSpring=reverser?20f:100f; lever.jointDamper=throttle?0f:reverser?.5f:10f;
            lever.scrollWheelSpring=throttle||meshName=="dh4_lever_dynamic_brake"?100f:reverser?20f:50f;
        }
        else if(source.kind=="Rotary")
        {
            var rotary=control.gameObject.AddComponent<RotaryProxy>(); spec=rotary;
            rotary.jointAxis=V(source.axis); rotary.jointLimitMin=source.min; rotary.jointLimitMax=source.max;
            rotary.notches=source.notches; rotary.scrollWheelHoverScroll=NotchScroll(rotary.notches);
            rotary.rigidbodyMass=1; rotary.rigidbodyAngularDrag=1; rotary.blockAngularDrag=1150;
            rotary.jointSpring=.2f; rotary.jointDamper=.00275f;
        }
        else if(source.kind=="ToggleSwitch")
        {
            var toggle=control.gameObject.AddComponent<ToggleSwitchProxy>(); spec=toggle;
            toggle.jointAxis=V(source.axis); toggle.jointLimitMin=source.min; toggle.jointLimitMax=source.max;
        }
        else if(source.kind=="Button")
        {
            var button=control.gameObject.AddComponent<ButtonProxy>(); spec=button;
            button.createRigidbody=source.createRigidbody; button.useJoints=source.useJoints;
            button.pushStrength=source.pushStrength; button.linearLimit=source.linearLimit; button.pushLocalOffset=V(source.pushLocalOffset);
            button.isToggle=source.isToggle; button.isTogglingBack=source.isTogglingBack;
        }
        else throw new InvalidOperationException("Unsupported DH4 control "+source.kind);
        var visual=Child(control,"DH4 "+name+" model",V(source.mesh.position)); visual.localRotation=Q(source.mesh.rotation); visual.localScale=V(source.mesh.scale);
        StockMesh(visual.gameObject,source.mesh.name,source.mesh.material);
        Vector3 grip=source.grip!=null?V(source.grip):Vector3.zero;
        Interact(control,spec,port,grip,Vector3.one*.14f);
        foreach(var collider in spec.colliderGameObjects) Object.DestroyImmediate(collider);
        var colliders=new List<GameObject>();
        foreach(var shape in source.colliders)
        {
            var c=Child(control,"DH4 physical grip",V(shape.position)); c.localRotation=Q(shape.rotation); c.gameObject.layer=13;
            if(shape.kind=="BoxCollider") Box(c,V(shape.center),V(shape.size));
            else if(shape.kind=="CapsuleCollider") { var capsule=c.gameObject.AddComponent<CapsuleCollider>(); capsule.center=V(shape.center); capsule.radius=shape.radius; capsule.height=shape.height; capsule.direction=shape.direction; }
            else { var sphere=c.gameObject.AddComponent<SphereCollider>(); sphere.center=V(shape.center); sphere.radius=shape.radius; }
            colliders.Add(c.gameObject);
        }
        spec.colliderGameObjects=colliders.ToArray();
        var l=spec as LeverProxy; if(l) l.interactionPoint=Child(control,"Physical lever grip",grip);
        if(fuse!=null) control.gameObject.AddComponent<InteractableFuseFeederProxy>().fuseId=fuse;
        if(source.kind=="Button" && input==14)
        {
            // CCL's wizard omits a horn Toggle mapping, but the installed DH4
            // uses ButtonUseKeyboardInput with HornIncremental. Match it exactly.
            var keyboard=control.gameObject.AddComponent<ButtonUseKeyboardInputProxy>();
            keyboard.useAction=new AKeyboardInputProxy.ActionReference("HornIncremental"); keyboard.OnValidate();
        }
        else AddInput(control.gameObject,input,source.kind=="Button"?1:0,true,flip);
        if(flip) foreach(var analog in control.GetComponents<Component>().Where(c=>c.GetType().Name=="AnalogSetValueJoystickInputProxy").ToArray()) Object.DestroyImmediate(analog);
        spec.OnValidate(); return control.gameObject;
    }

    static Quaternion Q(float[] values) { return new Quaternion(values[0],values[1],values[2],values[3]); }

    static GameObject Lever(Transform parent,string name,string mesh,Vector3 position,string port,int input,int notches,bool flip)
    {
        var control=Child(parent,"C_"+name,position); var lever=control.gameObject.AddComponent<LeverProxy>();
        // Native DE2 brake joints use Z under an X=-90 degree control frame.
        // Baking that frame into the donor visual maps their axis to local +Y.
        lever.jointAxis=mesh=="lever_train_brake"||mesh=="lever_independent_brake"?Vector3.up:Vector3.right;
        lever.jointLimitMin=-35; lever.jointLimitMax=35; lever.notches=notches; lever.invertDirection=flip;
        lever.rigidbodyMass=30; lever.rigidbodyDrag=15; lever.jointSpring=100; lever.jointDamper=0; lever.scrollWheelHoverScroll=NotchScroll(lever.notches);
        var visual=Child(control,"DE2 "+name+" model",Vector3.zero); bool brakeMesh=mesh=="lever_train_brake"||mesh=="lever_independent_brake";
        visual.localRotation=Quaternion.Euler(-90,brakeMesh?0:-90,0);
        StockMesh(visual.gameObject,mesh,mesh=="lever_train_brake"||mesh=="lever_independent_brake"?"LocoDE2_InteriorCab":"LocoDE2_Interior");
        Vector3 grip;
        switch(mesh)
        {
            case "lever_train_brake": grip=new Vector3(-.0627f,.0245f,-.0003f); break;
            case "lever_independent_brake": grip=new Vector3(-.0618f,.0162f,0); break;
            case "lever_throttle (580)": grip=new Vector3(-.0004f,.2254f,-.0011f); break;
            case "lever_reverser (465)": grip=new Vector3(.0614f,.0819f,0); break;
            case "lever_horn (391)": grip=new Vector3(0,.0562f,0); break;
            default: throw new InvalidOperationException("No verified native lever grip: "+mesh);
        }
        Interact(control,lever,port,grip,Vector3.one*.10f);
        FitNativeLeverCollider(lever,mesh,visual.localRotation);
        lever.interactionPoint=Child(control,"Physical lever grip",grip); lever.OnValidate(); AddInput(control.gameObject,input,0,false,flip);
        // CCL's absolute joystick input does not honour ActionReference.Multiplier.
        // Keep the correctly inverted pointer/keyboard control in the rear cab.
        if (flip)
            foreach (var absoluteInput in control.GetComponents<Component>().Where(c=>c.GetType().Name=="AnalogSetValueJoystickInputProxy").ToArray()) Object.DestroyImmediate(absoluteInput);
        Label(parent,name,position+new Vector3(0,-.09f,.12f));
        return control.gameObject;
    }
    static void FitNativeLeverCollider(LeverProxy lever,string mesh,Quaternion bake)
    {
        // Numeric native capsule dimensions/frames, measured from the installed
        // DE2 control specs. Slim physical capsules prevent adjacent handles from
        // colliding; the separate non-VR area remains an accessible trigger box.
        Vector3 position=Vector3.zero,centre=Vector3.zero; Quaternion rotation=Quaternion.identity;
        float radius,height;
        switch(mesh)
        {
            case "lever_train_brake": position=new Vector3(0,0,.0245f); rotation=Quaternion.Euler(0,-90,0); centre=new Vector3(0,0,.07f); radius=.014f; height=.22f; break;
            case "lever_independent_brake": position=new Vector3(0,0,.016f); rotation=Quaternion.Euler(0,-90,0); centre=new Vector3(0,0,.07f); radius=.014f; height=.24f; break;
            case "lever_throttle (580)": centre=new Vector3(0,0,.18f); radius=.015f; height=.14f; break;
            case "lever_reverser (465)": position=new Vector3(-.0012f,.052f,.0535f); rotation=new Quaternion(-.17774016f,0,0,.98407745f); radius=.02f; height=.10f; break;
            case "lever_horn (391)": position=new Vector3(0,0,.0013f); centre=new Vector3(0,0,.045f); radius=.012f; height=.065f; break;
            default: throw new InvalidOperationException("No native collider frame: "+mesh);
        }
        var colliderObject=lever.colliderGameObjects.Single(); Object.DestroyImmediate(colliderObject.GetComponent<BoxCollider>());
        colliderObject.transform.localPosition=bake*position; colliderObject.transform.localRotation=bake*rotation;
        var capsule=colliderObject.AddComponent<CapsuleCollider>(); capsule.direction=2; capsule.center=centre; capsule.radius=radius; capsule.height=height;
    }
    static GameObject Rotary(Transform parent,string name,string mesh,Vector3 position,string port,int input)
    {
        var control=Child(parent,"C_"+name,position); var rotary=control.gameObject.AddComponent<RotaryProxy>();
        rotary.jointAxis=Vector3.forward; rotary.jointLimitMin=-65; rotary.jointLimitMax=65; rotary.notches=port=="brakeCutout.EXT_IN"?2:name.StartsWith("Headlights")?6:3; rotary.scrollWheelHoverScroll=NotchScroll(rotary.notches);
        var visual=Child(control,"model",Vector3.zero); visual.localRotation=Quaternion.Euler(90,0,0); StockMesh(visual.gameObject,mesh,"LocoDE2_Interior");
        Interact(control,rotary,port,Vector3.zero,new Vector3(.08f,.08f,.08f)); AddInput(control.gameObject,input,0,true,false); Label(parent,name,position+new Vector3(0,-.065f,-.03f)); return control.gameObject;
    }
    static GameObject Switch(Transform parent,string name,string mesh,Vector3 position,string port,string fuse,int input)
    {
        var control=Child(parent,"C_"+name,position); var toggle=control.gameObject.AddComponent<ToggleSwitchProxy>();
        toggle.jointAxis=Vector3.right; toggle.jointLimitMin=-25; toggle.jointLimitMax=25;
        var visual=Child(control,"model",Vector3.zero); StockMesh(visual.gameObject,mesh,"LocoDE2_Interior");
        Interact(control,toggle,port,Vector3.zero,new Vector3(.06f,.07f,.05f));
        if(fuse!=null) control.gameObject.AddComponent<InteractableFuseFeederProxy>().fuseId=fuse;
        AddInput(control.gameObject,input,4,false,false); Label(parent,name,position+new Vector3(0,-.06f,-.025f)); return control.gameObject;
    }
    static GameObject Button(Transform parent,string name,Vector3 position,string port,int input)
    {
        var control=Child(parent,"C_"+name,position); var button=control.gameObject.AddComponent<ButtonProxy>(); button.createRigidbody=false; button.useJoints=false; button.pushLocalOffset=Vector3.zero;
        var visual=Child(control,"model",Vector3.zero); visual.localRotation=Quaternion.Euler(90,0,0); StockMesh(visual.gameObject,"button_emergency_off","LocoDE2_Interior");
        Interact(control,button,port,Vector3.zero,new Vector3(.06f,.06f,.04f)); AddInput(control.gameObject,input,1,false,false); Label(parent,name,position+new Vector3(0,-.06f,-.02f)); return control.gameObject;
    }
    static void Interact(Transform control,ControlSpecProxy spec,string port,Vector3 centre,Vector3 size)
    {
        var col=Child(control,"collider",Vector3.zero); Box(col,centre,size); col.gameObject.layer=13;
        spec.colliderGameObjects=new[]{col.gameObject};
        var ia=Child(control,"IA_"+control.name,Vector3.zero); Box(ia,centre,Vector3.Max(size,Vector3.one*.1f)).isTrigger=true;
        control.gameObject.layer=13;
        var area=ia.gameObject.AddComponent<StaticInteractionAreaProxy>(); ia.gameObject.SetActive(false); spec.nonVrStaticInteractionArea=area;
        ia.SetParent(control.parent,true);
        var lever=spec as LeverProxy; if(lever) lever.interactionPoint=col;
        if(port!=null) control.gameObject.AddComponent<InteractablePortFeederProxy>().portId=port;
        spec.OnValidate();
    }

    static IndicatorGaugeProxy DonorGauge(Transform parent,string name,string mesh,Vector3 position,float diameter,string role,string port,string brakeReader)
    {
        var holder=Child(parent,"I_"+name,position); holder.localRotation=Quaternion.Euler(-65,0,0);
        if(name!="Brake cylinder") Class150GaugeLayout.CreateDialFace(holder,role,diameter,Generated);
        var needle=Child(holder,"needle",name=="Brake cylinder"?new Vector3(0,.003f,0):Vector3.zero); var visual=Child(needle,"model",Vector3.zero); visual.localRotation=Quaternion.Euler(0,90,0);
        visual.localScale=Vector3.one*Class150GaugeLayout.NeedleScale(mesh,diameter);
        StockMesh(visual.gameObject,mesh,name=="Brake cylinder"?"NeedleRed":"LocoDE2_Gauges");
        var indicator=holder.gameObject.AddComponent<IndicatorGaugeProxy>(); indicator.needle=needle; Class150GaugeLayout.ApplyCalibration(indicator,role);
        if(port!=null) { var reader=holder.gameObject.AddComponent<IndicatorPortReaderProxy>(); reader.portId=port; reader.fuseId="fusebox.ELECTRONICS_MAIN"; reader.useAbsoluteValue=true; }
        else Add(holder.gameObject,brakeReader); return indicator;
    }
    static IndicatorGaugeProxy SimpleGauge(Transform parent,string name,Vector3 pos,float diameter,string role,string port)
    {
        var holder=Child(parent,"I_"+name,pos); holder.localRotation=Quaternion.Euler(-65,0,0); Class150GaugeLayout.CreateDialFace(holder,role,diameter,Generated);
        var needle=Child(holder,"needle",Vector3.zero); string mesh=role=="rpm"||role=="temperature"?"needle_rpm (174)":"needle_brake_pipe";
        var visual=Child(needle,"model",Vector3.zero); visual.localRotation=Quaternion.Euler(0,90,0); visual.localScale=Vector3.one*Class150GaugeLayout.NeedleScale(mesh,diameter); StockMesh(visual.gameObject,mesh,"LocoDE2_Gauges");
        var gauge=holder.gameObject.AddComponent<IndicatorGaugeProxy>(); gauge.needle=needle; Class150GaugeLayout.ApplyCalibration(gauge,role);
        var reader=holder.gameObject.AddComponent<IndicatorPortReaderProxy>(); reader.portId=port; reader.fuseId="fusebox.ELECTRONICS_MAIN";
        Label(parent,name,pos+new Vector3(0,-.035f,-.01f)); return gauge;
    }

    static void BuildDoors(Transform body,Transform sim,string car,Transform doorFrame)
    {
        var extra=Class150PassengerDoors.Prepare(body,car,Generated,true);
        var records=(Art.doors ?? new DoorRecord[0]).Where(d=>d.car==car).Concat(extra).ToArray();
        // The separation above only opens the doorways. Everything it cut away,
        // and the old surrounds, screens and cab-end room, gives way to
        // purpose-made parts; seals are finished on the source body that stays.
        Class150Rebuild.Begin(SourceMaterials);
        Class150Rebuild.RemoveOldLeaves(body,records);
        Class150SealPolish.Configure(body,car,Generated,Output);
        Class150Rebuild.ClearSource(body,car);
        Class150BodyPolish.Apply(body,car);
        foreach(var door in records)
        {
            Class150Access.ConfigureDoorRecord(door);
            var leaves=Class150Rebuild.FitLeaf(body,door);
            var motion=Class150Access.CreateClickDoor(doorFrame,sim,door);
            foreach(var leaf in leaves)
            {
                leaf.SetParent(motion,true);
                if(leaf.localPosition.sqrMagnitude>.000001f)throw new InvalidOperationException("Door origin mismatch "+leaf.name+" "+leaf.localPosition);
            }
            Class150Access.FinishClickDoor(motion,door);
            foreach(float phase in new[]{0f,.25f,.5f,.75f,1f})Class150Access.PreviewClickPose(motion.parent,phase);
            Class150Access.PreviewClickPose(motion.parent,0);
            BuiltDoors.Add(door);Line("One-click "+door.motion+" door "+Class150Access.DoorName(door));
        }
        Class150Rebuild.FitFixedParts(body,car);
        Class150Rebuild.WriteReport(Output,car);
        Class150Access.FinalizeClickGroups(doorFrame,records);
    }
    static void AddBackFaces(Transform leaf,string name)
    {
        var filter=leaf.GetComponent<MeshFilter>(); if(!filter || !filter.sharedMesh) throw new InvalidOperationException("Source mesh missing: "+leaf.name);
        var source=filter.sharedMesh; int count=source.vertexCount;
        var mesh=new Mesh(); mesh.name=name+"_two_sided"; mesh.indexFormat=count>65535?UnityEngine.Rendering.IndexFormat.UInt32:UnityEngine.Rendering.IndexFormat.UInt16;
        mesh.vertices=source.vertices;
        var normals=source.normals; if(normals.Length==count) mesh.normals=normals.Select(n=>-n).ToArray();
        if(source.uv.Length==count) mesh.uv=source.uv;
        mesh.subMeshCount=source.subMeshCount;
        for(int sub=0;sub<source.subMeshCount;sub++)
        {
            var front=source.GetTriangles(sub); var back=new int[front.Length];
            for(int i=0;i<front.Length;i+=3) { back[i]=front[i]; back[i+1]=front[i+2]; back[i+2]=front[i+1]; }
            mesh.SetTriangles(back,sub);
        }
        if(mesh.normals.Length!=mesh.vertexCount) mesh.RecalculateNormals(); mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh,Generated+"/"+mesh.name+".asset");
        // Keep the original exterior as the shadow caster. Reversed normals on
        // coincident shadow-casting faces caused visible normal-bias acne.
        var inside=Child(leaf,leaf.name+"_inside",Vector3.zero);
        inside.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
        var renderer=inside.gameObject.AddComponent<MeshRenderer>(); renderer.sharedMaterials=leaf.GetComponent<MeshRenderer>().sharedMaterials;
        renderer.receiveShadows=false;
        renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    static void BuildLights(GameObject root,Transform body,bool backwards)
    {
        Class150VehicleSystems.ConfigureExteriorLights(root,body,backwards);
        // Same arrangement as every stock locomotive: the lamp is saved
        // inactive under [cab lights]. The game's controller only turns off a
        // lamp that it turned on itself, so a lamp saved active stayed lit until
        // the fuse was toggled. The distance optimiser re-enables whatever it is
        // given, so it takes the parent and never the lamp. The controller adds
        // ItemLight before the inactive lamp first wakes; no proxy is needed.
        var cabLights=Child(body,"[cab lights]",Vector3.zero).gameObject;
        var lamp=Child(cabLights.transform,"CabLight",new Vector3(.78f,3.18f,9.4f)).gameObject.AddComponent<Light>(); lamp.type=LightType.Point; lamp.range=3; lamp.intensity=.75f; lamp.color=new Color(1,.91f,.78f);lamp.shadows=LightShadows.None;
        Class150PassengerLighting.LitCover(lamp.transform,body,backwards?"b":"a");
        lamp.gameObject.SetActive(false);
        var cab=cabLights.AddComponent<CabLightsControllerProxy>(); cab.controlId="cabLight.EXT_IN"; cab.powerFuseId="fusebox.ELECTRONICS_MAIN"; cab.lights=new[]{lamp.gameObject};
        root.GetComponentInChildren<CarLightsOptimizerProxy>().cabLights=new[]{cabLights};
        Class150PassengerLighting.Configure(root,body);
        Line("Native headlight modes/emissive lenses/glare/beams aligned to measured outward Class150 fixtures; right-hand cab illumination wired.");
    }

    public const float WiperSweepDegrees=45f;

    static void BuildWipers(GameObject root,Transform body,string car)
    {
        var source=body.GetComponentsInChildren<MeshFilter>(true).SingleOrDefault(x=>x.name=="LOD0_"+car+"_WindscreenWipers");
        if(!source) { Line("Wiper source mesh missing; motion cannot be authored"); return; }
        var controller=root.AddComponent<WiperControllerProxy>(); controller.speeds=new[]{0f,1f,2f}; controller.timeBetweenWipes=new[]{0f,1f,.1f};
        var drivers=new List<WiperDriverProxy>(); var mesh=source.sharedMesh;
        foreach(float sign in new[]{-1f,1f})
        {
            string side=sign<0?"Left":"Right";
            // Fit the axis through the two rings of the modelled upper spindle.
            var pivot=Child(body,"Wiper_"+side,new Vector3(sign*.855704f,3.163774f,10.290217f));
            pivot.localRotation=Quaternion.LookRotation(new Vector3(-sign*.002174f,-.033552f,.999435f),Vector3.up);
            var bodyToRotor=Quaternion.Inverse(pivot.localRotation);
            var visual=Child(pivot,"LOD0_"+car+"_Wiper"+side,Vector3.zero);
            var vertices=new List<Vector3>(); var normals=new List<Vector3>(); var uv=new List<Vector2>(); var remap=new Dictionary<int,int>();
            var split=new Mesh(); split.name=car+"_Wiper_"+side; split.subMeshCount=mesh.subMeshCount;
            var submeshes=new List<int[]>(); var originalVertices=mesh.vertices; var originalNormals=mesh.normals; var originalUV=mesh.uv;
            for(int sub=0;sub<mesh.subMeshCount;sub++)
            {
                var indices=new List<int>(); var triangles=mesh.GetTriangles(sub);
                for(int i=0;i<triangles.Length;i+=3)
                {
                    Vector3 centre=Vector3.zero; for(int v=0;v<3;v++) centre+=body.InverseTransformPoint(source.transform.TransformPoint(originalVertices[triangles[i+v]]));
                    if(centre.x*sign<=0) continue;
                    for(int v=0;v<3;v++)
                    {
                        int original=triangles[i+v],mapped;
                        if(!remap.TryGetValue(original,out mapped))
                        {
                            mapped=vertices.Count; remap[original]=mapped;
                            var point=body.InverseTransformPoint(source.transform.TransformPoint(originalVertices[original]));
                            var normal=originalNormals.Length==originalVertices.Length
                                ?body.InverseTransformDirection(source.transform.TransformDirection(originalNormals[original])):Vector3.forward;
                            vertices.Add(bodyToRotor*(point-pivot.localPosition));
                            normals.Add(bodyToRotor*normal);
                            uv.Add(originalUV.Length==originalVertices.Length?originalUV[original]:Vector2.zero);
                        }
                        indices.Add(mapped);
                    }
                }
                submeshes.Add(indices.ToArray());
            }
            split.SetVertices(vertices); split.SetNormals(normals); split.SetUVs(0,uv); for(int sub=0;sub<submeshes.Count;sub++) split.SetTriangles(submeshes[sub],sub); split.RecalculateBounds();
            AssetDatabase.CreateAsset(split,Generated+"/"+split.name+".asset"); visual.gameObject.AddComponent<MeshFilter>().sharedMesh=split; visual.gameObject.AddComponent<MeshRenderer>().sharedMaterials=source.GetComponent<Renderer>().sharedMaterials;
            var wiper=pivot.gameObject.AddComponent<WiperProxy>();
            wiper.start=Child(pivot,"Blade start",bodyToRotor*(new Vector3(sign*.929f,3.010f,10.271f)-pivot.localPosition));
            wiper.end=Child(pivot,"Blade end",bodyToRotor*(new Vector3(sign*1.109f,2.622f,10.271f)-pivot.localPosition));
            // DV evaluates the sweep relative to the driver's transform every
            // physics tick. Keep that reference fixed, independent of the rotor.
            var motor=Child(body,"Wiper motor "+side,pivot.localPosition);
            motor.localRotation=pivot.localRotation;
            var driver=motor.gameObject.AddComponent<RotaryWiperDriverProxy>();
            driver.wiper=wiper;
            driver.rotationaryTransforms=new[]{pivot};
            // With the upper pivot, the parked blades hang down and outboard.
            // Sweep them inward across their respective panes.
            driver.maxAngle=-sign*WiperSweepDegrees;
            drivers.Add(driver);
            var audio=pivot.gameObject.AddComponent<SimpleWiperAudio>(); audio.Type=SimpleWiperAudio.WiperType.Electric; audio.wiperController=controller; audio.driver=driver; audio.pitchMultiplierValues=new[]{0f,1f,1.2f};
        }
        controller.wiperDrivers=drivers.ToArray();
        var input=root.AddComponent<WipersSimControlInputProxy>(); input.controlId="wipers.EXT_IN"; input.powerFuseId="fusebox.ELECTRONICS_MAIN"; input.wiperController=controller;
        Object.DestroyImmediate(source.gameObject); Line("Wipers use fixed native motor references at the upper spindles and mirrored 45-degree sweeps; native audio wired. Native rain panes configured during body finishing.");
    }

    static GameObject BuildExternalInteractables(string folder,string id,bool backwards)
    {
        string path=folder+"/"+id+"_interactables.prefab"; var root=PrefabUtility.LoadPrefabContents(path);
        foreach(var t in root.transform.Cast<Transform>().ToArray()) Object.DestroyImmediate(t.gameObject);
        // The stock DH4 handwheel uses a stepped lever on the wheel axis.
        // The native feeder then receives exact notch values, including zero.
        var hand=Child(root.transform,"C_Handbrake",CabPoint(backwards,new Vector3(1.065f,1.565f,-10.311f)));
        // End wall at -10.284 m. Seat the 29 mm deep hub 2 mm into the panel.
        hand.localRotation=Quaternion.Euler(0,backwards?0:180,0);
        var handbrakeSpec=CabTemplate.controls.Single(c=>c.name=="C handbrake");
        var hw=hand.gameObject.AddComponent<LeverProxy>();
        hw.jointAxis=V(handbrakeSpec.axis);
        hw.jointLimitMin=handbrakeSpec.min;
        hw.jointLimitMax=handbrakeSpec.max;
        hw.notches=handbrakeSpec.notches;
        hw.useSteppedJoint=hw.steppedValueUpdate=true;
        hw.rigidbodyMass=200f;
        hw.rigidbodyDrag=1f;
        hw.jointDamper=10f;
        hw.scrollWheelHoverScroll=1f;
        hw.scrollWheelSpring=100f;
        var handMesh=Child(hand,"model",Vector3.zero); handMesh.localRotation=Quaternion.Euler(-90,0,0); StockMesh(handMesh.gameObject,"rotary_handwheel","LocoDE2_InteriorCab");
        Interact(hand,hw,null,new Vector3(0,0,.05f),new Vector3(.43f,.43f,.17f)); hand.gameObject.AddComponent<HandbrakeFeederProxy>(); AddInput(hand.gameObject,6,0,true,false);
        if(!hw.useSteppedJoint || !hw.steppedValueUpdate || !hand.GetComponent<HandbrakeFeederProxy>()
            || hand.GetComponent<MouseScrollKeyboardInputProxy>().scrollAction.name!="HandbrakeIncremental"
            || hand.GetComponent<ToggleValueKeyboardInputProxy>().useAction.name!="HandbrakeToggle")
            throw new InvalidOperationException("Handbrake requires native detents and the release input.");
        // CCL's [brake release] replacement supplies a dynamic 0.1kg jointed
        // stock button. It was seen oscillating without interaction.
        // Author the same supported native button/feeder and stock mesh references
        // using ButtonBase's non-jointed click animation, with bounded 12mm travel.
        // No new runtime code or proprietary mesh is exported. The exact solver
        // cause of the old oscillation has not been measured in the live game.
        var release=Child(root.transform,"Class150 brake cylinder release",CabPoint(backwards,new Vector3(.35f,1.015f,3.2f)));
        release.localRotation=Quaternion.Euler(0,backwards?270:90,0);
        var fixedPart=Child(release,"Stock release valve fixed body",Vector3.zero);
        StockMesh(fixedPart.gameObject,"BrakeCylinderRelease","TrainCarAccessories");
        var buttonRoot=Child(release,"C_Brake cylinder release",new Vector3(0,0,.8574f));
        var button=buttonRoot.gameObject.AddComponent<ButtonProxy>();
        button.createRigidbody=false; button.useJoints=false; button.pushLocalOffset=new Vector3(0,0,.012f);
        button.isToggle=false; button.isTogglingBack=false;
        var valve=Child(buttonRoot,"Stock release valve moving ring",Vector3.zero);
        StockMesh(valve.gameObject,"BrakeCylinderReleaseValve","TrainCarAccessories");
        Interact(buttonRoot,button,null,new Vector3(0,0,.125f),new Vector3(.05f,.18f,.21f));
        buttonRoot.gameObject.AddComponent<BrakeCylinderReleaseButtonFeederProxy>();
        var keyboard=buttonRoot.gameObject.AddComponent<ButtonUseKeyboardInputProxy>();
        keyboard.useAction=new AKeyboardInputProxy.ActionReference("ReleaseCyl"); keyboard.OnValidate();
        // Native model extends .8574+.210245m beyond the base. Centreward base
        // places its furthest ring at x1.417645m (1.429645m during a click), not
        // the old x2.387645m. Keep the stock native coordinate frame intact.
        Line(id+": non-jointed native brake-cylinder-release button; base x0.35/y1.015, ring outer x1.417645, click travel12mm; original live jitter solver cause unconfirmed.");
        ValidateNativeComponents(root); PrefabUtility.SaveAsPrefabAsset(root,path); PrefabUtility.UnloadPrefabContents(root); return AssetDatabase.LoadAssetAtPath<GameObject>(path);
    }
    static GameObject BuildAudio(string folder,string id,bool backwards)
    {
        var root=new GameObject(id+"_audio");
        Audio(root.transform,VanillaAudioSystem.DH4Engine,"de.RPM_NORMALIZED",null,new Vector3(0,.8f,0),2);
        Audio(root.transform,VanillaAudioSystem.DH4EnginePiston,"de.FUEL_CONSUMPTION_NORMALIZED","de.RPM_NORMALIZED",new Vector3(0,.8f,0),0);
        Audio(root.transform,VanillaAudioSystem.DH4EngineIgnition,"de.IGNITION_IN_PROGRESS",null,new Vector3(0,.8f,0),0);
        Audio(root.transform,VanillaAudioSystem.DH4FluidCoupler,"fluidCoupler.PUMP_TORQUE_NORMALIZED","fluidCoupler.TURBINE_RPM_NORMALIZED",new Vector3(0,.75f,2),0);
        Audio(root.transform,VanillaAudioSystem.DH4Compressor,"compressor.PRODUCTION_RATE_NORMALIZED",null,new Vector3(.8f,.7f,-2),0);
        Audio(root.transform,VanillaAudioSystem.DH4Horn,"horn.HORN",null,CabPoint(backwards,new Vector3(0,3.8f,9.8f)),0);
        Audio(root.transform,VanillaAudioSystem.DH4Bell,"bell.BELL_NORMALIZED",null,CabPoint(backwards,new Vector3(0,3.8f,9.1f)),0);
        Audio(root.transform,VanillaAudioSystem.SandFlow,"sander.SAND_FLOW",null,new Vector3(0,.6f,7),0);
        Class150NativeRepair.ConfigureAudio(root.transform,backwards);
        string path=folder+"/"+id+"_audio.prefab"; PrefabUtility.SaveAsPrefabAsset(root,path); Object.DestroyImmediate(root); return AssetDatabase.LoadAssetAtPath<GameObject>(path);
    }
    static void Audio(Transform parent,VanillaAudioSystem system,string port,string second,Vector3 pos,int positions)
    {
        var holder=Child(parent,system.ToString(),pos); var audio=holder.gameObject.AddComponent<CopyVanillaAudioSystem>(); audio.AudioSystem=system; audio.PortId1=port; audio.PortId2=second??"";
        audio.SourcePositions=Enumerable.Range(0,positions).Select(i=>Child(holder,"Source"+i,Vector3.zero)).ToArray();
    }

    static void BuildGangway()
    {
        string aPath=AssetDatabase.GetAssetPath(Pack.Cars[0].liveries[0].prefab);
        string bPath=AssetDatabase.GetAssetPath(Pack.Cars[1].liveries[0].prefab);
        var a=PrefabUtility.LoadPrefabContents(aPath); var b=PrefabUtility.LoadPrefabContents(bPath);
        try
        {
            var result=Class150Gangway.BuildPair(a,b,Generated,Output);
            FinishInterior(a,false); FinishInterior(b,true);
            PrefabUtility.SaveAsPrefabAsset(a,aPath); PrefabUtility.SaveAsPrefabAsset(b,bPath);
            Line("Native flexible gangway authored; "+result.PoseCount+" offline curve/compression poses passed. End door panels use native inward hinges.");
        }
        finally { PrefabUtility.UnloadPrefabContents(a); PrefabUtility.UnloadPrefabContents(b); }
    }

    static void FinishInterior(GameObject car,bool second)
    {
        // Coordinates in the already oriented walkable/items frames.
        foreach(var key in new[]{"[walkable]","[items]"})
        {
            var frame=car.transform.Find("[colliders]/"+key);
            void Wall(float x,float z,float width,float depth,float top=3.55f)
            {
                Box(frame,new Vector3(x,(FloorY+top)/2,z),new Vector3(width,top-FloorY,depth));
            }
            foreach(int side in new[]{-1,1})
            {
                foreach(float z in new[]{-4.4489f,-2.8240f,2.9071f,4.5489f})
                    Wall(side*.888f,z,.88f,.052f,2.265f);
                Wall(side*.866f,7.684f,.89f,.04f);
                Wall(side*.404f,9.507f,.026f,1.35f);
                Wall(side*.86f,10.19f,.92f,.04f);
                Wall(side*.9f,-10.21f,.86f,.04f);
            }
            Wall(-.86f,8.834f,.91f,.035f);
            Wall(.427f,8.862f,.052f,.05f);
            Wall(1.272f,8.862f,.072f,.05f);
            if(second)
            {
                Wall(-.97f,-7.27f,.68f,.04f);
                Wall(-.1f,-8.36f,.04f,1.32f);
                Wall(-.64f,-9.68f,.04f,.66f);
                foreach(var ends in new[]{new Vector4(-.64f,-9.35f,-.1f,-9.02f),new Vector4(-.63f,-7.27f,-.1f,-7.70f)})
                {
                    var start=new Vector3(ends.x,2.42f,ends.y);var end=new Vector3(ends.z,2.42f,ends.w);
                    var panel=Child(frame,"Angled partition",(start+end)/2);
                    panel.localRotation=Quaternion.LookRotation(end-start);
                    panel.gameObject.layer=key=="[walkable]"?11:(int)DVLayer.Train_Interior;
                    Box(panel,Vector3.zero,new Vector3(.04f,2.24f,(end-start).magnitude));
                }
            }
            frame.gameObject.SetActive(false);
        }
        car.transform.Find("[colliders]/[camera dampening]").gameObject.SetActive(false);

        CameraTriggerProxy Volume(Transform owner,string name)
        {
            var node=Child(owner,name,new Vector3(0,2.47f,0));
            var box=Box(node,Vector3.zero,new Vector3(2.68f,2.36f,20.42f));
            box.isTrigger=true;box.enabled=false;
            var trigger=node.gameObject.AddComponent<CameraTriggerProxy>();trigger.box=box;
            return trigger;
        }
        AddDryVolumes(car.transform,second);
        var rain=Volume(car.transform,"Glass rendering volume");
        rain.gameObject.AddComponent<CCL.Types.Proxies.VFX.WindowDropletsGrabPassProxy>().trigger=rain;

        // Marks the inside of the car for mods that look for it, as DV CAT does.
        // It reaches the middle of the gangway at each end, so a coupled train
        // is covered without a gap. Rain and sound have volumes of their own.
        var inside=Box(Child(car.transform,"[internal area]",new Vector3(0,2.47f,0)),Vector3.zero,new Vector3(2.68f,2.36f,21.4f));
        inside.isTrigger=true;inside.enabled=false;

        // DV's door-aware switcher only queries external interactables. These
        // doors live in persistent interior physics. Each native port slider
        // offsets just the disabled sampling box below the floor while open.
        // Stacking the offsets keeps it outside until the last opening seals.
        var parent=car.transform.Find("[persistent interior]");
        var doors=parent.Find("Class150Doors").GetComponentsInChildren<OpenableControlProxy>(true)
            .Where(d=>d.name!="C_DoorClick_CabPartition").OrderBy(d=>d.name).ToArray();
        if(doors.Length!=8)throw new InvalidOperationException("Exterior doorway count");
        foreach(var door in doors)
        {
            parent=Child(parent,"Audio seal "+door.name,Vector3.zero);
            var slider=parent.gameObject.AddComponent<IndicatorSliderProxy>();
            slider.pointer=parent;slider.startPosition=Vector3.zero;slider.endPosition=Vector3.down*4;
            slider.minValue=.02f;slider.maxValue=.08f;
            var input=door.GetComponent<InteractablePortFeederProxy>().portId;
            parent.gameObject.AddComponent<IndicatorPortReaderProxy>().portId=input.Replace(".EXT_IN",".CONTROL");
        }
        var audio=Volume(parent,"Enclosed car audio");
        audio.gameObject.AddComponent<InternalExternalSnapshotSwitcherProxy>().trigger=audio;
    }

    static void ValidatePair()
    {
        if(Pack.Cars.Length!=2) throw new InvalidOperationException("Complete A+B required");
        foreach(var type in Pack.Cars)
        {
            var livery=type.liveries.Single(); if(livery.TrainsetLiveries.Length!=2 || livery.MaxRepeatedSpawn!=2) throw new InvalidOperationException("Incomplete trainset or missing two-pair native repeat cap");
            var prefab=livery.prefab; var defs=prefab.GetComponentsInChildren<SimComponentDefinitionProxy>(true);
            var portIds=new HashSet<string>(defs.SelectMany(x=>x.ExposedPorts.Select(p=>x.GetFullPortId(p.ID))));
            foreach(var pref in livery.AllPrefabs.Concat(new[]{type.SimAudioPrefab}))
            {
                if(!pref) continue; ValidateNativeComponents(pref);
                foreach(var has in pref.GetComponentsInChildren<MonoBehaviour>(true).OfType<IHasPortIdFields>())
                    foreach(var field in has.ExposedPortIdFields) foreach(var port in field.AssignedIds ?? Enumerable.Empty<string>()) if(!portIds.Contains(port)) throw new InvalidOperationException(type.id+" unresolved port "+port);
            }
            Class150NativeRepair.ValidateVariant(livery,livery.id.EndsWith("_b",StringComparison.Ordinal));
            if(defs.OfType<ConfigurablePortDefinitionProxy>().Single(x=>x.ID=="poweredAxles").value!=2) throw new InvalidOperationException("DMU axle configuration mismatch");
            Line(type.id+": native references and DH4 bogie/two-powered-axle simulation configuration verified");
        }
        Line("Passenger Jobs: both variants declare complete A+B, maximum repeat2; native route fitting allows one or two complete pairs. Existing scoped helper preserves complete-pair radio spawning.");
    }
    static void ValidateNativeComponents(GameObject root)
    {
        foreach(var script in root.GetComponentsInChildren<MonoBehaviour>(true))
            if(!script || !script.GetType().Namespace.StartsWith("CCL.Types")) throw new InvalidOperationException("Non-native runtime component on "+root.name+": "+(script?script.GetType().FullName:"missing"));
        foreach(var grab in root.GetComponentsInChildren<MeshGrabberFilter>(true)) { string error; if(!grab.IsValid(out error)) throw new InvalidOperationException(error); }
        foreach(var grab in root.GetComponentsInChildren<MaterialGrabberRenderer>(true)) { string error; if(!grab.IsValid(out error)) throw new InvalidOperationException(error); grab.OnValidate(); }
    }
    public static void ExportReview(CustomCarPack pack) { Pack=pack; Output=Environment.GetEnvironmentVariable("CLASS150_BUILD_OUT"); Export(); }
    static void Export()
    {
        string mod=Output+"/dvrt_class150"; Directory.CreateDirectory(mod);
        var wizard=T("CCL.Creator.Wizards.ExportPackWizard");
        var dependencies=wizard.GetMethod("GetRequirements",BF).Invoke(null,new object[]{Pack});
        wizard.GetMethod("Export",BF).Invoke(null,new object[]{Pack,mod,dependencies});
        if(!File.Exists(mod+"/Info.json") || !Directory.GetFiles(mod,"*",SearchOption.TopDirectoryOnly).Any(x=>Path.GetFileName(x)!="Info.json")) throw new InvalidOperationException("CCL export did not produce pack + Info.json");
    }
    static void RenderPair()
    {
        var a=Object.Instantiate(Pack.Cars[0].liveries[0].prefab); var b=Object.Instantiate(Pack.Cars[1].liveries[0].prefab); b.transform.position=new Vector3(0,0,-HalfCoupler*2);
        RenderSettings.ambientLight=new Color(.7f,.7f,.7f); var sun=new GameObject("preview sun").AddComponent<Light>(); sun.type=LightType.Directional; sun.intensity=1.2f; sun.transform.rotation=Quaternion.Euler(45,-30,0);
        var camera=new GameObject("pair preview").AddComponent<Camera>(); camera.transform.position=new Vector3(28,12,25); camera.transform.LookAt(new Vector3(0,2,-HalfCoupler)); camera.orthographic=true; camera.orthographicSize=16;
        camera.backgroundColor=new Color(.13f,.17f,.21f); camera.clearFlags=CameraClearFlags.SolidColor;
        var rt=new RenderTexture(1800,1100,24); camera.targetTexture=rt; camera.Render(); RenderTexture.active=rt;
        var texture=new Texture2D(1800,1100,TextureFormat.RGB24,false); texture.ReadPixels(new Rect(0,0,1800,1100),0,0); texture.Apply(); File.WriteAllBytes(Output+"/pair-preview.png",texture.EncodeToPNG());
        RenderTexture.active=null; foreach(var obj in new Object[]{a,b,sun.gameObject,camera.gameObject,rt,texture}) Object.DestroyImmediate(obj);
        Line("Rendered complete A+B preview. Runtime donor meshes resolve in-game and are absent from this editor image.");
    }

    static void StockMesh(GameObject go,string mesh,string material)
    {
        var filter=go.AddComponent<MeshFilter>(); var renderer=go.AddComponent<MeshRenderer>(); renderer.sharedMaterial=Placeholder;
        var grab=go.AddComponent<MeshGrabberFilter>(); grab.Filter=filter; grab.ReplacementName=mesh;
        var mat=go.AddComponent<MaterialGrabberRenderer>(); mat.RenderersToAffect=new Renderer[]{renderer}; mat.Replacements=new[]{new MaterialGrabberRenderer.IndexToName{RendererIndex=0,ReplacementName=material}}; mat.OnValidate();
    }
    static void Label(Transform parent,string text,Vector3 position)
    { /* Labels are part of the printed desk plates. */ }
    static Material MaterialAsset(string name,Color color) { var mat=new Material(Shader.Find("Standard")); mat.name=name; mat.color=color; AssetDatabase.CreateAsset(mat,Generated+"/"+name+".mat"); return mat; }
    static void BoxVisual(Transform parent,string name,Vector3 position,Vector3 size,Material material)
    { var obj=GameObject.CreatePrimitive(PrimitiveType.Cube); obj.name=name; obj.transform.SetParent(parent,false); obj.transform.localPosition=position; obj.transform.localScale=size; Object.DestroyImmediate(obj.GetComponent<Collider>()); obj.GetComponent<Renderer>().sharedMaterial=material; Class150SurfaceMaterials.MapBoxUV(obj.transform,size); }
    // Native cabin dry volumes (DH4, DE2, DE6, DM3, S060, S282) are cab sized:
    // CabinDryVolume scales its edge fade by the camera's position as a
    // fraction of the box, so the Test19-23 single 20.48 m box left the cabs
    // and floors in the fade band (wet). One volume per compartment instead:
    // cab, cab-end vestibule and five saloon bays split at the door screens,
    // overlapping 0.1 m. Each has DH4's distance .1, inside fade .03 and the
    // DH4 DrySubVolume (relative position and scale). The outside fade is .06
    // rather than DH4's .3: these boxes sit inside the body shell, and the
    // bays seen across the open saloon must stay dry when the camera is in a
    // neighbouring bay. The boxes span y 1.00-3.95 (floor 1.30, ceiling 3.89)
    // and x +-1.40 (inner walls 1.33, outer skin 1.43).
    public static readonly float[] DryCellsA={-10.21f,-4.42f,-2.76f,2.90f,4.50f,7.69f,8.86f,10.21f};
    public const float DryBottom=1.00f,DryTop=3.95f,DryHalfWidth=1.40f,DryOverlap=.10f,DryEnd=10.24f;
    public static void AddDryVolumes(Transform car,bool second)
    {
        var old=car.Find("Interior dry volume");
        if(old)Object.DestroyImmediate(old.gameObject);
        var parent=Child(car,"Interior dry volumes",Vector3.zero);
        var cells=second?DryCellsA.Select(z=>-z).Reverse().ToArray():DryCellsA;
        for(int i=0;i+1<cells.Length;i++)
        {
            float start=Mathf.Max(-DryEnd,cells[i]-DryOverlap),end=Mathf.Min(DryEnd,cells[i+1]+DryOverlap);
            var dry=Child(parent,"DryVolume "+i,new Vector3(0,(DryBottom+DryTop)/2,(start+end)/2));
            dry.localScale=new Vector3(DryHalfWidth*2,DryTop-DryBottom,end-start);
            var sub=Child(dry,"DrySubVolume",new Vector3(0,.5338919758796692f,.009563922882080078f));
            sub.localScale=new Vector3(.922071635723114f,.21250000596046448f,1.1592514514923096f);
            var subDecal=sub.gameObject.AddComponent<WetDecalProxy>();subDecal.OnValidate();
            var decal=dry.gameObject.AddComponent<WetDecalProxy>();decal.OnValidate();
            var cabin=dry.gameObject.AddComponent<CabinDryVolumeProxy>();
            cabin.subVolumes=new[]{subDecal};
            cabin.distance=.1f;cabin.edgeFadeOffInside=.03f;cabin.edgeFadeOffOutside=.06f;
        }
    }
    static BoxCollider Box(Transform parent,Vector3 centre,Vector3 size) { var col=parent.gameObject.AddComponent<BoxCollider>(); col.center=centre; col.size=size; return col; }
    static Transform Child(Transform parent,string name,Vector3 pos) { var t=new GameObject(name).transform; t.SetParent(parent,false); t.localPosition=pos; return t; }
    static void Clear(Transform parent) { if(!parent) throw new InvalidOperationException("Missing template transform"); foreach(var child in parent.Cast<Transform>().ToArray()) Object.DestroyImmediate(child.gameObject); foreach(var col in parent.GetComponents<Collider>()) Object.DestroyImmediate(col); }
    static Transform Descendant(Transform root,string name) { return root.GetComponentsInChildren<Transform>(true).SingleOrDefault(t=>t.name==name); }
    static Vector3 CabPoint(bool backwards,Vector3 position) { return backwards?Quaternion.Euler(0,180,0)*position:position; }
    static Vector3 V(float[] values) { if(values==null||values.Length!=3) throw new InvalidOperationException("Expected coordinate triplet"); return new Vector3(values[0],values[1],values[2]); }
    static void SetPosition(Transform root,string name,Vector3 value) { var t=root.Find(name); if(!t) throw new InvalidOperationException("Missing template "+name); t.localPosition=value; }
    static void Folder(string path) { if(AssetDatabase.IsValidFolder(path)) return; string parent=Path.GetDirectoryName(path).Replace('\\','/'); Folder(parent); AssetDatabase.CreateFolder(parent,Path.GetFileName(path)); }
    static TAsset Find<TAsset>(string folder) where TAsset:Object { return AssetDatabase.FindAssets("t:"+typeof(TAsset).Name,new[]{folder}).Select(g=>AssetDatabase.LoadAssetAtPath<TAsset>(AssetDatabase.GUIDToAssetPath(g))).Single(); }
    static Type T(string name) { return AppDomain.CurrentDomain.GetAssemblies().Select(a=>a.GetType(name)).First(t=>t!=null); }
    static Component Add(GameObject obj,string type) { return obj.AddComponent(T(type)); }
    static void Field(object target,string name,object value) { var f=target.GetType().GetField(name,BF); f.SetValue(target,f.FieldType.IsEnum?Enum.ToObject(f.FieldType,value):value); }
    static void AddInput(GameObject target,int control,int input,bool autoToggle,bool flip) { var wizard=T("CCL.Creator.Wizards.ControlControlsWizard"); wizard.GetMethod("AddInput",BF).Invoke(null,new[]{(object)target,Enum.ToObject(T("CCL.Creator.Wizards.ControlControlsWizard+ControlType"),control),Enum.ToObject(T("CCL.Creator.Wizards.ControlControlsWizard+InputType"),input),autoToggle,flip});
        // Fuse switches have a toggle action but no scroll or joystick action. The
        // wizard still attaches those inputs with an empty name, and the game logs
        // "Didn't find action" for each one every time the player enters the cab.
        foreach(var scroll in target.GetComponents<MouseScrollKeyboardInputProxy>())if(string.IsNullOrEmpty(scroll.scrollAction.name))Object.DestroyImmediate(scroll);
        foreach(var joystick in target.GetComponents<AnalogSetValueJoystickInputProxy>())if(string.IsNullOrEmpty(joystick.action.name))Object.DestroyImmediate(joystick);
    }
    static void Line(string value) { Report.AppendLine(value); Debug.Log("[Class150] "+value); }
}

