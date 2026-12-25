using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

// Editor-only separation of owned Class150 source surfaces. No runtime component,
// original FBX rewrite, material replacement, or procedural runtime geometry.
public static class Class150PassengerDoors
{
    [Serializable] public sealed class SlidingLeaf
    {
        public string car,id,groupId,kind,node;
        public string[] lodNodes;
        public Vector3 closedPosition,openOffset,boundsMin,boundsMax;
        public int[] lodTriangles;
    }
    [Serializable] public sealed class Preparation
    {
        public string car;
        public SlidingLeaf[] leaves;
        public int sourceTriangles,remainingTriangles,leafTriangles,sourceVertices,remainingVertices,leafVertices;
        public double sourceArea,resultArea;
        public string evidence;
    }
    sealed class Region
    {
        public SlidingLeaf leaf;
        public Bounds bounds;
        public Buffers[] output={new Buffers(),new Buffers(),new Buffers()};
    }
    sealed class Vertex
    {
        public Vector3 p,n;
        public Vector4 t;
        public Color c;
        public Vector4[] uv=new Vector4[8];
        public static Vertex Lerp(Vertex a,Vertex b,float f)
        {
            var v=new Vertex{p=Vector3.LerpUnclamped(a.p,b.p,f),n=Vector3.LerpUnclamped(a.n,b.n,f),t=Vector4.LerpUnclamped(a.t,b.t,f),c=Color.LerpUnclamped(a.c,b.c,f)};
            for(int i=0;i<8;i++)v.uv[i]=Vector4.LerpUnclamped(a.uv[i],b.uv[i],f);
            return v;
        }
    }
    sealed class Buffers
    {
        public readonly List<Vertex> vertices=new List<Vertex>();
        public readonly List<Material> materials=new List<Material>();
        // Original imported vertices keep their reference identity through
        // clipping. Reuse them instead of tripling untouched triangle data.
        readonly Dictionary<Vertex,int> vertexIndices=new Dictionary<Vertex,int>();
        readonly List<List<int>> triangles=new List<List<int>>();
        public readonly bool[] uvPresent=new bool[8];
        public bool normals,tangents,colors;
        public int TriangleCount {get{return triangles.Sum(t=>t.Count/3);}}
        public double area;
        public void Channels(bool n,bool t,bool c,bool[] u)
        {normals|=n;tangents|=t;colors|=c;for(int i=0;i<8;i++)uvPresent[i]|=u[i];}
        public void Polygon(List<Vertex> polygon,Material material)
        {
            if(polygon.Count<3)return;
            int slot=materials.IndexOf(material);
            if(slot<0){slot=materials.Count;materials.Add(material);triangles.Add(new List<int>());}
            for(int i=1;i<polygon.Count-1;i++)
            {
                double a=Vector3.Cross(polygon[i].p-polygon[0].p,polygon[i+1].p-polygon[0].p).magnitude*.5;
                if(a<1e-11)continue;
                triangles[slot].Add(Index(polygon[0]));triangles[slot].Add(Index(polygon[i]));triangles[slot].Add(Index(polygon[i+1]));area+=a;
            }
        }
        int Index(Vertex vertex)
        {
            int index;if(vertexIndices.TryGetValue(vertex,out index))return index;
            index=vertices.Count;vertices.Add(vertex);vertexIndices.Add(vertex,index);return index;
        }
        public Mesh Build(string name,Matrix4x4 transform)
        {
            var normal=transform.inverse.transpose;float determinant=transform.determinant<0?-1:1;
            var mesh=new Mesh{name=name,indexFormat=vertices.Count>65535?IndexFormat.UInt32:IndexFormat.UInt16};
            mesh.SetVertices(vertices.Select(v=>transform.MultiplyPoint3x4(v.p)).ToList());
            if(normals)mesh.SetNormals(vertices.Select(v=>normal.MultiplyVector(v.n).normalized).ToList());
            if(tangents)mesh.SetTangents(vertices.Select(v=>{var t=transform.MultiplyVector(new Vector3(v.t.x,v.t.y,v.t.z)).normalized;return new Vector4(t.x,t.y,t.z,v.t.w*determinant);}).ToList());
            if(colors)mesh.SetColors(vertices.Select(v=>v.c).ToList());
            for(int i=0;i<8;i++)if(uvPresent[i]){int channel=i;mesh.SetUVs(i,vertices.Select(v=>v.uv[channel]).ToList());}
            mesh.subMeshCount=triangles.Count;
            for(int i=0;i<triangles.Count;i++)mesh.SetTriangles(triangles[i],i,false);
            if(!normals&&vertices.Count>0)mesh.RecalculateNormals();
            mesh.RecalculateBounds();return mesh;
        }
    }

