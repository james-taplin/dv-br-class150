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
// no custom runtime behaviour: the far skin bone follows the tagged B car endpoint,
// and native HalfMeet positions the walking plate between the two floor endpoints.
public static class Class150Gangway
{
    const float CarHalfLength = 10.69565f;
    const float ShellEndpoint = 10.5f, FloorEndpoint = 10.218270f, FloorY = 1.29643f;
    const float ShellBottom = 1.265f, ShellTop = 3.365f, ShellHalfWidth = .45f;
    const int RingCount = 11;
    const string ShellTag = "dvrt_class150_inner_shell";
    const string FloorTag = "dvrt_class150_inner_floor";

    [Serializable] public sealed class Result
    {
        public string[] AssetPaths;
        public string ValidationReport;
        public int PoseCount;
        public float MinimumTriangleArea;
        public float MinimumRingSpacing;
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

        var root=Child(carA.transform,"Class150Gangway",Vector3.zero);
        var ownBone=Child(root,"OwnEndpointBone",new Vector3(0,0,-ShellEndpoint));
        // Rest pose is the complete, straight A+B consist, with B behind A. The
        // authored B prefab remains centred at its own origin; only this bone's bind
        // pose includes the known straight consist spacing.
        var farBone=Child(root,"CoupledEndpointBone",new Vector3(0,0,ShellEndpoint-2*CarHalfLength));
        var bTags=Child(carB.transform,"Class150GangwayTags",Vector3.zero);
        Child(bTags,"ShellEndpoint",new Vector3(0,0,ShellEndpoint)).gameObject.AddComponent<CoupledAttachmentTag>().Tag=ShellTag;
        var attach=root.gameObject.AddComponent<CoupledAttachment>();
        attach.Direction=CouplerDirection.Rear; attach.OtherDirection=CouplerDirection.Front;
        attach.ConnectionTag=ShellTag; attach.Mode=ConnectionMode.Attach; attach.MovedObject=farBone; attach.HideWhenUncoupled=false;

        var skin=Child(root,"FlexibleBellows",Vector3.zero).gameObject.AddComponent<SkinnedMeshRenderer>();
        var mesh=CreateShell(); mesh.name="Class150 flexible bellows";
        mesh.bindposes=new[]{ownBone.worldToLocalMatrix*skin.transform.localToWorldMatrix,farBone.worldToLocalMatrix*skin.transform.localToWorldMatrix};
        string meshPath=assets+"/gangway-bellows.asset"; AssetDatabase.CreateAsset(mesh,meshPath);
        skin.sharedMesh=mesh; skin.bones=new[]{ownBone,farBone}; skin.rootBone=root; skin.sharedMaterial=rubber;
        skin.updateWhenOffscreen=true;
        // Relative-car motion stays within the native chain's slack (0.2-0.3 m),
        // but use a deliberately broad local bound so deformation never disappears.
        skin.localBounds=new Bounds(new Vector3(0,2.3f,-CarHalfLength),new Vector3(3.0f,3.6f,2.5f));

        var floorAnchor=Child(root,"FloorEndpoint",new Vector3(0,FloorY-.06f,-FloorEndpoint));
        floorAnchor.localRotation=Quaternion.Euler(0,180,0);
        var floorTarget=Child(bTags,"FloorEndpoint",new Vector3(0,FloorY-.06f,FloorEndpoint));
        floorTarget.gameObject.AddComponent<CoupledAttachmentTag>().Tag=FloorTag;
        // Hide the common ancestor of both bones AND the renderer. Shrinking
        // just the far bone leaves visible triangles drooping to its origin.
        // Match the native midpoint frame at rest before preserving world poses.
        var visibleRoot=Child(root,"ConnectedBellows",new Vector3(0,FloorY-.06f,-CarHalfLength));
        visibleRoot.localRotation=Quaternion.Euler(0,180,0);
        ownBone.SetParent(visibleRoot,true); farBone.SetParent(visibleRoot,true); skin.transform.SetParent(visibleRoot,true); skin.rootBone=visibleRoot;
        var hide=floorAnchor.gameObject.AddComponent<CoupledAttachment>();
        hide.Direction=CouplerDirection.Rear; hide.OtherDirection=CouplerDirection.Front;
        hide.ConnectionTag=FloorTag; hide.Mode=ConnectionMode.HalfMeet;
        hide.MovedObject=visibleRoot; hide.HideWhenUncoupled=true;
        var walkable=carA.transform.Find("[colliders]/[walkable]");
        if (!walkable) throw new InvalidOperationException("Native walkable collider root is required before gangway authoring");
        var floor=GameObject.CreatePrimitive(PrimitiveType.Cube); floor.name="Class150GangwayFloor"; floor.transform.SetParent(walkable,false);
        floor.transform.localPosition=new Vector3(0,FloorY-.06f,-CarHalfLength); floor.transform.localScale=new Vector3(.76f,.12f,1.32f);
        floor.GetComponent<Renderer>().sharedMaterial=plate; floor.layer=(int)DVLayer.Train_Walkable;
        var halfMeet=floorAnchor.gameObject.AddComponent<CoupledAttachment>();
        halfMeet.Direction=CouplerDirection.Rear; halfMeet.OtherDirection=CouplerDirection.Front;
        halfMeet.ConnectionTag=FloorTag; halfMeet.Mode=ConnectionMode.HalfMeet; halfMeet.MovedObject=floor.transform; halfMeet.HideWhenUncoupled=true;

        // Reproduce the native uncoupled action on the actual Unity skin, not an
        // algebraic vertex proxy. Every world-space triangle must collapse.
        visibleRoot.localScale=Vector3.zero;
        var collapsed=new Mesh(); skin.BakeMesh(collapsed);
        var collapsedWorld=collapsed.vertices.Select(v=>skin.transform.TransformPoint(v)).ToArray();
        if(collapsedWorld.Any(v=>float.IsNaN(v.x)||float.IsNaN(v.y)||float.IsNaN(v.z)) || collapsedWorld.Any(v=>(v-collapsedWorld[0]).sqrMagnitude>1e-8f))
            throw new InvalidOperationException("Uncoupled gangway still has visible world-space triangles");
        visibleRoot.localScale=Vector3.one; Object.DestroyImmediate(collapsed);

        var result=Validate(mesh);
        result.ValidationReport+="\nActual Unity SkinnedMeshRenderer.BakeMesh at native uncoupled scale: all world-space triangles collapse under the common renderer/bone ancestor. Coupled geometry restores at scale one.\n";
        result.AssetPaths=new[]{meshPath,rubberPath,platePath};
        if(!string.IsNullOrEmpty(evidenceDirectory))
        {
            Directory.CreateDirectory(evidenceDirectory);
            File.WriteAllText(Path.Combine(evidenceDirectory,"gangway-offline-validation.txt"),result.ValidationReport);
            File.WriteAllText(Path.Combine(evidenceDirectory,"gangway-offline-validation.json"),JsonUtility.ToJson(result,true));
            RenderDeformed(mesh,rubber,0,Path.Combine(evidenceDirectory,"gangway-straight.png"));
            RenderDeformed(mesh,rubber,25,Path.Combine(evidenceDirectory,"gangway-curve25.png"));
        }
        EditorUtility.SetDirty(carA); EditorUtility.SetDirty(carB); AssetDatabase.SaveAssets();
        Debug.Log("[Class150Gangway] " + result.ValidationReport);
        return result;
    }

