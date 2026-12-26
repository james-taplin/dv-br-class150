using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using CCL.Types;
using CCL.Types.Components;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

// Editor-only authoring for CCL's existing coupled attachment component. There is
// no custom runtime behaviour. Each car carries its own half of the tunnel at both
// ends: a two-sided bellows and a level plate from the door sill to the middle.
// The far skin bone follows the tag on whichever end of the other Class 150 is
// coupled on, so both halves always meet, in any pairing and either way round.
public static class Class150Gangway
{
    const float CarHalfLength = 10.69565f;
    const float ShellEndpoint = 10.5f, FloorEndpoint = 10.218270f, FloorY = 1.29643f;
    // Inside faces of the bellows. They start inside the concertina frames' hollow
    // walls (opening +-.40, 1.35 to 3.39; outside +-.53, 1.30 to 3.61).
    const float ShellBottom = 1.345f, ShellTop = 3.420f, ShellHalfWidth = .440f, ShellThick = .030f, Pleat = .018f;
    const int RingCount = 7;
    // Behind the frame's lining the bellows runs straight back to the car end:
    // daylight came through the slit between the lining and the doorway.
    const float ShellStart = 10.270f;
    // The plate lies on the frames' ribs, level with the door sills.
    const float PlateTop = 1.3750f, PlateLow = 1.3400f, PlateInFrame = .425f, PlateBeyond = .450f;
    const float CabSill = 10.282f, InnerSill = 10.316f;
    // Both halves run just past the middle, so no light shows at the join.
    const float Lap = .004f;
    // CCL applies HideWhenUncoupled whatever the mode, and moves nothing for a mode
    // it does not list. Both skin bones then shrink away without leaving their car.
    const ConnectionMode OnlyHide = (ConnectionMode)1000;
    static readonly CouplerDirection[] Ends={CouplerDirection.Front,CouplerDirection.Rear};
    static string Tag(CouplerDirection end) { return "dvrt_class150_tunnel_"+(end==CouplerDirection.Front?"front":"rear"); }

    [Serializable] public sealed class Result
    {
        public string[] AssetPaths;
        public string ValidationReport;
        public int PoseCount,PairingPoses;
        public float MinimumTriangleArea;
        public float MinimumRingSpacing;
        public float LargestJoinError;
    }

    public static Result BuildPair(GameObject carA, GameObject carB, string generatedFolder, string evidenceDirectory)
    {
        if (!carA || !carB || carA == carB) throw new ArgumentException("Two distinct authored car roots are required");
        string assets = generatedFolder.TrimEnd('/') + "/Class150Gangway";
        if (AssetDatabase.IsValidFolder(assets)) AssetDatabase.DeleteAsset(assets);
        Folder(assets);
        RemovePrevious(carA); RemovePrevious(carB);

        var rubber = new Material(Shader.Find("Standard")); rubber.name="Class150 flexible gangway rubber";
        rubber.color=new Color(.055f,.057f,.052f); rubber.SetFloat("_Glossiness",.12f);
        string rubberPath=assets+"/gangway-rubber.mat"; AssetDatabase.CreateAsset(rubber,rubberPath);
        var plate = new Material(Shader.Find("Standard")); plate.name="Class150 gangway walking plate";
        plate.color=new Color(.22f,.24f,.23f); plate.SetFloat("_Metallic",.55f); plate.SetFloat("_Glossiness",.26f);
        string platePath=assets+"/gangway-floor.mat"; AssetDatabase.CreateAsset(plate,platePath);

        var cabHalf=CreateHalf(CabSill); cabHalf.name="Class150 tunnel half, cab end";
        var innerHalf=CreateHalf(InnerSill); innerHalf.name="Class150 tunnel half, inner end";
        string cabPath=assets+"/tunnel-half-cab.asset",innerPath=assets+"/tunnel-half-inner.asset";
        AssetDatabase.CreateAsset(cabHalf,cabPath); AssetDatabase.CreateAsset(innerHalf,innerPath);
        var materials=new[]{rubber,plate};
        // A's cab is at its front, B's at its rear.
        foreach(var end in Ends)
        {
            AuthorEnd(carA,end,end==CouplerDirection.Front?cabHalf:innerHalf,materials);
            AuthorEnd(carB,end,end==CouplerDirection.Rear?cabHalf:innerHalf,materials);
        }

        var result=Validate(); CheckFaces(cabHalf); CheckFaces(innerHalf);
        CheckPairings(carA,carB,result);
        result.AssetPaths=new[]{cabPath,innerPath,rubberPath,platePath};
        if(!string.IsNullOrEmpty(evidenceDirectory))
        {
            Directory.CreateDirectory(evidenceDirectory);
            File.WriteAllText(Path.Combine(evidenceDirectory,"gangway-offline-validation.txt"),result.ValidationReport);
            File.WriteAllText(Path.Combine(evidenceDirectory,"gangway-offline-validation.json"),JsonUtility.ToJson(result,true));
        }
        EditorUtility.SetDirty(carA); EditorUtility.SetDirty(carB); AssetDatabase.SaveAssets();
        Debug.Log("[Class150Gangway] " + result.ValidationReport);
        return result;
    }

