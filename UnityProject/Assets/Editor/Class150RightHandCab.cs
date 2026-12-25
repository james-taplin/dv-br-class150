using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// Editor-only preparation. Both art cars are authored cab-forward +Z; B's
// existing parent yaw180 carries these local changes to the opposite car end.
// No runtime component, donor mesh reflection or negative transform scale.
public static class Class150RightHandCab
{
    public const float DriverX=.855f;
    const float CabBoundary=8.79f;
    [Serializable] public sealed class Change {public string node;public int sourceTriangles,resultTriangles,reflectedTriangles,cutTriangles;public Vector3 sourcePivot,resultPivot;public Class150RHDSourceProbe.Result untouchedRear;}
    [Serializable] public sealed class Report {public string car;public bool originalAssetsModified=false;public float forwardBoundary=CabBoundary;public Change[] changes;}
    struct Vertex
    {
        public Vector3 p,n;public Vector4 tangent;public Color color;public Vector4[] uv;public int index;
        public static Vertex Lerp(Vertex a,Vertex b,float t)
        {
            var r=new Vertex{p=Vector3.LerpUnclamped(a.p,b.p,t),n=Vector3.LerpUnclamped(a.n,b.n,t).normalized,tangent=Vector4.LerpUnclamped(a.tangent,b.tangent,t),color=Color.LerpUnclamped(a.color,b.color,t),uv=new Vector4[8],index=-1};
            for(int c=0;c<8;c++)r.uv[c]=Vector4.LerpUnclamped(a.uv[c],b.uv[c],t);return r;
        }
    }
    public static void ConfigureSource(Transform body,string car,string generated,Class150Build.DoorRecord[] records)
    {
        var partition=(records??new Class150Build.DoorRecord[0]).Single(d=>d.car==car&&d.kind=="cab-partition");
        if(partition.pivot_unity[0]>=0)throw new InvalidOperationException("Partition record was already mirrored: "+car);
        float innerHingeX=-partition.bounds_unity_max[0];
        if(innerHingeX<.4f||innerHingeX>.6f)throw new InvalidOperationException("Unexpected measured partition inner jamb "+innerHingeX);
        var changes=new List<Change>();
        foreach(var filter in body.GetComponentsInChildren<MeshFilter>(true).ToArray())
        {
            if(!filter.name.StartsWith("LOD",StringComparison.Ordinal)||!filter.sharedMesh)continue;
            bool leaf=filter.name.EndsWith("_CabPartitionDoor",StringComparison.Ordinal);
            bool interior=filter.name.EndsWith("_Interior",StringComparison.Ordinal);
            if(leaf||interior)changes.Add(ReflectSource(body,filter,generated,leaf,innerHingeX));
        }
        if(changes.Count(c=>c.node.EndsWith("_CabPartitionDoor",StringComparison.Ordinal))!=3||changes.Count(c=>c.node.EndsWith("_Interior",StringComparison.Ordinal))!=2)
            throw new InvalidOperationException("Expected three partition leaves and two original Interior LODs for "+car);
        foreach(var door in records??new Class150Build.DoorRecord[0])
        {
            if(door.car!=car||door.kind!="cab-partition")continue;
            // Inner edge opens rearward along the centre jamb, leaving the
            // right exterior entry free. Closed world geometry stays mirrored.
            door.pivot_unity[0]=innerHingeX;
            float x0=door.bounds_unity_min[0];door.bounds_unity_min[0]=-door.bounds_unity_max[0];door.bounds_unity_max[0]=-x0;
            if(door.slide_unity!=null&&door.slide_unity.Length==3)door.slide_unity[0]=-door.slide_unity[0];
            door.open_yaw=-door.open_yaw;
        }
        string output=Environment.GetEnvironmentVariable("CLASS150_BUILD_OUT");
        if(!string.IsNullOrEmpty(output))File.WriteAllText(Path.Combine(output,car+"_right-hand-source.json"),JsonUtility.ToJson(new Report{car=car,changes=changes.ToArray()},true));
    }
    static Change ReflectSource(Transform body,MeshFilter filter,string folder,bool wholeLeaf,float innerHingeX)
    {
        var source=filter.sharedMesh;var positions=source.vertices;var normals=source.normals;var tangents=source.tangents;var colors=source.colors;
        var uv=new List<Vector4>[8];var hasUV=new bool[8];
        for(int c=0;c<8;c++){uv[c]=new List<Vector4>();source.GetUVs(c,uv[c]);hasUV[c]=uv[c].Count==positions.Length;}
        var oldToBody=body.worldToLocalMatrix*filter.transform.localToWorldMatrix;
        var beforePivot=body.InverseTransformPoint(filter.transform.position);
        if(wholeLeaf){var hinge=Reflect(beforePivot);hinge.x=innerHingeX;filter.transform.position=body.TransformPoint(hinge);}
        var newToBody=body.worldToLocalMatrix*filter.transform.localToWorldMatrix;var fromBody=newToBody.inverse;
        var oldNormal=oldToBody.inverse.transpose;var newNormal=newToBody.transpose;
        var vertices=new List<Vector3>();var newNormals=new List<Vector3>();var newTangents=new List<Vector4>();var newColors=new List<Color>();
        var newUV=new List<Vector4>[8];for(int c=0;c<8;c++)newUV[c]=new List<Vector4>();
        var cache=new Dictionary<int,int>();var slots=new List<int[]>();int reflected=0,cuts=0,total=0;
        Func<int,Vertex> read=i=>{var v=new Vertex{index=i,p=oldToBody.MultiplyPoint3x4(positions[i]),n=normals.Length==positions.Length?oldNormal.MultiplyVector(normals[i]).normalized:Vector3.up,tangent=tangents.Length==positions.Length?tangents[i]:Vector4.zero,color=colors.Length==positions.Length?colors[i]:Color.white,uv=new Vector4[8]};for(int c=0;c<8;c++)v.uv[c]=hasUV[c]?uv[c][i]:Vector4.zero;return v;};
        Func<Vertex,bool,int> add=(v,mirror)=>
        {
            int key=v.index*2+(mirror?1:0),found;if(v.index>=0&&cache.TryGetValue(key,out found))return found;
            found=vertices.Count;if(v.index>=0)cache[key]=found;
            // Original rear corners have no geometric change. Keep their local
            // attributes verbatim: a float matrix round trip perturbs inputs to
            // the later door splitter and amplifies near-parallel intersections.
            bool untouched=!wholeLeaf&&!mirror&&v.index>=0;
            vertices.Add(untouched?positions[v.index]:fromBody.MultiplyPoint3x4(mirror?Reflect(v.p):v.p));
            newNormals.Add(untouched&&normals.Length==positions.Length?normals[v.index]:newNormal.MultiplyVector(mirror?Reflect(v.n):v.n).normalized);
            if(untouched&&tangents.Length==positions.Length)newTangents.Add(tangents[v.index]);
            else
            {
                var td=oldToBody.MultiplyVector(new Vector3(v.tangent.x,v.tangent.y,v.tangent.z));if(mirror)td=Reflect(td);td=fromBody.MultiplyVector(td).normalized;
                newTangents.Add(new Vector4(td.x,td.y,td.z,mirror?-v.tangent.w:v.tangent.w));
            }
            newColors.Add(v.color);
            for(int c=0;c<8;c++)newUV[c].Add(v.uv[c]);return found;
        };
        Action<List<Vertex>,bool,List<int>> emit=(polygon,mirror,indices)=>
        {
            for(int i=1;i+1<polygon.Count;i++){int a=add(polygon[0],mirror),b=add(polygon[i],mirror),c=add(polygon[i+1],mirror);indices.Add(a);indices.Add(mirror?c:b);indices.Add(mirror?b:c);if(mirror)reflected++;}
        };
        for(int sub=0;sub<source.subMeshCount;sub++)
        {
            var original=source.GetTriangles(sub);var indices=new List<int>();
            for(int i=0;i<original.Length;i+=3)
            {
                total++;var p=new List<Vertex>{read(original[i]),read(original[i+1]),read(original[i+2])};
                if(wholeLeaf||p.All(v=>v.p.z>=CabBoundary)){emit(p,true,indices);continue;}
                if(p.All(v=>v.p.z<CabBoundary)){emit(p,false,indices);continue;}
                cuts++;emit(Clip(p,false),false,indices);emit(Clip(p,true),true,indices);
            }
            slots.Add(indices.ToArray());
        }
        var mesh=new Mesh{name=filter.name+"_RHD",indexFormat=vertices.Count>65535?IndexFormat.UInt32:IndexFormat.UInt16};
        mesh.SetVertices(vertices);mesh.SetNormals(newNormals);if(tangents.Length==positions.Length)mesh.SetTangents(newTangents);if(colors.Length==positions.Length)mesh.SetColors(newColors);
        for(int c=0;c<8;c++)if(hasUV[c])mesh.SetUVs(c,newUV[c]);mesh.subMeshCount=slots.Count;
        for(int sub=0;sub<slots.Count;sub++)mesh.SetTriangles(slots[sub],sub,false);mesh.RecalculateBounds();
        var rearProbe=wholeLeaf?null:Class150RHDSourceProbe.Verify(source,mesh,oldToBody,CabBoundary);
        AssetDatabase.CreateAsset(mesh,folder+"/"+mesh.name+".asset");filter.sharedMesh=mesh;
        return new Change{node=filter.name,sourceTriangles=total,resultTriangles=slots.Sum(s=>s.Length/3),reflectedTriangles=reflected,cutTriangles=cuts,sourcePivot=beforePivot,resultPivot=body.InverseTransformPoint(filter.transform.position),untouchedRear=rearProbe};
    }
    static List<Vertex> Clip(List<Vertex> polygon,bool front)
    {
        var result=new List<Vertex>();var previous=polygon[polygon.Count-1];bool previousInside=front?previous.p.z>=CabBoundary:previous.p.z<=CabBoundary;
        foreach(var current in polygon)
        {
            bool inside=front?current.p.z>=CabBoundary:current.p.z<=CabBoundary;
            if(inside!=previousInside)result.Add(Vertex.Lerp(previous,current,(CabBoundary-previous.p.z)/(current.p.z-previous.p.z)));
            if(inside)result.Add(current);previous=current;previousInside=inside;
        }
        return result;
    }
    public static void ConfigureInterior(Transform fit)
    {
        // Translate desk hardware as rigid units: brake stays to the driver's
        // left and throttle to the right. Native joints, children and dial UVs
        // keep their original handedness. Side-wall hardware turns rigidly.
        var wallControls=new HashSet<string>(new[]{"C_Engine start","C_Engine stop","C_Electrics","C_Starter fuse","C_Aux brake cutout"});
        foreach(var control in fit.Cast<Transform>().Where(t=>t.name.StartsWith("C_",StringComparison.Ordinal)).ToArray())
        {
            Vector3 old=control.localPosition;Quaternion oldRotation=control.localRotation;
            bool side=wallControls.Contains(control.name);control.localPosition=side?Reflect(old):old+Vector3.right*(DriverX*2);
            if(side)control.localRotation=Quaternion.Euler(0,180,0)*oldRotation;
            var area=fit.Find("IA_"+control.name);if(area){var q=control.localRotation*Quaternion.Inverse(oldRotation);area.localPosition=control.localPosition+q*(area.localPosition-old);area.localRotation=q*area.localRotation;}
        }
        foreach(Transform child in fit)
        {
            if(child.name.StartsWith("C_",StringComparison.Ordinal)||child.name.StartsWith("IA_",StringComparison.Ordinal))continue;
            if(child.name=="DVGaugeCluster"){foreach(Transform gauge in child)gauge.localPosition+=Vector3.right*(DriverX*2);continue;}
            if(child.name.StartsWith("I_",StringComparison.Ordinal)){child.localPosition+=Vector3.right*(DriverX*2);continue;}
            child.localPosition=Reflect(child.localPosition);
            var q=child.localRotation;child.localRotation=new Quaternion(q.x,-q.y,-q.z,q.w);
        }
    }
    public static void ConfigureExterior(Transform root,bool backwards)
    {
        var frame=Quaternion.Euler(0,backwards?180:0,0);var cab=root.Find("[cab]");if(!cab)throw new InvalidOperationException("Missing native cab destination");
        var local=Quaternion.Inverse(frame)*cab.localPosition;cab.localPosition=frame*Reflect(local);
        foreach(string name in new[]{"CabHighlightGlow","teleport_indicator"}){var child=cab.Find(name);if(child)child.localPosition=Reflect(child.localPosition);}
    }
    static Vector3 Reflect(Vector3 value){value.x=-value.x;return value;}
}
