using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;
using Doors=Class150DoorShapes;
using Ends=Class150EndShapes;
using Kit=Class150Kit;

// Editor-only. Takes the imported model's own doors, door surrounds, screens and
// cab-end room out of the body and fits the rebuilt ones in their place. The
// original FBX files are never changed.
public static class Class150Rebuild
{
    const string Generated="Assets/Class150/Generated";
    const string Art="Assets/Class150/Art/Textures/";
    [Serializable] public sealed class Part{public string node;public int triangles,vertices;public string[] finishes;}
    [Serializable] public sealed class Cleared{public string node;public int dropped,trimmed,repainted;}
    [Serializable] public sealed class Report{public string car;public Cleared[] cleared;public Part[] parts;public string[] removed;}
    static readonly List<Part> parts=new List<Part>();
    static readonly List<Cleared> cleared=new List<Cleared>();
    static readonly List<string> removed=new List<string>();

    // ---- finishes ------------------------------------------------------------
    static IDictionary<string,Material> source;
    static readonly Dictionary<string,Material> made=new Dictionary<string,Material>();
    public static void Begin(IDictionary<string,Material> sourceMaterials){source=sourceMaterials;made.Clear();}
    public static Material Finish(string name)
    {
        Material material;
        if(!made.TryGetValue(name,out material))made[name]=material=Create(name);
        return material;
    }
    static Material Create(string name)
    {
        switch(name)
        {
            // Shared with the bodyside, so paint and wear run across the gaps.
            case "BodyRed":return source["Body Red"];
            case "BodyWhite":return source["Body"];
            case "FrontYellow":return source["Front Yellow"];
            case "Underframe":return source["Roof Black"];
            case "Wall":return source["Wall"];
            case "FloorLight":return source["Light Floor"];
            case "Glass":return source["Glass"];
            case "Rubber":return Class150SurfaceMaterials.SealRubber();
            case "Black":return Paint("trim_black",.33f,.35f,.36f,.30f);
            case "Laminate":return Paint("door_laminate",1.30f,1.30f,1.27f,.24f);
            case "Grey":return Paint("fixture_grey",.80f,.83f,.85f,.26f);
            case "Kick":return Paint("kick_plate",.36f,.38f,.40f,.22f);
            case "Alloy":return Metal(Paint("trim_alloy",1.24f,1.26f,1.28f,.40f),.55f);
            case "Tread":return Metal(Paint("tread_alloy",.92f,.93f,.94f,.30f),.45f);
            case "PoleRed":return Paint("grab_red",1.42f,.09f,.06f,.44f);
            case "Yellow":return Paint("safety_yellow",1.62f,1.24f,.14f,.30f);
            case "Orange":return Paint("beacon_orange",1.62f,.74f,.10f,.42f);
            case "RailWhite":return Paint("rail_white",1.42f,1.42f,1.38f,.34f);
            case "ButtonGreen":return Paint("button_green",.18f,.92f,.42f,.42f);
            case "ButtonRed":return Paint("button_red",1.30f,.12f,.10f,.42f);
            case "SeatShell":return Paint("seat_shell",.66f,.69f,.72f,.32f);
            case "ToiletDoor":return Paint("toilet_door",.34f,.55f,.74f,.30f);
            case "RackEnd":return Metal(Paint("rack_bracket",.87f,.885f,.90f,.30f),.60f);
            case "FloorDark":return Class150SurfaceMaterials.Finish("vestibule_floor",new Color(.62f,.66f,.68f),.14f,2);
            case "ButtonBlue":return Paint("button_blue",.10f,.36f,1.30f,.42f);
            case "Chrome":return Metal(Paint("trim_chrome",1.42f,1.43f,1.44f,.62f),.85f);
            case "CabPaint":return Paint("cab_blue_grey",1.01f,1.07f,1.13f,.20f);
            case "CabGrey":return Paint("cab_cabinet",.62f,.68f,.72f,.24f);
            case "CabCloth":return Class150SurfaceMaterials.Finish("cab_seat_cloth",Color.white,.07f,3);
            case "CabLamp":return Class150SurfaceMaterials.Finish("saloon_diffuser_off",new Color(1.10f,1.08f,1f),.16f,0);
            case "FarCloth":return Paint("cab_far_cloth",.91f,.83f,.735f,.06f);
            case "WiredGlass":return WiredGlass();
            case "Print":return Printed("Class150_prints","Class150_Prints",1024);
            case "CabPrint":return Printed("Class150_cab_prints","Class150_CabPrints",2048);
        }
        throw new InvalidOperationException("Unknown finish "+name);
    }
    // The shared paint tile averages about .52, so tints run roughly double.
    static Material Paint(string name,float r,float g,float b,float smoothness)
    {return Class150SurfaceMaterials.Finish(name,new Color(r,g,b),smoothness,0);}
    static Material Metal(Material material,float metallic)
    {material.SetFloat("_Metallic",metallic);EditorUtility.SetDirty(material);return material;}
    static Material Printed(string name,string sheet,int size)
    {
        string path=Generated+"/"+name+".mat",art=Art+sheet+".png";
        var old=AssetDatabase.LoadAssetAtPath<Material>(path);if(old)return old;
        AssetDatabase.ImportAsset(art);
        var importer=AssetImporter.GetAtPath(art) as TextureImporter;
        if(!importer)throw new InvalidOperationException("Missing "+sheet+"; run tools/make_prints.py");
        if(importer.maxTextureSize!=size||importer.anisoLevel!=8||importer.wrapMode!=TextureWrapMode.Clamp||importer.textureCompression!=TextureImporterCompression.CompressedHQ)
        {
            importer.maxTextureSize=size;importer.mipmapEnabled=true;importer.anisoLevel=8;importer.filterMode=FilterMode.Trilinear;
            importer.wrapMode=TextureWrapMode.Clamp;importer.textureCompression=TextureImporterCompression.CompressedHQ;importer.SaveAndReimport();
        }
        var material=new Material(Shader.Find("Standard")){name=name,mainTexture=AssetDatabase.LoadAssetAtPath<Texture2D>(art)};
        material.SetFloat("_Glossiness",.26f);AssetDatabase.CreateAsset(material,path);return material;
    }
    // Square wire mesh in clear glass, 12.5 mm pitch.
    static Material WiredGlass()
    {
        const string name="Class150_wired_pane";
        string path=Generated+"/"+name+".mat";var old=AssetDatabase.LoadAssetAtPath<Material>(path);if(old)return old;
        const int size=256,cell=32;
        var texture=new Texture2D(size,size,TextureFormat.RGBA32,true,false){name=name,wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Trilinear,anisoLevel=8};
        var pixels=new Color[size*size];
        var pane=new Color(.80f,.87f,.86f,.13f);var wire=new Color(.30f,.31f,.31f,.92f);
        for(int y=0;y<size;y++)for(int x=0;x<size;x++)
        {
            float dx=Mathf.Abs((x+.5f)%cell-cell*.5f),dy=Mathf.Abs((y+.5f)%cell-cell*.5f);
            pixels[y*size+x]=Color.Lerp(wire,pane,Mathf.Clamp01(Mathf.Min(dx,dy)-.45f));
        }
        texture.SetPixels(pixels);texture.Apply(true,false);texture.Compress(true);texture.Apply(false,false);
        AssetDatabase.CreateAsset(texture,Generated+"/"+name+".asset");
        var material=new Material(Shader.Find("Standard")){name=name,color=Color.white,mainTexture=texture,mainTextureScale=new Vector2(10,10)};
        material.SetFloat("_Mode",3);material.SetInt("_SrcBlend",(int)BlendMode.One);material.SetInt("_DstBlend",(int)BlendMode.OneMinusSrcAlpha);
        material.SetInt("_ZWrite",0);material.SetFloat("_Glossiness",.45f);material.SetOverrideTag("RenderType","Transparent");
        material.EnableKeyword("_ALPHAPREMULTIPLY_ON");material.renderQueue=3000;
        AssetDatabase.CreateAsset(material,path);return material;
    }