    static Mesh CreateShell()
    {
        var vertices=new Vector3[RingCount*4]; var uv=new Vector2[vertices.Length]; var weights=new BoneWeight[vertices.Length];
        var triangles=new List<int>();
        for(int ring=0;ring<RingCount;ring++)
        {
            float t=(float)ring/(RingCount-1);
            float pleat=(ring%2==1)?.018f:0;
            float z=Mathf.Lerp(-ShellEndpoint,ShellEndpoint-2*CarHalfLength,t);
            float w=ShellHalfWidth+pleat, low=ShellBottom-pleat, high=ShellTop+pleat;
            var section=new[]{new Vector3(-w,low,z),new Vector3(-w,high,z),new Vector3(w,high,z),new Vector3(w,low,z)};
            for(int corner=0;corner<4;corner++)
            {
                int index=ring*4+corner; vertices[index]=section[corner]; uv[index]=new Vector2((float)corner/4,ring*.5f);
                weights[index]=new BoneWeight{boneIndex0=0,weight0=1-t,boneIndex1=1,weight1=t};
            }
            if(ring==RingCount-1) continue;
            for(int side=0;side<4;side++)
            {
                int next=(side+1)%4,a=ring*4+side,b=ring*4+next,c=(ring+1)*4+side,d=(ring+1)*4+next;
                triangles.AddRange(new[]{a,b,c,b,d,c});
            }
        }
        var mesh=new Mesh(); mesh.vertices=vertices; mesh.uv=uv; mesh.triangles=triangles.ToArray(); mesh.boneWeights=weights;
        mesh.RecalculateNormals(); mesh.RecalculateBounds(); return mesh;
    }

