using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using CCL.Types;
using CCL.Types.Proxies.Resources;
using CCL.Types.Components;
using CCL.Types.Proxies.Indicators;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

// Editor-only, transient offline visual evidence. Donor data lives outside Assets.
// Never saves donor geometry/materials or modified prefabs, and never builds a bundle.
public static class Class150Preview
{
    static string Root => Class150Paths.Work;
    static string Private => Root+"/private-donor-preview";
    static readonly Dictionary<string,Mesh> Meshes=new Dictionary<string,Mesh>();
    static readonly Dictionary<string,Material> Materials=new Dictionary<string,Material>();
    static readonly List<Object> Transient=new List<Object>();
    static readonly List<string> Notes=new List<string>();
    static readonly Dictionary<string,string> PrefabHashes=new Dictionary<string,string>();
    static readonly List<GaugePose> GaugePoses=new List<GaugePose>();
    static string Output;
    [Serializable] public class Submesh {public int[] triangles;}
    [Serializable] public class MeshData {public string name;public float[] vertices,normals,uv;public Submesh[] submeshes;}
    [Serializable] public class MeshEntry {public string name,source_name,file,preferred_donor_path;public long source_id;public int vertices,triangles;}
    [Serializable] public class MaterialEntry {public string name,diffuse;public float[] color,scale,offset;public float metallic,smoothness;}
    [Serializable] public class XYZ {public float x,y,z;public Vector3 V(){return new Vector3(x,y,z);}}
    [Serializable] public class XYZW {public float x,y,z,w;public Quaternion Q(){return new Quaternion(x,y,z,w);}}
    [Serializable] public class BogieNode {public long id,parent_id;public string name;public XYZ position,scale;public XYZW rotation;public string[] meshes,materials;}
    [Serializable] public class Manifest {public bool private_only,release_allowed;public MeshEntry[] meshes;public MaterialEntry[] materials;public BogieNode[] bogie_nodes;public string[] missing;}
    [Serializable] public class Door {public string car,kind,side,node;public float open_yaw;}
    [Serializable] public class Art {public Class150Build.DoorRecord[] doors;}
    [Serializable] public class GaugePose {public string car,name;public float value,min,max,angle;public float[] axis;}
    [Serializable] public class GaugePoseReport {public GaugePose[] poses;public string method;}
    [Serializable] public class FitMesh {public string name,door;public float[] vertices;public int[] triangles;}
    [Serializable] public class FitMeshDump {public string car,classification;public FitMesh[] meshes;}
    static Manifest Data;

