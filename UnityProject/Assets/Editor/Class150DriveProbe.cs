using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using CCL.Types.Proxies.Ports;
using CCL.Types.Proxies.Simulation.Diesel;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

// Drives the installed game's own engine, transmission and signal components
// with the authored wiring, before (last saved prefab) and after (current
// script), and records how pull follows the power lever. Straight-line rail
// maths only: no world, wheelslip, couplers, brakes or MU.
public static class Class150DriveProbe
{
    static string Game => Class150Paths.Game+"/";
    const BindingFlags F=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
    const float Radius=.536f,LoadedCarKg=41559.5f;
    static Assembly Sim,Importer;
    static Type PortType,PortDefType,PortKind,ValueKind;
    static readonly List<GameObject> Hosts=new List<GameObject>();

    [Serializable] public class Series {public string layout,name;public int notch;public float stepSeconds;public float[] speedKmh,rpm,pullKn;public int[] stage;}
    [Serializable] public class Launch {public string layout;public int notch;public float t20=-1,t40=-1,t60=-1,t80=-1,changeKmh=-1,pullBeforeKn,highestAfterKn,lowestAfterKn,settledKn;}
    [Serializable] public class Reapply {public string layout;public float speedKmh;public int fromNotch,notch;public float pull1s,pull2s,pull3s,pull5s,pull8s,highest,lowest,rpm8s;}
    [Serializable] public class Rough {public string layout;public int fps;public float lowestPullKn,highestPullKn,lowestRpm,highestRpm;public int changes,repeats;public bool engineStayedOn=true;}
    [Serializable] public class Check {public string name;public bool pass;public string detail;}
    [Serializable] public class Result {public string validation="FAIL",error,method;public string[] order,components;public Launch[] launches;public Reapply[] reapplies;public Rough[] rough;public Check[] checks;public Series[] series;}

    class Chain
    {
        public readonly List<Action<float>> ticks=new List<Action<float>>();
        public readonly Dictionary<string,object> ports=new Dictionary<string,object>();
        readonly Dictionary<string,Func<float>> get=new Dictionary<string,Func<float>>();
        readonly Dictionary<string,Action<float>> set=new Dictionary<string,Action<float>>();
        public object engine;
        public float V(string id)
        {
            Func<float> f;if(!get.TryGetValue(id,out f))get[id]=f=(Func<float>)Delegate.CreateDelegate(typeof(Func<float>),ports[id],PortType.GetProperty("Value").GetGetMethod());
            return f();
        }
        public void Put(string id,float value)
        {
            Action<float> f;if(!set.TryGetValue(id,out f))set[id]=f=(Action<float>)Delegate.CreateDelegate(typeof(Action<float>),ports[id],PortType.GetProperty("Value").GetSetMethod());
            f(value);
        }
        public float Step(float notch,float speedKmh,float dt)
        {
            Put("throttle.EXT_IN",notch/7f);Put("traction.WHEEL_RPM_EXT_IN",speedKmh/3.6f/(2*Mathf.PI*Radius)*60);
            Put("traction.FORWARD_SPEED_EXT_IN",speedKmh/3.6f);Put("traction.WHEEL_SPEED_KMH_EXT_IN",speedKmh);
            foreach(var tick in ticks)tick(dt);
            float torque=V("fluidCoupler.OUTPUT_SHAFT_TORQUE");
            if(float.IsNaN(torque)||float.IsInfinity(torque))throw new InvalidOperationException("Native torque is not finite");
            return torque/Radius/1000f;
        }
        public float Rpm{get{return V("de.RPM");}}
        public int Stage{get{return (int)V("fluidCoupler.ACTIVE_CONFIGURATION");}}
        public bool On{get{return V("de.ENGINE_ON")>.5f;}}
    }

    public static void RunFromCommandLine(){Standalone();}
    static void Standalone()
    {
        string output=Environment.GetEnvironmentVariable("CLASS150_DRIVE_OUT");
        if(string.IsNullOrEmpty(output))throw new InvalidOperationException("Set CLASS150_DRIVE_OUT");
        bool before=Environment.GetEnvironmentVariable("CLASS150_DRIVE_BEFORE")=="1";
        var result=Run(output,before);EditorApplication.Exit(result.validation=="PASS"?0:1);
    }