    static Result Validate(Mesh mesh)
    {
        var result=new Result{MinimumTriangleArea=float.PositiveInfinity,MinimumRingSpacing=float.PositiveInfinity};
        var rest=mesh.vertices; var triangles=mesh.triangles; var report=new StringBuilder();
        // The actual coupler pivot is held fixed; turning the B vehicle around that
        // pivot follows the geometry of two independently rotating native cars.
        // Covers 60 mm of buffer compression and the native loose chain's 300 mm of extension.
        foreach(float compression in new[]{-.30f,-.20f,-.06f,0f,.06f})
        for(int yaw=-25;yaw<=25;yaw+=5)
        {
            var vertices=Deform(rest,yaw,compression); result.PoseCount++;
            for(int ring=0;ring<RingCount-1;ring++) for(int corner=0;corner<4;corner++)
            {
                float spacing=vertices[ring*4+corner].z-vertices[(ring+1)*4+corner].z;
                result.MinimumRingSpacing=Mathf.Min(result.MinimumRingSpacing,spacing);
                if(spacing<=.00001f) throw new InvalidOperationException("Gangway ring ordering reverses at yaw "+yaw+", compression "+compression);
            }
            for(int tri=0;tri<triangles.Length;tri+=3)
            {
                var normal=Vector3.Cross(vertices[triangles[tri+1]]-vertices[triangles[tri]],vertices[triangles[tri+2]]-vertices[triangles[tri]]);
                float area=normal.magnitude*.5f; result.MinimumTriangleArea=Mathf.Min(result.MinimumTriangleArea,area);
                if(area<.000001f) throw new InvalidOperationException("Degenerate gangway triangle at yaw "+yaw);
                int side=(tri/6)%4;
                Vector3 outward=side==0?Vector3.left:side==1?Vector3.up:side==2?Vector3.right:Vector3.down;
                outward=Quaternion.Euler(0,yaw*.5f,0)*outward;
                if(Vector3.Dot(normal,outward)<=0) throw new InvalidOperationException("Gangway face turns inside out at yaw "+yaw+", triangle "+tri/3);
            }
            if(SelfIntersections(vertices,triangles)>0) throw new InvalidOperationException("Non-adjacent gangway triangles intersect at yaw "+yaw+", compression "+compression);
        }
        report.AppendLine("Native CCL CoupledAttachment authoring: A rear -> B front tagged endpoint, Attach mode drives the far skin bone; HalfMeet mode drives a 1.32 m walking plate.");
        report.AppendLine("Mesh: "+rest.Length+" vertices, "+triangles.Length/3+" triangles, "+RingCount+" pleated rectangular rings; two native skin bones, no custom runtime DLL.");
        report.AppendLine("Offline deformation sweep: "+result.PoseCount+" poses, relative B yaw -25 through +25 degrees in 5-degree steps; endpoint extension 300/200/60 mm, straight, and 60 mm compression.");
        report.AppendLine("Minimum triangle area: "+result.MinimumTriangleArea.ToString("G6")+" m2; minimum longitudinal ring spacing: "+result.MinimumRingSpacing.ToString("G6")+" m.");
        report.AppendLine("No collapsed triangles, inward faces, reversed ring ordering, or non-adjacent non-coplanar triangle intersections found in those poses.");
        report.AppendLine("The floor plate overlaps the measured source floor gap (0.95476 m straight). Its native midpoint attachment rotates between the floors; player walking, body collision clearance, coupling reload, derailment, and renderer mapping require user in-game testing.");
        report.AppendLine("Existing source gangway tips and closed end panels are retained. This validates the new flexible connector geometry, not an open walk-through passenger tunnel.");
        result.ValidationReport=report.ToString(); return result;
    }

