using System;
using System.Collections.Generic;
using System.Linq;
using CCL.Types.Proxies.Controls;
using CCL.Types.Proxies.Indicators;
using CCL.Types.Proxies.Weather;
using UnityEngine;

// Editor-only AO visibility ownership. No component or new shader is exported.
// Only surfaces rigidly attached to the receiver may contribute baked AO.
public static class Class150AOMotionGroups
{
    [Serializable] public sealed class GroupReport
    {
        public int id,receivers,occluders;
        public string kind,path;
    }
    public sealed class Registry
    {
        readonly GameObject[] roots;
        readonly Dictionary<Transform,int> targets=new Dictionary<Transform,int>();
        public readonly List<GroupReport> groups=new List<GroupReport>{new GroupReport{id=0,kind="fixed",path="fixed assemblies"}};
        public Registry(params GameObject[] sourceRoots)
        {
            roots=sourceRoots;
            foreach(var root in roots)
            {
                foreach(var control in root.GetComponentsInChildren<ControlSpecProxy>(true))
                {
                    var button=control as ButtonProxy;
                    // Latched doorway commands have stationary pads. Their actual
                    // independently moving leaves are the indicator targets below.
                    if(button&&!button.createRigidbody&&!button.useJoints&&button.pushLocalOffset.sqrMagnitude<1e-12f)continue;
                    Register(control.transform,"control:"+control.GetType().Name);
                }
                foreach(var gauge in root.GetComponentsInChildren<IndicatorGaugeProxy>(true))
                    if(gauge.needle)Register(gauge.needle,gauge.needle.name=="DoorMotion"?"door-hinge":"gauge-needle");
                foreach(var slider in root.GetComponentsInChildren<IndicatorSliderProxy>(true))
                    if(slider.pointer)Register(slider.pointer,slider.pointer.name=="DoorMotion"?"door-slide":"indicator-slider");
                foreach(var wiper in root.GetComponentsInChildren<RotaryWiperDriverProxy>(true))
                    foreach(var target in wiper.rotationaryTransforms??new Transform[0])if(target)Register(target,"wiper");
            }
        }
        void Register(Transform target,string kind)
        {
            if(targets.ContainsKey(target))return;
            int id=groups.Count;targets.Add(target,id);groups.Add(new GroupReport{id=id,kind=kind,path=Path(target)});
        }
        public int Group(Transform target)
        {
            // The deepest independently driven ancestor owns the surface.
            for(var t=target;t;t=t.parent){int id;if(targets.TryGetValue(t,out id))return id;}
            return 0;
        }
        public string Path(Transform target)
        {
            var parts=new List<string>();
            for(var t=target;t;t=t.parent)
            {
                int root=Array.FindIndex(roots,r=>r.transform==t);
                if(root>=0){parts.Reverse();return root+":"+string.Join("/",parts.ToArray());}
                parts.Add(t.name);
            }
            throw new InvalidOperationException("AO motion target is outside the owned car roots");
        }
    }
    // Colliders by moving part and by the levels of detail they are on show in, so
    // a surface is only ever shaded by what the player sees beside it.
    public sealed class Visibility
    {
        sealed class Item{public Collider collider;public int group,shown;}
        readonly List<Item> items=new List<Item>();
        int current=-1,stage=-1;
        public int activations;
        public void Add(Collider collider,int group,int shown=~0){collider.enabled=false;items.Add(new Item{collider=collider,group=group,shown=shown});}
        public void Activate(int group,int level=0)
        {
            if(group==current&&level==stage)return;
            foreach(var item in items)item.collider.enabled=item.group==group&&(item.shown>>level&1)!=0;
            current=group;stage=level;activations++;Physics.SyncTransforms();
            foreach(var item in items)if(item.collider.enabled!=(item.group==group&&(item.shown>>level&1)!=0))throw new InvalidOperationException("Cross-group AO collider leaked into receiver visibility");
        }
    }
}