    public static Result Run(string output,bool compareSaved)
    {
        var result=new Result{method="Installed DV.Simulation and CCL.Importer components, authored wiring and tick order. Loaded car "+LoadedCarKg+" kg, level track, rolling resistance .001."};
        ResolveEventHandler resolve=(sender,args)=>{string n=new AssemblyName(args.Name).Name+".dll";foreach(var d in new[]{Game+"DerailValley_Data/Managed/",Game+"DerailValley_Data/Managed/UnityModManager/",Game+"Mods/DVCustomCarLoader/"})if(File.Exists(d+n))return Assembly.LoadFrom(d+n);return null;};
        AppDomain.CurrentDomain.AssemblyResolve+=resolve;
        try
        {
            Sim=Assembly.LoadFrom(Game+"DerailValley_Data/Managed/DV.Simulation.dll");
            Importer=Assembly.LoadFrom(Game+"Mods/DVCustomCarLoader/CCL.Importer.dll");
            PortType=Sim.GetType("LocoSim.Implementations.Port",true);PortDefType=Sim.GetType("LocoSim.Definitions.PortDefinition",true);
            PortKind=Sim.GetType("LocoSim.Definitions.PortType",true);ValueKind=Sim.GetType("LocoSim.Definitions.PortValueType",true);
            string path="Assets/_CCL_CARS/Class 150 A/dvrt_class150_a_template.prefab";
            var saved=AssetDatabase.LoadAssetAtPath<GameObject>(path);if(!saved)throw new InvalidOperationException("Missing "+path);
            var root=PrefabUtility.LoadPrefabContents(path);Hosts.Add(root);
            Object.DestroyImmediate(root.transform.Find("[sim]").gameObject);
            var creatorType=AppDomain.CurrentDomain.GetAssemblies().Select(a=>a.GetType("CCL.Creator.Wizards.SimSetup.DieselHydraulicSimCreator")).First(t=>t!=null);
            var creator=Activator.CreateInstance(creatorType,F|BindingFlags.Static,null,new object[]{root},null);
            creatorType.GetMethod("CreateSimForBasis",F|BindingFlags.Static).Invoke(creator,new object[]{0});
            Class150Physics.ConfigureSimulation(root);
            var graph=root.GetComponentInChildren<SimConnectionsDefinitionProxy>(true);
            graph.executionOrder=graph.GetComponentsInChildren<SimComponentDefinitionProxy>(true).ToList();
            result.order=graph.executionOrder.Select(x=>x.ID).ToArray();
            var sources=new List<KeyValuePair<string,GameObject>>();
            if(compareSaved)sources.Add(new KeyValuePair<string,GameObject>("before",saved));
            sources.Add(new KeyValuePair<string,GameObject>("after",root));
            var launches=new List<Launch>();var reapplies=new List<Reapply>();var rough=new List<Rough>();var checks=new List<Check>();var series=new List<Series>();
            foreach(var source in sources)
            {
                Func<Chain> make=()=>Create(source.Value);string layout=source.Key;
                result.components=make().ports.Keys.Select(x=>x.Split('.')[0]).Distinct().ToArray();
                for(int notch=1;notch<=7;notch++)launches.Add(RunLaunch(make(),layout,notch,series));
                foreach(float v in new[]{20f,40f,55f,70f,100f})for(int notch=1;notch<=7;notch++)reapplies.Add(RunChange(make(),layout,v,0,notch,series));
                foreach(var c in new[]{new[]{54,1,5},new[]{60,3,5},new[]{65,4,7},new[]{70,6,5},new[]{70,7,4},new[]{55,7,4},new[]{50,2,1}})reapplies.Add(RunChange(make(),layout,c[0],c[1],c[2],series));
                foreach(int fps in new[]{10,20,60})rough.Add(RunRough(make(),layout,fps));
                RunLever(make(),layout,series);
                // Coasting, retarder, reverse, neutral and dead-engine behaviour.
                foreach(float v in new[]{20f,45f,60f,100f})
                {
                    var c=make();float f=0;for(int i=0;i<500;i++)f=c.Step(0,v,.02f);
                    c.Put("hydroDynamicBrake.EXT_IN",1);float b=0;for(int i=0;i<500;i++)b=c.Step(0,v,.02f);
                    checks.Add(new Check{name=layout+" coast "+v,pass=Mathf.Abs(f)<.05f,detail="pull "+f.ToString("F3")+" kN, retarder "+b.ToString("F2")+" kN"});
                }
                {
                    var forward=make();var back=make();float worst=0;
                    for(int i=0;i<3000;i++){float v=Mathf.Min(110,i*.045f);int n=(i/200)%8;worst=Mathf.Max(worst,Mathf.Abs(forward.Step(n,v,.02f)+back.Step(n,-v,.02f)));if(i==0)back.Put("reverser.REVERSER",-1);}
                    checks.Add(new Check{name=layout+" backwards mirrors forwards",pass=worst<.5f,detail="largest difference "+worst.ToString("F3")+" kN"});
                }
                {
                    var c=make();c.Put("reverser.REVERSER",0);float most=0;for(int i=0;i<600;i++)most=Mathf.Max(most,Mathf.Abs(c.Step(5,30,.02f)));
                    checks.Add(new Check{name=layout+" neutral gives no pull",pass=most<.01f,detail=most.ToString("F3")+" kN"});
                }
            }
            var after=launches.Where(x=>x.layout=="after").OrderBy(x=>x.notch).ToArray();
            Action<string,bool,string> need=(name,pass,detail)=>checks.Add(new Check{name=name,pass=pass,detail=detail});
            need("full power times",after[6].t20>10&&after[6].t20<12.5f&&after[6].t80>74&&after[6].t80<84,after[6].t20.ToString("F1")+"/"+after[6].t40.ToString("F1")+"/"+after[6].t60.ToString("F1")+"/"+after[6].t80.ToString("F1")+" s");
            foreach(var l in after.Where(x=>x.changeKmh>0))need("changeover in notch "+l.notch,l.highestAfterKn<Mathf.Max(l.pullBeforeKn,l.settledKn)+3f,l.pullBeforeKn.ToString("F1")+" -> peak "+l.highestAfterKn.ToString("F1")+" -> "+l.settledKn.ToString("F1")+" kN at "+l.changeKmh.ToString("F1")+" km/h");
            foreach(var g in reapplies.Where(x=>x.layout=="after"&&x.fromNotch==0).GroupBy(x=>x.speedKmh))
            {
                var p=g.OrderBy(x=>x.notch).Select(x=>x.pull8s).ToArray();bool rising=true;for(int i=1;i<p.Length;i++)rising&=p[i]>=p[i-1]-.05f;
                need("each notch pulls harder at "+g.Key,rising&&p[0]>=-.05f,string.Join(" ",p.Select(x=>x.ToString("F1")).ToArray())+" kN");
            }
            foreach(var r in rough.Where(x=>x.layout=="after"))need("no drag or stall at "+r.fps+" fps",r.lowestPullKn>-.05f&&r.engineStayedOn&&r.lowestRpm>550&&r.highestRpm<2200&&r.repeats==0,r.lowestPullKn.ToString("F2")+" kN, "+r.lowestRpm.ToString("F0")+"-"+r.highestRpm.ToString("F0")+" rpm, "+r.changes+" changes");
            result.launches=launches.ToArray();result.reapplies=reapplies.ToArray();result.rough=rough.ToArray();result.checks=checks.ToArray();result.series=series.ToArray();
            result.validation=checks.Where(c=>!c.name.StartsWith("before")).All(c=>c.pass)?"PASS":"FAIL";
        }
        catch(Exception error){result.error=(error is TargetInvocationException&&error.InnerException!=null?error.InnerException:error).ToString();Debug.LogException(error);}
        finally
        {
            foreach(var host in Hosts)if(host){if(host.scene.IsValid()&&EditorUtility.IsPersistent(host)==false&&host.name.StartsWith("Offline"))Object.DestroyImmediate(host);else PrefabUtility.UnloadPrefabContents(host);}
            Hosts.Clear();AppDomain.CurrentDomain.AssemblyResolve-=resolve;
        }
        Directory.CreateDirectory(output);File.WriteAllText(Path.Combine(output,"drive_probe.json"),JsonUtility.ToJson(result,true));return result;
    }