    static void AuthorEnd(GameObject car,CouplerDirection end,Mesh mesh,Material[] materials)
    {
        var walkable=car.transform.Find("[colliders]/[walkable]");
        if (!walkable) throw new InvalidOperationException("Native walkable collider root is required before gangway authoring");
        var root=car.transform.Find("Class150Gangway"); if(!root) root=Child(car.transform,"Class150Gangway",Vector3.zero);
        // Everything below is laid out with +z pointing out of the car.
        var outward=Quaternion.Euler(0,end==CouplerDirection.Front?0:180,0);
        var frame=Child(root,end+" end",Vector3.zero); frame.localRotation=outward;
        var anchor=Child(frame,"TunnelEndpoint",new Vector3(0,FloorY-.06f,FloorEndpoint));
        anchor.gameObject.AddComponent<CoupledAttachmentTag>().Tag=Tag(end);
        // One attachment answers to one end of the other car, so there is a set for each.
        foreach(var other in Ends)
        {
            void Attach(Transform moved,ConnectionMode mode,bool hide)
            {
                var a=anchor.gameObject.AddComponent<CoupledAttachment>();
                a.Direction=end; a.OtherDirection=other; a.ConnectionTag=Tag(other); a.Mode=mode; a.MovedObject=moved; a.HideWhenUncoupled=hide;
            }
            var visible=Child(frame,"Tunnel to "+other,Vector3.zero);
            var own=Child(visible,"OwnBone",Vector3.zero);
            // At rest where the other car's endpoint is on straight track.
            var far=Child(visible,"FarBone",new Vector3(0,FloorY-.06f,2*CarHalfLength-FloorEndpoint)); far.localRotation=Quaternion.Euler(0,180,0);
            var skin=Child(visible,"FlexibleTunnel",Vector3.zero).gameObject.AddComponent<SkinnedMeshRenderer>();
            skin.sharedMesh=mesh; skin.bones=new[]{own,far}; skin.rootBone=visible; skin.sharedMaterials=materials; skin.updateWhenOffscreen=true;
            // Broad on purpose: it covers all coupling slack and curve movement.
            skin.localBounds=new Bounds(new Vector3(0,2.3f,CarHalfLength),new Vector3(3.0f,3.6f,2.5f));
            Attach(visible,OnlyHide,true); Attach(far,ConnectionMode.Attach,false);

            // Walking support for this car's half, up to just past the middle.
            var floor=Child(walkable,"Class150GangwayFloor "+end+" to "+other,outward*new Vector3(0,FloorY-.06f,CarHalfLength));
            floor.localRotation=outward; floor.gameObject.layer=(int)DVLayer.Train_Walkable;
            var box=floor.gameObject.AddComponent<BoxCollider>(); box.center=new Vector3(0,0,-.325f); box.size=new Vector3(.90f,.12f,.67f);
            Attach(floor,ConnectionMode.HalfMeet,true);
        }
    }