    // ---- taking the old parts out --------------------------------------------
    // The separated leaves are only wanted for the holes they leave behind.
    public static void RemoveOldLeaves(Transform body,IEnumerable<Class150Build.DoorRecord> records)
    {
        parts.Clear();cleared.Clear();removed.Clear();
        foreach(var door in records)for(int lod=0;lod<3;lod++)
        {
            string name=door.node.Replace("LOD0_","LOD"+lod+"_");
            var old=body.GetComponentsInChildren<Transform>(true).Single(t=>t.name==name);
            if(old.childCount>0)throw new InvalidOperationException("Old leaf carries other parts: "+name);
            removed.Add(name);Object.DestroyImmediate(old.gameObject);
        }
    }
    enum Fate{Keep,Drop,Trim,Repaint}
    // Where the source interior now ends: just inside the new saloon partition.
    const float InteriorEnd=7.684f;
    static readonly float[][] OldScreens={new[]{2.870f,2.935f},new[]{4.519f,4.584f},new[]{-4.444f,-4.373f},new[]{-2.795f,-2.724f}};
    static bool Inside(Vector3 a,Vector3 b,Vector3 c,float x0,float y0,float z0,float x1,float y1,float z1)
    {
        foreach(var p in new[]{a,b,c})
        {float x=Mathf.Abs(p.x);if(x<x0||x>x1||p.y<y0||p.y>y1||p.z<z0||p.z>z1)return false;}
        return true;
    }
    // What cutting the old leaves out left standing in the slots the new ones
    // run in: return flanges and edge strips beside an opening, and a loose
    // strip over its sill.
    static bool Leftover(Vector3 a,Vector3 b,Vector3 c,bool dark)
    {
        const float reach=.016f;var at=new[]{a,b,c};var depth=at.Select(p=>Doors.Skin(p.y)-Mathf.Abs(p.x)).ToArray();
        if(depth.Min()<-.001f||depth.Max()>.110f||at.Any(p=>p.y>3.24f))return false;
        foreach(var d in new[]{Doors.Passenger(1,true),Doors.Passenger(1,false),Doors.Crew(1)})
        {
            if(depth.Max()>.0085f&&(at.All(p=>Mathf.Abs(p.z-d.z0)<reach)||at.All(p=>Mathf.Abs(p.z-d.z1)<reach)))return true;
            if(dark&&depth.Min()>.050f&&at.All(p=>p.y>1.318f&&p.y<1.3225f&&p.z>d.z0-reach&&p.z<d.z1+reach))return true;
        }
        return false;
    }
    static Fate Judge(string part,string finish,Vector3 a,Vector3 b,Vector3 c,out string paint)
    {
        paint=null;bool yellow=finish=="Front Yellow",dark=finish.StartsWith("Roof Black",StringComparison.Ordinal);
        if(part=="Interior")
        {
            float low=Mathf.Min(a.z,Mathf.Min(b.z,c.z)),high=Mathf.Max(a.z,Mathf.Max(b.z,c.z));
            if(low>InteriorEnd-1e-5f)return Fate.Drop;
            // Old saloon partition sheets, then the door screens and their poles.
            if(Inside(a,b,c,.39f,1.28f,7.676f,1.33f,3.85f,7.692f))return Fate.Drop;
            foreach(var z in OldScreens)if(Inside(a,b,c,.33f,1.31f,z[0]-.012f,1.33f,3.90f,z[1]+.012f))return Fate.Drop;
            return high>InteriorEnd?Fate.Trim:Fate.Keep;
        }
        // Loose yellow step boards in the doorways.
        if(part=="ExternalBits"&&yellow&&(Inside(a,b,c,1.20f,1.26f,2.90f,1.43f,1.31f,4.56f)||Inside(a,b,c,1.20f,1.26f,-4.46f,1.43f,1.31f,-2.82f)||Inside(a,b,c,1.20f,1.26f,7.90f,1.43f,1.31f,8.90f)))return Fate.Drop;
        if(part=="CorridorDoors")
        {
            if(yellow)return Fate.Drop;
            // The 20 cm hump across the cab-end doorway and its wings.
            var m=(a+b+c)/3;
            if(Mathf.Abs(m.x)<.47f&&m.y>1.33f&&m.y<1.56f&&m.z>10.035f&&m.z<10.19f)return Fate.Drop;
            if(m.y>1.33f&&Inside(a,b,c,0,1.29f,10.03f,1f,1.56f,10.19f))return Fate.Drop;
        }
        // Recess lining behind the new front step; its outer face stays.
        if((part=="MainBody"||part=="CorridorDoors")&&dark&&Inside(a,b,c,0,1.26f,10.06f,.95f,1.52f,10.2815f)&&!(a.z>10.275f&&b.z>10.275f&&c.z>10.275f))return Fate.Drop;
        if(part=="MainBody")
        {
            // Cut-off ends of the crew doors' old grab rails are all it has in this paint.
            if(finish=="Emergency White"||Leftover(a,b,c,dark))return Fate.Drop;
            if(yellow&&a.y<1.18f&&b.y<1.18f&&c.y<1.18f){paint="Underframe";return Fate.Repaint;}
            // Rain gutter over the crew door and cab window, wrongly glazed.
            if((finish=="Glass"||finish=="Class150_SealRubber")&&Inside(a,b,c,1.28f,3.18f,7.755f,1.38f,3.30f,9.70f)){paint="BodyWhite";return Fate.Repaint;}
        }
        return Fate.Keep;
    }
    public static void ClearSource(Transform body,string car)
    {
        foreach(var filter in body.GetComponentsInChildren<MeshFilter>(true).ToArray())
        {
            var match=Regex.Match(filter.name,"^LOD[0-2]_"+car+"_(\\w+)$");
            if(!match.Success||!filter.sharedMesh)continue;
            if(filter.sharedMesh.triangles.Length==0)
            {
                // Everything here belonged to a door.
                if(filter.transform.childCount==0){removed.Add(filter.name+" (empty)");Object.DestroyImmediate(filter.gameObject);}
                continue;
            }
            Clear(body,filter,match.Groups[1].Value);
        }
        foreach(int lod in new[]{0,1})
            if(!cleared.Any(c=>c.node=="LOD"+lod+"_"+car+"_Interior"&&c.dropped>500))throw new InvalidOperationException("Old cab end was not found in LOD"+lod+" interior");
        if(cleared.Count(c=>c.node.EndsWith("_MainBody")&&c.repainted>0)==0)throw new InvalidOperationException("Mis-glazed gutter was not found");
        if(!cleared.Any(c=>c.node=="LOD0_"+car+"_MainBody"&&c.dropped>700))throw new InvalidOperationException("Old metal in the door slots was not found");
    }
    static void Clear(Transform body,MeshFilter filter,string part)
    {
        var mesh=filter.sharedMesh;var renderer=filter.GetComponent<MeshRenderer>();var materials=renderer.sharedMaterials.ToList();
        var toBody=body.worldToLocalMatrix*filter.transform.localToWorldMatrix;
        var at=mesh.vertices.Select(v=>toBody.MultiplyPoint3x4(v)).ToArray();
        var copy=new Corners(mesh);var lists=materials.Select(m=>new List<int>()).ToList();
        var note=new Cleared{node=filter.name};
        for(int s=0;s<mesh.subMeshCount;s++)
        {
            string finish=materials[s]?materials[s].name:"";var t=mesh.GetTriangles(s);
            for(int i=0;i<t.Length;i+=3)
            {
                string paint;var fate=Judge(part,finish,at[t[i]],at[t[i+1]],at[t[i+2]],out paint);
                if(fate==Fate.Drop){note.dropped++;continue;}
                if(fate==Fate.Keep){lists[s].Add(t[i]);lists[s].Add(t[i+1]);lists[s].Add(t[i+2]);continue;}
                if(fate==Fate.Trim)
                {
                    note.trimmed++;var kept=new List<int>();
                    for(int k=0;k<3;k++)
                    {
                        int p=t[i+k],q=t[i+(k+1)%3];bool ip=at[p].z<=InteriorEnd,iq=at[q].z<=InteriorEnd;
                        if(ip)kept.Add(p);if(ip!=iq)kept.Add(copy.Between(p,q,(InteriorEnd-at[p].z)/(at[q].z-at[p].z)));
                    }
                    for(int k=1;k+1<kept.Count;k++){lists[s].Add(kept[0]);lists[s].Add(kept[k]);lists[s].Add(kept[k+1]);}
                    continue;
                }
                note.repainted++;var material=Finish(paint);int slot=materials.IndexOf(material);
                if(slot<0){slot=materials.Count;materials.Add(material);lists.Add(new List<int>());}
                var flat=Vector3.Cross(copy.p[t[i+1]]-copy.p[t[i]],copy.p[t[i+2]]-copy.p[t[i]]).normalized;
                for(int k=0;k<3;k++)lists[slot].Add(copy.Flat(t[i+k],flat));
            }
        }
        if(note.dropped+note.trimmed+note.repainted==0)return;
        cleared.Add(note);
        var used=Enumerable.Range(0,lists.Count).Where(i=>lists[i].Count>0).ToArray();
        var result=copy.Build(filter.name+"_cleared",used.Select(i=>lists[i]).ToArray());
        AssetDatabase.CreateAsset(result,Generated+"/"+result.name+".asset");
        filter.sharedMesh=result;renderer.sharedMaterials=used.Select(i=>materials[i]).ToArray();
    }
    // Every vertex attribute of a mesh, open to appended corners.
    internal sealed class Corners
    {
        public readonly List<Vector3> p,n;readonly List<Vector4> t;readonly List<Color> c;
        readonly List<Vector4>[] uv=new List<Vector4>[8];
        public Corners(Mesh mesh)
        {
            p=mesh.vertices.ToList();n=mesh.normals.ToList();t=mesh.tangents.ToList();c=mesh.colors.ToList();
            if(n.Count!=p.Count)throw new InvalidOperationException("Normals missing on "+mesh.name);
            for(int i=0;i<8;i++){uv[i]=new List<Vector4>();mesh.GetUVs(i,uv[i]);}
        }
        public int Between(int a,int b,float f)
        {
            int count=p.Count;bool tangents=t.Count==count,colours=c.Count==count;var channels=uv.Select(l=>l.Count==count).ToArray();
            p.Add(Vector3.LerpUnclamped(p[a],p[b],f));n.Add(Vector3.LerpUnclamped(n[a],n[b],f).normalized);
            if(tangents)t.Add(new Vector4(Mathf.LerpUnclamped(t[a].x,t[b].x,f),Mathf.LerpUnclamped(t[a].y,t[b].y,f),Mathf.LerpUnclamped(t[a].z,t[b].z,f),t[a].w));
            if(colours)c.Add(Color.LerpUnclamped(c[a],c[b],f));
            for(int i=0;i<8;i++)if(channels[i])uv[i].Add(Vector4.LerpUnclamped(uv[i][a],uv[i][b],f));
            return count;
        }
        public int Copy(int from){return Between(from,from,0);}
        // The same corner facing another way.
        public int Turn(int from,Vector3 normal)
        {
            int at=Copy(from);n[at]=normal;
            if(t.Count==p.Count){var old=t[at];var along=new Vector3(old.x,old.y,old.z);along=Class150Kit.Unit(along-normal*Vector3.Dot(normal,along));if(along!=Vector3.zero)t[at]=new Vector4(along.x,along.y,along.z,old.w);}
            return at;
        }
        // New surface coordinates for one corner, with the tangent they imply.
        public void Lay(int at,Vector2 to,Vector3 along,Vector3 up)
        {
            if(uv[0].Count==p.Count){var old=uv[0][at];uv[0][at]=new Vector4(to.x,to.y,old.z,old.w);}
            if(t.Count!=p.Count)return;
            if(along==Vector3.zero){along=Mathf.Abs(n[at].y)<.9f?Vector3.Cross(Vector3.up,n[at]):Vector3.right;up=Vector3.Cross(n[at],along);}
            var tangent=Class150Kit.Unit(along-n[at]*Vector3.Dot(n[at],along));if(tangent==Vector3.zero)return;
            t[at]=new Vector4(tangent.x,tangent.y,tangent.z,Vector3.Dot(Vector3.Cross(n[at],tangent),up)<0?-1:1);
        }
        public int Flat(int from,Vector3 normal)
        {
            int at=Between(from,from,0);n[at]=normal;
            if(t.Count==p.Count){var along=Vector3.Cross(Vector3.up,normal);along=along.sqrMagnitude>.01f?along.normalized:Vector3.right;t[at]=new Vector4(along.x,along.y,along.z,1);}
            // Body paint is projected from the car side by the weathering step.
            for(int i=0;i<2;i++)if(uv[i].Count==p.Count)uv[i][at]=Vector4.zero;
            return at;
        }
        public Mesh Build(string name,List<int>[] triangles)
        {
            var map=new Dictionary<int,int>();var order=new List<int>();
            foreach(var list in triangles)for(int i=0;i<list.Count;i++)
            {int to;if(!map.TryGetValue(list[i],out to)){to=order.Count;map[list[i]]=to;order.Add(list[i]);}list[i]=to;}
            var mesh=new Mesh{name=name,indexFormat=order.Count>65535?IndexFormat.UInt32:IndexFormat.UInt16};
            mesh.SetVertices(order.Select(i=>p[i]).ToList());mesh.SetNormals(order.Select(i=>n[i]).ToList());
            if(t.Count==p.Count)mesh.SetTangents(order.Select(i=>t[i]).ToList());
            if(c.Count==p.Count)mesh.SetColors(order.Select(i=>c[i]).ToList());
            for(int ch=0;ch<8;ch++)if(uv[ch].Count==p.Count)
            {
                var channel=uv[ch];
                if(channel.All(v=>v.z==0&&v.w==0))mesh.SetUVs(ch,order.Select(i=>(Vector2)channel[i]).ToList());
                else mesh.SetUVs(ch,order.Select(i=>channel[i]).ToList());
            }
            mesh.subMeshCount=triangles.Length;for(int i=0;i<triangles.Length;i++)mesh.SetTriangles(triangles[i],i,false);
            mesh.RecalculateBounds();return mesh;
        }
    }

