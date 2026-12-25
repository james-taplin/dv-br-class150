using CCL.Types.Proxies.Weather;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CCL.Types.Components;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

// Editor-only repair of owned source meshes and existing native LOD/motion data.
// Original FBXs, canonical identities, controls and runtime assemblies are untouched.
public static class Class150VisualRepair
{
    public const string NativeWindowGlass="Glass (window_d)";

    [Serializable] public sealed class Report
    {
        public string car;
        public int cabNormals,paintCorners,numberMeshes,wiperLodMeshes,removedReverseTriangles,removedReverseRenderers,lodRenderers;
        public int windscreenRevealTriangles,nativeCabGlassTriangles,wiperBladeTriangles;
        public string[] reverseNodes;
        public string normals="Original source geometric normals preserved. Matched clone diagnostics established AO atlas chart contamination as the visible cab-facet cause; rejected normal edits reverted.";
        public string yellowPaint="Front Yellow paint only: front-facing body/door paint UV0 uses body X/Y in metres, one repeated tile/metre. Artwork and material tint retained.";
        public bool originalFbxModified=false,runtimeValidated=false;
    }
    static readonly Dictionary<string,Report> Reports=new Dictionary<string,Report>();
    public static void PrepareBody(Transform body,string car,string folder)
    {
        var report=new Report{car=car};Reports[car]=report;
        foreach(var filter in body.GetComponentsInChildren<MeshFilter>(true).ToArray())
        {
            if(!filter.sharedMesh)continue;
            var renderer=filter.GetComponent<Renderer>();if(!renderer)continue;
            if(!renderer.sharedMaterials.Any(m=>m&&m.name=="Front Yellow"))continue;
            RepairCabSurface(body,filter,folder,report);
        }
        RecessUnderframe(body,car,folder);
        TrimWindscreenReveal(body,car,folder,report);
        if(car=="B")MatchUnitNumbers(body,folder,report);
        Need(report.paintCorners>0,"No selected source yellow paint found for "+car);
        Write(report);
    }
    // The three high spots belong to the source underframe, not the bogies.
    // Taper only their upper ends before generating the reverse faces and AO.
    static void RecessUnderframe(Transform body,string car,string folder)
    {
        foreach(int level in new[]{0,1,2})
        {
            var filter=body.GetComponentsInChildren<MeshFilter>(true)
                .Single(f=>f.name=="LOD"+level+"_"+car+"_Undercarriage");
            var toBody=body.worldToLocalMatrix*filter.transform.localToWorldMatrix;
            var fromBody=toBody.inverse;
            var mesh=Object.Instantiate(filter.sharedMesh);
            var vertices=mesh.vertices;
            for(int i=0;i<vertices.Length;i++)
            {
                var p=toBody.MultiplyPoint3x4(vertices[i]);
                if(p.y<=1.24f)continue;
                bool tab=Mathf.Abs(p.x)<.19f && p.z>5.98f && p.z<6.09f;
                bool strip=Mathf.Abs(p.x)>.43f && Mathf.Abs(p.x)<1.08f && p.z>4.60f && p.z<5.06f;
                bool bracket=p.x>.54f && p.x<.86f && p.z>.80f && p.z<1.35f;
                if(!tab&&!strip&&!bracket)continue;
                p.y=1.24f+(p.y-1.24f)*.55f;
                vertices[i]=fromBody.MultiplyPoint3x4(p);
            }
            mesh.name=filter.name+"_floor_clearance";
            mesh.vertices=vertices;mesh.RecalculateBounds();
            Save(mesh,folder);filter.sharedMesh=mesh;
        }
    }