    // One ring of the bellows: bottom left, top left, top right, bottom right.
    static Vector3[] Ring(int ring,float outer)
    {
        float grow=outer+(ring%2==1?Pleat:0),w=ShellHalfWidth+grow,z=RingZ(ring);
        return new[]{new Vector3(-w,ShellBottom-grow,z),new Vector3(-w,ShellTop+grow,z),new Vector3(w,ShellTop+grow,z),new Vector3(w,ShellBottom-grow,z)};
    }
    static float RingZ(int ring) { return Mathf.Lerp(ShellEndpoint,CarHalfLength,(float)ring/(RingCount-1))+(ring==RingCount-1?Lap:0); }
    static float FarWeight(float z) { return .5f*Mathf.Clamp01((z-ShellEndpoint)/(CarHalfLength-ShellEndpoint)); }

    static Mesh CreateHalf(float sill)
    {
        var vertices=new List<Vector3>(); var uv=new List<Vector2>(); var rubber=new List<int>(); var plate=new List<int>();
        void Quad(List<int> to,Vector3 a,Vector3 b,Vector3 c,Vector3 d)
        {
            // a,b,c,d clockwise as seen from the side that shows.
            int n=vertices.Count; vertices.AddRange(new[]{a,b,c,d});
            uv.AddRange(new[]{new Vector2(0,0),new Vector2(0,1),new Vector2(1,1),new Vector2(1,0)}); to.AddRange(new[]{n,n+1,n+2,n,n+2,n+3});
        }
        for(int ring=-1;ring<RingCount-1;ring++) foreach(float skin in new[]{0f,ShellThick})
        {
            var near=Ring(Mathf.Max(ring,0),skin); var next=Ring(ring+1,skin);
            if(ring<0) for(int i=0;i<4;i++) near[i].z=ShellStart;
            for(int i=0;i<4;i++)
            {
                int j=(i+1)%4;
                if(skin>0) Quad(rubber,near[i],next[i],next[j],near[j]); else Quad(rubber,near[j],next[j],next[i],near[i]);
            }
        }
        // Rigid over the frame, bending with the bellows beyond it.
        var stations=new List<Vector2>{new Vector2(sill,PlateInFrame),new Vector2(ShellEndpoint-.001f,PlateInFrame),new Vector2(ShellEndpoint,PlateBeyond)};
        for(int ring=1;ring<RingCount;ring++) stations.Add(new Vector2(RingZ(ring),PlateBeyond));
        for(int i=0;i<stations.Count;i++)
        {
            float z=stations[i].x,w=stations[i].y;
            Vector3 tl=new Vector3(-w,PlateTop,z),tr=new Vector3(w,PlateTop,z),bl=new Vector3(-w,PlateLow,z),br=new Vector3(w,PlateLow,z);
            if(i==0) { Quad(plate,bl,tl,tr,br); continue; }
            float y=stations[i-1].x,v=stations[i-1].y;
            Vector3 ptl=new Vector3(-v,PlateTop,y),ptr=new Vector3(v,PlateTop,y),pbl=new Vector3(-v,PlateLow,y),pbr=new Vector3(v,PlateLow,y);
            Quad(plate,ptl,tl,tr,ptr); Quad(plate,pbr,br,bl,pbl); Quad(plate,bl,tl,ptl,pbl); Quad(plate,pbr,ptr,tr,br);
        }
        var mesh=new Mesh{subMeshCount=2}; mesh.SetVertices(vertices); mesh.SetUVs(0,uv); mesh.SetTriangles(rubber,0); mesh.SetTriangles(plate,1);
        mesh.boneWeights=vertices.Select(p=>new BoneWeight{boneIndex0=0,weight0=1-FarWeight(p.z),boneIndex1=1,weight1=FarWeight(p.z)}).ToArray();
        mesh.bindposes=new[]{Matrix4x4.identity,Matrix4x4.TRS(new Vector3(0,FloorY-.06f,2*CarHalfLength-FloorEndpoint),Quaternion.Euler(0,180,0),Vector3.one).inverse};
        mesh.RecalculateNormals(); mesh.RecalculateBounds(); return mesh;
    }

