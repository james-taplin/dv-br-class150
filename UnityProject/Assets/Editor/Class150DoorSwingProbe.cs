using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CCL.Types.Proxies.Controls;
using CCL.Types.Proxies.Indicators;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

// Private Edit Mode evidence. Reads saved prefabs, poses transient clones only,
// and never runs game scripts or changes serialized car assets.
public static class Class150DoorSwingProbe
{
    [Serializable] public sealed class Phase
    {
        public float phase,yaw,projectedLeafWidth,remainingApertureWidth,minimumFurnitureVertexDistance;
        public int furnitureTrianglesIntersectingLeaf,rightEntryRays,rightEntryRaysBlocked;
        public float minimumRightEntryLeafDistance;
        public Vector3 leafMin,leafMax;
    }
    [Serializable] public sealed class Door
    {
        public string car,name,motion="hinge",clearanceMethod="Triangle/OBB SAT against owned seat/desk/control-mount furniture; vertex-distance is sampled, not exact surface separation.";
        public float angle;public Vector3 pivot;
        public int[] lodVertices,lodTriangles;public int savedNativeControls,wholeLeafTargets,movingWalkableColliders,fixedTargets;
        public Phase[] phases;
    }
    static void Need(bool value,string message){if(!value)throw new InvalidOperationException(message);}
    static bool Furniture(string name)
    {
        return Class150Cab.Furniture.Contains(name);
    }
    public static Door[] CheckAndRender(GameObject exterior,GameObject interior,string id,string output)
    {
        var frame=exterior.transform.Find("[persistent interior]/Class150Doors");Need(frame,"Missing door frame");
        var fit=interior.transform.Find("DriverCab");Need(fit,"Missing DriverCab");
        var furniture=fit.GetComponentsInChildren<MeshFilter>(true).Where(m=>Furniture(m.name)&&m.sharedMesh).ToArray();
        Need(furniture.Length==Class150Cab.Furniture.Length,"Missing authored furniture for clearance evidence");
        var reports=new List<Door>();
        foreach(string name in new[]{"CabPartition","CabCentreEnd","GangwayEnd"})
        {
            var command=frame.Find("C_DoorClick_"+name);Need(command,"Missing command "+name);
            var holder=command.Find("Door_"+name);var motion=holder.Find("DoorMotion");
            var gauge=holder.GetComponent<IndicatorGaugeProxy>();Need(gauge&&!holder.GetComponent<IndicatorSliderProxy>(),"Door must hinge "+name);
            var button=command.GetComponent<ButtonProxy>();Need(button&&button.isToggle&&!button.isTogglingBack&&!button.useJoints&&!button.createRigidbody,"Native latched click contract changed");
            var definition=exterior.GetComponentsInChildren<GenericControlDefinitionProxy>(true).Single(d=>d.ID=="door"+name);
            Need(definition.saveState&&definition.defaultValue==0&&definition.smoothTime>0,"Native saved smooth control contract changed");
            var collision=motion.GetComponentsInChildren<BoxCollider>(true).Single(c=>c.name=="Door walkable collision");
            var whole=motion.GetComponentsInChildren<BoxCollider>(true).Where(c=>c.name=="Whole door click collider").ToArray();
            Need(whole.Length==1&&collision.gameObject.layer==11&&whole[0].gameObject.layer==13,"Door collision layers "+name);
            Need(button.colliderGameObjects.Length==1&&button.colliderGameObjects[0]==whole[0].gameObject,"Leaf-only click "+name);
            Need(name!="CabPartition"||Mathf.Abs(holder.localPosition.x-.455f)<.002f&&Mathf.Abs(gauge.maxAngle-80f)<.01f,"Partition must use inner RHD jamb and rearward +80 swing");
            bool front=name=="CabCentreEnd";
            bool endDoor=name!="CabPartition";
            if(endDoor)
            {
                Need(Mathf.Abs(holder.localPosition.x-(front?.375f:-.36f))<.001f&&Mathf.Abs(gauge.maxAngle+90f)<.001f,"End hinge must use the edge opposite the latch: "+name);
            }
            var r=new Door{car=id,name=name,angle=gauge.maxAngle,pivot=holder.localPosition,lodVertices=new int[3],lodTriangles=new int[3],savedNativeControls=1,wholeLeafTargets=whole.Length,movingWalkableColliders=1,fixedTargets=0};
            string letter=id.EndsWith("_a")?"A":"B";
            for(int lod=0;lod<3;lod++)
            {
                string leafName="LOD"+lod+"_"+letter+"_"+(name=="CabPartition"?"CabPartitionDoor":name);
                var leaf=motion.GetComponentsInChildren<MeshFilter>(true).Single(m=>m.name==leafName);
                Need(leaf.sharedMesh&&leaf.sharedMesh.vertexCount>0,"Empty door "+leafName);
                Need(leaf.transform.localPosition.magnitude<.001f,"Door LOD detached from pivot "+leafName);
                r.lodVertices[lod]=leaf.sharedMesh.vertexCount;r.lodTriangles[lod]=leaf.sharedMesh.triangles.Length/3;
            }
            var samples=new List<Phase>();
            Vector3 closedMin=Vector3.zero,closedMax=Vector3.zero;
            var closedLatch=new Vector3(front?-.24f:.24f,2.29f,front?10.29f:-10.285f);
            var latchOnLeaf=motion.InverseTransformPoint(frame.TransformPoint(closedLatch));
            foreach(float phase in new[]{0f,.25f,.5f,.75f,1f})
            {
                Class150Access.PreviewClickPose(holder,phase);
                var points=new List<Vector3>();
                foreach(var mesh in motion.GetComponentsInChildren<MeshFilter>(true).Where(m=>m.sharedMesh&&m.name.StartsWith("LOD0_",StringComparison.Ordinal)))
                    points.AddRange(mesh.sharedMesh.vertices.Select(v=>frame.InverseTransformPoint(mesh.transform.TransformPoint(v))));
                Need(points.Count>0,"Missing full-detail door vertices");
                var min=points.Aggregate(Vector3.Min);var max=points.Aggregate(Vector3.Max);
                if(phase==0){closedMin=min;closedMax=max;}
                else if(endDoor)
                {
                    float inward=(frame.InverseTransformPoint(motion.TransformPoint(latchOnLeaf)).z-closedLatch.z)*(front?-1:1);
                    Need(inward>.15f,"End door latch moves toward the outside: "+name);
                    Need(front?max.z<=closedMax.z+.001f:min.z>=closedMin.z-.001f,"End door extends beyond its closed outer envelope: "+name);
                }
                float distance=float.PositiveInfinity;int hits=0;
                foreach(var mesh in furniture)
                {
                    var vertices=mesh.sharedMesh.vertices.Select(v=>collision.transform.InverseTransformPoint(mesh.transform.TransformPoint(v))-collision.center).ToArray();
                    var half=collision.size*.5f;
                    foreach(var v in vertices)
                    {var d=Vector3.Max(Vector3.zero,new Vector3(Mathf.Abs(v.x),Mathf.Abs(v.y),Mathf.Abs(v.z))-half);distance=Mathf.Min(distance,d.magnitude);}
                    var triangles=mesh.sharedMesh.triangles;
                    for(int i=0;i<triangles.Length;i+=3)if(TriangleBox(vertices[triangles[i]],vertices[triangles[i+1]],vertices[triangles[i+2]],half))hits++;
                }
                int entryRays=0,entryBlocked=0;float entryDistance=float.PositiveInfinity;
                if(name=="CabPartition")
                {
                    // Direct right ladder-to-landing entry samples. A hinge may
                    // sweep temporarily across an entrance; closed and fully
                    // open endpoints must clear it. Every phase is reported.
                    foreach(float y in new[]{1.55f,2.05f,2.65f})foreach(float z in new[]{8.13f,8.38f,8.63f})
                    {
                        var start=collision.transform.InverseTransformPoint(frame.TransformPoint(new Vector3(1.48f,y,z)))-collision.center;
                        var end=collision.transform.InverseTransformPoint(frame.TransformPoint(new Vector3(.84f,y,z)))-collision.center;
                        entryRays++;if(SegmentBox(start,end,collision.size*.5f))entryBlocked++;
                        entryDistance=Mathf.Min(entryDistance,SegmentBoxDistance(start,end,collision.size*.5f));
                    }
                    if(phase==0||phase==1)Need(entryBlocked==0,id+" "+name+" endpoint "+phase+" blocks right ladder-to-landing entry: "+entryBlocked+" rays");
                }
                float apertureMin=name=="CabPartition"?.455f:-.36f,apertureMax=name=="CabPartition"?1.225f:.375f;
                float intrusion=Mathf.Max(0,Mathf.Min(max.x,apertureMax)-Mathf.Max(min.x,apertureMin));
                if(endDoor&&phase==1)
                {
                    // The original stepped sill can project into the door's
                    // plan bounds. Check the upright pass-through above it.
                    var upright=points.Where(v=>v.y>1.55f);
                    float uprightIntrusion=Mathf.Max(0,Mathf.Min(upright.Max(v=>v.x),apertureMax)-Mathf.Max(upright.Min(v=>v.x),apertureMin));
                    Need(apertureMax-apertureMin-uprightIntrusion>.57f,"End door obstructs the open passage: "+name);
                }
                samples.Add(new Phase{phase=phase,yaw=gauge.maxAngle*phase,projectedLeafWidth=max.x-min.x,remainingApertureWidth=apertureMax-apertureMin-intrusion,minimumFurnitureVertexDistance=distance,furnitureTrianglesIntersectingLeaf=hits,rightEntryRays=entryRays,rightEntryRaysBlocked=entryBlocked,minimumRightEntryLeafDistance=entryRays>0?entryDistance:-1,leafMin=min,leafMax=max});
                Need(hits==0,id+" "+name+" phase "+phase+" intersects authored driver furniture: "+hits+" triangles");
            }
            r.phases=samples.ToArray();reports.Add(r);
            Class150Access.PreviewClickPose(holder,0);
        }
        File.WriteAllText(Path.Combine(output,id+"-door-clearance.json"),JsonUtility.ToJson(new Report{doors=reports.ToArray()},true));
        RenderEvidence(exterior,interior,frame,id,output);
        return reports.ToArray();
    }
    [Serializable] sealed class Report{public string validation="PASS",classification="Private owned-mesh Edit Mode check; not live player/collision validation.";public Door[] doors;}
    static bool SegmentBox(Vector3 a,Vector3 b,Vector3 half)
    {
        float low=0,high=1;var d=b-a;
        for(int k=0;k<3;k++)
        {
            if(Mathf.Abs(d[k])<1e-9f){if(a[k]<-half[k]||a[k]>half[k])return false;continue;}
            float u=(-half[k]-a[k])/d[k],v=(half[k]-a[k])/d[k];if(u>v){float t=u;u=v;v=t;}low=Mathf.Max(low,u);high=Mathf.Min(high,v);if(low>high)return false;
        }
        return true;
    }
    // Exact minimum of the convex squared point/AABB distance along a segment.
    // Breakpoints occur only at box planes; each interval is a quadratic.
    static float SegmentBoxDistance(Vector3 a,Vector3 b,Vector3 half)
    {
        var d=b-a;var breaks=new List<float>{0,1};
        for(int k=0;k<3;k++)if(Mathf.Abs(d[k])>1e-9f)foreach(float plane in new[]{-half[k],half[k]}){float t=(plane-a[k])/d[k];if(t>0&&t<1)breaks.Add(t);}
        breaks.Sort();float best=float.PositiveInfinity;
        for(int j=0;j<breaks.Count-1;j++)
        {
            float lo=breaks[j],hi=breaks[j+1],mid=(lo+hi)*.5f,A=0,B=0;
            for(int k=0;k<3;k++){float p=a[k]+d[k]*mid,q=p< -half[k]?-half[k]:p>half[k]?half[k]:p;if(p==q)continue;A+=d[k]*d[k];B+=d[k]*(a[k]-q);}
            float t=A>0?Mathf.Clamp(-B/A,lo,hi):lo;
            foreach(float u in new[]{lo,hi,t}){var p=a+d*u;var delta=Vector3.Max(Vector3.zero,new Vector3(Mathf.Abs(p.x),Mathf.Abs(p.y),Mathf.Abs(p.z))-half);best=Mathf.Min(best,delta.sqrMagnitude);}
        }
        return Mathf.Sqrt(best);
    }
    public static bool TriangleBox(Vector3 a,Vector3 b,Vector3 c,Vector3 half)
    {
        var edges=new[]{b-a,c-b,a-c};
        foreach(var axis in new[]{Vector3.right,Vector3.up,Vector3.forward,Vector3.Cross(b-a,c-a)})if(Separated(axis,a,b,c,half))return false;
        foreach(var edge in edges)foreach(var axis in new[]{Vector3.right,Vector3.up,Vector3.forward})if(Separated(Vector3.Cross(edge,axis),a,b,c,half))return false;
        return true;
    }
    static bool Separated(Vector3 axis,Vector3 a,Vector3 b,Vector3 c,Vector3 half)
    {
        if(axis.sqrMagnitude<1e-12f)return false;
        float pa=Vector3.Dot(axis,a),pb=Vector3.Dot(axis,b),pc=Vector3.Dot(axis,c),r=Mathf.Abs(axis.x)*half.x+Mathf.Abs(axis.y)*half.y+Mathf.Abs(axis.z)*half.z;
        return Mathf.Min(pa,Mathf.Min(pb,pc))>r+1e-6f||Mathf.Max(pa,Mathf.Max(pb,pc))< -r-1e-6f;
    }
    static void RenderEvidence(GameObject exterior,GameObject interior,Transform frame,string id,string output)
    {
        // Disable all authored LODs except LOD0, and unresolved native placeholders.
        // This view concerns original door/room geometry; full resolved-native cab
        // renders remain the separate Class150Preview evidence.
        var changed=new Dictionary<Renderer,bool>();
        foreach(var root in new[]{exterior,interior})
        {
            foreach(var lod in root.GetComponentsInChildren<LODGroup>(true))lod.ForceLOD(0);
            foreach(var renderer in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                changed[renderer]=renderer.enabled;
                if(renderer.name.StartsWith("LOD1_",StringComparison.Ordinal)||renderer.name.StartsWith("LOD2_",StringComparison.Ordinal)||!renderer.GetComponent<MeshFilter>()||!renderer.GetComponent<MeshFilter>().sharedMesh)renderer.enabled=false;
            }
        }
        var sun=new GameObject("Private door evidence sun");var fill=new GameObject("Private door evidence fill");var eye=new GameObject("Private door evidence camera");
        try
        {
            var light=sun.AddComponent<Light>();light.type=LightType.Directional;light.intensity=1.2f;sun.transform.rotation=Quaternion.Euler(40,-35,0);
            var point=fill.AddComponent<Light>();point.type=LightType.Point;point.intensity=2;point.range=12;point.shadows=LightShadows.None;fill.transform.position=frame.TransformPoint(new Vector3(0,2.9f,9.2f));
            var camera=eye.AddComponent<Camera>();camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.08f,.09f,.12f);camera.nearClipPlane=.025f;camera.farClipPlane=40;camera.fieldOfView=70;
            foreach(string name in new[]{"CabPartition","CabCentreEnd","GangwayEnd"})foreach(float phase in new[]{0f,.5f,1f})
            {
                var holder=frame.Find("C_DoorClick_"+name+"/Door_"+name);Class150Access.PreviewClickPose(holder,phase);
                bool rear=name=="GangwayEnd";
                fill.transform.position=frame.TransformPoint(rear?new Vector3(0,3.2f,-13):name=="CabCentreEnd"?new Vector3(0,3.2f,14):new Vector3(0,2.9f,9.2f));
                point.intensity=name=="CabPartition"?2f:1.4f;
                var position=rear?new Vector3(.7f,2.6f,-12.8f):name=="CabPartition"?new Vector3(.84f,2.55f,7.95f):new Vector3(-1.8f,2.6f,13.4f);
                var target=rear?new Vector3(0,2.3f,-10.25f):name=="CabPartition"?new Vector3(.84f,2.2f,9.45f):new Vector3(0,2.3f,10.25f);
                camera.transform.position=frame.TransformPoint(position);camera.transform.rotation=Quaternion.LookRotation(frame.TransformPoint(target)-camera.transform.position,Vector3.up);
                var texture=new RenderTexture(1400,1000,24);Texture2D image=null;
                try{texture.Create();camera.targetTexture=texture;camera.Render();RenderTexture.active=texture;image=new Texture2D(1400,1000,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1400,1000),0,0);image.Apply();File.WriteAllBytes(Path.Combine(output,id+"-"+name+"-"+(phase==0?"closed":phase==1?"open":"half")+".png"),image.EncodeToPNG());}
                finally{RenderTexture.active=null;camera.targetTexture=null;if(image)Object.DestroyImmediate(image);Object.DestroyImmediate(texture);}
                Class150Access.PreviewClickPose(holder,0);
            }
        }
        finally{foreach(var state in changed)if(state.Key)state.Key.enabled=state.Value;Object.DestroyImmediate(eye);Object.DestroyImmediate(fill);Object.DestroyImmediate(sun);}
    }
}
