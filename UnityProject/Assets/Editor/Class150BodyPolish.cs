using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// Editor-only. Repairs to the parts of the imported body that stay: far levels
// that smeared the window band, speckled seat shells, stretched texture mapping,
// normals pointing into their own face, doubled faces and full-length strips too
// thin for the shading bake. The original FBX files are never changed.
public static class Class150BodyPolish
{
    const string Generated="Assets/Class150/Generated";
    // Repeats of the paint grain and the wear map per metre, outside.
    const float Density=.4f;
    // Stations between seat rows where the saloon's full-length strips are cut.
    static readonly float[] Stations={-7.26f,-4.66f,-2.04f,-.66f,1.92f,4.68f};
    // A corner this close to a station counts as standing on it. Cutting just
    // short of where a strip runs out to a point left ends half a millimetre wide.
    const float Snap=.35f;
    // Faces further apart than this meet in an edge rather than a curve. The
    // source averages across box corners, which made flat panels look melted.
    const float Crease=48f;
    // The simplified far levels of these two do not hold their outlines.
    static readonly string[] Shared={"MainBody","WindowSurrounds"};
    [Serializable] public sealed class Note{public string node;public int triangles,degenerate,duplicate,rackEnds,toiletDoor,seatShells,shortened,normals,creased,remapped,flattened,cut,repainted,turnedOver;public float turnedArea;}
    [Serializable] public sealed class Hidden{public string node;public int faces;public float area;}
    [Serializable] public sealed class Report{public string car;public Note[] parts;public Hidden[] hiddenBackFaces;public string[] sharedLevels;}
    static readonly List<Note> notes=new List<Note>();
    static readonly List<Hidden> hidden=new List<Hidden>();
    static readonly List<string> shared=new List<string>();

    public static void Apply(Transform body,string car)
    {
        notes.Clear();hidden.Clear();shared.Clear();
        foreach(var filter in body.GetComponentsInChildren<MeshFilter>(true).ToArray())
        {
            var match=Regex.Match(filter.name,"^LOD([0-2])_"+car+"_([\\w.]+)$");
            if(!match.Success||!filter.sharedMesh||filter.sharedMesh.name.EndsWith(Class150Kit.ClosedSuffix,StringComparison.Ordinal))continue;
            if(match.Groups[1].Value!="0"&&Shared.Contains(match.Groups[2].Value))continue;
            Polish(body,filter,match.Groups[2].Value,car);
        }
        foreach(string part in Shared)
        {
            var near=Named(body,"LOD0_"+car+"_"+part);
            foreach(int lod in new[]{1,2})
            {
                var far=Named(body,"LOD"+lod+"_"+car+"_"+part);
                far.transform.SetParent(near.transform.parent,false);
                far.transform.localPosition=near.transform.localPosition;far.transform.localRotation=near.transform.localRotation;far.transform.localScale=near.transform.localScale;
                far.sharedMesh=near.sharedMesh;far.GetComponent<MeshRenderer>().sharedMaterials=near.GetComponent<MeshRenderer>().sharedMaterials;shared.Add(far.name);
            }
        }
        foreach(int lod in new[]{0,1})
        {
            var note=notes.Single(n=>n.node=="LOD"+lod+"_"+car+"_Interior");
            if(note.seatShells<1000||note.rackEnds<40||note.cut<50||note.toiletDoor>0!=(car=="B")||note.repainted<4||note.turnedArea<12)throw new InvalidOperationException("Saloon repairs found less than expected in "+note.node+": "+JsonUtility.ToJson(note));
            // Walls and ceiling are single sheets facing in, so sunlight came
            // straight through them on to the seats and floor.
            Named(body,note.node).GetComponent<MeshRenderer>().shadowCastingMode=ShadowCastingMode.TwoSided;
        }
    }
    static MeshFilter Named(Transform body,string name){return body.GetComponentsInChildren<MeshFilter>(true).Single(f=>f.name==name);}
    public static void WriteReport(string output,string car)
    {
        if(string.IsNullOrEmpty(output))return;
        File.WriteAllText(Path.Combine(output,car+"_body-polish.json"),JsonUtility.ToJson(new Report{car=car,parts=notes.ToArray(),hiddenBackFaces=hidden.ToArray(),sharedLevels=shared.ToArray()},true));
    }