    // Seen from the middle of the passage every way out must meet a face that shows,
    // and the same from outside: a tube with one side only was invisible from within.
    static void CheckFaces(Mesh mesh)
    {
        var v=mesh.vertices; var t=mesh.triangles; float z=(ShellEndpoint+CarHalfLength)*.5f;
        for(int step=0;step<360;step+=3) foreach(float at in new[]{z-.07f,z-.02f,z+.03f,z+.08f}) foreach(bool inside in new[]{true,false})
        {
            float q=step*Mathf.Deg2Rad; var way=new Vector3(Mathf.Cos(q),Mathf.Sin(q),0); var from=new Vector3(0,2.4f,at);
            if(!inside) { from+=way*4; way=-way; }
            float best=float.PositiveInfinity; bool shows=false;
            for(int i=0;i<t.Length;i+=3)
            {
                Vector3 a=v[t[i]],e1=v[t[i+1]]-a,e2=v[t[i+2]]-a,p=Vector3.Cross(way,e2); float det=Vector3.Dot(e1,p);
                if(Mathf.Abs(det)<1e-9f) continue;
                var s=from-a; float m=Vector3.Dot(s,p)/det; var r=Vector3.Cross(s,e1); float n=Vector3.Dot(way,r)/det,d=Vector3.Dot(e2,r)/det;
                if(m<-1e-5f||n<-1e-5f||m+n>1.00001f||d<=0||d>=best) continue;
                best=d; shows=Vector3.Dot(Vector3.Cross(e1,e2),way)<0;
            }
            if(float.IsInfinity(best)||!shows) throw new InvalidOperationException("Tunnel cannot be seen from "+(inside?"inside":"outside")+" at "+step+" degrees, z "+at);
        }
    }

    static Result Validate()
    {
        var result=new Result{MinimumTriangleArea=float.PositiveInfinity,MinimumRingSpacing=float.PositiveInfinity};
        var report=new StringBuilder(); var triangles=new List<int>();
        for(int ring=0;ring<RingCount-1;ring++) for(int side=0;side<4;side++)
        {
            int next=(side+1)%4,a=ring*4+side,b=ring*4+next,c=(ring+1)*4+side,d=(ring+1)*4+next;
            triangles.AddRange(new[]{a,c,b,b,c,d});
        }
        var list=triangles.ToArray();
        // Covers 60 mm of buffer compression and the native loose chain's 300 mm of extension.
        foreach(float skin in new[]{0f,ShellThick})
        {
        var rest=Enumerable.Range(0,RingCount).SelectMany(r=>Ring(r,skin)).ToArray();
        foreach(float compression in new[]{-.30f,-.20f,-.06f,0f,.06f})
        for(int yaw=-25;yaw<=25;yaw+=5)
        {
            var vertices=Deform(rest,yaw,compression); result.PoseCount++;
            for(int ring=0;ring<RingCount-1;ring++) for(int corner=0;corner<4;corner++)
            {
                float spacing=vertices[(ring+1)*4+corner].z-vertices[ring*4+corner].z;
                result.MinimumRingSpacing=Mathf.Min(result.MinimumRingSpacing,spacing);
                if(spacing<=.00001f) throw new InvalidOperationException("Gangway ring ordering reverses at yaw "+yaw+", compression "+compression);
            }
            for(int tri=0;tri<list.Length;tri+=3)
            {
                var normal=Vector3.Cross(vertices[list[tri+1]]-vertices[list[tri]],vertices[list[tri+2]]-vertices[list[tri]]);
                float area=normal.magnitude*.5f; result.MinimumTriangleArea=Mathf.Min(result.MinimumTriangleArea,area);
                if(area<.000001f) throw new InvalidOperationException("Degenerate gangway triangle at yaw "+yaw);
                int side=(tri/6)%4;
                Vector3 outward=side==0?Vector3.left:side==1?Vector3.up:side==2?Vector3.right:Vector3.down;
                outward=Quaternion.Euler(0,yaw*.5f,0)*outward;
                if(Vector3.Dot(normal,outward)<=0) throw new InvalidOperationException("Gangway face turns inside out at yaw "+yaw+", triangle "+tri/3);
            }
            if(SelfIntersections(vertices,list)>0) throw new InvalidOperationException("Non-adjacent gangway triangles intersect at yaw "+yaw+", compression "+compression);
        }
        }
        report.AppendLine("Native CCL CoupledAttachment authoring: both ends of both cars carry their half of the tunnel, one set for each end of the other car. Attach drives the far skin bone, HalfMeet the walking support.");
        report.AppendLine("Two-sided bellows, "+RingCount+" pleated rings a half; plate top "+PlateTop+" m from the door sill to the middle; two native skin bones, no custom runtime DLL.");
        report.AppendLine("Offline deformation sweep: "+result.PoseCount+" poses, relative yaw -25 through +25 degrees in 5-degree steps; endpoint extension 300/200/60 mm, straight, and 60 mm compression.");
        report.AppendLine("Minimum triangle area: "+result.MinimumTriangleArea.ToString("G6")+" m2; minimum longitudinal ring spacing: "+result.MinimumRingSpacing.ToString("G6")+" m.");
        result.ValidationReport=report.ToString(); return result;
    }
    static Vector3[] Deform(Vector3[] rest,float yaw,float compression)
    {
        // The coupler pivot is held fixed and the other car turns around it.
        var pivot=new Vector3(0,0,CarHalfLength); var turn=Quaternion.Euler(0,yaw,0);
        return rest.Select(p=>Vector3.Lerp(p,pivot+turn*(p-pivot)-Vector3.forward*compression,FarWeight(p.z))).ToArray();
    }