    static void TrimWindscreenReveal(Transform body,string car,string folder,Report report)
    {
        var filters=body.GetComponentsInChildren<MeshFilter>(true);
        foreach(int lod in new[]{0,1})
        {
            var filter=filters.Single(f=>f.name=="LOD"+lod+"_"+car+"_Interior");
            var source=filter.sharedMesh;
            var toBody=body.worldToLocalMatrix*filter.transform.localToWorldMatrix;
            var vertices=source.vertices.Select(v=>toBody.MultiplyPoint3x4(v)).ToArray();
            var mesh=Object.Instantiate(source);
            mesh.name=source.name+"_windscreen_reveal_trim";
            int removed=0;
            for(int sub=0;sub<source.subMeshCount;sub++)
            {
                var indices=source.GetTriangles(sub);
                var remaining=new List<int>(indices.Length);
                for(int i=0;i<indices.Length;i+=3)
                {
                    var a=vertices[indices[i]];
                    var b=vertices[indices[i+1]];
                    var c=vertices[indices[i+2]];
                    var min=Vector3.Min(a,Vector3.Min(b,c));
                    var max=Vector3.Max(a,Vector3.Max(b,c));
                    // Remove the redundant upper-right reveal behind the fitted
                    // rubber. LOD1 joins some of these faces to the roof edge.
                    bool revealDepth=min.z>=10.178f&&max.z<=10.230f;
                    bool corner=min.x>=.84f&&max.x<=1.145f&&min.y>=3.20f;
                    bool roofEdge=lod==1&&min.x>.40f&&min.x<.42f&&max.x>1.045f&&max.x<1.06f
                        &&min.y>3.345f&&max.y>3.60f&&max.y<3.62f;
                    if(revealDepth&&(corner||roofEdge)){removed++;continue;}
                    remaining.Add(indices[i]);
                    remaining.Add(indices[i+1]);
                    remaining.Add(indices[i+2]);
                }
                if(remaining.Count!=indices.Length)mesh.SetTriangles(remaining,sub,false);
            }
            Need(removed>0,"No original upper-right windscreen reveal found on "+filter.name);
            // The later reverse-face pass uses the same trimmed index lists.
            Save(mesh,folder);
            filter.sharedMesh=mesh;
            report.windscreenRevealTriangles+=removed;
        }
    }
    static void RepairCabSurface(Transform body,MeshFilter filter,string folder,Report report)
    {
        var source=filter.sharedMesh;var p=source.vertices;var n=source.normals;var uv=source.uv;
        Need(n.Length==p.Length&&uv.Length==p.Length,"Missing source cab mesh channels "+filter.name);
        var toBody=body.worldToLocalMatrix*filter.transform.localToWorldMatrix;
        var normalToBody=toBody.inverse.transpose;
        var world=p.Select(v=>toBody.MultiplyPoint3x4(v)).ToArray();
        var materials=filter.GetComponent<Renderer>().sharedMaterials;
        var paintTriangles=new HashSet<int>();int triangle=0;
        for(int sub=0;sub<source.subMeshCount;sub++)
        {
            string material=sub<materials.Length&&materials[sub]?materials[sub].name:"";
            var tri=source.GetTriangles(sub);
            for(int t=0;t<tri.Length;t+=3,triangle++)
            {
                int a=tri[t],b=tri[t+1],c=tri[t+2];var centre=(world[a]+world[b]+world[c])/3;
                var localFace=Vector3.Cross(p[b]-p[a],p[c]-p[a]);
                var face=normalToBody.MultiplyVector(localFace).normalized;
                if(material=="Front Yellow"&&centre.z>9.8f&&Mathf.Abs(face.z)>.8f)paintTriangles.Add(triangle);
            }
        }
        // A source vertex can be shared by yellow and another material, or by
        // front and bevel faces. Isolate the selected triangle corners before
        // projecting so unselected artwork cannot inherit a changed coordinate.
        var result=ProjectYellowCorners(source,n,world,paintTriangles,filter.name+"_cab_surface_repair",report);
        Save(result,folder);filter.sharedMesh=result;
    }
    static Mesh ProjectYellowCorners(Mesh source,Vector3[] normals,Vector3[] bodyPoints,HashSet<int> projectedTriangles,string name,Report report)
    {
        var positions=source.vertices;var tangents=source.tangents;var colors=source.colors;
        var channels=new List<Vector4>[8];for(int ch=0;ch<8;ch++){channels[ch]=new List<Vector4>();source.GetUVs(ch,channels[ch]);}
        var originals=new List<int>();var projected=new List<bool>();var map=new Dictionary<long,int>();var slots=new List<int[]>();int triangle=0;
        for(int sub=0;sub<source.subMeshCount;sub++)
        {
            var tri=source.GetTriangles(sub);var output=new int[tri.Length];
            for(int t=0;t<tri.Length;t+=3,triangle++)for(int corner=0;corner<3;corner++)
            {
                int old=tri[t+corner];bool paint=projectedTriangles.Contains(triangle);long key=(long)old*2+(paint?1:0);int index;
                if(!map.TryGetValue(key,out index)){index=originals.Count;map.Add(key,index);originals.Add(old);projected.Add(paint);if(paint)report.paintCorners++;}
                output[t+corner]=index;
            }
            slots.Add(output);
        }
        var mesh=new Mesh{name=name,indexFormat=originals.Count>65535?IndexFormat.UInt32:IndexFormat.UInt16};
        mesh.vertices=originals.Select(i=>positions[i]).ToArray();mesh.normals=originals.Select(i=>normals[i]).ToArray();
        if(colors.Length==positions.Length)mesh.colors=originals.Select(i=>colors[i]).ToArray();
        for(int ch=0;ch<8;ch++)if(channels[ch].Count==positions.Length)
        {
            var output=new List<Vector4>();for(int i=0;i<originals.Count;i++)
            {var uv=channels[ch][originals[i]];if(ch==0&&projected[i]){uv.x=bodyPoints[originals[i]].x;uv.y=bodyPoints[originals[i]].y;}output.Add(uv);}mesh.SetUVs(ch,output);
        }
        mesh.subMeshCount=slots.Count;for(int sub=0;sub<slots.Count;sub++)mesh.SetTriangles(slots[sub],sub,false);mesh.RecalculateBounds();mesh.RecalculateTangents();
        if(tangents.Length==positions.Length)
        {var output=mesh.tangents;for(int i=0;i<originals.Count;i++)if(!projected[i])output[i]=tangents[originals[i]];mesh.tangents=output;}
        return mesh;
    }
    static void MatchUnitNumbers(Transform body,string folder,Report report)
    {
        for(int lod=0;lod<2;lod++)
        {
            string path="Assets/Class150/Art/Class150_A"+(lod==0?"":"_LOD"+lod)+".fbx";
            var asset=AssetDatabase.LoadAssetAtPath<GameObject>(path);Need(asset,"Missing source unit-number asset "+path);
            var source=asset.GetComponentsInChildren<MeshFilter>(true).Single(f=>f.name=="LOD"+lod+"_A_C1.001");
            var target=body.GetComponentsInChildren<MeshFilter>(true).Single(f=>f.name=="LOD"+lod+"_B_C1");
            var sourceMatrix=asset.transform.worldToLocalMatrix*source.transform.localToWorldMatrix;
            var targetMatrix=body.worldToLocalMatrix*target.transform.localToWorldMatrix;
            var conversion=targetMatrix.inverse*sourceMatrix;
            var mesh=Object.Instantiate(source.sharedMesh);mesh.name="LOD"+lod+"_B_unit_150234";
            mesh.vertices=mesh.vertices.Select(v=>conversion.MultiplyPoint3x4(v)).ToArray();
            mesh.normals=mesh.normals.Select(v=>conversion.inverse.transpose.MultiplyVector(v).normalized).ToArray();
            var tangents=mesh.tangents;
            if(tangents.Length==mesh.vertexCount)mesh.tangents=tangents.Select(t=>{var v=conversion.MultiplyVector(new Vector3(t.x,t.y,t.z)).normalized;return new Vector4(v.x,v.y,v.z,t.w);}).ToArray();
            mesh.RecalculateBounds();Save(mesh,folder);target.sharedMesh=mesh;report.numberMeshes++;
        }
    }
    public static void FinishBody(GameObject root,Transform body,string car,string folder)
    {
        var report=Reports[car];SplitWiperLod(body,car,folder,report);
        var removed=new List<string>();var cover=new Class150BodyPolish.Cover(body);
        foreach(var original in body.GetComponentsInChildren<MeshFilter>(true).ToArray())
        {
            if(!original||original.name.EndsWith("_inside",StringComparison.Ordinal)||!original.sharedMesh)continue;
            var reverse=original.transform.Find(original.name+"_inside");if(!reverse)continue;
            var back=reverse.GetComponent<MeshFilter>();if(!back||!back.sharedMesh)continue;
            var closed=ClosedTriangles(original.sharedMesh);
            // Decal/number back faces face the solid body and cannot be seen.
            bool decal=original.name.Contains("_Caution")||original.name.Contains("_DVRTBrand")||original.name.Contains("_RoofDecals")||original.name.EndsWith("_C1")||original.name.EndsWith("_C1.001");
            if(decal)for(int i=0;i<closed.Length;i++)closed[i]=true;
            else cover.Mark(original.transform,original.sharedMesh,closed);
            int count=closed.Count(v=>v);
            if(count==0)continue;
            Need(back.sharedMesh.triangles.Length/3==closed.Length,"Reverse/source triangle count mismatch "+original.name);
            report.removedReverseTriangles+=count;removed.Add(original.name+":"+count);
            if(count==closed.Length){Object.DestroyImmediate(reverse.gameObject);report.removedReverseRenderers++;}
            else
            {
                var mesh=Select(back.sharedMesh,(a,b,c,index)=>!closed[index],Matrix4x4.identity,original.name+"_selective_inside");
                Save(mesh,folder);back.sharedMesh=mesh;
            }
        }
        var panes=new Dictionary<string,List<MeshRenderer>>();
        foreach(var filter in root.GetComponentsInChildren<MeshFilter>(true))
        {
            if(!filter.name.StartsWith("LOD",StringComparison.Ordinal))continue;
            if(filter.name.EndsWith("_WiperLeft",StringComparison.Ordinal)||filter.name.EndsWith("_WiperRight",StringComparison.Ordinal))
                report.wiperBladeTriangles+=ApplyWiperBladeFinish(body,filter);
            bool mainBody=filter.name.EndsWith("_MainBody",StringComparison.Ordinal)||filter.name.EndsWith("_MainBody_inside",StringComparison.Ordinal);
            bool door=filter.name.Contains("_CabDoor")||filter.name.Contains("_Passenger");
            if(mainBody||door)report.nativeCabGlassTriangles+=SplitRainGlass(body,filter,folder,mainBody,panes);
        }
        BindRain(body,panes);
        Need(report.nativeCabGlassTriangles>0&&report.wiperBladeTriangles>0,"Missing cab glass or wiper blade geometry "+car);
        report.reverseNodes=removed.ToArray();Write(report);
        Need(report.wiperLodMeshes==2,"Expected two animated LOD1 wipers for "+car);
    }
    static int ApplyWiperBladeFinish(Transform body,MeshFilter filter)
    {
        var mesh=filter.sharedMesh;
        var renderer=filter.GetComponent<MeshRenderer>();
        var materials=renderer.sharedMaterials;
        Need(materials.Length==mesh.subMeshCount,"Missing wiper material slots "+filter.name);

        // The blade insert is the disconnected part that extends furthest down
        // the glass. Weld positions for the search so source UV seams don't cut it.
        var vertices=mesh.vertices;
        var keys=vertices.Select(PositionKey).ToArray();
        var toBody=body.worldToLocalMatrix*filter.transform.localToWorldMatrix;
        int tip=Enumerable.Range(0,vertices.Length).OrderBy(i=>toBody.MultiplyPoint3x4(vertices[i]).y).First();
        var bladeKeys=new HashSet<string>{keys[tip]};
        var triangles=mesh.triangles;
        int previousCount;
        do
        {
            previousCount=bladeKeys.Count;
            for(int i=0;i<triangles.Length;i+=3)
            {
                string a=keys[triangles[i]],b=keys[triangles[i+1]],c=keys[triangles[i+2]];
                if(!bladeKeys.Contains(a)&&!bladeKeys.Contains(b)&&!bladeKeys.Contains(c))continue;
                bladeKeys.Add(a);bladeKeys.Add(b);bladeKeys.Add(c);
            }
        }while(previousCount!=bladeKeys.Count);

        var blade=new List<int>();
        for(int sub=0;sub<materials.Length;sub++)
        {
            var indices=mesh.GetTriangles(sub);
            var arm=new List<int>(indices.Length);
            for(int i=0;i<indices.Length;i+=3)
            {
                var target=bladeKeys.Contains(keys[indices[i]])?blade:arm;
                target.Add(indices[i]);target.Add(indices[i+1]);target.Add(indices[i+2]);
            }
            if(arm.Count!=indices.Length)mesh.SetTriangles(arm,sub,false);
        }
        Need(blade.Count>0&&blade.Count<triangles.Length,"Wiper blade was not isolated "+filter.name);
        mesh.subMeshCount++;
        mesh.SetTriangles(blade,materials.Length,false);
        renderer.sharedMaterials=materials.Concat(new[]{Class150SurfaceMaterials.WiperBlade()}).ToArray();
        EditorUtility.SetDirty(mesh);
        return blade.Count/3;
    }