    static Vector3[] Deform(Vector3[] rest,float yaw,float compression)
    {
        var rotation=Quaternion.Euler(0,yaw,0); var coupler=new Vector3(0,0,-CarHalfLength);
        var target=coupler+rotation*new Vector3(0,0,ShellEndpoint-CarHalfLength)+Vector3.forward*compression;
        var restTarget=new Vector3(0,0,ShellEndpoint-2*CarHalfLength);
        var output=new Vector3[rest.Length];
        for(int i=0;i<rest.Length;i++)
        { float weight=(float)(i/4)/(RingCount-1); output[i]=Vector3.Lerp(rest[i],target+rotation*(rest[i]-restTarget),weight); }
        return output;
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

    static void RenderDeformed(Mesh source,Material material,float yaw,string path)
    {
        var mesh=Object.Instantiate(source); mesh.vertices=Deform(source.vertices,yaw,0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
        var obj=new GameObject("Gangway validation render"); obj.layer=31; obj.AddComponent<MeshFilter>().sharedMesh=mesh; obj.AddComponent<MeshRenderer>().sharedMaterial=material;
        var light=new GameObject("Gangway QA light").AddComponent<Light>(); light.type=LightType.Directional; light.transform.rotation=Quaternion.Euler(35,-50,0); light.intensity=1.4f;
        var camera=new GameObject("Gangway QA camera").AddComponent<Camera>(); camera.transform.position=new Vector3(2.6f,3.15f,-8.7f); camera.transform.LookAt(new Vector3(0,2.3f,-CarHalfLength)); camera.orthographic=true; camera.orthographicSize=1.65f;
        camera.backgroundColor=new Color(.18f,.21f,.23f); camera.clearFlags=CameraClearFlags.SolidColor; camera.cullingMask=1<<31; light.cullingMask=1<<31;
        var rt=new RenderTexture(900,900,24); camera.targetTexture=rt; camera.Render(); RenderTexture.active=rt;
        var pixels=new Texture2D(900,900,TextureFormat.RGB24,false); pixels.ReadPixels(new Rect(0,0,900,900),0,0); pixels.Apply(); File.WriteAllBytes(path,pixels.EncodeToPNG()); RenderTexture.active=null;
        foreach(var thing in new Object[]{obj,light.gameObject,camera.gameObject,mesh,rt,pixels}) Object.DestroyImmediate(thing);
    }
    static void RemovePrevious(GameObject root)
    {
        foreach(string name in new[]{"Class150Gangway","Class150GangwayTags"}) { var old=root.transform.Find(name); if(old) Object.DestroyImmediate(old.gameObject); }
        var oldFloor=root.transform.Find("[colliders]/[walkable]/Class150GangwayFloor"); if(oldFloor) Object.DestroyImmediate(oldFloor.gameObject);
    }
    static Transform Child(Transform parent,string name,Vector3 position) { var t=new GameObject(name).transform; t.SetParent(parent,false); t.localPosition=position; return t; }
    static void Folder(string path) { if(AssetDatabase.IsValidFolder(path)) return; string parent=Path.GetDirectoryName(path).Replace('\\','/'); Folder(parent); AssetDatabase.CreateFolder(parent,Path.GetFileName(path)); }
}