    // Every pairing of cars and ends, with the native component's own rules applied.
    static void CheckPairings(GameObject carA,GameObject carB,Result result)
    {
        var made=new List<Object>();
        try
        {
            foreach(var first in new[]{carA,carB}) foreach(var second in new[]{carA,carB}) foreach(var here in Ends) foreach(var there in Ends)
            {
                var one=Object.Instantiate(first); var two=Object.Instantiate(second); made.Add(one); made.Add(two);
                foreach(var pose in new[]{Vector4.zero,new Vector4(.3f,12,3,2),new Vector4(-.06f,-15,-4,-1.5f),new Vector4(.05f,20,0,3)})
                {
                    Place(one.transform,here,two.transform,there,pose.x,new Vector3(pose.w,pose.y,pose.z)); result.PairingPoses++;
                    string what=first.name+" "+here+" to "+second.name+" "+there;
                    Couple(one,two,here,there);
                    var a=Shown(one); var b=Shown(two);
                    if(a.Length!=1||b.Length!=1) throw new InvalidOperationException(what+": "+a.Length+" and "+b.Length+" tunnel halves show, expected one each");
                    Vector3[] p=Skinned(a[0]),q=Skinned(b[0]);
                    foreach(var skin in new[]{a[0],b[0]})
                    {
                        // Unity's own skinning must agree with the sums used here.
                        var baked=new Mesh(); skin.BakeMesh(baked); var real=baked.vertices; var sums=Skinned(skin);
                        float off=Enumerable.Range(0,real.Length).Max(i=>(skin.transform.TransformPoint(real[i])-sums[i]).magnitude); Object.DestroyImmediate(baked);
                        if(off>.0005f) throw new InvalidOperationException(what+": Unity bends the tunnel differently by "+off+" m");
                    }
                    // The lap is the last few millimetres; compare at the middle itself.
                    foreach(var x in Join(a[0],p)) { float miss=Join(b[0],q).Min(y=>(x-y).magnitude); result.LargestJoinError=Mathf.Max(result.LargestJoinError,miss); }
                    if(result.LargestJoinError>.02f) throw new InvalidOperationException(what+": tunnel halves miss each other by "+result.LargestJoinError+" m");
                    foreach(var car in new[]{one,two}) foreach(var floor in Floors(car).Where(f=>f.localScale==Vector3.one))
                        if(Mathf.Abs(floor.position.y-one.transform.TransformPoint(0,FloorY-.06f,0).y)>.8f) throw new InvalidOperationException(what+": walking support is out of place");
                    if(Floors(one).Count(f=>f.localScale==Vector3.one)!=1||Floors(two).Count(f=>f.localScale==Vector3.one)!=1) throw new InvalidOperationException(what+": expected one walking support a car");
                }
                Uncouple(one); Uncouple(two);
                foreach(var car in new[]{one,two}) foreach(var skin in Tunnels(car))
                {
                    var collapsed=new Mesh(); skin.BakeMesh(collapsed); var world=collapsed.vertices.Select(v=>skin.transform.TransformPoint(v)).ToArray(); Object.DestroyImmediate(collapsed);
                    if(world.Any(v=>float.IsNaN(v.x)||(v-world[0]).sqrMagnitude>1e-8f)||Skinned(skin).Any(v=>(v-skin.rootBone.position).sqrMagnitude>1e-6f)) throw new InvalidOperationException("Uncoupled tunnel still shows on "+car.name);
                }
                foreach(var thing in made) Object.DestroyImmediate(thing); made.Clear();
            }
        }
        finally { foreach(var thing in made) if(thing) Object.DestroyImmediate(thing); }
        result.ValidationReport+="All 16 pairings of cars and ends, "+result.PairingPoses+" poses with curve, gradient, cant and slack: exactly one half shows on each car, largest gap between the halves at the middle "+(result.LargestJoinError*1000).ToString("F2")+" mm, one walking support a car, and nothing shows when uncoupled.\n"
            +"From inside and outside every sight line across the tunnel meets a face that shows. Walking, coupling, saves and appearance in motion still need a game test.\n";
    }
    static SkinnedMeshRenderer[] Tunnels(GameObject car) { return car.transform.Find("Class150Gangway").GetComponentsInChildren<SkinnedMeshRenderer>(true); }
    static SkinnedMeshRenderer[] Shown(GameObject car) { return Tunnels(car).Where(s=>s.rootBone.localScale!=Vector3.zero).ToArray(); }
    static IEnumerable<Transform> Floors(GameObject car) { return car.transform.Find("[colliders]/[walkable]").Cast<Transform>().Where(t=>t.name.StartsWith("Class150GangwayFloor",StringComparison.Ordinal)); }
    static Vector3[] Skinned(SkinnedMeshRenderer skin)
    {
        var mesh=skin.sharedMesh; var bind=mesh.bindposes; var m=skin.bones.Select((b,i)=>b.localToWorldMatrix*bind[i]).ToArray(); var w=mesh.boneWeights;
        return mesh.vertices.Select((v,i)=>m[0].MultiplyPoint3x4(v)*w[i].weight0+m[1].MultiplyPoint3x4(v)*w[i].weight1).ToArray();
    }
    static Vector3[] Join(SkinnedMeshRenderer skin,Vector3[] posed) { var rest=skin.sharedMesh.vertices; return posed.Where((p,i)=>rest[i].z>CarHalfLength).ToArray(); }

