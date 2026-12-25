using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// Editor-only owned-source finish preparation. Never modifies an original FBX,
// native donor resource, collision component, or door motion/control definition.
public static class Class150MeshPolish
{
    [Serializable] public sealed class MeshChange
    {
        public string node;
        public int sourceVertices,resultVertices,triangles,projectedTriangles;
        public string[] projectedMaterials;
        public float maxPositionDelta;
    }
    [Serializable] public sealed class Report
    {
        public string car;
        public MeshChange[] changes;
        public string uvConvention="Original source interior finish slots only; UV0 one unit per metre, dominant face plane in the car art frame. Other UV channels, positions, normals and material slots retained.";
        public bool originalSourceModified=false,doorMotionModified=false,collidersAdded=false;
    }
    static readonly HashSet<string> ProjectedSlots=new HashSet<string>(new[]{"Wall","Light Floor","Dark Floor","Seat Blue","Seat Accent","Button Silver","Material","blue"});
    struct VertexKey : IEquatable<VertexKey>
    {
        public int source,plane;
        public bool Equals(VertexKey other){return source==other.source&&plane==other.plane;}
        public override bool Equals(object other){return other is VertexKey&&Equals((VertexKey)other);}
        public override int GetHashCode(){return source*397^plane;}
    }

    // Call after the three original LODs have been instantiated, BEFORE source
    // material replacement and BEFORE PassengerDoors.Prepare/BuildDoors.
    public static Report Configure(Transform body,string car,string generatedFolder)
    {
        if(!body||!(car=="A"||car=="B"))throw new ArgumentException("Body and car A/B required.");
        if(!AssetDatabase.IsValidFolder(generatedFolder))throw new ArgumentException("Existing generated Assets folder required.");
        var changes=new List<MeshChange>();
        foreach(var filter in body.GetComponentsInChildren<MeshFilter>(true).ToArray())
        {
            if(!filter.name.EndsWith("_Interior")||Lod(filter.name,car)<0)continue;
            var renderer=filter.GetComponent<MeshRenderer>();if(!renderer||!filter.sharedMesh)continue;
            changes.Add(ProjectInterior(body,filter,renderer,generatedFolder,car));
        }
        // The prepared far LOD deliberately omits passenger seating/Interior.
        // Keep that performance decision; finish the two existing interior LODs.
        if(changes.Count!=2||!changes.Any(c=>c.node=="LOD0_"+car+"_Interior")||!changes.Any(c=>c.node=="LOD1_"+car+"_Interior"))
            throw new InvalidOperationException("Expected original passenger Interior LOD0 andLOD1, found"+changes.Count);
        var report=new Report{car=car,changes=changes.ToArray()};
        string output=Environment.GetEnvironmentVariable("CLASS150_BUILD_OUT");
        if(!string.IsNullOrEmpty(output))File.WriteAllText(Path.Combine(output,car+"_mesh-polish.json"),JsonUtility.ToJson(report,true));
        return report;
    }
    static MeshChange ProjectInterior(Transform body,MeshFilter filter,MeshRenderer renderer,string folder,string car)
    {
        var source=filter.sharedMesh;var positions=source.vertices;var normals=source.normals;var colors=source.colors;
        if(normals.Length!=positions.Length)throw new InvalidOperationException("Preserved source normals missing: "+filter.name);
        var channels=new List<Vector4>[8];var present=new bool[8];
        for(int ch=0;ch<8;ch++){channels[ch]=new List<Vector4>();source.GetUVs(ch,channels[ch]);present[ch]=channels[ch].Count==positions.Length&&positions.Length>0;}
        var toBody=body.worldToLocalMatrix*filter.transform.localToWorldMatrix;
        var resultPositions=new List<Vector3>();var resultNormals=new List<Vector3>();var resultColors=new List<Color>();
        var resultUV=new List<Vector4>[8];for(int ch=0;ch<8;ch++)resultUV[ch]=new List<Vector4>();
        var remap=new Dictionary<VertexKey,int>();var triangles=new List<int[]>();int projected=0,total=0;
        var materials=renderer.sharedMaterials;var names=new HashSet<string>();
        for(int sub=0;sub<source.subMeshCount;sub++)
        {
            var original=source.GetTriangles(sub);var indices=new int[original.Length];bool project=sub<materials.Length&&materials[sub]&&ProjectedSlots.Contains(materials[sub].name);
            if(project)names.Add(materials[sub].name);
            for(int tri=0;tri<original.Length;tri+=3)
            {
                total++;int plane=-1;
                if(project)
                {
                    var a=toBody.MultiplyPoint3x4(positions[original[tri]]);var b=toBody.MultiplyPoint3x4(positions[original[tri+1]]);var c=toBody.MultiplyPoint3x4(positions[original[tri+2]]);
                    var face=Vector3.Cross(b-a,c-a);var abs=new Vector3(Mathf.Abs(face.x),Mathf.Abs(face.y),Mathf.Abs(face.z));
                    int axis=abs.x>=abs.y&&abs.x>=abs.z?0:(abs.y>=abs.z?1:2);plane=axis*2+(face[axis]<0?1:0);projected++;
                }
                for(int corner=0;corner<3;corner++)
                {
                    int old=original[tri+corner];var key=new VertexKey{source=old,plane=plane};int index;
                    if(!remap.TryGetValue(key,out index))
                    {
                        index=resultPositions.Count;remap.Add(key,index);resultPositions.Add(positions[old]);resultNormals.Add(normals[old]);
                        if(colors.Length==positions.Length)resultColors.Add(colors[old]);
                        for(int ch=0;ch<8;ch++)
                        {
                            var uv=present[ch]?channels[ch][old]:Vector4.zero;
                            if(ch==0&&plane>=0){var p=toBody.MultiplyPoint3x4(positions[old]);float sign=plane%2==0?1:-1;int axis=plane/2;
                                var projectedUV=axis==0?new Vector2(p.z*sign,p.y):axis==1?new Vector2(p.x,p.z*sign):new Vector2(p.x*sign,p.y);uv.x=projectedUV.x;uv.y=projectedUV.y;}
                            resultUV[ch].Add(uv);
                        }
                    }
                    indices[tri+corner]=index;
                }
            }
            triangles.Add(indices);
        }
        if(projected==0)throw new InvalidOperationException("No source interior finish slots found before material replacement: "+filter.name);
        var mesh=new Mesh{name=car+"_"+filter.name+"_finish_uv",indexFormat=resultPositions.Count>65535?IndexFormat.UInt32:IndexFormat.UInt16};
        mesh.SetVertices(resultPositions);mesh.SetNormals(resultNormals);if(resultColors.Count==resultPositions.Count)mesh.SetColors(resultColors);
        for(int ch=0;ch<8;ch++)if(ch==0||present[ch])mesh.SetUVs(ch,resultUV[ch]);
        mesh.subMeshCount=triangles.Count;for(int sub=0;sub<triangles.Count;sub++)mesh.SetTriangles(triangles[sub],sub,false);
        mesh.RecalculateBounds();mesh.RecalculateTangents();
        if(mesh.triangles.Length!=source.triangles.Length||Vector3.Distance(mesh.bounds.min,source.bounds.min)>.000001f||Vector3.Distance(mesh.bounds.max,source.bounds.max)>.000001f)
            throw new InvalidOperationException("Interior UV preparation changed owned source geometry: "+filter.name);
        Save(mesh,folder,mesh.name);filter.sharedMesh=mesh;
        return new MeshChange{node=filter.name,sourceVertices=positions.Length,resultVertices=resultPositions.Count,triangles=total,projectedTriangles=projected,projectedMaterials=names.OrderBy(n=>n).ToArray(),maxPositionDelta=0};
    }
    static int Lod(string name,string car){for(int lod=0;lod<3;lod++)if(name.StartsWith("LOD"+lod+"_"+car+"_",StringComparison.Ordinal))return lod;return -1;}
    static void Save(Mesh mesh,string folder,string name)
    {
        string path=folder+"/"+name+".asset";if(AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(path))throw new InvalidOperationException("Existing polished mesh "+path);AssetDatabase.CreateAsset(mesh,path);
    }
}
