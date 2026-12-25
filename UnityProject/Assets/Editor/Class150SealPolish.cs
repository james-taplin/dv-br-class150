using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

// Derived owned meshes only. Original model, paint, glass and opening shapes stay intact.
public static class Class150SealPolish
{
    [Serializable] public sealed class Change {public string node;public int triangles,sealTriangles,normalVertices;public bool positionsAndUVExact=true;public string[] slots;}
    [Serializable] public sealed class Report {public string validation="PASS",car;public Change[] changes;public int glassEdgeSealTriangles;public string method="Uniform native Standard dark rubber; selected seal normals smoothed, original positions/UV retained; original opaque window-edge bevels with shared glass boundary vertices isolated as seals, bounded85mm from that boundary. 3.5mm bevels on owned cab window strips and 4mm radius cab-door window rims. Source clipped glass slivers narrower than40mm effective width are retained but do not generate a tube. Thin rubber does not receive geometry AO, avoiding baked dark outlines.";}
    static string Key(Vector3 p){return Mathf.RoundToInt(p.x*100000)+","+Mathf.RoundToInt(p.y*100000)+","+Mathf.RoundToInt(p.z*100000);}
    public static void Configure(Transform body,string car,string folder,string output)
    {
        var rubber=Class150SurfaceMaterials.SealRubber();var changes=new List<Change>();int seamTriangles=0;
        foreach(var filter in body.GetComponentsInChildren<MeshFilter>(true).ToArray())
        {
            var renderer=filter.GetComponent<MeshRenderer>();var mesh=filter.sharedMesh;
            if(!renderer||!mesh||mesh.vertexCount==0)continue;
            seamTriangles+=IsolateGlassEdgeSeals(filter,rubber);mesh=filter.sharedMesh;
            var mats=renderer.sharedMaterials;var selected=new List<int>();
            bool window=filter.name.EndsWith("_WindowSurrounds",StringComparison.Ordinal);
            for(int s=0;s<Math.Min(mats.Length,mesh.subMeshCount);s++)
                if(mats[s]&&(mats[s]==rubber||window||mats[s].name=="Door Surround"||mats[s].name.StartsWith("Black Plastic",StringComparison.Ordinal)&&(filter.name.EndsWith("_MainBody")||filter.name.EndsWith("_DoorSurrounds")||filter.name.EndsWith("_Plane")||filter.name.Contains("Passenger"))))selected.Add(s);
            if(selected.Count>0)
            {
                var original=mats.Select(m=>m?m.name:"").ToArray();
                var p=mesh.vertices;var n=mesh.normals;var sums=new Dictionary<string,Vector3>();var used=new HashSet<int>();
                foreach(int slot in selected)
                {
                    var t=mesh.GetTriangles(slot);
                    for(int j=0;j<t.Length;j+=3)
                    {
                        var normal=Vector3.Cross(p[t[j+1]]-p[t[j]],p[t[j+2]]-p[t[j]]);
                        foreach(int i in new[]{t[j],t[j+1],t[j+2]}){used.Add(i);string key=Key(p[i]);Vector3 old;sums.TryGetValue(key,out old);sums[key]=old+normal;}
                    }
                }
                // A source vertex may also be used by painted roof/body faces.
                // Duplicate seal corners before changing normals. All attributes
                // on non-seal triangles remain verbatim, including tangents.
                var ordered=used.OrderBy(i=>i).ToArray();var remap=new Dictionary<int,int>();
                var originalTangents=mesh.tangents;var originalColors=mesh.colors;
                var positions=p.ToList();var normals=n.ToList();var tangents=originalTangents.ToList();var colors=originalColors.ToList();
                var channels=new List<Vector4>[8];for(int ch=0;ch<8;ch++){channels[ch]=new List<Vector4>();mesh.GetUVs(ch,channels[ch]);}
                foreach(int i in ordered)
                {
                    remap[i]=positions.Count;positions.Add(p[i]);var sum=sums[Key(p[i])];var smooth=sum.sqrMagnitude>1e-20f?sum/Mathf.Sqrt(sum.sqrMagnitude):Vector3.zero;var normal=smooth.sqrMagnitude>.5f&&Vector3.Dot(smooth,n[i])>.2f?smooth:n[i];normals.Add(normal);
                    if(originalTangents.Length==p.Length){var old=originalTangents[i];var direction=new Vector3(old.x,old.y,old.z);direction-=normal*Vector3.Dot(normal,direction);direction=direction.sqrMagnitude>1e-20f?direction/Mathf.Sqrt(direction.sqrMagnitude):Vector3.Cross(normal,Vector3.up).normalized;tangents.Add(new Vector4(direction.x,direction.y,direction.z,old.w));}
                    if(originalColors.Length==p.Length)colors.Add(originalColors[i]);for(int ch=0;ch<8;ch++)if(channels[ch].Count>=p.Length)channels[ch].Add(channels[ch][i]);
                }
                var derived=new Mesh{name=car+"_"+filter.name+"_seal_normals",indexFormat=positions.Count>65535?IndexFormat.UInt32:IndexFormat.UInt16};derived.SetVertices(positions);derived.SetNormals(normals);
                if(tangents.Count==positions.Count)derived.SetTangents(tangents);if(colors.Count==positions.Count)derived.SetColors(colors);for(int ch=0;ch<8;ch++)if(channels[ch].Count==positions.Count)derived.SetUVs(ch,channels[ch]);
                derived.subMeshCount=mesh.subMeshCount;for(int s=0;s<mesh.subMeshCount;s++){var t=mesh.GetTriangles(s);if(selected.Contains(s))t=t.Select(i=>remap[i]).ToArray();derived.SetTriangles(t,s,false);}derived.RecalculateBounds();
                foreach(int slot in selected)mats[slot]=rubber;
                AssetDatabase.CreateAsset(derived,folder+"/"+derived.name+".asset");filter.sharedMesh=derived;renderer.sharedMaterials=mats;
                changes.Add(new Change{node=filter.name,triangles=mesh.triangles.Length/3,sealTriangles=selected.Sum(s=>mesh.GetTriangles(s).Length/3),normalVertices=used.Count,slots=selected.Select(s=>original[s]).ToArray()});
            }
        }
        if(changes.Count<3)throw new InvalidOperationException("Missing source seal coverage "+car);
        File.WriteAllText(Path.Combine(output,car+"_seal-polish.json"),JsonUtility.ToJson(new Report{car=car,changes=changes.ToArray(),glassEdgeSealTriangles=seamTriangles},true));
    }
    // The source door window has an opaque bevel sharing the glass perimeter.
    // It used the painted panel's material, hiding the thin gasket from inside.
    // Reassign only the existing bounded edge band; never repaint broad panels.
    static int IsolateGlassEdgeSeals(MeshFilter filter,Material rubber)
    {
        var source=filter.sharedMesh;var mats=filter.GetComponent<MeshRenderer>().sharedMaterials;
        if(!mats.Any(m=>m&&m.name=="Glass"))return 0;
        var p=source.vertices;var vertices=new List<Vector3>();var lookup=new Dictionary<string,int>();var edgeCounts=new Dictionary<string,int>();var edgeIds=new Dictionary<string,int[]>();
        Func<int,int> weld=i=>{int id;string key=Key(p[i]);if(!lookup.TryGetValue(key,out id)){id=vertices.Count;lookup.Add(key,id);vertices.Add(p[i]);}return id;};
        for(int s=0;s<Math.Min(mats.Length,source.subMeshCount);s++)if(mats[s]&&mats[s].name=="Glass")
        {var t=source.GetTriangles(s);for(int j=0;j<t.Length;j+=3)for(int k=0;k<3;k++){int a=weld(t[j+k]),b=weld(t[j+(k+1)%3]);if(a==b)continue;string key=Math.Min(a,b)+":"+Math.Max(a,b);int count;edgeCounts.TryGetValue(key,out count);edgeCounts[key]=count+1;edgeIds[key]=new[]{a,b};}}
        var graph=new Dictionary<int,List<int>>();foreach(var e in edgeCounts.Where(x=>x.Value==1).Select(x=>edgeIds[x.Key]))foreach(int k in new[]{0,1}){List<int> list;if(!graph.TryGetValue(e[k],out list))graph.Add(e[k],list=new List<int>());list.Add(e[1-k]);}
        var visited=new HashSet<int>();var boundary=new HashSet<string>();var segments=new List<Vector3[]>();
        foreach(int first in graph.Keys)
        {
            if(visited.Contains(first))continue;
            var component=new HashSet<int>();var pending=new Stack<int>();pending.Push(first);while(pending.Count>0){int id=pending.Pop();if(!component.Add(id))continue;foreach(int next in graph[id])pending.Push(next);}
            // Clipped source remnants can form branching graphs. They are not
            // closed window perimeters and do not identify a seal band.
            if(component.Any(id=>graph[id].Count!=2)){foreach(int id in component)visited.Add(id);continue;}
            var loop=new List<Vector3>();int current=first,previous=-1;
            do{visited.Add(current);loop.Add(vertices[current]);int next=graph[current][0]==previous?graph[current][1]:graph[current][0];previous=current;current=next;}while(current!=first&&loop.Count<=graph.Count);
            if(current!=first)throw new InvalidOperationException("Open seal boundary "+filter.name);
            var w=loop.Select(x=>filter.transform.TransformPoint(x)).ToArray();var centre=w.Aggregate(Vector3.zero,(a,b)=>a+b)/w.Length;var area=Vector3.zero;float diameter=0;
            for(int i=0;i<w.Length;i++){area+=Vector3.Cross(w[i]-centre,w[(i+1)%w.Length]-centre);for(int j=0;j<i;j++)diameter=Mathf.Max(diameter,Vector3.Distance(w[i],w[j]));}
            if(area.magnitude/Mathf.Max(diameter,1e-8f)<.04f)continue;
            for(int i=0;i<w.Length;i++){boundary.Add(Key(loop[i]));segments.Add(new[]{w[i],w[(i+1)%w.Length]});}
        }
        if(segments.Count==0)return 0;
        Func<int,bool> near=i=>{var q=filter.transform.TransformPoint(p[i]);return segments.Any(e=>{var d=e[1]-e[0];float t=Mathf.Clamp01(Vector3.Dot(q-e[0],d)/Mathf.Max(d.sqrMagnitude,1e-20f));return (q-e[0]-d*t).sqrMagnitude<=.085f*.085f;});};
        var seam=new List<int>();var kept=new List<int[]>();
        for(int s=0;s<source.subMeshCount;s++)
        {
            var keep=new List<int>();var t=source.GetTriangles(s);bool eligible=s<mats.Length&&mats[s]&&mats[s].name!="Glass"&&mats[s]!=rubber&&mats[s].name!="Door Surround"&&!filter.name.EndsWith("_WindowSurrounds");
            for(int j=0;j<t.Length;j+=3){bool edge=eligible&&(boundary.Contains(Key(p[t[j]]))||boundary.Contains(Key(p[t[j+1]]))||boundary.Contains(Key(p[t[j+2]])))&&near(t[j])&&near(t[j+1])&&near(t[j+2]);(edge?seam:keep).AddRange(new[]{t[j],t[j+1],t[j+2]});}kept.Add(keep.ToArray());
        }
        if(seam.Count==0)return 0;
        var mesh=Object.Instantiate(source);mesh.subMeshCount=source.subMeshCount+1;for(int s=0;s<kept.Count;s++)mesh.SetTriangles(kept[s],s,false);mesh.SetTriangles(seam,kept.Count,false);mesh.RecalculateBounds();filter.sharedMesh=mesh;filter.GetComponent<MeshRenderer>().sharedMaterials=mats.Concat(new[]{rubber}).ToArray();return seam.Count/3;
    }
    public static Mesh RoundedBox(string name,Vector3 size,float radius)
    {
        var h=size*.5f;float r=Mathf.Min(radius,Mathf.Min(h.x,Mathf.Min(h.y,h.z))*.8f);var inner=h-Vector3.one*r;
        var p=new List<Vector3>();var n=new List<Vector3>();var uv=new List<Vector2>();var triangles=new List<int>();
        for(int axis=0;axis<3;axis++)foreach(int sign in new[]{-1,1})
        {
            int u=(axis+1)%3,v=(axis+2)%3,start=p.Count;float[] us={-h[u],-inner[u],inner[u],h[u]},vs={-h[v],-inner[v],inner[v],h[v]};
            for(int y=0;y<4;y++)for(int x=0;x<4;x++)
            {
                var q=Vector3.zero;q[axis]=sign*h[axis];q[u]=us[x];q[v]=vs[y];
                var c=new Vector3(Mathf.Clamp(q.x,-inner.x,inner.x),Mathf.Clamp(q.y,-inner.y,inner.y),Mathf.Clamp(q.z,-inner.z,inner.z));var normal=(q-c).normalized;
                p.Add(c+normal*r);n.Add(normal);uv.Add(new Vector2(q[u],q[v]));
            }
            for(int y=0;y<3;y++)for(int x=0;x<3;x++){int a=start+y*4+x,b=a+1,c=a+4,d=c+1;triangles.AddRange(sign>0?new[]{a,b,c,b,d,c}:new[]{a,c,b,b,c,d});}
        }
        var mesh=new Mesh{name=name};mesh.SetVertices(p);mesh.SetNormals(n);mesh.SetUVs(0,uv);mesh.SetTriangles(triangles,0);mesh.RecalculateBounds();return mesh;
    }
}