    static float Accelerate(float speedKmh,float pullKn,float dt)
    {
        return Mathf.Max(0,speedKmh+(pullKn*1000f/LoadedCarKg-9.81f*.001f)*dt*3.6f);
    }
    static Launch RunLaunch(Chain c,string layout,int notch,List<Series> series)
    {
        const float dt=.02f;var l=new Launch{layout=layout,notch=notch};var v=new List<float>();var r=new List<float>();var p=new List<float>();var s=new List<int>();
        for(int i=0;i<100;i++)c.Step(0,0,dt);
        float speed=0;var all=new List<float>();int change=-1;int last=0;
        for(int i=0;i<Mathf.RoundToInt(200/dt);i++)
        {
            float f=c.Step(notch,speed,dt);speed=Accelerate(speed,f,dt);float t=(i+1)*dt;all.Add(f);
            if(l.t20<0&&speed>=20)l.t20=t;if(l.t40<0&&speed>=40)l.t40=t;if(l.t60<0&&speed>=60)l.t60=t;if(l.t80<0&&speed>=80)l.t80=t;
            if(change<0&&c.Stage>0){change=i;l.changeKmh=speed;}
            if(i%5==0){v.Add(speed);r.Add(c.Rpm);p.Add(f);s.Add(c.Stage);}
            last=i;if(speed>=100||(change>0&&i>change+600&&speed>=80))break;
        }
        if(change>0)
        {
            l.pullBeforeKn=all[Mathf.Max(0,change-10)];int end=Mathf.Min(all.Count-1,change+300);l.settledKn=all[end];
            l.highestAfterKn=all.Skip(change).Take(end-change).Max();l.lowestAfterKn=all.Skip(change).Take(end-change).Min();
        }
        series.Add(new Series{layout=layout,name="launch",notch=notch,stepSeconds=.1f,speedKmh=v.ToArray(),rpm=r.ToArray(),pullKn=p.ToArray(),stage=s.ToArray()});return l;
    }
    static Reapply RunChange(Chain c,string layout,float speed,int from,int to,List<Series> series)
    {
        const float dt=.02f;for(int i=0;i<700;i++)c.Step(from,speed,dt);
        var p=new List<float>();var r=new List<float>();var s=new List<int>();
        for(int i=0;i<400;i++){p.Add(c.Step(to,speed,dt));r.Add(c.Rpm);s.Add(c.Stage);}
        series.Add(new Series{layout=layout,name=(from==0?"coast":"notch"+from)+" at "+speed,notch=to,stepSeconds=.1f,speedKmh=new[]{speed},rpm=r.Where((x,i)=>i%5==0).ToArray(),pullKn=p.Where((x,i)=>i%5==0).ToArray(),stage=s.Where((x,i)=>i%5==0).ToArray()});
        return new Reapply{layout=layout,speedKmh=speed,fromNotch=from,notch=to,pull1s=p[49],pull2s=p[99],pull3s=p[149],pull5s=p[249],pull8s=p[399],highest=p.Max(),lowest=p.Min(),rpm8s=r[399]};
    }
    static Rough RunRough(Chain c,string layout,int fps)
    {
        float dt=1f/fps;var random=new System.Random(150);var result=new Rough{layout=layout,fps=fps,lowestPullKn=1e9f,highestPullKn=-1e9f,lowestRpm=1e9f};
        float speed=0,next=2,lastChange=-9,lastMove=0;int notch=0,stage=0;float grade=0;
        for(int i=0;i<Mathf.RoundToInt(900/dt);i++)
        {
            float t=i*dt;if(t>=next){notch=random.Next(0,8);next=t+1+(float)random.NextDouble()*6;lastMove=t;if(random.Next(0,6)==0)grade=new[]{-.01f,-.005f,0f,.01f,.02f}[random.Next(0,5)];}
            float f=c.Step(notch,speed,dt);speed=Mathf.Clamp(speed+(f*1000f/LoadedCarKg-9.81f*(.001f+grade))*dt*3.6f,0,120);
            result.lowestPullKn=Mathf.Min(result.lowestPullKn,f);result.highestPullKn=Mathf.Max(result.highestPullKn,f);result.lowestRpm=Mathf.Min(result.lowestRpm,c.Rpm);result.highestRpm=Mathf.Max(result.highestRpm,c.Rpm);result.engineStayedOn&=c.On;
            if(c.Stage!=stage){result.changes++;if(t-lastChange<1&&lastMove<lastChange)result.repeats++;lastChange=t;stage=c.Stage;}
        }
        return result;
    }
    // One driver's run: notch up a step at a time, ease off, reopen on the move.
    static void RunLever(Chain c,string layout,List<Series> series)
    {
        const float dt=.02f;var plan=new[]{new[]{0,0},new[]{2,1},new[]{6,2},new[]{10,3},new[]{14,4},new[]{18,5},new[]{26,7},new[]{50,0},new[]{62,3},new[]{72,5},new[]{84,6},new[]{100,0},new[]{110,4},new[]{124,7},new[]{150,0}};
        float speed=0;var v=new List<float>();var r=new List<float>();var p=new List<float>();var s=new List<int>();
        for(int i=0;i<Mathf.RoundToInt(155/dt);i++){float t=i*dt;int notch=plan.Last(x=>x[0]<=t)[1];float f=c.Step(notch,speed,dt);speed=Accelerate(speed,f,dt);if(i%5==0){v.Add(speed);r.Add(c.Rpm);p.Add(f);s.Add(notch);}}
        series.Add(new Series{layout=layout,name="driver",notch=-1,stepSeconds=.1f,speedKmh=v.ToArray(),rpm=r.ToArray(),pullKn=p.ToArray(),stage=s.ToArray()});
    }