    static int SplitRainGlass(Transform body,MeshFilter filter,string folder,bool main,
        Dictionary<string,List<MeshRenderer>> panes)
    {
        var source=filter.sharedMesh;
        var materials=filter.GetComponent<MeshRenderer>().sharedMaterials;
        int slot=Array.FindIndex(materials,m=>m&&m.name=="Glass");
        if(slot<0)return 0;
        var toBody=body.worldToLocalMatrix*filter.transform.localToWorldMatrix;
        var points=source.vertices.Select(v=>toBody.MultiplyPoint3x4(v)).ToArray();
        var indices=source.GetTriangles(slot);
        int first=Enumerable.Range(0,slot).Sum(s=>(int)source.GetIndexCount(s)/3);
        var keys=new string[indices.Length/3];
        var retained=new List<int>();
        for(int i=0;i<indices.Length;i+=3)
        {
            var a=points[indices[i]];var b=points[indices[i+1]];var c=points[indices[i+2]];
            var p=(a+b+c)/3;
            string side=p.x>0?"Right":"Left";
            bool front=main&&p.z>10.20f&&p.y>2.4f&&Mathf.Abs(p.x)<1.2f;
            // The glass slot also includes narrow reveal and sill fragments.
            bool sidePane=Mathf.Abs(p.x)>1.18f&&p.y>2.18f&&p.y<3.01f
                &&Mathf.Abs(Vector3.Cross(b-a,c-a).normalized.x)>.7f;
            if(front)keys[i/3]="Front"+side;
            else if(sidePane&&main&&p.z>9.05f)keys[i/3]="Cab"+side;
            else if(sidePane&&main&&p.z<7.3f)
                keys[i/3]="Saloon"+side+(p.z< -7.4f?1:p.z< -4?2:p.z<0?3:p.z<4?4:5);
            else if(sidePane&&!main)keys[i/3]=filter.name.Substring(7).Replace("_inside","");
            else retained.AddRange(new[]{indices[i],indices[i+1],indices[i+2]});
        }
        if(retained.Count==indices.Length)return 0;
        foreach(string key in keys.Where(k=>k!=null).Distinct())
        {
            string name=filter.name+(key=="CabRight"?"_NativeCabGlass":"_Rain_"+key);
            var glass=Select(source,(a,b,c,t)=>t>=first&&t<first+keys.Length&&keys[t-first]==key,Matrix4x4.identity,name);
            var triangles=glass.GetTriangles(slot);glass.subMeshCount=1;glass.SetTriangles(triangles,0);
            glass.uv=glass.vertices.Select(v=>new Vector2(.5f,.5f)).ToArray();
            Save(glass,folder);
            var pane=new GameObject(name);pane.transform.SetParent(filter.transform,false);
            pane.AddComponent<MeshFilter>().sharedMesh=glass;
            var r=pane.AddComponent<MeshRenderer>();
            r.sharedMaterial=Class150SurfaceMaterials.NativeGlassPreview();
            r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;
            var grab=pane.AddComponent<MaterialGrabberRenderer>();
            grab.RenderersToAffect=new Renderer[]{r};
            grab.Replacements=new[]{new MaterialGrabberRenderer.IndexToName{RendererIndex=0,ReplacementName=NativeWindowGlass}};
            grab.OnValidate();
            if(!panes.ContainsKey(key))panes[key]=new List<MeshRenderer>();
            panes[key].Add(r);
        }
        var shell=Object.Instantiate(source);
        shell.name=filter.name+"_without_rain"+(source.name.EndsWith("_two_sided")?"_two_sided":"");
        shell.SetTriangles(retained,slot,false);Save(shell,folder);filter.sharedMesh=shell;
        return (indices.Length-retained.Count)/3;
    }