    // body must be the original car art frame (+Z at this car's cab), before the
    // builder reparents doors. A parent Y180 on car B is handled by its matrix.
    // generatedFolder=null makes transient meshes for an offline survey only.
    public static Class150Build.DoorRecord[] Prepare(Transform body,string car,string generatedFolder,bool includeEndDoors=true)
    {
        var report=PrepareGeometry(body,car,generatedFolder,includeEndDoors);
        string buildOut=Environment.GetEnvironmentVariable("CLASS150_BUILD_OUT");
        if(!string.IsNullOrEmpty(buildOut))File.WriteAllText(Path.Combine(buildOut,car+"_door-geometry.json"),JsonUtility.ToJson(report,true));
        return report.leaves.Select(leaf=>new Class150Build.DoorRecord{
            car=leaf.car,kind=leaf.kind=="end-centre"?"gangway":"passenger",side=leaf.id,
            group=leaf.groupId,motion=leaf.kind=="end-centre"?"hinge":"slide",node=leaf.node,
            pivot_unity=XYZ(leaf.closedPosition),bounds_unity_min=XYZ(leaf.boundsMin),bounds_unity_max=XYZ(leaf.boundsMax),
            slide_unity=XYZ(leaf.openOffset),open_yaw=leaf.kind=="end-centre"?-90:0
        }).ToArray();
    }
    static float[] XYZ(Vector3 value){return new[]{value.x,value.y,value.z};}
    public static Preparation PrepareGeometry(Transform body,string car,string generatedFolder,bool includeEndDoors=true)
    {
        if(!body||!(car=="A"||car=="B"))throw new ArgumentException("Class150 body and car A/B required.");
        if(!string.IsNullOrEmpty(generatedFolder)&&!AssetDatabase.IsValidFolder(generatedFolder))throw new ArgumentException("Existing generated Assets folder required.");
        var regions=Regions(car,includeEndDoors);
        foreach(var region in regions)foreach(string node in region.leaf.lodNodes)
            if(body.GetComponentsInChildren<Transform>(true).Any(t=>t.name==node))throw new InvalidOperationException("Sliding source already prepared: "+node);
        var result=new Preparation{car=car,evidence="Exact triangle clipping in imported art coordinates; original position/UV/normal/material surfaces conserved. No original FBX or material asset modified."};
        foreach(var filter in body.GetComponentsInChildren<MeshFilter>(true).ToArray())
        {
            var renderer=filter.GetComponent<MeshRenderer>();var source=filter.sharedMesh;
            if(!source||!renderer)continue;
            int lod=Lod(filter.name,car);if(lod<0)continue;
            bool passenger=PassengerSource(filter.name),end=includeEndDoors&&EndSource(filter.name);
            if(!passenger&&!end)continue;
            Matrix4x4 toBody=body.worldToLocalMatrix*filter.transform.localToWorldMatrix;
            var p=source.vertices;var n=source.normals;var t=source.tangents;var c=source.colors;
            var uv=new List<Vector4>[8];var present=new bool[8];
            for(int ch=0;ch<8;ch++){uv[ch]=new List<Vector4>();source.GetUVs(ch,uv[ch]);present[ch]=uv[ch].Count==p.Length&&p.Length>0;}
            var converted=new Vertex[p.Length];var normal=toBody.inverse.transpose;float determinant=toBody.determinant<0?-1:1;
            for(int i=0;i<p.Length;i++)
            {
                var tangent=t.Length==p.Length?toBody.MultiplyVector(new Vector3(t[i].x,t[i].y,t[i].z)).normalized:Vector3.right;
                var v=new Vertex{p=toBody.MultiplyPoint3x4(p[i]),n=n.Length==p.Length?normal.MultiplyVector(n[i]).normalized:Vector3.up,t=new Vector4(tangent.x,tangent.y,tangent.z,t.Length==p.Length?t[i].w*determinant:1),c=c.Length==p.Length?c[i]:Color.white};
                for(int ch=0;ch<8;ch++)if(present[ch])v.uv[ch]=uv[ch][i];converted[i]=v;
            }
            var remaining=new Buffers();remaining.Channels(n.Length==p.Length,t.Length==p.Length,c.Length==p.Length,present);
            foreach(var region in regions)region.output[lod].Channels(n.Length==p.Length,t.Length==p.Length,c.Length==p.Length,present);
            int moved=0,filterTriangles=0;double filterArea=0;result.sourceVertices+=p.Length;
            for(int sub=0;sub<source.subMeshCount;sub++)
            {
                var indices=source.GetTriangles(sub);Material material=sub<renderer.sharedMaterials.Length?renderer.sharedMaterials[sub]:null;
                for(int tri=0;tri<indices.Length;tri+=3)
                {
                    var polygon=new List<Vertex>{converted[indices[tri]],converted[indices[tri+1]],converted[indices[tri+2]]};
                    result.sourceTriangles++;filterTriangles++;
                    double triangleArea=Vector3.Cross(polygon[1].p-polygon[0].p,polygon[2].p-polygon[0].p).magnitude*.5;
                    result.sourceArea+=triangleArea;filterArea+=triangleArea;
                    // Retain horizontal threshold/floor faces; moving doors must
                    // reveal the existing floor instead of carrying it away.
                    var faceNormal=Vector3.Cross(polygon[1].p-polygon[0].p,polygon[2].p-polygon[0].p).normalized;
                    bool sill=Mathf.Abs(faceNormal.y)>.8f&&polygon.Max(v=>v.p.y)<1.335f;
                    var pieces=new List<List<Vertex>>{polygon};
                    if(!sill)foreach(var region in regions)
                    {
                        if(region.leaf.kind=="passenger"?!passenger:!end)continue;
                        var outside=new List<List<Vertex>>();
                        foreach(var piece in pieces)
                        {
                            List<Vertex> inside;List<List<Vertex>> rest;
                            Partition(piece,region.bounds,out inside,out rest);outside.AddRange(rest);
                            if(inside.Count>=3){region.output[lod].Polygon(inside,material);moved++;}
                        }
                        pieces=outside;if(pieces.Count==0)break;
                    }
                    foreach(var piece in pieces)remaining.Polygon(piece,material);
                }
            }
            result.remainingTriangles+=moved==0?filterTriangles:remaining.TriangleCount;
            result.remainingVertices+=moved==0?p.Length:remaining.vertices.Count;result.resultArea+=moved==0?filterArea:remaining.area;
            if(moved==0)continue;
            var replacement=remaining.Build("Class150 source remainder "+filter.name,toBody.inverse);
            Save(replacement,generatedFolder,car+"_"+filter.name+"_sliding_remainder");filter.sharedMesh=replacement;renderer.sharedMaterials=remaining.materials.ToArray();
            if(replacement.vertexCount==0)renderer.enabled=false;
        }
        foreach(var region in regions)for(int lod=0;lod<3;lod++)
        {
            var output=region.output[lod];
            if(output.TriangleCount==0)throw new InvalidOperationException("No source geometry for "+region.leaf.lodNodes[lod]+"; do not publish an empty moving door.");
            var mesh=output.Build("Class150 separated "+region.leaf.lodNodes[lod],Matrix4x4.Translate(-region.leaf.closedPosition));
            Save(mesh,generatedFolder,region.leaf.lodNodes[lod]);
            var leaf=new GameObject(region.leaf.lodNodes[lod]);leaf.transform.SetParent(body,false);leaf.transform.localPosition=region.leaf.closedPosition;
            leaf.AddComponent<MeshFilter>().sharedMesh=mesh;leaf.AddComponent<MeshRenderer>().sharedMaterials=output.materials.ToArray();
            region.leaf.lodTriangles[lod]=output.TriangleCount;result.leafTriangles+=output.TriangleCount;result.leafVertices+=output.vertices.Count;result.resultArea+=output.area;
        }
        double error=Math.Abs(result.resultArea-result.sourceArea);
        if(error>Math.Max(.001,result.sourceArea*.00002))throw new InvalidOperationException("Door separation changed source surface area by "+error+"m2.");
        result.leaves=regions.Select(r=>r.leaf).ToArray();return result;
    }