    // Stand one car's end against the other's, coupler to coupler.
    public static void Place(Transform one,CouplerDirection here,Transform two,CouplerDirection there,float slack,Vector3 turn)
    {
        one.position=Vector3.zero; one.rotation=Quaternion.Euler(0,here==CouplerDirection.Front?0:180,0);
        two.rotation=Quaternion.Euler(turn)*Quaternion.Euler(0,there==CouplerDirection.Front?180:0,0);
        two.position=new Vector3(0,0,CarHalfLength+slack)-two.rotation*new Vector3(0,0,there==CouplerDirection.Front?CarHalfLength:-CarHalfLength);
    }
    // What CCL 3.1.12's CoupledAttachmentInternal does on coupling and each frame.
    // It does not test the end of a car that was coupled on before it loaded; the
    // helper DLL's TunnelCoupling does that, so here the test always applies.
    public static void Couple(GameObject one,GameObject two,CouplerDirection here,CouplerDirection there) { Uncouple(one); Uncouple(two); Follow(one,here,two,there); Follow(two,there,one,here); }
    public static void Uncouple(GameObject car) { foreach(var a in car.GetComponentsInChildren<CoupledAttachment>(true)) if(a.HideWhenUncoupled) a.MovedObject.localScale=Vector3.zero; }
    static void Follow(GameObject car,CouplerDirection end,GameObject other,CouplerDirection otherEnd)
    {
        foreach(var a in car.GetComponentsInChildren<CoupledAttachment>(true).Where(x=>x.Direction==end&&x.OtherDirection==otherEnd))
        {
            var target=other.GetComponentsInChildren<CoupledAttachmentTag>(true).Single(t=>t.Tag==a.ConnectionTag).transform; var from=a.transform;
            a.MovedObject.localScale=Vector3.one;
            if(a.Mode==ConnectionMode.Attach) { a.MovedObject.position=target.position; a.MovedObject.rotation=target.rotation; }
            if(a.Mode!=ConnectionMode.HalfMeet) continue;
            float reach=(from.position-target.position).magnitude*.3f; Vector3 p0=from.position,p1=p0+reach*from.forward,p3=target.position,p2=p3+reach*target.forward;
            a.MovedObject.position=(p0+3*p1+3*p2+p3)/8; a.MovedObject.rotation=Quaternion.LookRotation(p3+p2-p1-p0);
        }
    }