    static void BindRain(Transform body,Dictionary<string,List<MeshRenderer>> panes)
    {
        var windows=new List<WindowProxy>();
        foreach(var pair in panes)
        {
            string key=pair.Key;
            bool front=key.StartsWith("Front");
            bool fixedPane=front||key.StartsWith("Saloon")||key=="CabLeft"||key=="CabRight";
            var parent=fixedPane?body:pair.Value.First().GetComponentsInParent<Transform>(true).First(t=>t.name=="DoorMotion");
            var tr=new GameObject("Rain "+key).transform;tr.SetParent(parent,false);
            tr.rotation=body.rotation*Quaternion.Euler(0,front?0:key.Contains("Right")?90:-90,0);
            // DV projects rain in window space. The constant preview UVs cannot
            // generate tangents, and reversed inside faces need opposite handedness.
            foreach(var renderer in pair.Value)
            {
                var mesh=renderer.GetComponent<MeshFilter>().sharedMesh;
                var windowToMesh=renderer.transform.worldToLocalMatrix*tr.localToWorldMatrix;
                var right=windowToMesh.MultiplyVector(Vector3.right);
                var up=windowToMesh.MultiplyVector(Vector3.up);
                Need(mesh.normals.Length==mesh.vertexCount,"Missing glass normals "+mesh.name);
                mesh.tangents=mesh.normals.Select(n=>{
                    var t=Vector3.ProjectOnPlane(right,n).normalized;
                    var sign=Vector3.Dot(Vector3.Cross(n,t),up);
                    Need(Mathf.Abs(sign)>1e-6f,"Degenerate glass basis "+mesh.name);
                    return new Vector4(t.x,t.y,t.z,Mathf.Sign(sign));
                }).ToArray();
                EditorUtility.SetDirty(mesh);
            }
            var vertices=pair.Value.SelectMany(r=>r.GetComponent<MeshFilter>().sharedMesh.vertices.Select(v=>tr.InverseTransformPoint(r.transform.TransformPoint(v)))).ToArray();
            var bounds=new Bounds(vertices[0],Vector3.zero);foreach(var v in vertices)bounds.Encapsulate(v);
            tr.position=tr.TransformPoint(bounds.center);
            var w=tr.gameObject.AddComponent<WindowProxy>();
            w.sizeInMeters=new Vector2(bounds.size.x+.01f,bounds.size.y+.01f);
            w.visuals=pair.Value.ToArray();w.useBakedUVs=false;w.simulate=true;
            if(front)w.wipers=new[]{body.Find("Wiper_"+key.Substring(5)).GetComponent<WiperProxy>()};
            typeof(WindowProxy).GetMethod("CreateWindowEdges",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).Invoke(w,null);
            windows.Add(w);
        }
        // Share droplet textures among like-facing saloon panes and door leaves.
        foreach(string side in new[]{"Left","Right"})
        foreach(string family in new[]{"Saloon","Passenger"})
        {
            var group=windows.Where(w=>w.name.StartsWith("Rain "+family+side)).ToArray();
            if(group.Length<2)continue;
            group[0].duplicates=group.Skip(1).ToArray();
            foreach(var duplicate in group[0].duplicates)duplicate.simulate=false;
        }
        Need(windows.Count(w=>w.wipers.Length==1)==2,"Missing wiped glass");
    }