    static int Lod(string name,string car)
    {for(int i=0;i<3;i++)if(name.StartsWith("LOD"+i+"_"+car+"_",StringComparison.Ordinal))return i;return -1;}
    static bool PassengerSource(string name)
    {return name.EndsWith("_MainBody")||name.EndsWith("_Interior")||name.EndsWith("_DoorSurrounds")||name.EndsWith("_Plane");}
    static bool EndSource(string name)
    {return name.EndsWith("_MainBody")||name.EndsWith("_Interior")||name.EndsWith("_ExternalBits")||name.Contains("_CorridorDoors");}
    static void Save(Mesh mesh,string folder,string name)
    {
        if(string.IsNullOrEmpty(folder)){mesh.hideFlags=HideFlags.DontSave;return;}
        string path=folder+"/"+Regex.Replace(name,"[^a-zA-Z0-9_.-]","_")+".asset";
        if(AssetDatabase.LoadAssetAtPath<Object>(path))throw new InvalidOperationException("Derived door mesh already exists: "+path);
        AssetDatabase.CreateAsset(mesh,path);
    }
    static List<Region> Regions(string car,bool ends)
    {
        var list=new List<Region>();
        foreach(int side in new[]{-1,1})foreach(bool front in new[]{true,false})
        {
            float low=front?3.02460f:-4.33140f,high=front?4.43140f:-2.94145f,mid=front?3.7280f:-3.63643f;
            string group="Passenger"+(side<0?"Left":"Right")+(front?"Front":"Rear");
            foreach(bool fore in new[]{false,true})
            {
                float z0=fore?mid:low,z1=fore?high:mid;var min=new Vector3(side<0?-1.46f:1.225f,1.29635f,z0);var max=new Vector3(side<0?-1.225f:1.46f,3.19550f,z1);
                list.Add(Make(car,group+(fore?"Fore":"Aft"),group,"passenger",min,max,new Vector3(side*.06f,0,fore?.725f:-.725f)));
            }
        }
        if(ends)foreach(int sign in new[]{-1,1})
        {
            string id=sign>0?"CabCentreEnd":"GangwayEnd";
            var min=new Vector3(-.36f,1.320f,sign>0?10.14f:-10.43f);var max=new Vector3(.375f,3.340f,sign>0?10.43f:-10.14f);
            var region=Make(car,id,id,"end-centre",min,max,Vector3.zero);
            // Closed art stays at its source position. The cab-end handle is on
            // -X; the A gangway handles are on +X, which sets the B handedness too.
            // A negative yaw moves each latch edge toward this car's interior.
            region.leaf.closedPosition=sign>0
                ? new Vector3(max.x,min.y,10.205f)
                : new Vector3(min.x,(min.y+max.y)*.5f,-10.258f);
            list.Add(region);
        }
        return list;
    }
    static Region Make(string car,string id,string group,string kind,Vector3 min,Vector3 max,Vector3 offset)
    {
        var leaf=new SlidingLeaf{car=car,id=id,groupId=group,kind=kind,node="LOD0_"+car+"_"+id,lodNodes=Enumerable.Range(0,3).Select(i=>"LOD"+i+"_"+car+"_"+id).ToArray(),closedPosition=(min+max)*.5f,openOffset=offset,boundsMin=min,boundsMax=max,lodTriangles=new int[3]};
        return new Region{leaf=leaf,bounds=new Bounds((min+max)*.5f,max-min)};
    }
    static void Partition(List<Vertex> source,Bounds bounds,out List<Vertex> inside,out List<List<Vertex>> outside)
    {
        inside=source;outside=new List<List<Vertex>>();
        for(int a=0;a<3;a++)if(source.Max(v=>v.p[a])<bounds.min[a]||source.Min(v=>v.p[a])>bounds.max[a])
        {inside=new List<Vertex>();outside.Add(source);return;}
        for(int axis=0;axis<3;axis++)for(int side=0;side<2;side++)
        {
            if(inside.Count==0)return;
            float boundary=side==0?bounds.min[axis]:bounds.max[axis];
            List<Vertex> accepted,rejected;Split(inside,axis,boundary,side==0?1:-1,out accepted,out rejected);
            if(rejected.Count>=3)outside.Add(rejected);inside=accepted;
        }
    }
    static void Split(List<Vertex> polygon,int axis,float boundary,float sign,out List<Vertex> inside,out List<Vertex> outside)
    {
        inside=new List<Vertex>();outside=new List<Vertex>();if(polygon.Count==0)return;
        var a=polygon[polygon.Count-1];float da=(a.p[axis]-boundary)*sign;bool ai=da>=0;
        foreach(var b in polygon)
        {
            float db=(b.p[axis]-boundary)*sign;bool bi=db>=0;
            if(ai!=bi)
            {
                var cut=Vertex.Lerp(a,b,da/(da-db));cut.p[axis]=boundary;inside.Add(cut);outside.Add(cut);
            }
            (bi?inside:outside).Add(b);a=b;da=db;ai=bi;
        }
    }