    [MenuItem("DVRT/Class 150/Render Private Offline Preview")]
    public static void RenderTest8(){RenderStatic();}
    public static void RenderTest10(){RenderStatic();}
    public static void RenderTest13(){RenderStatic();}
    public static void RenderTest14(){RenderStatic();}
    public static void RenderTest12Normals(){Environment.SetEnvironmentVariable("CLASS150_NORMAL_COMPARISON","1");RenderTest11();}
    public static void RenderTest11()
    {
        try{Class150Test11Probe.CheckSavedPair(Environment.GetEnvironmentVariable("CLASS150_FINAL_GATE_OUT"));}
        catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);return;}
        RenderStatic();
    }
    public static void RenderStatic()
    {
        int exit=0;
        Output=Environment.GetEnvironmentVariable("CLASS150_PREVIEW_OUT")??Root+"/offline-preview";
        Directory.CreateDirectory(Output);Meshes.Clear();Materials.Clear();Transient.Clear();Notes.Clear();PrefabHashes.Clear();GaugePoses.Clear();
        try
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Offline preview requires Edit Mode.");
            if(QualitySettings.activeColorSpace!=ColorSpace.Linear||!GraphicsSettings.lightsUseLinearIntensity)throw new InvalidOperationException("Test10 preview requires game-matched Linear color space and light intensity.");
            Data=JsonUtility.FromJson<Manifest>(File.ReadAllText(Private+"/manifest.json"));
            if(!Data.private_only||Data.release_allowed)throw new InvalidOperationException("Donor preview classification is invalid.");
            if(Data.missing!=null && Data.missing.Length>0)throw new InvalidOperationException("Missing private donors: "+string.Join(", ",Data.missing));
            foreach(var file in Directory.GetFiles(Root+"/unity/Assets/_CCL_CARS","*.prefab",SearchOption.AllDirectories))PrefabHashes[file]=Hash(file);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            foreach(var entry in Data.meshes)Meshes[entry.name]=LoadMesh(entry);
            foreach(var entry in Data.materials)Materials[entry.name]=LoadMaterial(entry);
            var a=CloneCar("a",Vector3.zero);var b=CloneCar("b",new Vector3(0,0,-21.3913f));
            Class150Gangway.Couple(a,b,CouplerDirection.Rear,CouplerDirection.Front);
            if(Environment.GetEnvironmentVariable("CLASS150_PREVIEW_FIT_TRIAL")=="1")
            { ApplyFittingTrial(a);ApplyFittingTrial(b);DumpFittingGeometry(a,"A");DumpFittingGeometry(b,"B");Notes.Add("CLONE ONLY FITTING TRIAL: complete native controls fitting, correct native lever planes, rearward partition+80. Source prefabs unchanged."); }
            ValidateDoorHinges(a,"A");ValidateDoorHinges(b,"B");
            RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.48f,.5f,.53f);RenderSettings.ambientIntensity=1;
            RenderSettings.skybox=null;RenderSettings.fog=false;
            var sun=TransientObject("Preview sun");var directional=sun.AddComponent<Light>();directional.type=LightType.Directional;directional.intensity=1.5f;
            sun.transform.rotation=Quaternion.Euler(35,-25,0);directional.shadows=LightShadows.Soft;
            var floor=GameObject.CreatePrimitive(PrimitiveType.Plane);Transient.Add(floor);floor.name="Preview studio floor";floor.transform.position=new Vector3(0,-.055f,-10.7f);floor.transform.localScale=new Vector3(7,1,7);
            var floorMat=new Material(Shader.Find("Standard"));floorMat.color=new Color(.105f,.115f,.13f);floor.GetComponent<Renderer>().sharedMaterial=floorMat;Transient.Add(floorMat);
            var cameraObject=TransientObject("Offline evidence camera");var camera=cameraObject.AddComponent<Camera>();camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.065f,.073f,.09f);camera.nearClipPlane=.025f;camera.farClipPlane=150;camera.allowHDR=true;
            camera.renderingPath=RenderingPath.Forward;camera.allowMSAA=true;
            if(Environment.GetEnvironmentVariable("CLASS150_VIEWS")!=null){RenderViews(camera,a,b,directional);return;}
            ForceFullDetail(a);ForceFullDetail(b);
            if(Class150Weather.Review(camera,a,b,directional))return;
            Render(camera,"pair-native-donors.png",new Vector3(27,13,20),new Vector3(0,1.65f,-10.69565f),true,30);
            Render(camera,"pair-side-native-donors.png",new Vector3(37,8,-10.7f),new Vector3(0,1.65f,-10.7f),true,30);
            b.SetActive(false);floor.SetActive(false);
            CabLight(a.transform,"Cab A preview fill");
            Cab(camera,a.transform,false,"cab-a-closed.png");
            if(Environment.GetEnvironmentVariable("CLASS150_CAB_LAYOUT_V14")=="1")CabLayoutViews(camera,a,false,"a");
            CabPolishViews(camera,a,false,"a");
            Render(camera,"cab-deck.png",new Vector3(.82f,2.70f,9.39f),new Vector3(.82f,2.04f,9.74f),false,43);
            Render(camera,"cab-panel.png",new Vector3(.82f,2.48f,9.28f),new Vector3(.82f,2.235f,9.96f),false,40);
            CabShadowComparison(camera,a,false,"a","day");
            OpenDoors(a,"A",true);Cab(camera,a.transform,false,"cab-a-open.png");OpenDoors(a,"A",false);
            Render(camera,"cab-a-entry-closed.png",new Vector3(-5,3,8.3f),new Vector3(-.7f,2.1f,8.7f),true,4.2f);
            Render(camera,"passenger-a-closed.png",new Vector3(-6,2.9f,3.728f),new Vector3(-.7f,2.0f,3.728f),true,4.7f);
            Render(camera,"gangway-a-closed.png",new Vector3(0,2.6f,-14),new Vector3(0,2.3f,-10.2f),true,3.5f);
            OpenDoors(a,"A",true);
            if(Environment.GetEnvironmentVariable("CLASS150_PREVIEW_FIT_TRIAL")=="1")RecordFittingGeometry(a,"A");
            Render(camera,"cab-a-entry-open.png",new Vector3(-5,3,8.3f),new Vector3(-.7f,2.1f,8.7f),true,4.2f);
            Render(camera,"cab-a-right-entry-open.png",new Vector3(5,3,8.3f),new Vector3(.7f,2.1f,8.7f),true,4.2f);
            Render(camera,"cab-a-partition-open.png",new Vector3(.84f,2.9f,8.15f),new Vector3(.84f,2.25f,9.4f),false,75);
            Render(camera,"cab-a-lower-controls.png",new Vector3(.84f,2.15f,8.93f),new Vector3(.84f,1.74f,9.49f),false,65);
            Render(camera,"passenger-a-open.png",new Vector3(-6,2.9f,3.728f),new Vector3(-.7f,2.0f,3.728f),true,4.7f);
            Render(camera,"gangway-a-open.png",new Vector3(0,2.6f,-14),new Vector3(0,2.3f,-10.2f),true,3.5f);
            OpenDoors(a,"A",false);
            a.SetActive(false);b.SetActive(true);CabLight(b.transform,"Cab B preview fill");
            Cab(camera,b.transform,true,"cab-b-closed.png");
            if(Environment.GetEnvironmentVariable("CLASS150_CAB_LAYOUT_V14")=="1")CabLayoutViews(camera,b,true,"b");
            CabPolishViews(camera,b,true,"b");
            CabShadowComparison(camera,b,true,"b","day");
            Render(camera,"cab-b-entry-closed.png",new Vector3(5,3,-29.6913f),new Vector3(.7f,2.1f,-30.0913f),true,4.2f);
            Render(camera,"passenger-b-closed.png",new Vector3(6,2.9f,-25.1193f),new Vector3(.7f,2,-25.1193f),true,4.7f);
            OpenDoors(b,"B",true);Cab(camera,b.transform,true,"cab-b-open.png");
            if(Environment.GetEnvironmentVariable("CLASS150_PREVIEW_FIT_TRIAL")=="1")RecordFittingGeometry(b,"B");
            Render(camera,"cab-b-entry-open.png",new Vector3(5,3,-29.6913f),new Vector3(.7f,2.1f,-30.0913f),true,4.2f);
            Render(camera,"cab-b-right-entry-open.png",new Vector3(-5,3,-29.6913f),new Vector3(-.7f,2.1f,-30.0913f),true,4.2f);
            Render(camera,"cab-b-partition-open.png",new Vector3(-.84f,2.9f,-29.5413f),new Vector3(-.84f,2.25f,-30.7913f),false,75);
            Render(camera,"cab-b-lower-controls.png",new Vector3(-.84f,2.15f,-30.3213f),new Vector3(-.84f,1.74f,-30.8813f),false,65);
            Render(camera,"passenger-b-open.png",new Vector3(6,2.9f,-25.1193f),new Vector3(.7f,2,-25.1193f),true,4.7f);
            OpenDoors(b,"B",false);
            RenderSaloons(camera,a,b,directional);
            RenderExteriorLightModes(camera,a,b);
            if(Environment.GetEnvironmentVariable("CLASS150_NORMAL_COMPARISON")=="1")Class150NormalDetailPreview.Render(camera,a,b,directional,Output);
            Notes.Add("All meshes/materials were constructed in memory from private local resource extracts and assigned to cloned prefabs only.");
            Notes.Add("Actual built prefab hierarchy, fitted desk/control placements, native source mesh coordinates and stock DH4 bogie transforms were preserved.");
            Notes.Add("Door poses sample authored native slider translations or service-door hinge angles in Edit Mode; no full game input/physics operation or game process was exercised.");
            File.WriteAllText(Output+"/gauge-preview-poses.json",JsonUtility.ToJson(new GaugePoseReport{poses=GaugePoses.ToArray(),method="Static clone needle rotations use authored value/angle ranges. Values are explicit preview inputs; no native sim ports were run."},true));
            foreach(var pair in PrefabHashes)if(Hash(pair.Key)!=pair.Value)throw new InvalidOperationException("Source prefab changed during preview "+pair.Key);
            File.WriteAllLines(Output+"/prefab-integrity.txt",PrefabHashes.Select(pair=>pair.Value+"  "+pair.Key));
            Notes.Add("All source prefab SHA256 hashes unchanged after rendering.");
            File.WriteAllText(Output+"/preview-result.json","{\"rendered\":true,\"colorSpace\":\"Linear\",\"lightsUseLinearIntensity\":true,\"offlineEditorOnly\":true,\"donorAssetsSavedInProject\":false,\"runtimeValidated\":false}");
        }
        catch(Exception error){exit=1;Notes.Add(error.ToString());Debug.LogException(error);File.WriteAllText(Output+"/preview-result.json","{\"rendered\":false,\"offlineEditorOnly\":true,\"runtimeValidated\":false}");}
        finally
        {
            File.WriteAllLines(Output+"/preview-report.txt",Notes);
            foreach(var item in Transient.AsEnumerable().Reverse())if(item)Object.DestroyImmediate(item);
            EditorApplication.Exit(exit);
        }
    }

    static GameObject TransientObject(string name){var go=new GameObject(name);Transient.Add(go);return go;}
    static Transform Named(GameObject root,string name){return root.GetComponentsInChildren<Transform>(true).Single(t=>t.name==name);}
    static void ApplyFittingTrial(GameObject root)
    {
        Named(root,"C_Train brake").localPosition=new Vector3(-1.03f,2.08f,9.73f);
        Named(root,"C_Aux independent brake").localPosition=new Vector3(-.8f,2.13f,9.47f);
        Named(root,"C_Aux brake cutout").localPosition=new Vector3(-.49f,1.53f,9.47f);
        var horn=Named(root,"C_Horn");var hp=horn.localPosition;hp.x=-.9f;horn.localPosition=hp;
        var reverser=Named(root,"C_Reverser");var rp=reverser.localPosition;rp.x=-.54f;reverser.localPosition=rp;
        foreach(string name in new[]{"C_Throttle","C_Reverser","C_Horn"})
            Named(root,name).GetComponentsInChildren<MeshFilter>(true).Single().transform.localRotation=Quaternion.Euler(-90,-90,0);
    }
    static void RecordFittingGeometry(GameObject root,string car)
    {
        var fit=Named(root,"DriverCab");
        foreach(string name in new[]{"C_Train brake","C_Aux independent brake","C_Aux brake cutout","C_Throttle","C_Reverser","C_Horn","LOD0_"+car+"_CabPartitionDoor"})
        {
            var node=Named(root,name);var original=node.localRotation;
            bool isLever=name=="C_Train brake"||name=="C_Aux independent brake"||name=="C_Throttle"||name=="C_Reverser"||name=="C_Horn";
            foreach(float angle in isLever?new[]{-35f,0f,35f}:new[]{0f})
            {
                if(isLever)node.localRotation=Quaternion.AngleAxis(angle,name=="C_Train brake"||name=="C_Aux independent brake"?Vector3.up:Vector3.right);
                bool first=true;Bounds bounds=new Bounds();
                foreach(var filter in node.GetComponentsInChildren<MeshFilter>(true))foreach(var vertex in filter.sharedMesh.vertices)
                {
                    var point=fit.InverseTransformPoint(filter.transform.TransformPoint(vertex));
                    if(first){bounds=new Bounds(point,Vector3.zero);first=false;}else bounds.Encapsulate(point);
                }
                Notes.Add(car+" FITTING "+name+" angle"+angle+" min"+bounds.min.ToString("F6")+" max"+bounds.max.ToString("F6"));
            }
            node.localRotation=original;
        }
    }
    static void DumpFittingGeometry(GameObject root,string car)
    {
        var fit=Named(root,"DriverCab");var meshes=new List<FitMesh>();
        foreach(var filter in root.GetComponentsInChildren<MeshFilter>(true))
        {
            if(!filter.sharedMesh||filter.name.Contains("LOD1_")||filter.name.Contains("LOD2_"))continue;
            var original=filter.sharedMesh.vertices;var points=original.Select(v=>fit.InverseTransformPoint(filter.transform.TransformPoint(v))).ToArray();
            var triangles=new List<int>();var all=filter.sharedMesh.triangles;
            for(int i=0;i<all.Length;i+=3)
            {
                var a=points[all[i]];var b=points[all[i+1]];var c=points[all[i+2]];
                if(Mathf.Max(a.z,b.z,c.z)<7.7f||Mathf.Min(a.z,b.z,c.z)>9.65f||Mathf.Max(a.y,b.y,c.y)<1.31f||Mathf.Min(a.y,b.y,c.y)>3.20f||Mathf.Max(a.x,b.x,c.x)<-1.55f||Mathf.Min(a.x,b.x,c.x)>-.40f)continue;
                triangles.Add(all[i]);triangles.Add(all[i+1]);triangles.Add(all[i+2]);
            }
            if(triangles.Count==0)continue;
            string door="";for(var t=filter.transform;t&&t!=root.transform;t=t.parent)if(t.name.StartsWith("Door_Cab")){door=t.name;break;}
            meshes.Add(new FitMesh{name=filter.name,door=door,vertices=points.SelectMany(v=>new[]{v.x,v.y,v.z}).ToArray(),triangles=triangles.ToArray()});
        }
        File.WriteAllText(Output+"/private-cab-fitting-"+car+".json",JsonUtility.ToJson(new FitMeshDump{car=car,classification="Private offline geometry audit on transient clones; excluded from release",meshes=meshes.ToArray()}));
    }
    static string Hash(string path){using(var sha=SHA256.Create())using(var stream=File.OpenRead(path))return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","").ToLowerInvariant();}
    static Mesh LoadMesh(MeshEntry entry)
    {
        var data=JsonUtility.FromJson<MeshData>(File.ReadAllText(Private+"/"+entry.file));
        var mesh=new Mesh();mesh.name="PRIVATE PREVIEW "+entry.name;mesh.hideFlags=HideFlags.DontSave;mesh.indexFormat=IndexFormat.UInt32;
        var vertices=new Vector3[data.vertices.Length/3];for(int i=0;i<vertices.Length;i++)vertices[i]=new Vector3(data.vertices[i*3],data.vertices[i*3+1],data.vertices[i*3+2]);mesh.vertices=vertices;
        if(data.normals!=null&&data.normals.Length==data.vertices.Length){var normals=new Vector3[vertices.Length];for(int i=0;i<normals.Length;i++)normals[i]=new Vector3(data.normals[i*3],data.normals[i*3+1],data.normals[i*3+2]);mesh.normals=normals;}
        if(data.uv!=null&&data.uv.Length==vertices.Length*2){var uv=new Vector2[vertices.Length];for(int i=0;i<uv.Length;i++)uv[i]=new Vector2(data.uv[i*2],data.uv[i*2+1]);mesh.uv=uv;}
        mesh.subMeshCount=data.submeshes.Length;for(int i=0;i<data.submeshes.Length;i++)mesh.SetTriangles(data.submeshes[i].triangles,i);
        if(mesh.normals.Length!=vertices.Length)mesh.RecalculateNormals();mesh.RecalculateBounds();Transient.Add(mesh);return mesh;
    }
    static Material LoadMaterial(MaterialEntry entry)
    {
        var material=new Material(Shader.Find("Standard"));material.name="PRIVATE PREVIEW "+entry.name;material.hideFlags=HideFlags.DontSave;
        material.color=entry.color!=null?new Color(entry.color[0],entry.color[1],entry.color[2],entry.color[3]):Color.white;
        material.SetFloat("_Metallic",entry.metallic);material.SetFloat("_Glossiness",Mathf.Min(entry.smoothness,.42f));
        if(!string.IsNullOrEmpty(entry.diffuse))
        {
            var texture=new Texture2D(2,2,TextureFormat.RGBA32,true,false);texture.name="PRIVATE PREVIEW "+entry.name;texture.hideFlags=HideFlags.DontSave;
            if(!texture.LoadImage(File.ReadAllBytes(Private+"/"+entry.diffuse)))throw new InvalidOperationException("Texture decode failed "+entry.diffuse);
            texture.filterMode=FilterMode.Trilinear;texture.wrapMode=TextureWrapMode.Repeat;material.mainTexture=texture;Transient.Add(texture);
            if(entry.scale!=null)material.mainTextureScale=new Vector2(entry.scale[0],entry.scale[1]);if(entry.offset!=null)material.mainTextureOffset=new Vector2(entry.offset[0],entry.offset[1]);
        }
        Transient.Add(material);return material;
    }
    // Editor only. CCL creates localized text in-game. Show the corresponding
    // flush plaque footprint and abbreviated English in the private clone.
    static void PreviewPlaques(GameObject root)
    {
        var backing=new Material(Shader.Find("Standard")){color=new Color(.086f,.092f,.098f)};
        backing.SetFloat("_Glossiness",.2f);Transient.Add(backing);
        var font=Resources.GetBuiltinResource<Font>("Arial.ttf");
        // The font's own material ignores depth and would show through walls.
        var ink=new Material(Shader.Find("UI/Default"));ink.SetVector("_TextureSampleAdd",new Vector4(1,1,1,0));Transient.Add(ink);
        foreach(var label in root.GetComponentsInChildren<CCL.Types.Proxies.Indicators.LabelLocalizer>(true))
        {
            var plate=GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(plate.GetComponent<Collider>());
            plate.transform.SetParent(label.transform,false);
            plate.transform.localScale=new Vector3(.065f,.015f,1);
            plate.GetComponent<Renderer>().sharedMaterial=backing;
            var text=new GameObject("Preview text").AddComponent<TextMesh>();
            text.transform.SetParent(label.transform,false);
            text.transform.localPosition=Vector3.back*.0005f;
            text.font=font;text.GetComponent<Renderer>().sharedMaterial=ink;
            text.fontSize=64;text.anchor=TextAnchor.MiddleCenter;
            text.text=label.key.Substring(4).Replace('_',' ').ToUpperInvariant();
            float width=0;
            font.RequestCharactersInTexture(text.text,64);
            foreach(char c in text.text){CharacterInfo ch;if(font.GetCharacterInfo(c,out ch,64))width+=ch.advance;}
            text.characterSize=Mathf.Min(.00156f,.60f/Mathf.Max(1,width));
        }
        ink.mainTexture=font.material.mainTexture;
    }

    static GameObject CloneCar(string letter,Vector3 position)
    {
        string folder="Assets/_CCL_CARS/Class 150 "+letter.ToUpperInvariant()+"/dvrt_class150_"+letter;
        var exterior=AssetDatabase.LoadAssetAtPath<GameObject>(folder+"_template.prefab");var interior=AssetDatabase.LoadAssetAtPath<GameObject>(folder+"_interior.prefab");
        if(!exterior||!interior)throw new InvalidOperationException("Missing built Class 150 prefabs for "+letter);
        var root=Object.Instantiate(Class150Weather.Exterior(letter,exterior));root.name="PRIVATE PREVIEW CLASS150 "+letter;root.transform.position=position;Transient.Add(root);
        var external=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(folder+"_interactables.prefab"));
        external.transform.SetParent(root.transform,false);
        var inside=Object.Instantiate(interior);inside.transform.SetParent(root.transform,false);inside.name="PRIVATE PREVIEW INTERIOR";root.transform.Find("[interior LOD]").gameObject.SetActive(false);
        int resolved=0;
        foreach(var grab in root.GetComponentsInChildren<MeshGrabberFilter>(true))
        {
            Mesh mesh;if(!Meshes.TryGetValue(grab.ReplacementName,out mesh))throw new InvalidOperationException("Preview mesh missing "+grab.ReplacementName);
            var filter=grab.Filter?grab.Filter:grab.GetComponent<MeshFilter>();if(!filter)throw new InvalidOperationException("Missing stock MeshFilter "+grab.name);filter.sharedMesh=mesh;resolved++;
        }
        foreach(var grab in root.GetComponentsInChildren<MaterialGrabberRenderer>(true))foreach(var replacement in grab.Replacements)
        {
            // Use the transparent stand-in for stock glass's game-only shader.
            if(replacement.ReplacementName==Class150VisualRepair.NativeWindowGlass)continue;
            Material material;if(!Materials.TryGetValue(replacement.ReplacementName,out material))throw new InvalidOperationException("Preview material missing "+replacement.ReplacementName);
            if(replacement.RendererIndex<0||replacement.RendererIndex>=grab.RenderersToAffect.Length)throw new InvalidOperationException("Preview material renderer index invalid");
            var renderer=grab.RenderersToAffect[replacement.RendererIndex];if(renderer)renderer.sharedMaterials=Enumerable.Repeat(material,Mathf.Max(1,renderer.sharedMaterials.Length)).ToArray();
        }
        foreach(string markerName in new[]{"BogieF","BogieR"})
        {
            var marker=root.transform.Find(markerName);if(!marker)throw new InvalidOperationException("Missing native bogie marker "+markerName);
            // A native custom outer bogie is already authored here; its grabbers
            // were resolved above. Only empty stock markers need a preview donor.
            if(marker.childCount>0)continue;
            var dictionary=new Dictionary<long,Transform>();
            foreach(var node in Data.bogie_nodes)
            {
                var go=new GameObject("PRIVATE DH4 "+node.name);var transform=go.transform;
                Transform parent;transform.SetParent(node.parent_id!=0&&dictionary.TryGetValue(node.parent_id,out parent)?parent:marker,false);
                transform.localPosition=node.position.V();transform.localRotation=node.rotation.Q();transform.localScale=node.scale.V();dictionary[node.id]=transform;
                if(node.meshes!=null&&node.meshes.Length>0)
                {
                    go.AddComponent<MeshFilter>().sharedMesh=Meshes[node.meshes[0]];
                    var renderer=go.AddComponent<MeshRenderer>();renderer.sharedMaterials=node.materials.Select(n=>Materials[n]).ToArray();
                }
            }
        }
        // Keep Animator components only to sample authored poses; other native
        // proxies are metadata and must not be executed during static rendering.
        PreviewPlaques(root);PreviewInfoBoards(root);
        SetGaugePreviewPoses(root,letter.ToUpperInvariant());
        foreach(var script in root.GetComponentsInChildren<MonoBehaviour>(true))if(!(script is CoupledAttachment||script is CoupledAttachmentTag))Object.DestroyImmediate(script);
        foreach(var light in root.GetComponentsInChildren<Light>(true))light.enabled=false;
        Notes.Add(letter.ToUpperInvariant()+": resolved "+resolved+" stock mesh placeholders; retained authored custom bogie and filled empty stock DH4 bogie markers.");
        return root;
    }
    // The game makes its own information boards at run time. This stands in for
    // them with sample wording, at the size and on the anchors the game uses.
    static void PreviewInfoBoards(GameObject root)
    {
        string file=Private+"/info-board-sample.png";if(!File.Exists(file))return;
        var picture=new Texture2D(2,2,TextureFormat.RGB24,true);picture.LoadImage(File.ReadAllBytes(file));picture.anisoLevel=8;Transient.Add(picture);
        var face=new Material(Shader.Find("Standard")){mainTexture=picture};face.SetFloat("_Glossiness",.30f);Transient.Add(face);
        foreach(var anchor in root.GetComponentsInChildren<Transform>(true).Where(t=>t.name.StartsWith("[car plate anchor")).ToArray())
        {
            foreach(var dummy in anchor.GetComponentsInChildren<Renderer>(true))dummy.enabled=false;
            var mesh=new Mesh{name="Sample information board"};Transient.Add(mesh);
            // Front and four edges of the .01 x .32 x 1.30 m board, facing +X.
            var p=new List<Vector3>();var uv=new List<Vector2>();var t=new List<int>();
            Action<Vector3,Vector3,Vector3,Vector3,bool> quad=(a,b,c,d,print)=>
            {
                int k=p.Count;p.AddRange(new[]{a,b,c,d});uv.AddRange(print?new[]{new Vector2(0,0),new Vector2(0,1),new Vector2(1,1),new Vector2(1,0)}:new[]{Vector2.zero,Vector2.zero,Vector2.zero,Vector2.zero});
                t.AddRange(new[]{k,k+1,k+2,k,k+2,k+3});
            };
            float x=.005f,y=.16f,z=.65f;
            quad(new Vector3(x,-y,-z),new Vector3(x,y,-z),new Vector3(x,y,z),new Vector3(x,-y,z),true);
            quad(new Vector3(-x,y,-z),new Vector3(-x,y,z),new Vector3(x,y,z),new Vector3(x,y,-z),false);
            quad(new Vector3(-x,-y,z),new Vector3(-x,-y,-z),new Vector3(x,-y,-z),new Vector3(x,-y,z),false);
            quad(new Vector3(-x,-y,z),new Vector3(x,-y,z),new Vector3(x,y,z),new Vector3(-x,y,z),false);
            quad(new Vector3(x,-y,-z),new Vector3(-x,-y,-z),new Vector3(-x,y,-z),new Vector3(x,y,-z),false);
            mesh.SetVertices(p);mesh.SetUVs(0,uv);mesh.SetTriangles(t,0);mesh.RecalculateNormals();mesh.RecalculateBounds();
            var board=new GameObject("Sample information board");board.transform.SetParent(anchor,false);board.AddComponent<MeshFilter>().sharedMesh=mesh;board.AddComponent<MeshRenderer>().sharedMaterial=face;
        }
    }
    static void SetGaugePreviewPoses(GameObject root,string car)
    {
        foreach(var gauge in root.GetComponentsInChildren<IndicatorGaugeProxy>(true).Where(g=>!g.name.StartsWith("Door_")))
        {
            if(!gauge.needle)throw new InvalidOperationException("Preview gauge needle missing: "+gauge.name);
            string name=gauge.name.ToLowerInvariant();float value;
            if(name.Contains("speed"))value=45;
            else if(name.Contains("turbine"))value=900;
            else if(name.Contains("rpm"))value=1100;
            else if(name.Contains("brake pipe")||name.Contains("brakepipe"))value=5;
            else if(name.Contains("brake cylinder")||name.Contains("brakecylinder"))value=1.5f;
            else if(name.Contains("reservoir"))value=8;
            else if(name.Contains("coolant")||name.Contains("temp"))value=70;
            else if(name.Contains("fuel"))value=Mathf.Lerp(gauge.minValue,gauge.maxValue,.7f);
            else if(name.Contains("oil"))value=Mathf.Lerp(gauge.minValue,gauge.maxValue,.65f);
            else if(name.Contains("sand"))value=Mathf.Lerp(gauge.minValue,gauge.maxValue,.55f);
            else value=Mathf.Lerp(gauge.minValue,gauge.maxValue,.45f);
            value=Mathf.Clamp(value,gauge.minValue,gauge.maxValue);
            float angle=Mathf.Lerp(gauge.minAngle,gauge.maxAngle,Mathf.InverseLerp(gauge.minValue,gauge.maxValue,value));
            if(gauge.rotationAxis.sqrMagnitude<.0001f)throw new InvalidOperationException("Preview gauge axis missing: "+gauge.name);
            gauge.needle.localRotation=Quaternion.AngleAxis(angle,gauge.rotationAxis.normalized);
            GaugePoses.Add(new GaugePose{car=car,name=gauge.name,value=value,min=gauge.minValue,max=gauge.maxValue,angle=angle,axis=new[]{gauge.rotationAxis.x,gauge.rotationAxis.y,gauge.rotationAxis.z}});
            Notes.Add(car+" gauge "+gauge.name+" preview="+value+" range="+gauge.minValue+".."+gauge.maxValue+" needle="+angle+"deg");
        }
    }
    // Quick looks from a text list, so a new angle needs no new code. One view
    // per line, in that car's own art frame (cab at +Z):
    //   name car  eye x y z  target x y z  view  [flags, comma separated]
    // Flags: open half ortho pair night cablamp noint lod1 lod2.
    static void RenderViews(Camera camera,GameObject a,GameObject b,Light sun)
    {
        camera.backgroundColor=new Color(.42f,.50f,.58f);
        // Plain sky over ground, so metal has something to reflect.
        var sky=new Cubemap(16,TextureFormat.RGBAHalf,true);Transient.Add(sky);
        foreach(CubemapFace face in new[]{CubemapFace.PositiveX,CubemapFace.NegativeX,CubemapFace.PositiveY,CubemapFace.NegativeY,CubemapFace.PositiveZ,CubemapFace.NegativeZ})
        {
            var pixels=new Color[256];
            for(int i=0;i<256;i++)
            {
                float up=face==CubemapFace.PositiveY?1:face==CubemapFace.NegativeY?-1:1-2*((i/16)+.5f)/16;
                pixels[i]=Color.Lerp(new Color(.16f,.16f,.15f),new Color(.46f,.52f,.60f),Mathf.SmoothStep(0,1,up*1.6f+.5f));
            }
            sky.SetPixels(pixels,face);
        }
        sky.Apply();RenderSettings.defaultReflectionMode=DefaultReflectionMode.Custom;RenderSettings.customReflection=sky;
        // Label text reads its depth test from the UI, which never runs here;
        // without this it shows through walls.
        Shader.SetGlobalInt("unity_GUIZTestMode",(int)CompareFunction.LessEqual);
        var cars=new[]{a,b};float sunlight=sun.intensity;var ambient=RenderSettings.ambientLight;
        var shown=cars.Select(c=>c.GetComponentsInChildren<Renderer>(true).ToDictionary(r=>r,r=>r.enabled)).ToArray();
        var on=AssetDatabase.LoadAssetAtPath<Material>("Assets/Class150/Generated/saloon_diffuser_on.mat");
        var off=AssetDatabase.LoadAssetAtPath<Material>("Assets/Class150/Generated/saloon_diffuser_off.mat");
        var doors=JsonUtility.FromJson<Art>(File.ReadAllText(Root+"/unity/Assets/Class150/Generated/door-motion-manifest.json")).doors;
        // CLASS150_LOOKS lists strengths for the baked shading, CLASS150_SHADING is the
        // folder the bake wrote to: every view once in each, the name in front.
        string list=Environment.GetEnvironmentVariable("CLASS150_LOOKS");
        foreach(string look in list==null?new[]{""}:File.ReadAllLines(list).Where(l=>l.Trim().Length>0&&!l.StartsWith("#")))
        {
        string first=look==""?"":Class150AmbientOcclusion.Dress(cars,Environment.GetEnvironmentVariable("CLASS150_SHADING"),look,Transient)+"-";
        foreach(string line in File.ReadAllLines(Environment.GetEnvironmentVariable("CLASS150_VIEWS")))
        {
            var word=line.Split(new[]{' ','\t'},StringSplitOptions.RemoveEmptyEntries);if(word.Length<9||word[0].StartsWith("#"))continue;
            var n=word.Skip(2).Take(7).Select(s=>float.Parse(s,System.Globalization.CultureInfo.InvariantCulture)).ToArray();
            var flags=new HashSet<string>(word.Skip(9).SelectMany(s=>s.Split(',')));int which=word[1]=="b"?1:0;bool night=flags.Contains("night");
            float phase=flags.Contains("open")?1:flags.Contains("half")?.5f:0;string level=flags.Contains("lod1")?"LOD1_":flags.Contains("lod2")?"LOD2_":"LOD0_";
            for(int i=0;i<2;i++)
            {
                cars[i].SetActive(i==which||flags.Contains("pair"));
                foreach(var group in cars[i].GetComponentsInChildren<LODGroup>(true))group.ForceLOD(level[3]-'0');
                foreach(var pair in shown[i])pair.Key.enabled=pair.Value&&(!pair.Key.name.StartsWith("LOD")||pair.Key.name.StartsWith(level));
                foreach(var light in cars[i].GetComponentsInChildren<Light>(true))
                {
                    bool lit=night&&light.name=="Saloon illumination"||flags.Contains("cablamp")&&light.name=="CabLight";
                    if(lit)light.gameObject.SetActive(true);light.enabled=lit;
                }
                foreach(var renderer in cars[i].GetComponentsInChildren<Renderer>(true).Where(r=>r.name=="Saloon lamp diffuser"))renderer.sharedMaterial=night?on:off;
                cars[i].transform.Find("PRIVATE PREVIEW INTERIOR").gameObject.SetActive(!flags.Contains("noint"));
                cars[i].transform.Find("[interior LOD]").gameObject.SetActive(flags.Contains("noint"));
                foreach(var door in doors.Where(d=>d.car==(i==0?"A":"B")))PreviewDoorPose(Named(cars[i],"Door_"+Class150Access.DoorName(door)),door,phase);
            }
            // join:Front:Rear:yaw stands that end of car b against that end of car a.
            var join=flags.FirstOrDefault(f=>f.StartsWith("join:"));var at=join?.Split(':');
            CouplerDirection End(string name)=>(CouplerDirection)Enum.Parse(typeof(CouplerDirection),name);
            var here=join==null?CouplerDirection.Rear:End(at[1]);var there=join==null?CouplerDirection.Front:End(at[2]);
            Class150Gangway.Place(a.transform,here,b.transform,there,0,new Vector3(0,at!=null&&at.Length>3?float.Parse(at[3],System.Globalization.CultureInfo.InvariantCulture):0,0));
            if(join==null)b.transform.SetPositionAndRotation(new Vector3(0,0,-21.3913f),Quaternion.identity);if(join==null)a.transform.rotation=Quaternion.identity;
            Class150Gangway.Couple(a,b,here,there);
            StandInTunnels(cars);
            sun.intensity=night?0:sunlight;RenderSettings.ambientLight=night?new Color(.018f,.022f,.03f):ambient;
            var frame=cars[which].transform.Find("Model/Class150Body");
            Render(camera,first+word[0]+".png",frame.TransformPoint(new Vector3(n[0],n[1],n[2])),frame.TransformPoint(new Vector3(n[3],n[4],n[5])),flags.Contains("ortho"),n[6]);
        }
        }
        var parts=new List<string>();
        for(int i=0;i<2;i++)foreach(var renderer in cars[i].GetComponentsInChildren<MeshRenderer>(true))
        {
            var filter=renderer.GetComponent<MeshFilter>();if(!filter||!filter.sharedMesh)continue;
            for(int s=0;s<filter.sharedMesh.subMeshCount;s++)
                parts.Add((i==0?"A":"B")+"\t"+renderer.name+"\t"+s+"\t"+(s<renderer.sharedMaterials.Length&&renderer.sharedMaterials[s]?renderer.sharedMaterials[s].name:"-")+"\t"+filter.sharedMesh.GetIndexCount(s)/3);
        }
        File.WriteAllLines(Output+"/parts.tsv",parts);
        if(Environment.GetEnvironmentVariable("CLASS150_DUMP")!=null)for(int i=0;i<2;i++){cars[i].SetActive(true);Class150MeshDump.Write(Output+"/"+"ab"[i]+".bin",cars[i]);}
    }
    // The editor bends a skin once a frame, and all pictures share one frame, so
    // each picture gets plain copies baked from where the bones are now.
    static void StandInTunnels(GameObject[] cars)
    {
        foreach(var skin in cars.SelectMany(c=>c.GetComponentsInChildren<SkinnedMeshRenderer>(true)))
        {
            var old=skin.transform.Find("stand-in");if(old){Object.DestroyImmediate(old.GetComponent<MeshFilter>().sharedMesh);Object.DestroyImmediate(old.gameObject);}
            skin.enabled=false;if(skin.rootBone.localScale==Vector3.zero)continue;
            var mesh=new Mesh();skin.BakeMesh(mesh);var copy=new GameObject("stand-in");copy.transform.SetParent(skin.transform,false);
            copy.AddComponent<MeshFilter>().sharedMesh=mesh;copy.AddComponent<MeshRenderer>().sharedMaterials=skin.sharedMaterials;
        }
    }
    static void ForceFullDetail(GameObject root)
    {
        foreach(var group in root.GetComponentsInChildren<LODGroup>(true))group.ForceLOD(0);
        foreach(var renderer in root.GetComponentsInChildren<Renderer>(true))if(renderer.name.Contains("LOD1_")||renderer.name.Contains("LOD2_"))renderer.enabled=false;
    }
    static void CabLight(Transform root,string name)
    {
        var lamp=root.GetComponentsInChildren<Light>(true).Single(light=>light.name=="CabLight");
        lamp.gameObject.SetActive(true);lamp.enabled=true; // saved inactive, like stock
        Notes.Add(name+": actual authored CabLight enabled; no extra preview fill light.");
    }
    static void Cab(Camera camera,Transform root,bool backwards,string filename)
    {
        var rotation=Quaternion.Euler(0,backwards?180:0,0);
        var eye=root.TransformPoint(rotation*new Vector3(.84f,2.61f,9.19f));var target=root.TransformPoint(rotation*new Vector3(.80f,2.22f,9.91f));
        Render(camera,filename,eye,target,false,70);
    }
    static void CabLayoutViews(Camera camera,GameObject root,bool backwards,string letter)
    {
        var frame=Quaternion.Euler(0,backwards?180:0,0);
        Func<Vector3,Vector3> point=p=>root.transform.TransformPoint(frame*p);
        Render(camera,"cab-"+letter+"-desk-layout.png",point(new Vector3(.82f,2.73f,9.11f)),point(new Vector3(.82f,2.17f,9.80f)),false,60);
        Render(camera,"cab-"+letter+"-instrument-panel.png",point(new Vector3(.82f,2.40f,9.40f)),point(new Vector3(.82f,2.27f,9.97f)),false,65);
        Render(camera,"cab-"+letter+"-left-wall-intercom.png",point(new Vector3(.99f,2.70f,9.70f)),point(new Vector3(.445f,2.63f,9.45f)),false,60);
    }
    static void RenderSaloons(Camera camera,GameObject a,GameObject b,Light sun)
    {
        a.SetActive(true);b.SetActive(false);
        Render(camera,"saloon-a-day.png",new Vector3(0,2.48f,6.9f),new Vector3(0,2.30f,-7),false,78);
        a.SetActive(false);b.SetActive(true);
        Render(camera,"saloon-b-day.png",new Vector3(0,2.48f,-28.2913f),new Vector3(0,2.30f,-14.3913f),false,78);
        sun.intensity=0;RenderSettings.ambientLight=new Color(.018f,.022f,.03f);
        var on=AssetDatabase.LoadAssetAtPath<Material>("Assets/Class150/Generated/saloon_diffuser_on.mat");
        if(!on)throw new InvalidOperationException("Missing authored night diffuser material");
        foreach(var root in new[]{a,b})
        {
            foreach(var light in root.GetComponentsInChildren<Light>(true))light.enabled=light.name=="Saloon illumination";
            foreach(var renderer in root.GetComponentsInChildren<Renderer>(true).Where(r=>r.name=="Saloon lamp diffuser"))renderer.sharedMaterial=on;
        }
        a.SetActive(true);b.SetActive(false);
        Render(camera,"saloon-a-night.png",new Vector3(0,2.48f,6.9f),new Vector3(0,2.30f,-7),false,78);
        a.SetActive(false);b.SetActive(true);
        Render(camera,"saloon-b-night.png",new Vector3(0,2.48f,-28.2913f),new Vector3(0,2.30f,-14.3913f),false,78);
        a.SetActive(true);
        Render(camera,"pair-night.png",new Vector3(27,8,16),new Vector3(0,1.9f,-10.69565f),true,30);
        b.SetActive(false);CabLight(a.transform,"Cab A night authored light");Cab(camera,a.transform,false,"cab-a-night.png");
        CabShadowComparison(camera,a,false,"a","night");
        a.SetActive(false);b.SetActive(true);CabLight(b.transform,"Cab B night authored light");Cab(camera,b.transform,true,"cab-b-night.png");
        CabShadowComparison(camera,b,true,"b","night");
        Notes.Add("Saloon night views explicitly enable authored coach lights/materials on clones after stripping native scripts. They demonstrate illumination, not automatic world-time switching.");
    }
    static void CabShadowComparison(Camera camera,GameObject root,bool backwards,string letter,string phase)
    {
        var fit=root.transform.Find("PRIVATE PREVIEW INTERIOR/DriverCab");
        string prefix="dvrt_class150_"+letter+"_";
        var targets=fit.GetComponentsInChildren<MeshRenderer>(true).Where(r=>r.sharedMaterials.Any(m=>m&&m.shader.name=="Standard"&&m.GetFloat("_Mode")==0&&(m.name.StartsWith(prefix)||(m.GetTexture("_OcclusionMap")&&m.IsKeywordEnabled("_DETAIL_MULX2")&&m.GetFloat("_UVSec")==1)))).ToArray();
        if(targets.Length<20)throw new InvalidOperationException("Shadow-receiving trial has insufficient owned cab coverage");
        var previous=targets.Select(r=>r.receiveShadows).ToArray();
        Cab(camera,root.transform,backwards,"cab-"+letter+"-"+phase+"-shadow-current.png");
        try
        {
            foreach(var renderer in targets)renderer.receiveShadows=true;
            Cab(camera,root.transform,backwards,"cab-"+letter+"-"+phase+"-shadow-receiving.png");
            Notes.Add(letter+" "+phase+": clone-only shadow-receiving trial on "+targets.Length+" opaque owned cab renderers; casting flags, source/backfaces, donor controls and glass unchanged.");
        }
        finally{for(int i=0;i<targets.Length;i++)targets[i].receiveShadows=previous[i];}
    }
    static void RenderExteriorLightModes(Camera camera,GameObject a,GameObject b)
    {
        foreach(var pair in new[]{new{car=a,letter="a",backwards=false},new{car=b,letter="b",backwards=true}})
        {
            a.SetActive(pair.car==a);b.SetActive(pair.car==b);
            var frame=pair.car.transform.Find("Model/Class150Body");
            foreach(var light in pair.car.GetComponentsInChildren<Light>(true))light.enabled=false;
            foreach(var mode in new[]{"markers","dip","full","red"})
            {
                string prefix="Assets/Class150/Generated/dvrt_class150_"+pair.letter;
                var white=AssetDatabase.LoadAssetAtPath<Material>(prefix+(mode=="dip"?"_white_dip_on.mat":mode=="full"?"_white_full_on.mat":"_white_lens_off.mat"));
                var marker=AssetDatabase.LoadAssetAtPath<Material>(prefix+(mode=="red"?"_red_tail_on.mat":"_white_marker_on.mat"));
                if(!white||!marker)throw new InvalidOperationException("Missing authored light preview materials");
                foreach(var renderer in pair.car.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if(renderer.name.EndsWith(" headlamp lens"))renderer.sharedMaterial=white;
                    else if(renderer.name.EndsWith(" marker/tail lens"))renderer.sharedMaterial=marker;
                }
                foreach(var light in pair.car.GetComponentsInChildren<Light>(true))
                    light.enabled=mode=="dip"?light.name.StartsWith("WhiteLow illumination"):mode=="full"&&light.name.StartsWith("WhiteHigh illumination");
                Render(camera,"lights-"+pair.letter+"-"+mode+".png",frame.TransformPoint(new Vector3(2.4f,2.4f,15.6f)),frame.TransformPoint(new Vector3(0,1.8f,10.3f)),false,50);
            }
        }
        Notes.Add("Light-mode views sample authored lens materials and per-fixture illumination on stripped clones. Actual native six-state switching is separately checked by native-vehicle-systems-probe.json; these static views do not run MU or player input.");
    }
    internal static void OpenDoors(GameObject root,string car,bool open)
    {
        var art=JsonUtility.FromJson<Art>(File.ReadAllText(Root+"/unity/Assets/Class150/Generated/door-motion-manifest.json"));
        foreach(var door in art.doors.Where(d=>d.car==car))
        {
            string name="Door_"+Class150Access.DoorName(door);
            var pivot=root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t=>t.name==name);if(!pivot)throw new InvalidOperationException("Missing preview door "+name);
            PreviewDoorPose(pivot,door,open?1:0);
            if(open&&name=="Door_CabPartition"&&Environment.GetEnvironmentVariable("CLASS150_PREVIEW_FIT_TRIAL")=="1")pivot.localRotation=Quaternion.Euler(0,80,0);
            Notes.Add(car+" "+name+" sampled "+(open?"open":"closed"));
        }
    }
    static void ValidateDoorHinges(GameObject root,string car)
    {
        var art=JsonUtility.FromJson<Art>(File.ReadAllText(Root+"/unity/Assets/Class150/Generated/door-motion-manifest.json"));
        foreach(var door in art.doors.Where(d=>d.car==car))
        {
            var leaf=root.GetComponentsInChildren<Transform>(true).Single(t=>t.name==door.node);var pivot=leaf.parent;
            if(leaf.localPosition.magnitude>.001f)throw new InvalidOperationException(car+" "+door.node+" imported origin is "+leaf.localPosition+" away from authored hinge; manifest/import axes disagree.");
            foreach(float phase in new[]{0f,.25f,.5f,.75f,1f})
            {
                PreviewDoorPose(pivot.parent,door,phase);
                if(Vector3.Distance(leaf.position,pivot.position)>.001f)throw new InvalidOperationException("Detached preview hinge "+door.node+" phase "+phase);
                Notes.Add(car+" "+door.node+" phase"+phase+" hinge-origin offset="+Vector3.Distance(leaf.position,pivot.position).ToString("F6")+"m");
            }
            PreviewDoorPose(pivot.parent,door,0);
        }
    }
    static void PreviewDoorPose(Transform frame,Class150Build.DoorRecord door,float value)
    {
        // Preview clones intentionally strip runtime proxies. Reproduce the
        // recorded native ranges instead of looking for stripped components.
        var motion=frame.Find("DoorMotion");
        if(door.motion=="hinge")motion.localRotation=Quaternion.Euler(0,door.open_yaw*value,0);
        else motion.localPosition=DoorVector(door.slide_unity)*value;
    }
    static Vector3 DoorVector(float[] v){return new Vector3(v[0],v[1],v[2]);}
    static void CabPolishViews(Camera camera,GameObject root,bool backwards,string letter)
    {
        Func<Vector3,Vector3> world=p=>root.transform.TransformPoint(backwards?Quaternion.Euler(0,180,0)*p:p);
        foreach(float shift in new[]{-.03f,0f,.03f})
            Render(camera,"cab-"+letter+"-windscreen-"+(shift<0?"left":shift>0?"right":"centre")+".png",world(new Vector3(.84f+shift,2.82f,9.45f)),world(new Vector3(.84f,2.82f,10.3f)),false,68);
        Render(camera,"cab-"+letter+"-right-side-window.png",world(new Vector3(.855f,2.65f,9.16f)),world(new Vector3(1.339794f,2.649484f,9.3064965f)),false,75);
        var front=root.GetComponentsInChildren<Transform>(true).Single(t=>t.name=="Door_CabCentreEnd");
        var records=JsonUtility.FromJson<Art>(File.ReadAllText(Root+"/unity/Assets/Class150/Generated/door-motion-manifest.json"));
        var door=records.doors.Single(d=>d.car==letter.ToUpperInvariant()&&Class150Access.DoorName(d)=="CabCentreEnd");
        foreach(float phase in new[]{0f,.5f,1f})
        {
            PreviewDoorPose(front,door,phase);
            Render(camera,"front-yellow-"+letter+"-"+(phase==0?"closed":phase==1?"open":"half")+".png",world(new Vector3(1.8f,2.6f,13.4f)),world(new Vector3(0,2.3f,10.25f)),false,55);
        }
        PreviewDoorPose(front,door,0);
        Notes.Add("Test10 "+letter+": three nearby driving-camera windscreen poses and front yellow door closed/half/open; transient clone only.");
    }
    public static void Render(Camera camera,string name,Vector3 eye,Vector3 target,bool ortho,float view)
    {
        camera.transform.position=eye;camera.transform.rotation=Quaternion.LookRotation(target-eye,Vector3.up);camera.orthographic=ortho;
        if(ortho)camera.orthographicSize=view*.5f;else camera.fieldOfView=view;
        var targetTexture=new RenderTexture(1800,1100,24,RenderTextureFormat.ARGB32);targetTexture.antiAliasing=4;targetTexture.Create();camera.targetTexture=targetTexture;
        camera.Render();RenderTexture.active=targetTexture;var image=new Texture2D(1800,1100,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1800,1100),0,0);image.Apply();File.WriteAllBytes(Output+"/"+name,image.EncodeToPNG());
        RenderTexture.active=null;camera.targetTexture=null;Object.DestroyImmediate(image);Object.DestroyImmediate(targetTexture);Notes.Add("Rendered "+name);Debug.Log("CLASS150_PRIVATE_PREVIEW_RENDER "+name);
    }
}