    static readonly string[] FixedParts={"DoorFrames","FrontDoorway","RearDoorway","Vestibules","VestibuleGlazing","CabRoom","CabRoomGlazing","RackEnds","ToiletDoor"};
    // Modelled for this project rather than kept from the source body. Works by
    // node name because the shading bake renames the meshes.
    public static bool PurposeMade(MeshFilter filter)
    {
        string name=filter.name;if(Class150Cab.Furniture.Contains(name))return true;
        if(!name.StartsWith("LOD",StringComparison.Ordinal)||name.Length<8)return false;
        return FixedParts.Contains(name.Substring(7))||filter.GetComponentsInParent<Transform>(true).Any(t=>t.name=="DoorMotion");
    }

    // ---- fitting the new parts -------------------------------------------------
    static Kit New(int lod){return new Kit(lod,Doors.BodyPaint);}
    static GameObject Attach(Kit kit,Transform parent,string name,Vector3 pivot)
    {
        var go=kit.Attach(parent,name,pivot,Finish,Generated);var mesh=go.GetComponent<MeshFilter>().sharedMesh;
        parts.Add(new Part{node=name,triangles=mesh.triangles.Length/3,vertices=mesh.vertexCount,finishes=go.GetComponent<MeshRenderer>().sharedMaterials.Select(m=>m.name).ToArray()});
        return go;
    }
    static void Clearly(GameObject go)
    {
        var renderer=go.GetComponent<MeshRenderer>();renderer.shadowCastingMode=ShadowCastingMode.Off;
    }
    static Vector3 V(float[] v){return new Vector3(v[0],v[1],v[2]);}
    static Doors.Doorway Doorway(Class150Build.DoorRecord door)
    {
        string name=Class150Access.DoorName(door);
        return door.kind=="passenger"?Doors.Passenger(name.Contains("Left")?-1:1,name.Contains("Front")):Doors.Crew(door.side=="Left"?-1:1);
    }
    static int Fore(Class150Build.DoorRecord door){return Class150Access.DoorName(door).EndsWith("Fore",StringComparison.Ordinal)?1:-1;}
    // Passenger leaves part from the middle; crew doors run back, away from the cab.
    public static float Travel(Class150Build.DoorRecord door)
    {return Doors.Travel(Doorway(door))*(door.kind=="passenger"?Fore(door):-1);}
    // The flat panel of a fitted leaf without its handles, in car coordinates.
    public static void Panel(Class150Build.DoorRecord door,out Vector3 centre,out Vector3 size,out Quaternion lean)
    {
        var min=V(door.bounds_unity_min);var max=V(door.bounds_unity_max);centre=(min+max)*.5f;size=max-min;lean=Quaternion.identity;
        string name=Class150Access.DoorName(door);
        if(door.motion=="hinge")
        {
            size.z=.035f;centre.z=name=="CabPartition"?8.830f:name=="CabCentreEnd"?10.2345f:-10.283f;
            return;
        }
        int side=centre.x<0?-1:1;size.x=.04f;
        centre.x=side*(Doors.Skin(centre.y)-(Doors.LeafOut+Doors.LeafIn)*.5f);
        lean=Quaternion.FromToRotation(Vector3.up,new Vector3(side*(Doors.Skin(3.1f)-Doors.Skin(1.6f)),1.5f,0));
    }
    // A leaf keeps the name, pivot and closed position of the one it replaces.
    public static Transform[] FitLeaf(Transform body,Class150Build.DoorRecord door)
    {
        string name=Class150Access.DoorName(door);var pivot=V(door.pivot_unity);var leaves=new List<Transform>();
        for(int lod=0;lod<3;lod++)
        {
            string node=door.node.Replace("LOD0_","LOD"+lod+"_");
            var kit=New(lod);var glass=New(lod);
            if(door.kind=="passenger")Doors.PassengerLeaf(kit,Doorway(door),Fore(door));
            else if(door.kind=="cab-exterior")Doors.CrewLeaf(kit,Doorway(door));
            else if(door.kind=="cab-partition")Ends.PartitionLeaf(kit,glass);
            else if(name=="CabCentreEnd")Ends.FrontLeaf(kit);
            else if(name=="GangwayEnd")Ends.RearLeaf(kit,glass);
            else throw new InvalidOperationException("No rebuilt leaf for "+name);
            var leaf=Attach(kit,body,node,pivot);leaf.transform.localPosition=pivot;leaves.Add(leaf.transform);
            if(glass.Triangles>0)Clearly(Attach(glass,leaf.transform,node+"Glazing",pivot));
            if(lod>0)continue;
            var bounds=leaf.GetComponent<MeshFilter>().sharedMesh.bounds;var min=bounds.min+pivot;var max=bounds.max+pivot;
            door.bounds_unity_min=new[]{min.x,min.y,min.z};door.bounds_unity_max=new[]{max.x,max.y,max.z};
        }
        return leaves.ToArray();
    }
    public static void FitFixedParts(Transform body,string car)
    {
        for(int lod=0;lod<3;lod++)
        {
            string prefix="LOD"+lod+"_"+car+"_";
            var frames=New(lod);foreach(var d in Doors.All())Doors.Frame(frames,d);
            Attach(frames,body,prefix+"DoorFrames",Vector3.zero);
            var front=New(lod);Ends.FrontDoorway(front);Attach(front,body,prefix+"FrontDoorway",Vector3.zero);
            var rear=New(lod);Ends.RearDoorway(rear);Attach(rear,body,prefix+"RearDoorway",Vector3.zero);
            // The source model drops its interior at the far level too.
            if(lod==2)continue;
            var fittings=New(lod);var panes=New(lod);
            foreach(var d in Doors.All().Where(d=>!d.crew))
            {
                foreach(int s in new[]{-1,1})Ends.Screen(fittings,panes,d.side,(s<0?d.z0:d.z1)+s*Ends.ScreenGap,s);
                if(d.side>0)Ends.VestibuleFloor(fittings,d.z0,d.z1);
            }
            Attach(fittings,body,prefix+"Vestibules",Vector3.zero);
            Clearly(Attach(panes,body,prefix+"VestibuleGlazing",Vector3.zero));
            var racks=New(lod);Ends.RackEnds(racks,car);Ends.WindowFrames(racks,car);Attach(racks,body,prefix+"RackEnds",Vector3.zero);
            if(car=="B"){var toilet=New(lod);Ends.ToiletDoor(toilet);Attach(toilet,body,prefix+"ToiletDoor",Vector3.zero);}
            var room=New(lod);var wired=New(lod);Ends.Shell(room,wired);
            Attach(room,body,prefix+"CabRoom",Vector3.zero);
            Clearly(Attach(wired,body,prefix+"CabRoomGlazing",Vector3.zero));
        }
    }
    public static void WriteReport(string output,string car)
    {
        if(string.IsNullOrEmpty(output))return;
        File.WriteAllText(Path.Combine(output,car+"_rebuild.json"),JsonUtility.ToJson(new Report{car=car,cleared=cleared.ToArray(),parts=parts.ToArray(),removed=removed.ToArray()},true));
    }
}
