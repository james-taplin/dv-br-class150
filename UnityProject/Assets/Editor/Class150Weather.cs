using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using CCL.Types;
using CCL.Types.Components;
using CCL.Types.Proxies;
using CCL.Types.Proxies.Weather;
using CCL.Types.Proxies.VFX;
using UnityEngine.Rendering;
using CCL.Types.Proxies.Customization;
using Object=UnityEngine.Object;

public static class Class150Weather
{
    const string Dir="Assets/Class150/Generated/WeatherReview";
    static readonly Dictionary<Material,Material> clean=new Dictionary<Material,Material>();
    static readonly Dictionary<string,Texture2D> maps=new Dictionary<string,Texture2D>();
    static readonly Dictionary<string,GameObject> staged=new Dictionary<string,GameObject>();
    public static GameObject Exterior(string car,GameObject original)
    {
        GameObject result;
        return staged.TryGetValue(car,out result)?result:original;
    }
    static Texture2D Map(string name)
    {
        if(maps.ContainsKey(name))return maps[name];
        string path=Dir+"/"+name+".png";
        File.Copy(Path.Combine(Environment.GetEnvironmentVariable("CLASS150_PAINT_MAPS")??Path.GetFullPath(Application.dataPath+"/../../model/paint"),name+".png"),path,true);
        AssetDatabase.ImportAsset(path);
        var imp=(TextureImporter)AssetImporter.GetAtPath(path);
        imp.maxTextureSize=2048;imp.mipmapEnabled=true;imp.anisoLevel=8;imp.filterMode=FilterMode.Trilinear;
        imp.textureCompression=TextureImporterCompression.CompressedHQ;
        if(name=="Pitting")imp.textureType=TextureImporterType.NormalMap;
        imp.wrapMode=TextureWrapMode.Repeat;
        imp.SaveAndReimport();
        var tex=AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if(tex.width!=2048||tex.height!=2048)throw new Exception(name);
        return maps[name]=tex;
    }
    // Split the exposed shoulder's UV seams only. Shared vertices outside the
    // repair keep their own charts. The AO bake reserves 64x64 white at (0,0).
    static void Shoulder(Mesh mesh,Matrix4x4 tr,HashSet<int> panels)
    {
        var pos=mesh.vertices.ToList();var normals=mesh.normals.ToList();
        var tangents=mesh.tangents.ToList();var ao=mesh.uv.ToList();var paint=mesh.uv2.ToList();
        var colors=mesh.colors32.ToList();
        var split=new Dictionary<int,int>();
        var edits=new Dictionary<int,int[]>();
        foreach(int sub in panels){
            var tri=mesh.GetTriangles(sub);
            for(int i=0;i<tri.Length;i+=3){
                var p=tr.MultiplyPoint3x4((pos[tri[i]]+pos[tri[i+1]]+pos[tri[i+2]])/3f);
                if(Mathf.Abs(p.x)<1.16f||Mathf.Abs(p.z)<9.48f||p.y<3.15f||p.y>3.56f)continue;
                for(int j=i;j<i+3;j++){
                    int k=tri[j],to;
                    if(!split.TryGetValue(k,out to)){
                        split[k]=to=pos.Count;
                        pos.Add(pos[k]);normals.Add(normals[k]);paint.Add(paint[k]);
                        if(tangents.Count>0)tangents.Add(tangents[k]);
                        if(colors.Count>0)colors.Add(colors[k]);
                        ao.Add(Vector2.one/128f);
                    }
                    tri[j]=to;
                }
            }
            edits[sub]=tri;
        }
        if(split.Count==0)return;
        mesh.SetVertices(pos);mesh.SetNormals(normals);
        if(tangents.Count>0)mesh.SetTangents(tangents);
        if(colors.Count>0)mesh.SetColors(colors);
        mesh.SetUVs(0,ao);mesh.SetUVs(1,paint);
        foreach(var edit in edits)mesh.SetTriangles(edit.Value,edit.Key,false);
    }
    // The finish a shaded material was made from, spaces as underscores.
    static string Source(Material m,string car){string p="AO_"+car+"_";return m&&m.name.StartsWith(p,StringComparison.Ordinal)?m.name.Substring(p.Length):null;}
    static readonly string[] WornPaint={"Front_Yellow","Body","Body_Red","Orange","Body_Grey","Metallic_Purple","Copper"},WornDark={"Roof_Black","Wheels","Black_Plastic"};
    static bool Worn(string source){return source!=null&&(WornPaint.Contains(source)||WornDark.Any(source.StartsWith));}
    static bool Dark(string source){return source=="Body_Grey"||source=="Metallic_Purple"||source=="Copper"||WornDark.Any(source.StartsWith);}
    static GameObject Stage(GameObject source,string car)
    {
        string path=Dir+"/"+source.name+".prefab";
        if(!AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(source),path))throw new Exception(path);
        var root=PrefabUtility.LoadPrefabContents(path);
        try {
            var proxy=root.AddComponent<TrainCarPaintProxy>();
            proxy.CurrentTheme="DVRT";proxy.targetArea=TrainCarPaintProxy.Target.Exterior;
            var sets=new Dictionary<string,MaterialSet>();
            var body=root.transform.Find("Model/Class150Body");
            int serial=0;var laid=new Dictionary<Mesh,KeyValuePair<Matrix4x4,Mesh>>();
            foreach(var r in root.GetComponentsInChildren<MeshRenderer>(true)){
                string name=r.name;
                if(!name.StartsWith("LOD")||name.Contains("inside")||!new[]{"MainBody","CabDoor","CabCentreEnd","GangwayEnd","Passenger","RoofDetail","Spoiler","ExternalBits","Undercarriage","Steps","CorridorDoors","DoorFrames","FrontDoorway","RearDoorway"}.Any(name.Contains))continue;
                var ms=r.sharedMaterials;var filter=r.GetComponent<MeshFilter>();
                if(!filter||!filter.sharedMesh)continue;
                var mesh=filter.sharedMesh;
                var uv=mesh.uv2;var v=mesh.vertices;
                bool changed=false;
                var panels=new HashSet<int>();
                var tr=body.worldToLocalMatrix*r.transform.localToWorldMatrix;
                for(int j=0;j<ms.Length;j++){
                    var m=ms[j];string finish=Source(m,car);if(!Worn(finish)||m.GetTexture("_DetailAlbedoMap")?.name!="DVRT_paint_2K")continue;
                    var idx=mesh.GetIndices(j).Distinct().ToArray();if(idx.Length==0)continue;
                    bool flat=idx.All(k=>uv[k].Equals(Vector2.zero));
                    bool shell=name.EndsWith("_MainBody");
                    // The gangway door is part of the same painted nose.
                    bool nose=finish=="Front_Yellow"&&(shell||name.EndsWith("_CabCentreEnd"));
                    if(shell&&(finish=="Body_Red"||finish=="Body"))panels.Add(j);
                    if(flat||shell||nose){
                        foreach(int k in idx){
                            var p=tr.MultiplyPoint3x4(v[k]);
                            if(nose && p.z>9.8f){
                                // Beyond the tangent point, measure depth as well as width.
                                float around=p.x+Mathf.Clamp(p.x/1.1f,-1,1)*(10.33f-p.z);
                                uv[k]=new Vector2(around/3.8f,p.y/3.8f);
                            }else if(flat){
                                float along=p.z+Mathf.Clamp(p.x,-1.1f,1.1f)*.91f;
                                if(shell && p.z < -9.7f)
                                    along-=Mathf.Max(0,1.40f-Mathf.Abs(p.x))*Mathf.Clamp01((-p.z-9.7f)*3);
                                uv[k]=new Vector2(along/5.7f,(p.y+.73f*p.x*Mathf.SmoothStep(0,1,Mathf.Clamp01((p.y-3.45f)*2)))/4.4f);
                            }
                        }
                        changed=true;
                    }
                    string key=m.name+(flat?"_projected":"_original");
                    MaterialSet set;
                    if(!sets.TryGetValue(key,out set)){
                        var fresh=m;
                        if(flat){
                            fresh=new Material(m);fresh.SetTextureScale("_DetailAlbedoMap",Vector2.zero);
                            AssetDatabase.CreateAsset(fresh,Dir+"/DVRT_New_"+key+".mat");
                        }
                        var worn=new Material(m);
                        bool dark=Dark(finish),bright=finish=="Front_Yellow"||finish=="Body_Red";
                        var c=m.color;
                        float value=Mathf.Max(c.r,c.g,c.b);
                        var tint=Color.Lerp(c,new Color(value,value*.97f,value*.93f),dark?.26f:.36f);
                        if(dark)tint=new Color(tint.r*1.28f+.044f,tint.g*1.18f+.029f,tint.b*1.09f+.018f);
                        if(bright||finish=="Orange")tint=new Color(tint.r*.92f,tint.g*.92f,tint.b*.92f);
                        // UV0 is the packed AO atlas. Keep its white base and use only
                        // UV1 for wear. Standard samples metallic/gloss on UV0 too.
                        worn.color=tint;
                        worn.SetFloat("_UVSec",1f);
                        worn.SetTexture("_DetailAlbedoMap",Map(flat?"Enamel":"Oxide"));
                        worn.SetTextureScale("_DetailAlbedoMap",Vector2.one);
                        worn.SetTextureOffset("_DetailAlbedoMap",Vector2.zero);
                        worn.SetTexture("_MetallicGlossMap",null);
                        worn.DisableKeyword("_METALLICGLOSSMAP");
                        worn.SetFloat("_Metallic",0f);
                        worn.SetFloat("_Glossiness",dark?.215f:(bright?.36f:.38f));
                        worn.SetTexture("_DetailNormalMap",Map("Pitting"));worn.SetFloat("_DetailNormalMapScale",-1);
                        worn.EnableKeyword("_NORMALMAP");
                        AssetDatabase.CreateAsset(worn,Dir+"/DVRT_"+key+".mat");
                        clean.Add(worn,fresh);
                        set=root.AddComponent<MaterialSet>();set.OriginalMaterial=worn;
                        set.Replacements=new MaterialSet.RendererMaterialReplacement[0];sets.Add(key,set);
                    }
                    ms[j]=set.OriginalMaterial;
                    set.Replacements=set.Replacements.Concat(new[]{new MaterialSet.RendererMaterialReplacement{Renderer=r,MaterialIndex=j}}).ToArray();
                }
                KeyValuePair<Matrix4x4,Mesh> done;
                // Far levels that share the near mesh go on sharing it.
                if(changed&&laid.TryGetValue(mesh,out done)&&done.Key==tr)filter.sharedMesh=done.Value;
                else if(changed){
                    var copy=Object.Instantiate(mesh);copy.uv2=uv;
                    if(panels.Count>0)Shoulder(copy,tr,panels);
                    AssetDatabase.CreateAsset(copy,Dir+"/"+car+(serial++)+".asset");filter.sharedMesh=copy;laid[mesh]=new KeyValuePair<Matrix4x4,Mesh>(tr,copy);
                }
                r.sharedMaterials=ms;
            }
            foreach(var set in sets.Values){set.OnValidate();proxy.Sets.Add(set);}
            if(sets.Count<5)throw new Exception("Insufficient slots "+sets.Count);
            LineShellBacks(root,body,car,ref serial);
            ConfigureWindowOrdering(root);
            // Test24: replace the saved single 20.48 m dry volume with the
            // per-compartment native layout (Class150Build.AddDryVolumes).
            // Cars from a current full build are saved with that layout already.
            if(!root.transform.Find("Interior dry volumes"))
            {
                if(!root.transform.Find("Interior dry volume"))throw new InvalidOperationException("Missing saved dry volume");
                Class150Build.AddDryVolumes(root.transform,car=="b");
            }
            PrefabUtility.SaveAsPrefabAsset(root,path);
        }finally{PrefabUtility.UnloadPrefabContents(root);}
        return staged[car]=AssetDatabase.LoadAssetAtPath<GameObject>(path);
    }
    public static readonly Dictionary<string,int> DoorStats=new Dictionary<string,int>();
    static void Count(string key,int n){int v;DoorStats.TryGetValue(key,out v);DoorStats[key]=v+n;}
    // Test26: the dark exterior paint on the body shell's inward faces shows
    // wherever the lining stops (over the end doors and above the ceiling).
    // Those faces take the interior wall finish.
    static void LineShellBacks(GameObject root,Transform body,string car,ref int serial)
    {
        var wall=root.GetComponentsInChildren<MeshRenderer>(true).Single(r=>r.name=="LOD0_"+car.ToUpperInvariant()+"_Interior")
            .sharedMaterials.Single(m=>Source(m,car)=="Wall");
        foreach(var r in root.GetComponentsInChildren<MeshRenderer>(true)){
            if(!r.name.StartsWith("LOD")||!r.name.EndsWith("_MainBody_inside"))continue;
            var filter=r.GetComponent<MeshFilter>();if(!filter||!filter.sharedMesh)continue;
            var mats=r.sharedMaterials.ToList();
            int dark=mats.FindIndex(m=>Source(m,car)=="Roof_Black");
            if(dark<0||dark>=filter.sharedMesh.subMeshCount)continue;
            var tr=body.worldToLocalMatrix*r.transform.localToWorldMatrix;
            var mesh=Object.Instantiate(filter.sharedMesh);mesh.name=filter.sharedMesh.name;
            var pos=mesh.vertices;
            var subs=Enumerable.Range(0,mesh.subMeshCount).Select(i=>mesh.GetTriangles(i).ToList()).ToList();
            var keep=new List<int>();var move=new List<int>();var t=subs[dark];
            for(int i=0;i<t.Count;i+=3){
                var m=(tr.MultiplyPoint3x4(pos[t[i]])+tr.MultiplyPoint3x4(pos[t[i+1]])+tr.MultiplyPoint3x4(pos[t[i+2]]))/3f;
                bool hit=(Mathf.Abs(m.x)<1.25f&&m.y>3.45f)||(m.z>10f&&Mathf.Abs(m.x)<.5f&&m.y>1.3f);
                (hit?move:keep).AddRange(new[]{t[i],t[i+1],t[i+2]});
            }
            if(move.Count==0){Object.DestroyImmediate(mesh);continue;}
            int wallSlot=subs.Count;subs.Add(new List<int>());mats.Add(wall);subs[dark]=keep;
            move=NeutralAO(mesh,move,wall,ref pos);
            subs[wallSlot].AddRange(move);
            mesh.subMeshCount=subs.Count;
            for(int s=0;s<subs.Count;s++)mesh.SetTriangles(subs[s],s,false);
            AssetDatabase.CreateAsset(mesh,Dir+"/"+car+"back"+(serial++)+".asset");
            filter.sharedMesh=mesh;r.sharedMaterials=mats.ToArray();
            Count(car+" shell back faces->wall",move.Count/3);
        }
        foreach(var kv in DoorStats.Where(k=>k.Key.StartsWith(car+" ")))Debug.Log("CLASS150_DOOR_FINISH "+kv.Key+" "+kv.Value);
    }
    // The inward copies share the outer skin's baked shading, which means
    // nothing indoors. Moved faces read the atlas's reserved white corner.
    static List<int> NeutralAO(Mesh mesh,List<int> move,Material wall,ref Vector3[] pos)
    {
        if(!wall.GetTexture("_OcclusionMap"))throw new InvalidOperationException("Wall AO map missing");
        var verts=mesh.vertices.ToList();var normals=mesh.normals.ToList();var tangents=mesh.tangents.ToList();var colors=mesh.colors.ToList();
        int[] dims;var uvs=ReadUVs(mesh,verts.Count,out dims);
        var map=new Dictionary<int,int>();var result=new List<int>();
        foreach(int v in move){
            int to;
            if(!map.TryGetValue(v,out to)){
                to=verts.Count;map[v]=to;verts.Add(verts[v]);
                if(normals.Count>0)normals.Add(normals[v]);
                if(tangents.Count>0)tangents.Add(tangents[v]);
                if(colors.Count>0)colors.Add(colors[v]);
                for(int ch=0;ch<8;ch++)if(uvs[ch]!=null)uvs[ch].Add(ch==0?new Vector4(1/128f,1/128f,0,0):uvs[ch][v]);
            }
            result.Add(to);
        }
        if(verts.Count>65535)mesh.indexFormat=IndexFormat.UInt32;
        mesh.SetVertices(verts);
        if(normals.Count>0)mesh.SetNormals(normals);
        if(tangents.Count>0)mesh.SetTangents(tangents);
        if(colors.Count>0)mesh.SetColors(colors);
        WriteUVs(mesh,uvs,dims);
        pos=mesh.vertices;
        return result;
    }
    static List<Vector4>[] ReadUVs(Mesh mesh,int count,out int[] dims)
    {
        var uvs=new List<Vector4>[8];dims=new int[8];
        for(int ch=0;ch<8;ch++){
            dims[ch]=mesh.GetVertexAttributeDimension(VertexAttribute.TexCoord0+ch);
            if(dims[ch]==0)continue;
            var l=new List<Vector4>();mesh.GetUVs(ch,l);if(l.Count==count)uvs[ch]=l;
        }
        return uvs;
    }
    static void WriteUVs(Mesh mesh,List<Vector4>[] uvs,int[] dims)
    {
        for(int ch=0;ch<8;ch++){
            if(uvs[ch]==null)continue;
            if(dims[ch]==2)mesh.SetUVs(ch,uvs[ch].Select(v=>new Vector2(v.x,v.y)).ToList());
            else if(dims[ch]==3)mesh.SetUVs(ch,uvs[ch].Select(v=>new Vector3(v.x,v.y,v.z)).ToList());
            else mesh.SetUVs(ch,uvs[ch]);
        }
    }
    static void ConfigureWindowOrdering(GameObject root)
    {
        var pass=root.GetComponentsInChildren<WindowDropletsGrabPassProxy>(true).Single();
        if(!pass.trigger)throw new InvalidOperationException("Missing rain camera trigger");
        var order=root.AddComponent<CabinRenderOrderingProxy>();
        order.triggerNullable=pass.trigger;
        // DH4 draws glass after the order-9 screen capture inside. Keep each
        // visual on its existing LOD and door transform, without grouping bodywork.
        foreach(var pane in root.GetComponentsInChildren<WindowProxy>(true).SelectMany(w=>w.visuals).Distinct())
        {
            var group=pane.gameObject.AddComponent<SortingGroup>();
            group.sortingOrder=0;
            order.ordering.Add(new CabinRenderOrderingProxy.OrderingRenderer{
                group=group,initialOrder=0,whenInside=10
            });
        }
        if(order.ordering.Count==0)throw new InvalidOperationException("Missing rain visuals");
        order.OnValidate();
    }
    public static void ExportThemes(CustomCarPack pack){
            pack.Version=Class150Build.PackVersion;
            clean.Clear();maps.Clear();staged.Clear();DoorStats.Clear();
            if(AssetDatabase.IsValidFolder(Dir))AssetDatabase.DeleteAsset(Dir);
            AssetDatabase.CreateFolder("Assets/Class150/Generated","WeatherReview");

            var variants=pack.Cars.Select(t=>t.liveries.Single()).ToArray();
            var original=variants.Select(l=>l.prefab).ToArray();
            var subs=pack.PaintSubstitutions;
            try{
                for(int i=0;i<2;i++){
                    variants[i].prefab=Stage(original[i],variants[i].id.EndsWith("_b")?"b":"a");
                    EditorUtility.SetDirty(variants[i]);
                }
                pack.PaintSubstitutions=new[]{"DVRT","DVRT_New"}.Select(theme=>{
                    var sub=ScriptableObject.CreateInstance<PaintSubstitutions>();sub.Paint=theme;
                    sub.Substitutions=clean.Select(p=>new PaintSubstitutions.Substitution{Original=p.Key,Substitute=theme=="DVRT"?p.Key:p.Value}).ToArray();
                    sub.OnValidate();EditorUtility.SetDirty(sub);AssetDatabase.CreateAsset(sub,Dir+"/"+theme+".asset");return sub;
                }).ToArray();
                EditorUtility.SetDirty(pack);AssetDatabase.SaveAssets();
                Class150Build.ExportReview(pack);
            }finally{
                for(int i=0;i<2;i++){variants[i].prefab=original[i];EditorUtility.SetDirty(variants[i]);}
                pack.PaintSubstitutions=subs;EditorUtility.SetDirty(pack);AssetDatabase.SaveAssets();
            }
    }
    public static void Run(){
        try{
            ExportThemes(AssetDatabase.LoadAssetAtPath<CustomCarPack>("Assets/_CCL_CARS/Class 150 A/dvrt_class150_a_pack.asset"));
            Class150Preview.RenderStatic();
        }catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
    // Door finish review: stage both cars exactly as the export does, then
    // render only the door close-ups. No bundle is written.
    public static void ReviewDoors(){
        try{
            clean.Clear();maps.Clear();staged.Clear();DoorStats.Clear();
            if(AssetDatabase.IsValidFolder(Dir))AssetDatabase.DeleteAsset(Dir);
            AssetDatabase.CreateFolder("Assets/Class150/Generated","WeatherReview");
            var pack=AssetDatabase.LoadAssetAtPath<CustomCarPack>("Assets/_CCL_CARS/Class 150 A/dvrt_class150_a_pack.asset");
            foreach(var livery in pack.Cars.Select(t=>t.liveries.Single()))
                Stage(livery.prefab,livery.id.EndsWith("_b")?"b":"a");
            AssetDatabase.SaveAssets();
            Environment.SetEnvironmentVariable("CLASS150_DOOR_REVIEW","1");
            Class150Preview.RenderStatic();
        }catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
    static void DoorViews(Camera cam,GameObject a,GameObject b){
        RenderSettings.ambientLight=new Color(.62f,.64f,.68f);
        cam.backgroundColor=new Color(.38f,.46f,.55f);
        foreach(var r in a.GetComponentsInChildren<Renderer>(true).Concat(b.GetComponentsInChildren<Renderer>(true)))
            if(r.name=="DummyPlate")r.enabled=false;
        foreach(var pair in new[]{new{car=a,id="a",other=b},new{car=b,id="b",other=a}}){
            var body=pair.car.GetComponentsInChildren<Transform>(true).First(t=>t.name=="Class150Body");
            Func<float,float,float,Vector3> w=(x,y,z)=>body.TransformPoint(new Vector3(x,y,z));
            string p="doors-"+pair.id+"-";
            pair.other.SetActive(false);
            if(Environment.GetEnvironmentVariable("CLASS150_DOOR_FRAMES")=="1"){FrameViews(cam,pair.car,pair.id,w,p);pair.other.SetActive(true);continue;}
            if(Environment.GetEnvironmentVariable("CLASS150_DOOR_IDS")=="1"){
                // Flat colour per renderer submesh, legend in the Editor log.
                var saved=new Dictionary<Renderer,Material[]>();int n=0;
                var unlit=Shader.Find("Unlit/Color");
                foreach(var r in pair.car.GetComponentsInChildren<Renderer>(true)){
                    saved[r]=r.sharedMaterials;
                    r.sharedMaterials=r.sharedMaterials.Select((m,i)=>{
                        n++;var c=new Color32((byte)((n&15)*16+8),(byte)(((n>>4)&15)*16+8),(byte)(((n>>8)&15)*16+8),255);
                        Debug.Log("CLASS150_ID "+c.r+","+c.g+","+c.b+" "+r.name+" #"+i+" "+(m?m.name:"null"));
                        var u=new Material(unlit);u.color=c;return u;}).ToArray();
                }
                Class150Preview.Render(cam,p+"header-ids.png",w(-.75f,1.9f,3.05f),w(-1.3f,3.15f,3.73f),false,75);
                Class150Preview.Render(cam,p+"edge-ids.png",w(-.7f,2.3f,3.9f),w(-1.35f,2.3f,3.05f),false,55);
                Class150Preview.OpenDoors(pair.car,pair.id.ToUpperInvariant(),true);
                Class150Preview.Render(cam,p+"gangway-leaf-ids.png",w(.9f,2.3f,-9.0f),w(-.36f,2.2f,-9.8f),false,60);
                Class150Preview.Render(cam,p+"cabend-leaf-ids.png",w(-.05f,2.35f,11.5f),w(.3f,2.25f,9.9f),false,55);
                Class150Preview.OpenDoors(pair.car,pair.id.ToUpperInvariant(),false);
                foreach(var kv in saved)kv.Key.sharedMaterials=kv.Value;
            }
            Class150Preview.Render(cam,p+"inside-closed.png",w(.35f,2.25f,2.2f),w(-1.3f,2.15f,3.73f),false,62);
            Class150Preview.Render(cam,p+"header.png",w(-.75f,1.9f,3.05f),w(-1.3f,3.15f,3.73f),false,75);
            Class150Preview.Render(cam,p+"cabend-inside-closed.png",w(.1f,2.35f,9.25f),w(0,2.2f,10.3f),false,70);
            Class150Preview.Render(cam,p+"cabend-front.png",w(0,2.3f,12.5f),w(0,2.3f,10.3f),true,2.4f);
            Class150Preview.Render(cam,p+"cabend-front-oblique.png",w(-1.2f,2.3f,11.6f),w(0,2.3f,10.3f),false,45);
            pair.other.SetActive(true);
            Class150Preview.Render(cam,p+"gangway-closed.png",w(0,2.35f,-8f),w(0,2.2f,-10.3f),false,60);
            Class150Preview.OpenDoors(pair.car,pair.id.ToUpperInvariant(),true);
            pair.other.SetActive(false);
            Class150Preview.Render(cam,p+"inside-open.png",w(.35f,2.25f,2.2f),w(-1.3f,2.15f,3.73f),false,62);
            Class150Preview.Render(cam,p+"edge-open.png",w(-.7f,2.3f,3.9f),w(-1.35f,2.3f,3.05f),false,55);
            Class150Preview.Render(cam,p+"outside-open.png",w(-3.2f,2.4f,3.73f),w(-1.3f,2.2f,3.73f),false,50);
            Class150Preview.Render(cam,p+"cabend-open.png",w(-.5f,2.4f,9.3f),w(.3f,2.2f,10.2f),false,70);
            Class150Preview.Render(cam,p+"cabend-outside-open.png",w(.2f,2.4f,12.3f),w(0,2.2f,10.3f),false,55);
            Class150Preview.Render(cam,p+"gangway-open.png",w(.6f,2.4f,-8.6f),w(-.2f,2.2f,-10.3f),false,65);
            Class150Preview.Render(cam,p+"gangway-leaf.png",w(.9f,2.3f,-9.0f),w(-.36f,2.2f,-9.8f),false,60);
            Class150Preview.Render(cam,p+"cabend-leaf.png",w(-.05f,2.35f,11.5f),w(.3f,2.25f,9.9f),false,55);
            pair.other.SetActive(true);
            Class150Preview.OpenDoors(pair.car,pair.id.ToUpperInvariant(),false);
        }
    }
    // Frame close-ups of the cab side doors, the cab-end door and the front pair of
    // side doors: closed, open, and closed with flat per-submesh ID colours.
    static void FrameViews(Camera cam,GameObject car,string id,Func<float,float,float,Vector3> w,string p){
        var views=new List<KeyValuePair<string,Vector3[]>>();
        Action<string,Vector3,Vector3,float> v=(nm,e,t,f)=>views.Add(new KeyValuePair<string,Vector3[]>(nm,new[]{e,t,new Vector3(f,0,0)}));
        foreach(var s in new[]{1f,-1f}){
            string sd=s>0?"R":"L";
            v("cab"+sd+"-in",w(.15f*s,2.05f,8.39f),w(1.25f*s,2.25f,8.39f),78);
            v("cab"+sd+"-header",w(.65f*s,1.8f,8.25f),w(1.25f*s,3.25f,8.45f),78);
            v("cab"+sd+"-sill",w(.6f*s,2.35f,8.39f),w(1.25f*s,1.35f,8.39f),72);
            v("cab"+sd+"-rearjamb",w(.55f*s,2.2f,8.2f),w(1.25f*s,2.3f,8.8f),70);
            v("side"+sd+"-in",w(.25f*s,2.1f,3.73f),w(1.25f*s,2.25f,3.73f),78);
            v("side"+sd+"-header",w(.7f*s,1.8f,3.73f),w(1.25f*s,3.25f,3.73f),78);
            v("side"+sd+"-sill",w(.65f*s,2.4f,3.73f),w(1.25f*s,1.35f,3.73f),72);
            v("side"+sd+"-forejamb",w(.6f*s,2.2f,3.5f),w(1.25f*s,2.3f,4.5f),70);
            v("side"+sd+"-aftjamb",w(.6f*s,2.2f,3.95f),w(1.25f*s,2.3f,2.95f),70);
            // Test27: luggage rack end brackets either side of the front side door.
            v("rack"+sd+"-vest-aft",w(.15f*s,1.9f,3.73f),w(1.0f*s,3.40f,2.79f),70);
            v("rack"+sd+"-vest-fore",w(.15f*s,1.9f,3.73f),w(1.0f*s,3.40f,4.65f),70);
            v("rack"+sd+"-saloon",w(.05f*s,1.95f,1.0f),w(1.0f*s,3.35f,2.76f),70);
        }
        v("rackR-cabend",w(.15f,1.95f,6.2f),w(1.0f,3.40f,7.66f),70);
        v("rackR-gangway",w(.15f,1.95f,-8.6f),w(1.0f,3.40f,-10.04f),70);
        v("cabend-in",w(0,2.2f,9.2f),w(0,2.2f,10.3f),78);
        // Internal cab partition door: leaf x .455..1.225 at z 8.83, cab forward.
        v("part-saloon",w(.84f,2.15f,7.55f),w(.84f,2.25f,8.83f),78);
        v("part-saloon-header",w(.84f,1.8f,8.05f),w(.84f,3.3f,8.83f),78);
        v("part-cab",w(.75f,2.15f,9.75f),w(.84f,2.25f,8.83f),78);
        v("part-cab-header",w(.75f,1.8f,9.45f),w(.84f,3.3f,8.83f),78);
        v("part-jamb-inner",w(1.05f,2.2f,8.1f),w(.42f,2.3f,8.86f),70);
        v("part-jamb-outer",w(.6f,2.2f,8.1f),w(1.27f,2.3f,8.86f),70);
        v("part-sill",w(.84f,2.4f,8.25f),w(.84f,1.3f,8.83f),72);
        v("walkway",w(.75f,2.0f,7.7f),w(.2f,1.7f,8.85f),75);
        v("cabend-header",w(0,1.8f,9.55f),w(0,3.35f,10.2f),78);
        v("cabend-sill",w(0,2.4f,9.45f),w(0,1.35f,10.15f),72);
        v("cabend-jambL",w(.3f,2.2f,9.55f),w(-.4f,2.2f,10.2f),70);
        v("cabend-jambR",w(-.3f,2.2f,9.55f),w(.4f,2.2f,10.2f),70);
        foreach(var kv in views)Class150Preview.Render(cam,p+"frame-"+kv.Key+".png",kv.Value[0],kv.Value[1],false,kv.Value[2].x);
        Class150Preview.OpenDoors(car,id.ToUpperInvariant(),true);
        foreach(var kv in views)Class150Preview.Render(cam,p+"frame-"+kv.Key+"-open.png",kv.Value[0],kv.Value[1],false,kv.Value[2].x);
        Class150Preview.OpenDoors(car,id.ToUpperInvariant(),false);
        var saved=new Dictionary<Renderer,Material[]>();int n=0;
        var unlit=Shader.Find("Unlit/Color");
        foreach(var r in car.GetComponentsInChildren<Renderer>(true)){
            saved[r]=r.sharedMaterials;
            r.sharedMaterials=r.sharedMaterials.Select((m,i)=>{
                n++;var c=new Color32((byte)((n&15)*16+8),(byte)(((n>>4)&15)*16+8),(byte)(((n>>8)&15)*16+8),255);
                Debug.Log("CLASS150_FID "+id+" "+c.r+","+c.g+","+c.b+" "+r.name+" #"+i+" "+(m?m.name:"null"));
                var u=new Material(unlit);u.color=c;return u;}).ToArray();
        }
        foreach(var kv in views)Class150Preview.Render(cam,p+"frame-"+kv.Key+"-ids.png",kv.Value[0],kv.Value[1],false,kv.Value[2].x);
        foreach(var kv in saved)kv.Key.sharedMaterials=kv.Value;
    }
    public static bool Review(Camera cam,GameObject a,GameObject b,Light sun){
        if(staged.Count==0)return false;
        if(Environment.GetEnvironmentVariable("CLASS150_DOOR_REVIEW")=="1"){DoorViews(cam,a,b);return true;}
        RenderSettings.ambientLight=new Color(.73f,.76f,.81f);
        sun.intensity=2.05f;sun.transform.rotation=Quaternion.Euler(42,146,0);
        cam.backgroundColor=new Color(.38f,.46f,.55f);
        foreach(string theme in new[]{"DVRT","DVRT_New"}){
            foreach(var car in new[]{a,b}){
                foreach(var r in car.GetComponentsInChildren<Renderer>(true)){
                    if(r.name=="DummyPlate")r.enabled=false;
                    if(theme=="DVRT_New")r.sharedMaterials=r.sharedMaterials.Select(m=>m&&clean.ContainsKey(m)?clean[m]:m).ToArray();
                }
            }
            Class150Preview.Render(cam,theme+"-corner.png",new Vector3(-3.3f,2.7f,10.94f),new Vector3(-1.29f,2.4f,10.12f),true,2.66f);
            b.SetActive(false);
            Class150Preview.Render(cam,theme+"-rear.png",new Vector3(-3.7f,2.8f,-11.7f),new Vector3(-1.2f,2.45f,-10.1f),true,2.9f);
            Class150Preview.Render(cam,theme+"-handbrake-a.png",new Vector3(1.45f,1.83f,-12.1f),new Vector3(.89f,1.61f,-10.28f),true,1.2f);
            b.SetActive(true);a.SetActive(false);
            Class150Preview.Render(cam,theme+"-handbrake-b.png",new Vector3(-1.45f,1.83f,-9.29f),new Vector3(-.89f,1.61f,-11.11f),true,1.2f);
            a.SetActive(true);
            Class150Preview.Render(cam,theme+"-front.png",new Vector3(-10,4.1f,18),new Vector3(0,1.98f,6.4f),false,26);
            Class150Preview.Render(cam,theme+"-door.png",new Vector3(-6,2.35f,5),new Vector3(-1.25f,2.15f,5),true,3.95f);
            Class150Preview.Render(cam,theme+"-cab.png",new Vector3(-3.6f,2.7f,14.3f),new Vector3(0,2.2f,9.6f),false,42);
            Class150Preview.Render(cam,theme+"-pair.png",new Vector3(-35,10,5),new Vector3(0,1.85f,-10.7f),true,25.5f);
        }
        return true;
    }
}