    // Independent import validation entry point; never writes original assets.
    public static void SurveyImported()
    {
        string output=Environment.GetEnvironmentVariable("CLASS150_PASSENGER_DOOR_SURVEY")??Class150Paths.Work+"/test4-imported-sliding-doors.json";
        var reports=new List<Preparation>();var temporary=new List<GameObject>();int exit=0;
        try
        {
            foreach(string car in new[]{"A","B"})
            {
                var body=new GameObject("Transient Class150 "+car);temporary.Add(body);
                for(int lod=0;lod<3;lod++)
                {
                    string path="Assets/Class150/Art/Class150_"+car+(lod==0?"":"_LOD"+lod)+".fbx";
                    var asset=AssetDatabase.LoadAssetAtPath<GameObject>(path);if(!asset)throw new InvalidOperationException("Missing "+path);
                    Object.Instantiate(asset,body.transform,false);
                }
                reports.Add(PrepareGeometry(body.transform,car,null,true));
            }
            File.WriteAllText(output,JsonUtility.ToJson(new Survey{reports=reports.ToArray(),passed=true},true));
            Debug.Log("CLASS150_SLIDING_SOURCE_SURVEY_PASS "+output);
        }
        catch(Exception e){exit=1;Debug.LogException(e);File.WriteAllText(output,JsonUtility.ToJson(new Survey{reports=reports.ToArray(),passed=false,error=e.ToString()},true));}
        finally{foreach(var go in temporary)if(go)Object.DestroyImmediate(go);EditorApplication.Exit(exit);}
    }
    [Serializable] sealed class Survey {public bool passed;public string error;public Preparation[] reports;}