    // ---- one source mesh -------------------------------------------------------
    enum Mapping{Keep,Flat,Project}
    static Mapping Map(string part,Material m)
    {
        // Signs, brand panels, fabric and rubber have their own coordinates.
        if(part=="Interior"||!m||!m.mainTexture||m.mainTexture.name!="DVRT_paint_2K")return Mapping.Keep;
        // Zeroed slots are laid out along the body by the weathering step.
        if(part=="MainBody")return m.name=="Roof Black"||m.name=="Body Grey"||m.name=="Orange"?Mapping.Flat:Mapping.Keep;
        return Mapping.Project;
    }
    static bool Floor(Vector3 a,Vector3 b,Vector3 c,Vector3 n)
    {return Mathf.Abs(n.y)>.9f&&a.y>1.28f&&b.y>1.28f&&c.y>1.28f&&a.y<1.31f&&b.y<1.31f&&c.y<1.31f;}
    // The luggage shelf over the seats behind the cab twisted: its underside rose
    // 105 mm along its length and came out through the top. Where a corner of it
    // belongs, on the section the other shelves have.
    static Vector3 Straight(Vector3 p,bool under)
    {
        float x=Mathf.Abs(p.x),side=Mathf.Sign(p.x);const float lip=.7390f,edge=.7463f,slope=.2060f;
        if(x>.7425f&&x<.7490f)return new Vector3(side*edge,3.2660f,p.z);
        if(x>1.2300f)x=under?1.2480f:1.2460f;
        if(under)return new Vector3(side*x,3.2660f-(x-edge)*slope,p.z);
        return x<=.7425f?new Vector3(side*lip,3.3110f,p.z):new Vector3(side*x,3.3110f-(x-lip)*slope,p.z);
    }
    // Takes the straight runs of the lining's edge clear of the panes as well.
    static void ClearRuns(Mesh mesh,List<Material> materials,List<Vector3> at,Func<int,Vector3,bool> move)
    {
        Func<int,string> spot=i=>Mathf.RoundToInt(at[i].x*1e4f)+" "+Mathf.RoundToInt(at[i].y*1e4f)+" "+Mathf.RoundToInt(at[i].z*1e4f);
        var open=new Dictionary<string,int[]>();var same=new Dictionary<string,HashSet<int>>();var way=new Dictionary<string,int>();
        for(int s=0;s<mesh.subMeshCount;s++)
        {
            if(!materials[s]||materials[s].name!="Wall")continue;var t=mesh.GetTriangles(s);
            for(int h=0;h<t.Length;h++)
            {
                int a=t[h],b=t[h/3*3+(h+1)%3];string p=spot(a),q=spot(b);HashSet<int> twins;if(!same.TryGetValue(p,out twins))same[p]=twins=new HashSet<int>();twins.Add(a);
                if(p==q)continue;string key=string.CompareOrdinal(p,q)<0?p+"/"+q:q+"/"+p;open[key]=open.ContainsKey(key)?null:new[]{a,b};
            }
        }
        foreach(var e in open.Values)
        {
            int crosses=e==null?0:Class150EndShapes.CrossesPane(at[e[0]],at[e[1]]);if(crosses==0)continue;
            foreach(int i in e){string p=spot(i);int had;way.TryGetValue(p,out had);way[p]=had|crosses;}
        }
        foreach(var pair in way)foreach(int i in same[pair.Key])move(i,Class150EndShapes.SquareToPane(at[i],pair.Value));
    }
    static void StraightenShelf(Mesh mesh,List<Material> materials,List<Vector3> at,Func<int,Vector3,bool> move)
    {
        var to=new Dictionary<int,Vector3>();
        for(int s=0;s<mesh.subMeshCount;s++)
        {
            string name=materials[s]?materials[s].name:"";if(name!="Wall"&&name!="Button Silver")continue;var t=mesh.GetTriangles(s);
            for(int i=0;i<t.Length;i+=3)
            {
                bool inside=true,below=true;
                for(int k=0;k<3;k++)
                {
                    var p=at[t[i+k]];float x=Mathf.Abs(p.x);inside&=x>.735f&&x<1.2478f&&p.y>3.15f&&p.y<3.385f&&p.z>4.64f&&p.z<7.70f;
                    below&=p.y<3.3080f-(x-1.071f)*.206f;
                }
                if(!inside)continue;
                if(name=="Wall"&&!(below&&Mathf.Abs(Class150Kit.Unit(Vector3.Cross(at[t[i+1]]-at[t[i]],at[t[i+2]]-at[t[i]])).y)>.9f))continue;
                for(int k=0;k<3;k++)to[t[i+k]]=Straight(at[t[i+k]],name=="Wall");
            }
        }
        foreach(var m in to)move(m.Key,m.Value);
    }
    // Old rack end plates: inside one of the six slabs, between shelf and cove.
    static bool RackEnd(Vector3 a,Vector3 b,Vector3 c)
    {
        foreach(var z in Class150EndShapes.RackSlabs)
        {
            bool all=true;
            foreach(var p in new[]{a,b,c}){float x=Mathf.Abs(p.x);all&=x>.735f&&x<1.25f&&p.y>3.15f&&p.y<3.69f&&p.z>z[0]-.010f&&p.z<z[1]+.010f;}
            if(all)return true;
        }
        return false;
    }
    // Walls round car B's toilet, which the source painted as flooring.
    static bool Toilet(Vector3 a,Vector3 b,Vector3 c)
    {
        foreach(var p in new[]{a,b,c})if(p.z>-7.24f||p.z<-10.02f||p.x>-.09f)return false;
        return true;
    }
    // The light cover down the middle of the saloon ceiling.
    static bool LightCover(string part,Material m,Vector3 p){return part=="Interior"&&m&&(m.name=="Material"||m.name=="Button Silver")&&Mathf.Abs(p.x)<.32f&&p.y>3.6f;}
    // Faces the source left in the wrong paint: the colour they should have.
    static string Slip(string part,string paint,Vector3 a,Vector3 b,Vector3 c,Vector3 facing)
    {
        float low=Mathf.Min(a.z,Mathf.Min(b.z,c.z)),high=Mathf.Max(a.z,Mathf.Max(b.z,c.z)),top=Mathf.Max(a.y,Mathf.Max(b.y,c.y)),foot=Mathf.Min(a.y,Mathf.Min(b.y,c.y));
        if(part=="MainBody")
        {
            // Rear end wall: a dark line down one corner of car A, half of car B's.
            if(paint=="Body Grey"&&high<-10.27f)return "Body";
            // The red band runs out at the same place on both cars.
            float near=Mathf.Min(Mathf.Abs(a.x),Mathf.Min(Mathf.Abs(b.x),Mathf.Abs(c.x))),far=Mathf.Max(Mathf.Abs(a.x),Mathf.Max(Mathf.Abs(b.x),Mathf.Abs(c.x)));
            if(paint=="Roof Black"&&low>-10.135f&&high<-10.015f&&foot>3.37f&&top<3.545f&&near>1.20f&&far<1.30f)return "Body Red";
            if(paint=="Body Red"&&top<1.325f)return "Roof Black";
        }
        // Alloy edges with one colour between them. Every other long triangle of
        // some facets was alloy too, a bright stripe running out to a point.
        if(part=="Interior"&&(paint=="Material"||paint=="Button Silver")&&foot>3.6f&&Mathf.Abs(a.x)<.32f&&Mathf.Abs(b.x)<.32f&&Mathf.Abs(c.x)<.32f)
            return Mathf.Abs(facing.z)>.5f||Mathf.Abs((a.x+b.x+c.x)/3)>.2285f?"Button Silver":"Material";
        return paint;
    }
    static void Polish(Transform body,MeshFilter filter,string part,string car)
    {
        var mesh=filter.sharedMesh;var renderer=filter.GetComponent<MeshRenderer>();var materials=renderer.sharedMaterials.ToList();
        if(mesh.triangles.Length==0)return;
        var toBody=body.worldToLocalMatrix*filter.transform.localToWorldMatrix;var fromBody=toBody.inverse;
        var copy=new Class150Rebuild.Corners(mesh);var at=mesh.vertices.Select(v=>toBody.MultiplyPoint3x4(v)).ToList();
        var lists=materials.Select(m=>new List<int>()).ToList();var note=new Note{node=filter.name};
        Func<int,Vector3,bool> move=(i,q)=>{at[i]=q;copy.p[i]=fromBody.MultiplyPoint3x4(q);note.shortened++;return true;};
        for(int i=0;i<at.Count&&part=="ExternalBits";i++)
        {
            var q=at[i];float x=Mathf.Abs(q.x);
            // Exhaust brackets ran on through the end wall into the saloon, and
            // the backs of the side lamp boxes came up through the floor.
            if(q.z>-10.25f&&q.z<-9.90f&&q.y>1.31f&&q.y<3.44f&&x<1.2f)move(i,new Vector3(q.x,q.y,-10.25f));
            else if(Mathf.Abs(q.z)>7.2f&&Mathf.Abs(q.z)<7.98f&&q.y>1.262f&&q.y<1.32f&&x<1.33f)move(i,new Vector3(q.x,1.262f,q.z));
        }
        // One top corner of car B's toilet wall came out through the cantrail.
        for(int i=0;i<at.Count&&part=="Interior";i++)if(at[i].y>3.3f&&at[i].y<3.45f&&Mathf.Abs(at[i].x)>1.292f)move(i,new Vector3(Mathf.Sign(at[i].x)*1.292f,at[i].y,at[i].z));
        // The light cover hung 20 mm to one side of the lamps under it.
        var cover=new HashSet<int>();
        for(int s=0;s<mesh.subMeshCount;s++)foreach(int i in mesh.GetTriangles(s))if(LightCover(part,materials[s],at[i]))cover.Add(i);
        foreach(int i in cover)move(i,at[i]+Vector3.left*.020f);
        if(part=="Interior")
        {
            StraightenShelf(mesh,materials,at,move);
            var edge=new HashSet<int>();var end=new HashSet<int>();
            for(int s=0;s<mesh.subMeshCount;s++)
            {
                string name=materials[s]?materials[s].name:"";var t=mesh.GetTriangles(s);
                if(name=="Wall")foreach(int i in t)edge.Add(i);
                // The floor dipped 20 mm towards the gangway end.
                if(name=="Light Floor")for(int i=0;i<t.Length;i+=3)
                    if(Floor(at[t[i]],at[t[i+1]],at[t[i+2]],Class150Kit.Unit(Vector3.Cross(at[t[i+1]]-at[t[i]],at[t[i+2]]-at[t[i]]))))for(int k=0;k<3;k++)if(at[t[i+k]].z<-9.70f)end.Add(t[i+k]);
            }
            foreach(int i in edge){var q=Class150EndShapes.ClearOfPane(at[i]);if(q!=at[i])move(i,q);}
            ClearRuns(mesh,materials,at,move);
            foreach(int i in end)move(i,new Vector3(at[i].x,1.3062f,at[i].z));
        }
        var around=part=="MainBody"?null:Around(mesh,copy.p,at);
        var laid=new Dictionary<long,int>();var turned=new Dictionary<long,int>();var cuts=new Dictionary<string,int>();var seen=new HashSet<string>();bool interior=part=="Interior";
        Func<int,Vector3,int> faced=(i,n)=>
        {
            if((copy.n[i]-n).sqrMagnitude<1e-6f)return i;
            long key=((long)i<<30)|((long)Mathf.RoundToInt((n.x+1)*511)<<20)|((long)Mathf.RoundToInt((n.y+1)*511)<<10)|(long)Mathf.RoundToInt((n.z+1)*511);int k;
            if(!turned.TryGetValue(key,out k)){turned[key]=k=copy.Turn(i,n);at.Add(at[i]);}
            return k;
        };
        for(int s=0;s<mesh.subMeshCount;s++)
        {
            var source=materials[s];var t=mesh.GetTriangles(s);
            for(int i=0;i<t.Length;i+=3)
            {
                note.triangles++;var corner=new[]{t[i],t[i+1],t[i+2]};
                var a=at[corner[0]];var b=at[corner[1]];var c=at[corner[2]];var cross=Vector3.Cross(b-a,c-a);
                if(cross.sqrMagnitude<4e-20f){note.degenerate++;continue;}
                var facing=Class150Kit.Unit(cross);
                // The floor of the rear saloon was laid upside down on both cars.
                if(interior&&source&&source.name=="Light Floor"&&facing.y<0&&Floor(a,b,c,facing))
                {int swap=corner[1];corner[1]=corner[2];corner[2]=swap;var q=b;b=c;c=q;facing=-facing;note.turnedOver++;note.turnedArea+=cross.magnitude*.5f;}
                if(!seen.Add(s+Key(a,b,c))){note.duplicate++;continue;}
                if(interior&&RackEnd(a,b,c)){note.rackEnds++;continue;}
                // Bare door sheet covered in seat cloth; Class150EndShapes models it now.
                if(interior&&source&&source.name=="blue"){note.toiletDoor++;continue;}
                int slot=s;var material=source;var mapping=Map(part,material);
                if(interior&&material&&material.name=="Light Floor"&&!Floor(a,b,c,facing))
                {
                    note.seatShells++;var shell=Class150Rebuild.Finish(car=="B"&&Toilet(a,b,c)?"Laminate":"SeatShell");slot=materials.IndexOf(shell);
                    if(slot<0){slot=materials.Count;materials.Add(shell);lists.Add(new List<int>());}
                }
                string paint=material?Slip(part,material.name,a,b,c,facing):null;
                if(material&&paint!=material.name)
                {
                    note.repainted++;slot=materials.FindIndex(m=>m&&m.name==paint);if(slot<0)throw new InvalidOperationException(filter.name+" has no "+paint);
                    material=materials[slot];if(part=="MainBody")mapping=Mapping.Flat;
                }
                // Floor corners leaned towards the wall they met; the floor is flat.
                bool level=interior&&material&&material.name=="Light Floor"&&facing.y>.98f&&Floor(a,b,c,facing);
                // A corner normal that looks into its own face renders black.
                var p=corner.Select(k=>copy.p[k]).ToArray();var flat=Class150Kit.Unit(Vector3.Cross(p[1]-p[0],p[2]-p[0]));bool bent=false;
                
                if(around!=null&&material&&material.name!="Class150_SealRubber")for(int k=0;k<3;k++)
                {int to=faced(corner[k],level?flat:Crisp(around[Where(at[corner[k]])],flat));if(to!=corner[k]){note.creased++;corner[k]=to;}}
                for(int k=0;k<3;k++)if(copy.n[corner[k]].sqrMagnitude<.25f||Vector3.Dot(copy.n[corner[k]],flat)<=0){corner[k]=faced(corner[k],flat);bent=true;}
                if(bent)note.normals++;
                if(mapping!=Mapping.Keep)
                {
                    float x=Mathf.Abs(facing.x),y=Mathf.Abs(facing.y),z=Mathf.Abs(facing.z);
                    int axis=mapping==Mapping.Flat?3:y>x&&y>z?1:x>=z?0:2;if(mapping==Mapping.Flat)note.flattened++;else note.remapped++;
                    for(int k=0;k<3;k++)
                    {
                        long key=(long)corner[k]*4+axis;int to;
                        if(!laid.TryGetValue(key,out to))
                        {
                            laid[key]=to=copy.Copy(corner[k]);var q=at[corner[k]];at.Add(q);
                            if(axis==3)copy.Lay(to,Vector2.zero,Vector3.zero,Vector3.zero);
                            else
                            {
                                var u=axis==0?Vector3.forward:Vector3.right;var v=axis==1?Vector3.forward:Vector3.up;
                                copy.Lay(to,new Vector2(Vector3.Dot(q,u),Vector3.Dot(q,v))*Density,fromBody.MultiplyVector(u),fromBody.MultiplyVector(v));
                            }
                        }
                        corner[k]=to;
                    }
                }
                if(!interior){lists[slot].AddRange(corner);continue;}
                foreach(var piece in Cut(corner.ToList(),copy,at,toBody,cuts,note))lists[slot].AddRange(piece);
            }
        }
        if(note.degenerate+note.duplicate+note.rackEnds+note.toiletDoor+note.seatShells+note.shortened+note.normals+note.creased+note.remapped+note.flattened+note.cut+note.repainted+note.turnedOver==0)return;
        notes.Add(note);var used=Enumerable.Range(0,lists.Count).Where(i=>lists[i].Count>0).ToArray();
        var result=copy.Build(filter.name+"_polished",used.Select(i=>lists[i]).ToArray());
        AssetDatabase.CreateAsset(result,Generated+"/"+result.name.Replace('.','_')+".asset");
        filter.sharedMesh=result;renderer.sharedMaterials=used.Select(i=>materials[i]).ToArray();
    }
    static long Where(Vector3 p)
    {return ((long)(Mathf.RoundToInt(p.x*50000)+1048576)<<42)|((long)(Mathf.RoundToInt(p.y*50000)+1048576)<<21)|(long)(Mathf.RoundToInt(p.z*50000)+1048576);}
    // Every face meeting at each point: its direction, as long as it should count.
    static Dictionary<long,List<Vector3>> Around(Mesh mesh,List<Vector3> p,List<Vector3> at)
    {
        var result=new Dictionary<long,List<Vector3>>();
        for(int s=0;s<mesh.subMeshCount;s++)
        {
            var t=mesh.GetTriangles(s);
            for(int i=0;i<t.Length;i+=3)
            {
                var cross=Vector3.Cross(at[t[i+1]]-at[t[i]],at[t[i+2]]-at[t[i]]);var facing=Class150Kit.Unit(Vector3.Cross(p[t[i+1]]-p[t[i]],p[t[i+2]]-p[t[i]]));
                for(int k=0;k<3;k++)
                {
                    // Area by corner angle, so how a panel was split does not matter.
                    var a=at[t[i+k]];float angle=Vector3.Angle(at[t[i+(k+1)%3]]-a,at[t[i+(k+2)%3]]-a);long key=Where(a);
                    List<Vector3> list;if(!result.TryGetValue(key,out list))result[key]=list=new List<Vector3>();
                    if(facing!=Vector3.zero)list.Add(facing*Mathf.Max(cross.magnitude*angle*100,1e-6f));
                }
            }
        }
        return result;
    }
    static Vector3 Crisp(List<Vector3> faces,Vector3 own)
    {
        var sum=own*1e-6f;float limit=Mathf.Cos(Crease*Mathf.Deg2Rad);
        foreach(var f in faces)if(Vector3.Dot(f,own)>limit*Mathf.Sqrt(f.sqrMagnitude))sum+=f;
        return sum/Mathf.Sqrt(sum.sqrMagnitude);
    }
    // Same three points in the same winding, whichever corner comes first.
    static string Key(Vector3 a,Vector3 b,Vector3 c)
    {
        var s=new[]{a,b,c}.Select(p=>Mathf.RoundToInt(p.x*10000)+","+Mathf.RoundToInt(p.y*10000)+","+Mathf.RoundToInt(p.z*10000)).ToArray();
        int first=string.CompareOrdinal(s[0],s[1])<=0?(string.CompareOrdinal(s[0],s[2])<=0?0:2):(string.CompareOrdinal(s[1],s[2])<=0?1:2);
        return "|"+s[first]+"|"+s[(first+1)%3]+"|"+s[(first+2)%3];
    }
    static float Off(Vector3 p,float station){float d=p.z-station;return Mathf.Abs(d)<Snap?0:d;}
    static IEnumerable<int[]> Cut(List<int> corner,Class150Rebuild.Corners copy,List<Vector3> at,Matrix4x4 toBody,Dictionary<string,int> cuts,Note note)
    {
        var pieces=new List<List<int>>{corner};
        foreach(float station in Stations)
        {
            var next=new List<List<int>>();
            foreach(var piece in pieces)
            {
                if(!piece.Any(i=>Off(at[i],station)<0)||!piece.Any(i=>Off(at[i],station)>0)){next.Add(piece);continue;}
                note.cut++;
                foreach(int side in new[]{-1,1})
                {
                    var kept=new List<int>();
                    for(int k=0;k<piece.Count;k++)
                    {
                        int i=piece[k],j=piece[(k+1)%piece.Count];float di=Off(at[i],station)*side,dj=Off(at[j],station)*side;
                        if(di>=0)kept.Add(i);
                        if(!(di>0&&dj<0||di<0&&dj>0))continue;
                        // Both neighbours of an edge must arrive at the same point.
                        int from=i,to=j;var a=at[i];var b=at[j];
                        if(a.z>b.z||a.z==b.z&&(a.x>b.x||a.x==b.x&&a.y>b.y)){from=j;to=i;var swap=a;a=b;b=swap;}
                        string key=from+"/"+to+"/"+station;int mid;
                        if(!cuts.TryGetValue(key,out mid))
                        {cuts[key]=mid=copy.Between(from,to,(station-a.z)/(b.z-a.z));at.Add(toBody.MultiplyPoint3x4(copy.p[mid]));}
                        kept.Add(mid);
                    }
                    if(kept.Count>2)next.Add(kept);
                }
            }
            pieces=next;
        }
        foreach(var piece in pieces)
        {
            if(piece.Count==3){yield return piece.ToArray();continue;}
            foreach(var t in Class150Kit.Corners(piece.Select(i=>at[i]).ToArray()))yield return new[]{piece[t[0]],piece[t[1]],piece[t[2]]};
        }
    }