    static void SplitWiperLod(Transform body,string car,string folder,Report report)
    {
        var source=body.GetComponentsInChildren<MeshFilter>(true).Single(f=>f.name=="LOD1_"+car+"_WindscreenWipers");
        var originalToBody=body.worldToLocalMatrix*source.transform.localToWorldMatrix;
        foreach(int sign in new[]{-1,1})
        {
            string side=sign<0?"Left":"Right";var pivot=body.Find("Wiper_"+side);Need(pivot,"Missing native wiper pivot "+side);
            var toPivot=pivot.worldToLocalMatrix*source.transform.localToWorldMatrix;var vertices=source.sharedMesh.vertices;
            var mesh=Select(source.sharedMesh,(a,b,c,t)=>((originalToBody.MultiplyPoint3x4(vertices[a])+originalToBody.MultiplyPoint3x4(vertices[b])+originalToBody.MultiplyPoint3x4(vertices[c]))/3).x*sign>0,toPivot,"LOD1_"+car+"_Wiper"+side);
            Need(mesh.vertexCount>0,"Empty split LOD1 wiper "+car+side);Save(mesh,folder);
            var go=new GameObject(mesh.name);go.transform.SetParent(pivot,false);go.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=go.AddComponent<MeshRenderer>();renderer.sharedMaterials=source.GetComponent<Renderer>().sharedMaterials;
            report.wiperLodMeshes++;
        }
        // The source's derived inward copy is removed with it; these are solid
        // blade assemblies. LOD0 and LOD1 now inherit one native rotary phase.
        Object.DestroyImmediate(source.gameObject);
    }
    public static void IncludePersistentRenderers(Transform body)
    {
        var group=body.GetComponent<LODGroup>();Need(group,"Missing body LOD group");var lods=group.GetLODs();
        var extras=body.GetComponentsInChildren<Renderer>(true).Where(r=>!r.name.StartsWith("LOD",StringComparison.Ordinal)).ToArray();
        for(int i=0;i<lods.Length;i++)lods[i].renderers=lods[i].renderers.Concat(extras).Distinct().ToArray();
        group.SetLODs(lods);group.RecalculateBounds();
        string car=body.GetComponentsInChildren<MeshFilter>(true).Any(f=>f.name.StartsWith("LOD0_A_",StringComparison.Ordinal))?"A":"B";
        Reports[car].lodRenderers=extras.Length;Write(Reports[car]);
    }
    delegate bool Keep(int a,int b,int c,int triangle);
    static Mesh Select(Mesh source,Keep keep,Matrix4x4 matrix,string name)
    {
        var mesh=new Mesh{name=name,indexFormat=source.indexFormat};var positions=source.vertices;var normals=source.normals;var tangents=source.tangents;var colors=source.colors;
        var ids=new List<int>();var map=new Dictionary<int,int>();var slots=new List<int[]>();int triangle=0;
        for(int sub=0;sub<source.subMeshCount;sub++)
        {
            var result=new List<int>();var tri=source.GetTriangles(sub);
            for(int i=0;i<tri.Length;i+=3,triangle++)if(keep(tri[i],tri[i+1],tri[i+2],triangle))foreach(int old in new[]{tri[i],tri[i+1],tri[i+2]})
            {int id;if(!map.TryGetValue(old,out id)){id=ids.Count;map.Add(old,id);ids.Add(old);}result.Add(id);}
            slots.Add(result.ToArray());
        }
        mesh.vertices=ids.Select(i=>matrix.MultiplyPoint3x4(positions[i])).ToArray();
        if(normals.Length==positions.Length)mesh.normals=ids.Select(i=>matrix.inverse.transpose.MultiplyVector(normals[i]).normalized).ToArray();
        if(tangents.Length==positions.Length)mesh.tangents=ids.Select(i=>{var t=tangents[i];var v=matrix.MultiplyVector(new Vector3(t.x,t.y,t.z)).normalized;return new Vector4(v.x,v.y,v.z,t.w);}).ToArray();
        if(colors.Length==positions.Length)mesh.colors=ids.Select(i=>colors[i]).ToArray();
        for(int ch=0;ch<8;ch++){var uv=new List<Vector4>();source.GetUVs(ch,uv);if(uv.Count==positions.Length)mesh.SetUVs(ch,ids.Select(i=>uv[i]).ToList());}
        mesh.subMeshCount=slots.Count;for(int sub=0;sub<slots.Count;sub++)mesh.SetTriangles(slots[sub],sub,false);mesh.RecalculateBounds();return mesh;
    }
    static bool[] ClosedTriangles(Mesh mesh)
    {
        var p=mesh.vertices;var tri=mesh.triangles;var ids=new Dictionary<string,int>();var weld=new int[p.Length];var parent=new List<int>();
        for(int i=0;i<p.Length;i++){string key=PositionKey(p[i]);int index;if(!ids.TryGetValue(key,out index)){index=ids.Count;ids.Add(key,index);parent.Add(index);}weld[i]=index;}
        Func<int,int> find=null;find=i=>{while(parent[i]!=i){parent[i]=parent[parent[i]];i=parent[i];}return i;};
        for(int i=0;i<tri.Length;i+=3){int a=find(weld[tri[i]]),b=find(weld[tri[i+1]]),c=find(weld[tri[i+2]]);parent[b]=a;parent[c]=a;}
        var edges=new Dictionary<string,int>();var bad=new HashSet<int>();var volumes=new Dictionary<int,double>();var origins=new Dictionary<int,Vector3>();var islandVertices=new Dictionary<int,HashSet<int>>();var islandTriangles=new Dictionary<int,int>();
        for(int i=0;i<tri.Length;i+=3)
        {
            int a=weld[tri[i]],b=weld[tri[i+1]],c=weld[tri[i+2]],island=find(a);
            if(!origins.ContainsKey(island)){origins.Add(island,p[tri[i]]);islandVertices.Add(island,new HashSet<int>());islandTriangles.Add(island,0);}
            islandVertices[island].Add(a);islandVertices[island].Add(b);islandVertices[island].Add(c);islandTriangles[island]++;
            if(a==b||b==c||c==a){bad.Add(island);continue;}
            foreach(var edge in new[]{new[]{a,b},new[]{b,c},new[]{c,a}}){string key=island+":"+Math.Min(edge[0],edge[1])+":"+Math.Max(edge[0],edge[1]);int count;edges.TryGetValue(key,out count);edges[key]=count+1;}
            double volume=SignedVolume(p[tri[i]],p[tri[i+1]],p[tri[i+2]],origins[island]);double old;volumes.TryGetValue(island,out old);volumes[island]=old+volume;
        }
        foreach(var edge in edges)if(edge.Value!=2)bad.Add(int.Parse(edge.Key.Split(':')[0]));
        foreach(var pair in origins)if(islandVertices[pair.Key].Count<4||islandTriangles[pair.Key]<4)bad.Add(pair.Key);
        foreach(var pair in volumes)if(Math.Abs(pair.Value)<1e-9)bad.Add(pair.Key);
        return Enumerable.Range(0,tri.Length/3).Select(i=>!bad.Contains(find(weld[tri[i*3]]))).ToArray();
    }
    static double SignedVolume(Vector3 a,Vector3 b,Vector3 c,Vector3 origin)
    {
        // Subtract in double precision too: float Vector3.Cross/Dot can invent
        // volume for an opposite-winding planar pair ten metres from the origin.
        double ax=(double)a.x-origin.x,ay=(double)a.y-origin.y,az=(double)a.z-origin.z;
        double bx=(double)b.x-origin.x,by=(double)b.y-origin.y,bz=(double)b.z-origin.z;
        double cx=(double)c.x-origin.x,cy=(double)c.y-origin.y,cz=(double)c.z-origin.z;
        return (ax*(by*cz-bz*cy)+ay*(bz*cx-bx*cz)+az*(bx*cy-by*cx))/6;
    }
    static string PositionKey(Vector3 p){return Math.Round(p.x,5)+","+Math.Round(p.y,5)+","+Math.Round(p.z,5);}
    static void Save(Mesh mesh,string folder){string path=folder+"/"+mesh.name+".asset";Need(!AssetDatabase.LoadAssetAtPath<Object>(path),"Existing repair mesh "+path);AssetDatabase.CreateAsset(mesh,path);}
    static void Need(bool condition,string message){if(!condition)throw new InvalidOperationException(message);}
    static void Write(Report report){string output=Environment.GetEnvironmentVariable("CLASS150_BUILD_OUT");if(!string.IsNullOrEmpty(output))File.WriteAllText(Path.Combine(output,report.car+"_visual-repair.json"),JsonUtility.ToJson(report,true));}
}