    static Chain Create(GameObject source)
    {
        var graph=source.GetComponentInChildren<SimConnectionsDefinitionProxy>(true);var chain=new Chain();var byId=new Dictionary<string,object>();
        var host=new GameObject("Offline native chain");host.SetActive(false);Hosts.Add(host);object compressor=null;
        var wanted=new[]{"DieselEngineDirectDefinitionProxy","HydraulicTransmissionDefinitionProxy","MechanicalCompressorDefinitionProxy","ConfigurableAddDefinitionProxy","ConfigurableMultiplierDefinitionProxy","ConfigurableFunctionDefinitionProxy","ConfigurablePortDefinitionProxy","ConstantMultiplierOffsetDefinition","TractionDefinitionProxy"};
        foreach(var proxy in graph.executionOrder)
        {
            string name=proxy.GetType().Name;if(!wanted.Contains(name))continue;
            var type=name=="ConstantMultiplierOffsetDefinition"?Importer.GetType("CCL.Importer.Components.Simulation.ConstantMultiplierOffsetDefinitionInternal",true):Sim.GetType("LocoSim.Definitions."+name.Replace("Proxy",""),true);
            var definition=host.AddComponent(type);
            foreach(var field in proxy.GetType().GetFields(BindingFlags.Instance|BindingFlags.Public)){var dest=Find(type,field.Name);if(dest!=null&&!dest.IsInitOnly)dest.SetValue(definition,Clone(field.GetValue(proxy),dest.FieldType));}
            object native=type.GetMethod("InstantiateImplementation").Invoke(definition,null);
            var parameters=Activator.CreateInstance(Sim.GetType("LocoSim.Implementations.SimGameParams",true),new object[]{false,false,false,1f,1f});native.GetType().GetMethod("SetGameParams").Invoke(native,new[]{parameters});
            byId[proxy.ID]=native;chain.ticks.Add((Action<float>)Delegate.CreateDelegate(typeof(Action<float>),native,native.GetType().GetMethod("Tick")));
            foreach(var port in (IEnumerable)native.GetType().GetMethod("GetAllPorts").Invoke(native,null))chain.ports[(string)Get(port,"id")]=port;
            if(name=="DieselEngineDirectDefinitionProxy")chain.engine=native;if(name=="MechanicalCompressorDefinitionProxy")compressor=native;
        }
        foreach(var entry in graph.portReferenceConnections)
        {
            if(string.IsNullOrEmpty(entry.portId)||string.IsNullOrEmpty(entry.portReferenceId))continue;
            string owner=entry.portReferenceId.Split('.')[0];if(!byId.ContainsKey(owner))continue;
            object reference=((IEnumerable)byId[owner].GetType().GetMethod("GetAllPortReferences").Invoke(byId[owner],null)).Cast<object>().Single(r=>(string)Get(r,"id")==entry.portReferenceId);
            if(!chain.ports.ContainsKey(entry.portId)){string known=entry.portId.Split('.')[0];if(byId.ContainsKey(known))throw new InvalidOperationException("Wired to a missing port: "+entry.portId);chain.ports[entry.portId]=Constant(entry.portId,Default(entry.portId));}
            reference.GetType().GetMethod("SetPortReference").Invoke(reference,new[]{chain.ports[entry.portId]});
        }
        var fuseDef=Activator.CreateInstance(Sim.GetType("LocoSim.Definitions.FuseDefinition",true),new object[]{"ENGINE_STARTER",true,0f});
        var fuse=Activator.CreateInstance(Sim.GetType("LocoSim.Implementations.Fuse",true),new object[]{"fusebox",fuseDef});
        foreach(var reference in (IEnumerable)chain.engine.GetType().GetMethod("GetAllFuseReferences").Invoke(chain.engine,null))reference.GetType().GetMethod("SetFuse").Invoke(reference,new[]{fuse});
        Set(chain.engine,"engineOn",true);Set(chain.engine,"lubrication",1f);chain.Put("de.RPM",700f);
        PortType.GetProperty("Value").SetValue(Get(compressor,"activationSignalExtIn"),1f,null);
        foreach(var native in byId.Values)native.GetType().GetMethod("InitializationAfterConnecting").Invoke(native,null);
        foreach(string id in new[]{"throttle.EXT_IN","reverser.REVERSER","hydroDynamicBrake.EXT_IN"})if(!chain.ports.ContainsKey(id))throw new InvalidOperationException("Nothing reads "+id);
        return chain;
    }
    static float Default(string id)
    {
        if(id=="reverser.REVERSER")return 1;if(id=="fuel.AMOUNT")return 1500;if(id=="oil.AMOUNT")return 38.6f;
        return id.EndsWith("TEMPERATURE")?80:0;
    }
    static object Constant(string id,float value)
    {
        var definition=Activator.CreateInstance(PortDefType,new[]{Enum.Parse(PortKind,"EXTERNAL_IN"),Enum.Parse(ValueKind,"GENERIC"),(object)id.Split('.')[1]});
        return Activator.CreateInstance(PortType,new object[]{id.Split('.')[0],definition,value});
    }
    static object Clone(object source,Type target)
    {
        if(source==null)return null;if(target.IsInstanceOfType(source))return source;
        if(target.IsEnum)return Enum.ToObject(target,Convert.ToInt32(source));
        if(target.IsArray){var input=(Array)source;var output=Array.CreateInstance(target.GetElementType(),input.Length);for(int i=0;i<input.Length;i++)output.SetValue(Clone(input.GetValue(i),target.GetElementType()),i);return output;}
        object result=FormatterServices.GetUninitializedObject(target);
        foreach(var field in source.GetType().GetFields(BindingFlags.Instance|BindingFlags.Public)){var dest=Find(target,field.Name);if(dest!=null)dest.SetValue(result,Clone(field.GetValue(source),dest.FieldType));}return result;
    }
    static FieldInfo Find(Type type,string field){for(;type!=null;type=type.BaseType){var f=type.GetField(field,F|BindingFlags.DeclaredOnly);if(f!=null)return f;}return null;}
    static object Get(object source,string field){var f=Find(source.GetType(),field);if(f==null)throw new MissingFieldException(source.GetType().Name,field);return f.GetValue(source);}
    static void Set(object source,string field,object value){Find(source.GetType(),field).SetValue(source,value);}
}