    // ---- reversed copies ---------------------------------------------------------
    // Single sheets of the source get a reversed copy so they show from behind.
    // Where that copy would lie on the front of another sheet, the two flicker;
    // this finds those faces so the copy can leave them out.
    public sealed class Cover
    {
        struct Face{public Vector3 a,b,c,n;public int owner;}
        sealed class Owner{public string name;public Material finish;public bool own;}
        public sealed class Clash{public string what;public float area;}
        const float Cell=.25f;readonly float Gap;readonly bool together;
        readonly List<Owner> owners=new List<Owner>();
        readonly List<Face> faces=new List<Face>();
        readonly Dictionary<string,Dictionary<long,List<int>>> levels=new Dictionary<string,Dictionary<long,List<int>>>();
        readonly Transform body;
        static long At(int x,int y,int z){return ((long)(x+4096)<<40)|((long)(y+4096)<<20)|(long)(z+4096);}
        static int Of(float v){return Mathf.FloorToInt(v/Cell);}
        string Level(string name){return together?"all":name.StartsWith("LOD",StringComparison.Ordinal)?name.Substring(0,4):"";}
        public Cover(Transform body,MeshFilter[] parts=null,float gap=.0015f)
        {
            this.body=body;Gap=gap;together=parts!=null;
            foreach(var filter in parts??body.GetComponentsInChildren<MeshFilter>(true))
            {
                string level=Level(filter.name);if(level==""||!filter.sharedMesh)continue;bool own=Class150Rebuild.PurposeMade(filter);
                Dictionary<long,List<int>> grid;if(!levels.TryGetValue(level,out grid))levels[level]=grid=new Dictionary<long,List<int>>();
                var mesh=filter.sharedMesh;var m=body.worldToLocalMatrix*filter.transform.localToWorldMatrix;var p=mesh.vertices.Select(v=>m.MultiplyPoint3x4(v)).ToArray();
                var materials=filter.GetComponent<MeshRenderer>().sharedMaterials;
                for(int s=0;s<mesh.subMeshCount;s++)
                {
                    if(s>=materials.Length||!materials[s]||materials[s].renderQueue>=2450)continue; // Glass hides nothing.
                    var t=mesh.GetTriangles(s);owners.Add(new Owner{name=filter.name,finish=materials[s],own=own});
                    for(int i=0;i<t.Length;i+=3)
                    {
                        var f=new Face{a=p[t[i]],b=p[t[i+1]],c=p[t[i+2]],owner=owners.Count-1};f.n=Class150Kit.Unit(Vector3.Cross(f.b-f.a,f.c-f.a));if(f.n==Vector3.zero)continue;
                        int id=faces.Count;faces.Add(f);var lo=Vector3.Min(f.a,Vector3.Min(f.b,f.c));var hi=Vector3.Max(f.a,Vector3.Max(f.b,f.c));
                        for(int x=Of(lo.x-Gap);x<=Of(hi.x+Gap);x++)for(int y=Of(lo.y-Gap);y<=Of(hi.y+Gap);y++)for(int z=Of(lo.z-Gap);z<=Of(hi.z+Gap);z++)
                        {
                            var middle=new Vector3(x+.5f,y+.5f,z+.5f)*Cell;if(Mathf.Abs(Vector3.Dot(middle-f.a,f.n))>Cell)continue;
                            List<int> list;long key=At(x,y,z);if(!grid.TryGetValue(key,out list))grid[key]=list=new List<int>();list.Add(id);
                        }
                    }
                }
            }
        }
        bool On(Dictionary<long,List<int>> grid,Vector3 p,Vector3 n){return Under(grid,p,n,null,false)>=0;}
        // Which part has a face at this point looking the same way, or -1.
        int Under(Dictionary<long,List<int>> grid,Vector3 p,Vector3 n,Material other,bool ownOnly)
        {
            List<int> list;if(!grid.TryGetValue(At(Of(p.x),Of(p.y),Of(p.z)),out list))return -1;
            foreach(int id in list)
            {
                var f=faces[id];if(Vector3.Dot(f.n,n)<.995f||Mathf.Abs(Vector3.Dot(p-f.a,f.n))>Gap||owners[f.owner].finish==other||ownOnly&&!owners[f.owner].own)continue;
                const float edge=-1e-6f;
                if(Vector3.Dot(Vector3.Cross(f.b-f.a,p-f.a),f.n)>=edge&&Vector3.Dot(Vector3.Cross(f.c-f.b,p-f.b),f.n)>=edge&&Vector3.Dot(Vector3.Cross(f.a-f.c,p-f.c),f.n)>=edge)return f.owner;
            }
            return -1;
        }
        // Faces of a part lying on another finish that faces the same way, where
        // at least one of the two is purpose-made.
        public List<Clash> Clashes(MeshFilter filter)
        {
            var found=new Dictionary<int,Clash>();var grid=levels["all"];var mesh=filter.sharedMesh;var materials=filter.GetComponent<MeshRenderer>().sharedMaterials;bool own=Class150Rebuild.PurposeMade(filter);
            var m=body.worldToLocalMatrix*filter.transform.localToWorldMatrix;var p=mesh.vertices.Select(v=>m.MultiplyPoint3x4(v)).ToArray();
            for(int s=0;s<Math.Min(mesh.subMeshCount,materials.Length);s++)
            {
                if(!materials[s]||materials[s].renderQueue>=2450)continue;var t=mesh.GetTriangles(s);
                for(int i=0;i<t.Length;i+=3)
                {
                    var a=p[t[i]];var b=p[t[i+1]];var c=p[t[i+2]];var cross=Vector3.Cross(b-a,c-a);var n=Class150Kit.Unit(cross);if(n==Vector3.zero)continue;var mid=(a+b+c)/3;
                    int on=Under(grid,mid,n,materials[s],!own);if(on<0)continue;
                    if(Under(grid,Vector3.Lerp(mid,a,.85f),n,materials[s],!own)<0||Under(grid,Vector3.Lerp(mid,b,.85f),n,materials[s],!own)<0||Under(grid,Vector3.Lerp(mid,c,.85f),n,materials[s],!own)<0)continue;
                    Clash clash;if(!found.TryGetValue(on*64+s,out clash))found[on*64+s]=clash=new Clash{what=filter.name+" "+materials[s].name+" on "+owners[on].name+" "+owners[on].finish.name+" near "+mid.ToString("F3")};
                    clash.area+=cross.magnitude*.5f;
                }
            }
            return found.Values.Where(c=>c.area>1e-6f).ToList();
        }
        // Marks the triangles whose reversed copy would lie on another front.
        public void Mark(Transform leaf,Mesh source,bool[] drop)
        {
            Dictionary<long,List<int>> grid;if(!levels.TryGetValue(Level(leaf.name),out grid))return;
            var m=body.worldToLocalMatrix*leaf.localToWorldMatrix;var p=source.vertices.Select(v=>m.MultiplyPoint3x4(v)).ToArray();
            var note=new Hidden{node=leaf.name};int index=0;
            for(int s=0;s<source.subMeshCount;s++)
            {
                var t=source.GetTriangles(s);
                for(int i=0;i<t.Length;i+=3,index++)
                {
                    if(drop[index])continue;
                    var a=p[t[i]];var b=p[t[i+1]];var c=p[t[i+2]];var cross=Vector3.Cross(b-a,c-a);var n=-Class150Kit.Unit(cross);var mid=(a+b+c)/3;
                    if(n==Vector3.zero||!On(grid,mid,n)||!On(grid,Vector3.Lerp(mid,a,.85f),n)||!On(grid,Vector3.Lerp(mid,b,.85f),n)||!On(grid,Vector3.Lerp(mid,c,.85f),n))continue;
                    drop[index]=true;note.faces++;note.area+=cross.magnitude*.5f;
                }
            }
            if(note.faces>0)hidden.Add(note);
        }
    }
}