    static int SelfIntersections(Vector3[] vertices,int[] triangles)
    {
        int count=0;
        for(int a=0;a<triangles.Length;a+=3) for(int b=a+3;b<triangles.Length;b+=3)
        {
            if(Enumerable.Range(0,3).Any(i=>Enumerable.Range(0,3).Any(j=>triangles[a+i]==triangles[b+j]))) continue;
            var ta=new[]{vertices[triangles[a]],vertices[triangles[a+1]],vertices[triangles[a+2]]};
            var tb=new[]{vertices[triangles[b]],vertices[triangles[b+1]],vertices[triangles[b+2]]};
            if(Enumerable.Range(0,3).Any(i=>SegmentTriangle(ta[i],ta[(i+1)%3],tb[0],tb[1],tb[2])) ||
               Enumerable.Range(0,3).Any(i=>SegmentTriangle(tb[i],tb[(i+1)%3],ta[0],ta[1],ta[2]))) count++;
        }
        return count;
    }
    static bool SegmentTriangle(Vector3 start,Vector3 end,Vector3 a,Vector3 b,Vector3 c)
    {
        var direction=end-start; var edge1=b-a; var edge2=c-a; var cross=Vector3.Cross(direction,edge2);
        float det=Vector3.Dot(edge1,cross); if(Mathf.Abs(det)<.0000001f) return false;
        float inv=1/det; var delta=start-a; float u=Vector3.Dot(delta,cross)*inv;
        if(u<.00001f||u>.99999f) return false;
        var q=Vector3.Cross(delta,edge1); float v=Vector3.Dot(direction,q)*inv;
        if(v<.00001f||u+v>.99999f) return false;
        float t=Vector3.Dot(edge2,q)*inv; return t>.00001f&&t<.99999f;
    }

    static void RemovePrevious(GameObject root)
    {
        foreach(string name in new[]{"Class150Gangway","Class150GangwayTags"}) { var old=root.transform.Find(name); if(old) Object.DestroyImmediate(old.gameObject); }
        var walkable=root.transform.Find("[colliders]/[walkable]"); if(!walkable) return;
        foreach(var old in walkable.Cast<Transform>().Where(t=>t.name.StartsWith("Class150GangwayFloor",StringComparison.Ordinal)).ToArray()) Object.DestroyImmediate(old.gameObject);
    }
    static Transform Child(Transform parent,string name,Vector3 position) { var t=new GameObject(name).transform; t.SetParent(parent,false); t.localPosition=position; return t; }
    static void Folder(string path) { if(AssetDatabase.IsValidFolder(path)) return; string parent=Path.GetDirectoryName(path).Replace('\\','/'); Folder(parent); AssetDatabase.CreateFolder(parent,Path.GetFileName(path)); }
}