    // Call after the standard collider roots exist. They already carry the B
    // rotation, so segment their local coordinates without another rotation.
    public static int ConfigurePassengerApertures(Transform root,bool backwards)
    {
        int created=0;
        foreach(string name in new[]{"[walkable]","[items]"})
        {
            var frame=root.Find("[colliders]/"+name);
            if(!frame)throw new InvalidOperationException("Missing passenger collider frame "+name);
            var walls=frame.GetComponents<BoxCollider>().Where(c=>Mathf.Abs(Mathf.Abs(c.center.x)-1.38f)<.002f&&c.size.x<.2f&&c.size.z>15).ToArray();
            if(walls.Length!=2)throw new InvalidOperationException("Expected2 original broad side walls in "+name+", found"+walls.Length);
            foreach(var wall in walls)
            {
                var min=wall.center-wall.size*.5f;var max=wall.center+wall.size*.5f;
                float cursor=min.z;
                foreach(var opening in new[]{new Vector2(-4.33140f,-2.94145f),new Vector2(3.02460f,4.43140f)})
                {
                    AddWall(frame,wall,new Vector3(min.x,min.y,cursor),new Vector3(max.x,max.y,opening.x));created++;
                    AddWall(frame,wall,new Vector3(min.x,3.19550f,opening.x),new Vector3(max.x,max.y,opening.y));created++;
                    cursor=opening.y;
                }
                AddWall(frame,wall,new Vector3(min.x,min.y,cursor),max);created++;
                Object.DestroyImmediate(wall);
            }
        }
        return created;
    }
    static void AddWall(Transform frame,BoxCollider original,Vector3 min,Vector3 max)
    {
        if(max.x<=min.x||max.y<=min.y||max.z<=min.z)throw new InvalidOperationException("Invalid passenger wall segment");
        var box=frame.gameObject.AddComponent<BoxCollider>();box.center=(min+max)*.5f;box.size=max-min;box.isTrigger=original.isTrigger;box.sharedMaterial=original.sharedMaterial;box.contactOffset=original.contactOffset;box.enabled=original.enabled;
    }
}
