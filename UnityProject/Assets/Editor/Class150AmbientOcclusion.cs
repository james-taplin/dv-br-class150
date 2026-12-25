using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using CCL.Types.Components;
using Unity.Collections;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

// Editor-only geometry AO. No custom shader, game script or new dependency.
// Standard reads the shading from UV0, as occlusion for the light of the sky and
// as a tint on lit surfaces; the original tiled paint remains in UV1/detail.
public static class Class150AmbientOcclusion
{
    static string Root => Class150Paths.Work;
    const string Generated="Assets/Class150/Generated";
    const int Resolution=4096,RayCount=64,Layer=30;
    // Metres. Three reaches are read from the same rays: contact, corner and room.
    const float Near=.22f,Middle=.85f,Far=2.6f,RayBias=.006f,Strength=1,NativeDetailDouble=4.59479380f;
    static readonly string[] UvMaps={"_BumpMap","_ParallaxMap","_MetallicGlossMap","_SpecGlossMap","_DetailAlbedoMap","_DetailNormalMap","_DetailMask","_EmissionMap","_OcclusionMap"};
    [Serializable] public sealed class ProbeReport{public string validation="FAIL",error,method;public bool linear,geometryAO;public string compensation="sRGB-linear-divide-sRGB";public float nativeDetailDouble=NativeDetailDouble;public int maximumColorByteError,foregroundMinimum=255,foregroundMaximum;public float meanColorByteError,foregroundMean,underBoxAO,openAO;public string[] notes;}
    [Serializable] public sealed class MeshReport{public string name,sourceMesh,path,sharedWith;public int motionGroup;public bool receiving,occluding,geometryPreserved,originalAlbedoUVPreserved;public int verticesBefore,verticesAfter,triangles,patches,folds,missed,texels,buried;public float area,texelsPerMetre,meanOpen;}
    [Serializable] public sealed class BakeReport
    {
        public string validation="FAIL",error,car,method="One 4K sheet for each car, read by the native Standard shader. Faces that meet within 52 degrees share a patch, patches never share a texel and every texel is looked out from on its own; contact, corner and room reaches come from the same rays. Paint coordinates and the shapes themselves are kept exactly.",visibilityPolicy="same rigid movement group and same level of detail only; fixed excludes every moving group; moving excludes fixed and other moving groups";
        public int atlasSize=Resolution,raysPerSample=RayCount,materialCopies,receivers,occluders,tracedTexels,buriedTexels,patches,folds,visibilityActivations;public bool layoutOnly,raysMatchSingleCasts;
        public float texelsPerMetre,covered,receivingArea,contactReach=Near,cornerReach=Middle,roomReach=Far,strength=Strength,minimumAO=1,maximumAO,meanAO,layoutSeconds,traceSeconds,totalSeconds;
        public Class150AOMotionGroups.GroupReport[] motionGroups;public MeshReport[] meshes;public string[] exclusions;
    }
    sealed class Entry{public MeshFilter filter;public MeshRenderer renderer;public Mesh source,mesh;public Material[] original;public bool[] ao;public Vector3[] normals;public Class150ShadingLayout.Part part;public string sourceHash;public readonly List<MeshFilter> twins=new List<MeshFilter>();public int level,shown;public MeshReport report;}
    static void Need(bool value,string message){if(!value)throw new InvalidOperationException(message);}
    static bool ExcludedName(string name)
    {
        string n=name.ToLowerInvariant();return n.Contains("glare")||n.Contains("beam")||n.Contains("brand")||n.Contains("logo")||n.Contains("gauge")||n.Contains("needle")||n.Contains("decal")||n.Contains("diffuser")||n.Contains("lens")||n.Contains("light white")||n.Contains("red glass");
    }
    static bool Eligible(Material material)
    {return material&&material.name!="Class150_SealRubber"&&material.name!=Class150SurfaceMaterials.WiperBladeName&&AssetDatabase.GetAssetPath(material).StartsWith("Assets/Class150/",StringComparison.Ordinal)&&material.shader&&material.shader.name=="Standard"&&material.GetFloat("_Mode")==0&&!ExcludedName(material.name)&&!material.IsKeywordEnabled("_EMISSION");}
    internal static string Unsafe(Material material)
    {
        if(!material)return "missing material";
        if(material.shader.name!="Standard")return "non-Standard material";
        if(!AssetDatabase.GetAssetPath(material).StartsWith("Assets/Class150/",StringComparison.Ordinal)&&material.GetTexture("_MainTex"))return "external mapped material needs original UV0";
        if(material.GetFloat("_Mode")!=0)
        {
            if(material.GetTexture("_MainTex"))return "excluded alpha/cutout texture needs original UV0";
            foreach(string map in UvMaps)if(material.HasProperty(map)&&material.GetTexture(map))return "excluded transparent mapped surface";
            return null; // Flat glass has no UV dependence and remains untouched.
        }
        foreach(string map in UvMaps)if(material.HasProperty(map)&&material.GetTexture(map))
        {if(map=="_DetailNormalMap"&&Class150NormalDetail.Managed(material))continue;return "existing "+map+" needs original UV0";}
        if(material.GetFloat("_SmoothnessTextureChannel")!=0)return "albedo-alpha smoothness needs original UV0";
        return null;
    }
    // Converted materials keep their source's name, so later steps choose a
    // surface by what it is instead of by its place in a list.
    static string ConvertedPath(string car,Material original,HashSet<string> taken)
    {
        string name="AO_"+car+"_"+original.name.Replace(' ','_').Replace('.','_'),unique=name;
        for(int i=2;!taken.Add(unique);i++)unique=name+"_"+i;
        return Generated+"/"+unique+".mat";
    }
    internal static Material ConvertMaterial(Material original,Texture atlas,string path,bool receive)
    {
        if(!original.GetTexture("_MainTex")&&!receive)return original;
        if(original.GetFloat("_Mode")!=0)return original;
        var material=new Material(original);material.name=original.name+"_native_AO";
        var texture=original.GetTexture("_MainTex");var scale=original.GetTextureScale("_MainTex");var offset=original.GetTextureOffset("_MainTex");
        var white=path==null?Texture2D.whiteTexture:PersistentWhite();material.SetTexture("_MainTex",receive&&atlas?atlas:white);material.SetTextureScale("_MainTex",Vector2.one);material.SetTextureOffset("_MainTex",Vector2.zero);
        material.SetTexture("_DetailAlbedoMap",texture?texture:white);material.SetTextureScale("_DetailAlbedoMap",scale);material.SetTextureOffset("_DetailAlbedoMap",offset);
        material.SetTexture("_DetailMask",null);material.SetFloat("_UVSec",1);material.EnableKeyword("_DETAIL_MULX2");
        // Actual game and authoring are Linear. Seven-tint native rendering
        // calibrated this sRGB-property conversion (max1byte, mean0.00000124).
        // Direct-half and raw divide failed. Alpha remains exact and unchanged.
        var color=original.color;material.color=new Color(CompensateLinear(color.r),CompensateLinear(color.g),CompensateLinear(color.b),color.a);
        material.SetTexture("_OcclusionMap",receive?atlas:null);material.SetFloat("_OcclusionStrength",receive?Strength:0);
        if(path!=null)AssetDatabase.CreateAsset(material,path);return material;
    }
    public static Texture2D PersistentWhite()
    {
        const string path=Generated+"/Class150_AO_PersistentWhite2x2.asset";var white=AssetDatabase.LoadAssetAtPath<Texture2D>(path);if(white)return white;
        white=new Texture2D(2,2,TextureFormat.RGBA32,false,true);white.name="Class150_AO_PersistentWhite2x2";white.wrapMode=TextureWrapMode.Clamp;white.filterMode=FilterMode.Point;white.SetPixels(Enumerable.Repeat(Color.white,4).ToArray());white.Apply(false,false);AssetDatabase.CreateAsset(white,path);return white;
    }
    static float CompensateLinear(float value){return Mathf.LinearToGammaSpace(Mathf.GammaToLinearSpace(value)/NativeDetailDouble);}
    public static void ProbeStandalone()
    {
        string output=Environment.GetEnvironmentVariable("CLASS150_AO_PROBE_OUT")??Root+"/test10-ao/feasibility";Directory.CreateDirectory(output);
        var result=Probe(output);EditorApplication.Exit(result.validation=="PASS"?0:1);
    }
    public static ProbeReport Probe(string output)
    {
        Directory.CreateDirectory(output);var r=new ProbeReport{linear=QualitySettings.activeColorSpace==ColorSpace.Linear,method="Actual native Standard rendering comparison, plus deterministic geometric hemisphere ray visibility. No source assets changed."};
        var cleanup=new List<Object>();var oldAmbient=RenderSettings.ambientLight;var oldMode=RenderSettings.ambientMode;bool oldBackfaces=Physics.queriesHitBackfaces;
        try
        {
            Need(r.linear,"AO albedo compensation requires verified native game Linear color space.");
            var texture=new Texture2D(64,64,TextureFormat.RGBA32,true,false);cleanup.Add(texture);texture.wrapMode=TextureWrapMode.Repeat;
            var pixels=new Color[4096];for(int y=0;y<64;y++)for(int x=0;x<64;x++)pixels[y*64+x]=new Color(.12f+.74f*x/63,.15f+.61f*y/63,(x/8+y/8)%2==0?.22f:.83f,1);texture.SetPixels(pixels);texture.Apply();
            var source=new Material(Shader.Find("Standard"));cleanup.Add(source);source.color=new Color(.94f,.77f,.62f);source.mainTexture=texture;source.mainTextureScale=new Vector2(2.3f,1.7f);source.mainTextureOffset=new Vector2(.14f,-.21f);source.SetFloat("_Glossiness",.19f);
            var converted=ConvertMaterial(source,null,null,false);cleanup.Add(converted);
            var plane=GameObject.CreatePrimitive(PrimitiveType.Quad);cleanup.Add(plane);Object.DestroyImmediate(plane.GetComponent<Collider>());plane.transform.position=new Vector3(0,0,100);
            var originalMesh=plane.GetComponent<MeshFilter>().sharedMesh;var mapped=Object.Instantiate(originalMesh);cleanup.Add(mapped);var oldUV=mapped.uv;
            mapped.uv2=oldUV;mapped.uv=oldUV.Select(v=>new Vector2(.2f+v.x*.31f,.13f+v.y*.27f)).ToArray();
            var cameraObject=new GameObject("Private native AO equivalence camera");cleanup.Add(cameraObject);var camera=cameraObject.AddComponent<Camera>();cameraObject.transform.position=new Vector3(0,0,98);cameraObject.transform.rotation=Quaternion.identity;camera.orthographic=true;camera.orthographicSize=.6f;camera.nearClipPlane=.01f;camera.farClipPlane=5;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=Color.black;
            var lightObject=new GameObject("Private AO equivalence sun");cleanup.Add(lightObject);var light=lightObject.AddComponent<Light>();light.type=LightType.Directional;light.intensity=.9f;lightObject.transform.rotation=Quaternion.identity;
            RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.45f,.45f,.45f);
            plane.GetComponent<MeshRenderer>().sharedMaterial=source;var a=Capture(camera,Path.Combine(output,"original-albedo.png"));
            plane.GetComponent<MeshFilter>().sharedMesh=mapped;plane.GetComponent<MeshRenderer>().sharedMaterial=converted;var b=Capture(camera,Path.Combine(output,"detail-UV1-no-AO.png"));
            long total=0,foreground=0;int count=0;
            for(int y=30;y<226;y++)for(int x=30;x<226;x++)
            {int i=y*256+x;int luminance=(a[i].r+a[i].g+a[i].b)/3;r.foregroundMinimum=Math.Min(r.foregroundMinimum,luminance);r.foregroundMaximum=Math.Max(r.foregroundMaximum,luminance);foreground+=luminance;int[] error={Math.Abs(a[i].r-b[i].r),Math.Abs(a[i].g-b[i].g),Math.Abs(a[i].b-b[i].b)};foreach(int value in error){r.maximumColorByteError=Math.Max(r.maximumColorByteError,value);total+=value;count++;}}
            r.foregroundMean=(float)foreground/(196*196);Need(r.foregroundMean>20&&r.foregroundMaximum-r.foregroundMinimum>20,"No varied foreground in albedo comparison; a blank camera must not pass");
            r.meanColorByteError=(float)total/count;Need(r.maximumColorByteError<=2&&r.meanColorByteError<.5f,"Native no-AO albedo comparison failed");
            Physics.queriesHitBackfaces=true;var box=GameObject.CreatePrimitive(PrimitiveType.Cube);cleanup.Add(box);box.name="Private geometry AO occluder";box.layer=Layer;box.transform.position=new Vector3(0,.30f,0);box.transform.localScale=new Vector3(.5f,.4f,.5f);Physics.SyncTransforms();
            r.underBoxAO=Trace(new Vector3(0,0,0),Vector3.up,0);r.openAO=Trace(new Vector3(2,0,0),Vector3.up,0);r.geometryAO=r.underBoxAO<.75f&&r.openAO>.95f;Need(r.geometryAO,"Geometry AO open/contact contrast failed");
            r.notes=new[]{"Original texture tiling/offset and tint compared through actual Standard, with AO disabled; converted UV0 deliberately differs.","AO is geometry ray visibility, independent of source albedo and lighting; linear texture green channel.","Alpha-cutout branding and any unsupported original map will remain wholly on original UV0; no silent map remapping.","Probe does not validate final car atlas or day/night appearance; root must run full bake and preview gates."};r.validation="PASS";
        }
        catch(Exception error){r.error=error.ToString();Debug.LogException(error);}
        finally{Physics.queriesHitBackfaces=oldBackfaces;RenderSettings.ambientLight=oldAmbient;RenderSettings.ambientMode=oldMode;foreach(var item in cleanup.AsEnumerable().Reverse())if(item)Object.DestroyImmediate(item);}
        File.WriteAllText(Path.Combine(output,"native-AO-feasibility.json"),JsonUtility.ToJson(r,true));return r;
    }
    static Color32[] Capture(Camera camera,string path)
    {
        var target=new RenderTexture(256,256,24,RenderTextureFormat.ARGB32);Texture2D image=null;
        try{target.Create();camera.targetTexture=target;camera.Render();RenderTexture.active=target;image=new Texture2D(256,256,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,256,256),0,0);image.Apply();File.WriteAllBytes(path,image.EncodeToPNG());return image.GetPixels32();}
        finally{RenderTexture.active=null;camera.targetTexture=null;if(image)Object.DestroyImmediate(image);Object.DestroyImmediate(target);}
    }
    [Serializable] public sealed class MotionIsolationReport{public string validation="FAIL",error;public float sharedNeighbourAO,fixedOwnAO,movingOwnAO,fixedWithoutMovingAO,movingWithoutFixedAO,otherMovingExcludedAO;public int poseChecks;public string policy="Only same rigid group participates in each ray query; synthetic negative control first reproduces the old shared-neighbour imprint.";}
    public static MotionIsolationReport ProbeMotionIsolation(string output)
    {
        var result=new MotionIsolationReport();var cleanup=new List<GameObject>();bool old=Physics.queriesHitBackfaces;
        try
        {
            Physics.queriesHitBackfaces=true;var colliders=new List<Collider>();
            for(int i=0;i<3;i++){var box=GameObject.CreatePrimitive(PrimitiveType.Cube);cleanup.Add(box);box.layer=Layer;box.transform.position=new Vector3(i*2,.30f,0);box.transform.localScale=new Vector3(.5f,.4f,.5f);colliders.Add(box.GetComponent<Collider>());}
            Physics.SyncTransforms();result.sharedNeighbourAO=Trace(new Vector3(2,0,0),Vector3.up,0);Need(result.sharedNeighbourAO<.75f,"Old shared-set negative control did not reproduce neighbour occlusion");
            var visibility=new Class150AOMotionGroups.Visibility();for(int i=0;i<3;i++)visibility.Add(colliders[i],i);
            visibility.Activate(0);result.fixedOwnAO=Trace(Vector3.zero,Vector3.up,0);result.fixedWithoutMovingAO=Trace(new Vector3(2,0,0),Vector3.up,0);
            visibility.Activate(1);result.movingOwnAO=Trace(new Vector3(2,0,0),Vector3.up,0);result.movingWithoutFixedAO=Trace(Vector3.zero,Vector3.up,0);
            visibility.Activate(2);result.otherMovingExcludedAO=Trace(new Vector3(2,0,0),Vector3.up,0);
            Need(result.fixedOwnAO<.75f&&result.movingOwnAO<.75f,"Rigid-group self AO was lost");
            Need(result.fixedWithoutMovingAO==1&&result.movingWithoutFixedAO==1&&result.otherMovingExcludedAO==1,"Cross-group AO imprint remains");
            foreach(float phase in new[]{0f,.1f,.22f,.5f,1f,.5f,.22f,.1f,0f})
            {
                visibility.Activate(0);cleanup[1].transform.position=new Vector3(2+phase*.8f,.3f,0);cleanup[1].transform.rotation=Quaternion.Euler(0,phase*95,0);Physics.SyncTransforms();
                Need(Trace(new Vector3(2,0,0),Vector3.up,0)==1,"Moved door imprinted fixed receiver");result.poseChecks++;
            }
            result.validation="PASS";
        }
        catch(Exception error){result.error=error.ToString();}
        finally{foreach(var go in cleanup)Object.DestroyImmediate(go);Physics.queriesHitBackfaces=old;}
        File.WriteAllText(Path.Combine(output,"native-AO-motion-isolation.json"),JsonUtility.ToJson(result,true));return result;
    }
    public static void BakeStandalone()
    {
        string output=Environment.GetEnvironmentVariable("CLASS150_AO_BAKE_OUT")??Root+"/test10-ao/bake";int exit=0;
        try{BakeSavedPair(output);}catch(Exception e){exit=1;Debug.LogException(e);}finally{EditorApplication.Exit(exit);}
    }
    public static BakeReport[] BakeSavedPair(string output)
    {
        Need(QualitySettings.activeColorSpace==ColorSpace.Linear,"Native detail compensation requires actual game Linear color space");Directory.CreateDirectory(output);
        var results=new List<BakeReport>();
        foreach(string letter in new[]{"a","b"})
        {
            string prefix="Assets/_CCL_CARS/Class 150 "+letter.ToUpperInvariant()+"/dvrt_class150_"+letter;
            var exterior=PrefabUtility.LoadPrefabContents(prefix+"_template.prefab");var interior=PrefabUtility.LoadPrefabContents(prefix+"_interior.prefab");
            try{var report=Bake(exterior,interior,letter,output);results.Add(report);Need(report.validation=="PASS",report.error);PrefabUtility.SaveAsPrefabAsset(exterior,prefix+"_template.prefab");PrefabUtility.SaveAsPrefabAsset(interior,prefix+"_interior.prefab");}
            finally{PrefabUtility.UnloadPrefabContents(interior);PrefabUtility.UnloadPrefabContents(exterior);}
        }
        AssetDatabase.SaveAssets();return results.ToArray();
    }
    public static void ValidateUvLayoutsStandalone()
    {
        // The layout alone, without the rays: quick, and saves nothing.
        string output=Environment.GetEnvironmentVariable("CLASS150_AO_LAYOUT_VALIDATE_OUT")??Root+"/test10-ao/layout-validation";Directory.CreateDirectory(output);int exit=0;
        try
        {
            foreach(string letter in new[]{"a","b"})
            {
                string prefix="Assets/_CCL_CARS/Class 150 "+letter.ToUpperInvariant()+"/dvrt_class150_"+letter;var exterior=PrefabUtility.LoadPrefabContents(prefix+"_template.prefab");var interior=PrefabUtility.LoadPrefabContents(prefix+"_interior.prefab");
                try{var report=Bake(exterior,interior,letter,output,true);Need(report.validation=="PASS",report.error);}finally{PrefabUtility.UnloadPrefabContents(interior);PrefabUtility.UnloadPrefabContents(exterior);}
            }
        }
        catch(Exception e){exit=1;Debug.LogException(e);}finally{EditorApplication.Exit(exit);}
    }
    // One car: lay its surfaces out, look out from every texel, write one sheet.
    public static BakeReport Bake(GameObject exterior,GameObject interior,string car,string output,bool layoutOnly=false)
    {
        var result=new BakeReport{car=car,layoutOnly=layoutOnly};var clock=System.Diagnostics.Stopwatch.StartNew();
        var entries=new List<Entry>();var reports=new List<MeshReport>();var exclusions=new List<string>();var temporary=new List<Object>();bool oldBackfaces=Physics.queriesHitBackfaces;
        var motion=new Class150AOMotionGroups.Registry(exterior,interior);var visibility=new Class150AOMotionGroups.Visibility();result.motionGroups=motion.groups.ToArray();
        try
        {
            Need(QualitySettings.activeColorSpace==ColorSpace.Linear,"Unverified color-space conversion");Class150ShadingLayout.Check();
            var donorMeshes=new HashSet<MeshFilter>();var donorRenderers=new HashSet<Renderer>();
            foreach(var root in new[]{exterior,interior})
            {
                foreach(var grab in root.GetComponentsInChildren<MeshGrabberFilter>(true)){var target=grab.Filter?grab.Filter:grab.GetComponent<MeshFilter>();if(target)donorMeshes.Add(target);}
                foreach(var grab in root.GetComponentsInChildren<MaterialGrabberRenderer>(true))foreach(var target in grab.RenderersToAffect??new Renderer[0])if(target)donorRenderers.Add(target);
                foreach(var head in root.GetComponentsInChildren<CCL.Types.Proxies.Headlights.HeadlightProxy>(true))
                {
                    if(head.glare)foreach(var target in head.glare.GetComponentsInChildren<Renderer>(true))donorRenderers.Add(target);
                    if(head.beamData!=null&&head.beamData.beam)foreach(var target in head.beamData.beam.GetComponentsInChildren<Renderer>(true))donorRenderers.Add(target);
                }
            }
            foreach(var root in new[]{exterior,interior})foreach(var filter in root.GetComponentsInChildren<MeshFilter>(true))
            {
                var renderer=filter.GetComponent<MeshRenderer>();if(!renderer||!filter.sharedMesh)continue;
                if(!renderer.enabled||!filter.gameObject.activeInHierarchy||filter.sharedMesh.vertexCount==0||filter.sharedMesh.triangles.Length==0){exclusions.Add(filter.name+": disabled, inactive or empty source renderer");continue;}
                if(donorMeshes.Contains(filter)||donorRenderers.Contains(renderer)){exclusions.Add(filter.name+": native runtime donor/VFX placeholder");continue;}
                var materials=renderer.sharedMaterials;var source=filter.sharedMesh;string reason=null;
                if(ExcludedName(filter.name)&&!filter.name.ToLowerInvariant().Contains("interior"))reason="excluded named branding/gauge/lens renderer";
                if(materials.Length<source.subMeshCount)reason="missing material slots";
                if(reason==null)foreach(var material in materials){reason=Unsafe(material);if(reason!=null)break;}
                bool[] ao=materials.Select(Eligible).ToArray();if(reason==null&&!ao.Any(v=>v))reason="no owned Assets/Class150 AO receiving material";
                if(reason!=null){exclusions.Add(filter.name+": "+reason);continue;}
                // Which levels of detail this is on show in; the fourth is the car
                // with its loadable cab away and the distant stand-in in its place.
                bool standIn=filter.GetComponentsInParent<Transform>(true).Any(t=>t.name=="[interior LOD]"),levelled=filter.name.StartsWith("LOD",StringComparison.Ordinal);
                int level=standIn?3:levelled?filter.name[3]-'0':0,shown=standIn?8:root==interior?7:levelled?(level==0?9:1<<level):15;
                var record=new MeshReport{name=filter.name,sourceMesh=source.name,path=motion.Path(filter.transform),motionGroup=motion.Group(filter.transform),receiving=true,verticesBefore=source.vertexCount,triangles=source.triangles.Length/3};reports.Add(record);motion.groups[record.motionGroup].receivers++;
                Class150NormalDetail.PrepareMesh(filter,materials);source=filter.sharedMesh;
                string before=GeometryHash(source);
                // A far level that reuses the near mesh reuses its shading too.
                var twin=entries.FirstOrDefault(e=>e.sourceHash==before&&Level(e.filter.name)==Level(filter.name)&&e.report.motionGroup==record.motionGroup&&e.filter.transform.localToWorldMatrix==filter.transform.localToWorldMatrix&&e.original.SequenceEqual(materials));
                if(twin!=null){twin.twins.Add(filter);twin.shown|=shown;record.sharedWith=twin.filter.name;continue;}
                Need(source.normals.Length==source.vertexCount&&source.uv.Length==source.vertexCount,"Missing normals or paint coordinates "+filter.name);
                var normalMatrix=filter.transform.localToWorldMatrix.inverse.transpose;
                var part=new Class150ShadingLayout.Part{name=filter.name,world=source.vertices.Select(v=>filter.transform.TransformPoint(v)).ToArray(),corners=Enumerable.Range(0,source.subMeshCount).Where(s=>ao[s]).SelectMany(s=>source.GetTriangles(s)).ToArray(),density=Weight(filter,root==interior||standIn)};
                entries.Add(new Entry{filter=filter,renderer=renderer,source=source,original=materials,ao=ao,part=part,normals=source.normals.Select(v=>normalMatrix.MultiplyVector(v).normalized).ToArray(),sourceHash=before,level=level,shown=shown,report=record});
            }
            Need(entries.Count>0,"No owned AO receivers found");
            float scale;result.patches=Class150ShadingLayout.Arrange(entries.Select(e=>e.part).ToList(),Resolution,64,out scale).Count;result.texelsPerMetre=scale;
            var blank=new Vector2(32f/Resolution,32f/Resolution);
            foreach(var entry in entries)
            {
                var flat=new Vector2[entry.source.triangles.Length];int cursor=0,corner=0;
                for(int sub=0;sub<entry.source.subMeshCount;sub++)for(int i=entry.source.GetTriangles(sub).Length;i>0;i--)flat[cursor++]=entry.ao[sub]?entry.part.uv[corner++]/Resolution:blank;
                var mesh=entry.mesh=CreatePreservedUvMesh(entry.source,entry.source.name+"_AO_UV",null,flat,out _);
                // Standard reads shading from the first channel and paint from the second.
                var sheet=mesh.uv2;mesh.uv2=mesh.uv;mesh.uv=sheet;Need(sheet.Length==mesh.vertexCount&&entry.sourceHash==GeometryHash(mesh,true),"Shading layout changed the shape, normals or paint of "+entry.filter.name);
                var r=entry.report;r.geometryPreserved=r.originalAlbedoUVPreserved=true;r.verticesAfter=mesh.vertexCount;r.area=entry.part.area;r.patches=entry.part.patches.Count;r.folds=entry.part.folds;r.texelsPerMetre=scale*entry.part.density;
                result.receivingArea+=entry.part.area;result.folds+=entry.part.folds;
            }
            result.layoutSeconds=(float)clock.Elapsed.TotalSeconds;
            if(!layoutOnly)
            {
                foreach(var entry in entries)
                {
                    if(entry.filter.name.EndsWith("_inside",StringComparison.Ordinal)||entry.filter.sharedMesh.name.EndsWith("_two_sided",StringComparison.Ordinal))continue;
                    var solid=new Mesh{indexFormat=IndexFormat.UInt32};temporary.Add(solid);solid.vertices=entry.part.world;solid.SetTriangles(entry.part.corners,0);solid.RecalculateBounds();
                    var go=new GameObject("Private AO collider "+entry.filter.name);temporary.Add(go);go.layer=Layer;go.hideFlags=HideFlags.DontSave;var collider=go.AddComponent<MeshCollider>();collider.sharedMesh=solid;
                    visibility.Add(collider,entry.report.motionGroup,entry.shown);entry.report.occluding=true;result.occluders++;motion.groups[entry.report.motionGroup].occluders++;
                }
                Need(result.occluders>0,"No geometry occluders built");Physics.queriesHitBackfaces=true;Physics.SyncTransforms();
                Need(TellsInsideFromOutside(temporary),"Rays do not say which side of a face they struck");
                var body=exterior.GetComponentsInChildren<Transform>(true).Single(t=>t.name=="Class150Body");
                var owner=new int[Resolution*Resolution];var open=new Color32[owner.Length];
                foreach(var entry in entries.OrderBy(e=>e.report.motionGroup).ThenBy(e=>e.level))
                {
                    visibility.Activate(entry.report.motionGroup,entry.level);
                    var samples=Class150ShadingLayout.Samples(entry.part,Resolution,scale);int count=samples.Count;
                    entry.report.missed=Class150ShadingLayout.Missed(entry.part,samples,Resolution,scale);Need(entry.report.missed*2000<=entry.part.corners.Length/3,entry.report.missed+" faces of "+entry.filter.name+" are shaded from the wrong place");
                    var point=new Vector3[count];var normal=new Vector3[count];var face=new Vector3[count];var turn=new float[count];var seen=new Vector3[count];
                    var p=entry.part.world;var c=entry.part.corners;var n=entry.normals;
                    Parallel.For(0,count,i=>
                    {
                        var s=samples[i];int f=s.face*3;Vector3 a=p[c[f]],b=p[c[f+1]],d=p[c[f+2]];var cross=Vector3.Cross(b-a,d-a);float twice=cross.magnitude;
                        float t=1-s.u-s.v,u=s.u,v=s.v;var bent=n[c[f]]*t+n[c[f+1]]*u+n[c[f+2]]*v;
                        face[i]=twice>1e-10f?cross/twice:bent.normalized;normal[i]=bent.sqrMagnitude>.01f&&Vector3.Dot(bent,face[i])>0?bent.normalized:face[i];
                        // Kept a few millimetres in from where the surface ends, so a ray along
                        // a corner starts on the right side of the wall. Only from there: done at
                        // every edge, it slid the samples of thin faces along to somewhere else.
                        var q=a*t+b*u+d*v;
                        for(int k=0;k<6&&twice>1e-9f;k++)
                        {
                            if(!entry.part.rim[f+k%3])continue;Vector3 from=p[c[f+k%3]],edge=p[c[f+(k+1)%3]]-from;float length=edge.magnitude;if(length<1e-6f)continue;
                            var inward=Vector3.Cross(face[i],edge/length);float short_=Mathf.Min(.004f,.25f*twice/length)-Vector3.Dot(q-from,inward);if(short_>0)q+=inward*short_;
                        }
                        point[i]=q;
                        int x=s.texel%Resolution,y=s.texel/Resolution;float noise=.06711056f*x+.00583715f*y;noise=52.9829189f*(noise-Mathf.Floor(noise));turn[i]=noise-Mathf.Floor(noise);
                    });
                    if(!result.raysMatchSingleCasts){Need(MatchesSingleCasts(point,normal,face,turn),"Batched rays disagree with single ones");result.raysMatchSingleCasts=true;}
                    Look(point,normal,face,turn,seen);
                    int whole=Kind(entry.filter);double sum_=0;
                    for(int i=0;i<count;i++)
                    {
                        int texel=samples[i].texel;Need(owner[texel]==0,"Two patches share texel "+texel+" in "+entry.filter.name);
                        // Under the foot of a pole or behind the ceiling: nobody sees it,
                        // and its shading would spread to the surface round about.
                        if(seen[i].x<0){owner[texel]=-1;entry.report.buried++;continue;}
                        int kind=whole>=0?whole:Kind(body.InverseTransformPoint(point[i]),body.InverseTransformDirection(normal[i]));owner[texel]=samples[i].patch+1;
                        open[texel]=new Color32((byte)(seen[i].x*255+.5f),(byte)(seen[i].y*255+.5f),(byte)(seen[i].z*255+.5f),(byte)(255-kind));sum_+=seen[i].y;
                    }
                    entry.report.texels=count;entry.report.meanOpen=(float)(sum_/Math.Max(1,count-entry.report.buried));result.tracedTexels+=count;result.buriedTexels+=entry.report.buried;
                }
                result.traceSeconds=(float)clock.Elapsed.TotalSeconds-result.layoutSeconds;
                open=Smooth(open,owner);result.covered=(float)result.tracedTexels/owner.Length;
                for(int i=0;i<owner.Length;i++)if(owner[i]<=0)open[i]=new Color32(255,255,255,0);
                var raw=new Texture2D(Resolution,Resolution,TextureFormat.RGBA32,false,true);temporary.Add(raw);raw.SetPixels32(open);File.WriteAllBytes(Path.Combine(output,ReachesName(car)),raw.EncodeToPNG());
                var atlas=Sheet(open,"Class150_"+car+"_geometric_AO_4K",result);
                File.WriteAllBytes(Path.Combine(output,atlas.name+".png"),atlas.EncodeToPNG());
                EditorUtility.CompressTexture(atlas,TextureFormat.BC7,TextureCompressionQuality.Normal);AssetDatabase.CreateAsset(atlas,Generated+"/"+atlas.name+".asset");
                // The game never reads it back, so it need not keep a second copy in memory.
                var saved=new SerializedObject(atlas);saved.FindProperty("m_IsReadable").boolValue=false;saved.ApplyModifiedPropertiesWithoutUndo();
                var mapped=new Dictionary<Material,Material>();var taken=new HashSet<string>();int serial=0;
                foreach(var entry in entries)
                {
                    AssetDatabase.CreateAsset(entry.mesh,Generated+"/AO_"+car+"_"+(serial++)+".asset");entry.filter.sharedMesh=entry.mesh;foreach(var twin in entry.twins)twin.sharedMesh=entry.mesh;
                    entry.renderer.sharedMaterials=entry.original.Select(original=>
                    {
                        if(original.GetFloat("_Mode")!=0)return original;Material converted;if(mapped.TryGetValue(original,out converted))return converted;
                        string path=ConvertedPath(car,original,taken);converted=ConvertMaterial(original,atlas,path,Eligible(original));mapped[original]=converted;return converted;
                    }).ToArray();
                    foreach(var twin in entry.twins)twin.GetComponent<MeshRenderer>().sharedMaterials=entry.renderer.sharedMaterials;
                }
                result.materialCopies=mapped.Values.Count(m=>AssetDatabase.GetAssetPath(m).StartsWith(Generated+"/AO_",StringComparison.Ordinal));
                Need(result.minimumAO<.35f&&result.maximumAO>.95f,"Shading lacks contrast between corners and open surfaces");
            }
            result.visibilityActivations=visibility.activations;result.receivers=entries.Count;result.validation="PASS";
        }
        catch(Exception error){result.error=error.ToString();Debug.LogException(error);}
        finally{Physics.queriesHitBackfaces=oldBackfaces;foreach(var item in temporary.AsEnumerable().Reverse())if(item)Object.DestroyImmediate(item);if(layoutOnly)foreach(var entry in entries)if(entry.mesh)Object.DestroyImmediate(entry.mesh);}
        result.totalSeconds=(float)clock.Elapsed.TotalSeconds;result.meshes=reports.ToArray();result.exclusions=exclusions.ToArray();Directory.CreateDirectory(output);File.WriteAllText(Path.Combine(output,"native-AO-"+car+".json"),JsonUtility.ToJson(result,true));return result;
    }
    static string ReachesName(string car){return "Class150_"+car+"_shading_reaches.png";}
    // Detail goes where the player's eye gets close.
    static float Weight(MeshFilter filter,bool cab)
    {
        string n=filter.name;if(n=="Visible passenger floor")return .12f; // Only seen from far off, through the windows.
        float value=cab?2.2f:n.Contains("Undercarriage")?.6f:new[]{"Door","Vestibule","CabRoom","CabLeft","CabRight","Passenger","GangwayEnd","CabCentreEnd","CabPartition"}.Any(n.Contains)&&!n.StartsWith("Visible")?1.4f:1;
        if(n.EndsWith("_inside",StringComparison.Ordinal))value*=.5f;
        return value*(n.StartsWith("LOD1",StringComparison.Ordinal)?.45f:n.StartsWith("LOD2",StringComparison.Ordinal)?.25f:1);
    }
    // 0 outside, 1 passenger and vestibule spaces, 2 the vestibule behind the cab,
    // the corridor and the cab itself; -1 for doors and frames, which are in both.
    static int Kind(MeshFilter filter)
    {
        string n=filter.name;
        if(n.Contains("CabRoom")||n.Contains("CabPartition")||filter.GetComponentsInParent<Transform>(true).Any(t=>t.name=="DriverCab"||t.name=="[interior LOD]"))return 2;
        if(new[]{"Interior","Vestibule","RackEnds","ToiletDoor","passenger floor"}.Any(n.Contains))return 1;
        return new[]{"Door","Passenger","GangwayEnd","CabCentreEnd"}.Any(n.Contains)?-1:0;
    }
    // The same for one point of a door or frame, in the car's own frame.
    static int Kind(Vector3 p,Vector3 n)
    {
        bool inside=p.z>10.05f?n.z<.2f&&p.z<10.27f:p.z<-10.15f?n.z>-.2f&&p.z>-10.30f:Class150DoorShapes.Skin(p.y)-Mathf.Abs(p.x)>.030f&&n.x*Mathf.Sign(p.x)<.2f;
        return !inside?0:p.z>7.70f?2:1;
    }

    // ---- rays ------------------------------------------------------------------------
    // Even cover of a half dome, weighted the way a matt surface takes light.
    static readonly Vector3[] Dome=Enumerable.Range(0,RayCount).Select(i=>{float u=(i+.5f)/RayCount,angle=i*2.39996323f,r=Mathf.Sqrt(u);return new Vector3(Mathf.Cos(angle)*r,Mathf.Sin(angle)*r,Mathf.Sqrt(1-u));}).ToArray();
    static void Aim(Vector3 point,Vector3 normal,Vector3 face,float turn,RaycastCommand[] into,int at)
    {
        var side=Vector3.Cross(normal,Mathf.Abs(normal.y)<.95f?Vector3.up:Vector3.right).normalized;var across=Vector3.Cross(normal,side);
        float angle=turn*Mathf.PI*2,co=Mathf.Cos(angle),si=Mathf.Sin(angle);var a=side*co+across*si;var b=across*co-side*si;var origin=point+face*RayBias;
        for(int i=0;i<RayCount;i++)
        {
            var d=a*Dome[i].x+b*Dome[i].y+normal*Dome[i].z;float under=Vector3.Dot(d,face);if(under<0)d-=face*(2*under);
            into[at+i]=new RaycastCommand(origin,d,Far,1<<Layer,1);
        }
    }
    // How open each point is within the three reaches, 1 for nothing in the way.
    // Less than nothing marks a point nobody can see: shut up inside a solid part,
    // or in the space behind the linings, with only the backs of faces around it. So
    // does one with many backs close by, tucked just behind the edge of another part:
    // left in, those showed as a row of dark ticks along the join.
    static void Look(Vector3[] point,Vector3[] normal,Vector3[] face,float[] turn,Vector3[] open)
    {
        int count=point.Length,per=Mathf.Min(count,(1<<20)/RayCount);var aim=new RaycastCommand[per*RayCount];var met=new RaycastHit[per*RayCount];
        for(int start=0;start<count;start+=per)
        {
            int batch=Mathf.Min(per,count-start),from=start;Parallel.For(0,batch,k=>Aim(point[from+k],normal[from+k],face[from+k],turn[from+k],aim,k*RayCount));
            Cast(aim,met,batch*RayCount);
            Parallel.For(0,batch,k=>
            {
                float near=0,middle=0,far=0;int behind=0,close=0;
                for(int i=k*RayCount,end=i+RayCount;i<end;i++)
                {
                    float d=met[i].distance;if(d<=0)continue;
                    far+=1-d/Far;if(d<Middle)middle+=1-d/Middle;if(d<Near)near+=1-d/Near;
                    if(Vector3.Dot(met[i].normal,aim[i].direction)>0){behind++;if(d<Near)close++;}
                }
                open[from+k]=behind>=RayCount-2||behind*10>=RayCount*9&&near>.4f*RayCount||close*10>=RayCount*3?-Vector3.one:new Vector3(1-near/RayCount,1-middle/RayCount,1-far/RayCount);
            });
        }
    }
    static void Cast(RaycastCommand[] aim,RaycastHit[] met,int count)
    {
        var commands=new NativeArray<RaycastCommand>(count,Allocator.TempJob,NativeArrayOptions.UninitializedMemory);var hits=new NativeArray<RaycastHit>(count,Allocator.TempJob);
        try{NativeArray<RaycastCommand>.Copy(aim,commands,count);RaycastCommand.ScheduleBatch(commands,hits,512).Complete();NativeArray<RaycastHit>.Copy(hits,met,count);}
        finally{commands.Dispose();hits.Dispose();}
    }
    // A box well away from the car, looked at from outside and from within.
    static bool TellsInsideFromOutside(List<Object> temporary)
    {
        var at=new Vector3(0,400,0);var box=GameObject.CreatePrimitive(PrimitiveType.Cube);temporary.Add(box);box.hideFlags=HideFlags.DontSave;box.layer=Layer;box.transform.position=at;
        var mesh=box.GetComponent<MeshFilter>().sharedMesh;Object.DestroyImmediate(box.GetComponent<Collider>());box.AddComponent<MeshCollider>().sharedMesh=mesh;Physics.SyncTransforms();
        var aim=new[]{new RaycastCommand(at+Vector3.up*2,Vector3.down,Far,1<<Layer,1),new RaycastCommand(at,Vector3.down,Far,1<<Layer,1)};var met=new RaycastHit[2];Cast(aim,met,2);
        return met[0].distance>0&&met[1].distance>0&&Vector3.Dot(met[0].normal,Vector3.down)<-.9f&&Vector3.Dot(met[1].normal,Vector3.down)>.9f;
    }
    static bool MatchesSingleCasts(Vector3[] point,Vector3[] normal,Vector3[] face,float[] turn)
    {
        int some=Mathf.Min(120,point.Length);var aim=new RaycastCommand[some*RayCount];var met=new RaycastHit[aim.Length];
        for(int k=0;k<some;k++){int i=(int)((long)k*point.Length/some);Aim(point[i],normal[i],face[i],turn[i],aim,k*RayCount);}
        Cast(aim,met,aim.Length);int wrong=0,struck=0;
        for(int i=0;i<aim.Length;i++)
        {
            RaycastHit hit;bool one=Physics.Raycast(aim[i].from,aim[i].direction,out hit,Far,1<<Layer,QueryTriggerInteraction.Ignore);if(one)struck++;
            if(one!=met[i].distance>0||one&&Mathf.Abs(hit.distance-met[i].distance)>.001f)wrong++;
        }
        return struck>some&&wrong*1000<aim.Length;
    }
    static float Trace(Vector3 point,Vector3 normal,int seed)
    {
        var open=new Vector3[1];Look(new[]{point},new[]{normal},new[]{normal},new[]{(seed%997)*.61803398875f%1},open);return Shade(open[0],0);
    }

    // ---- strength --------------------------------------------------------------------
    // How much each reach darkens: contact, corner, room. One row for each kind.
    internal static float[][] Weights={new[]{.60f,.90f,.45f},new[]{.60f,.80f,.55f},new[]{.65f,.75f,.30f}};
    // How open the middle of a clear wall is. A room shuts out most of what lies
    // beyond it, which is the lamps' business; only what is closer in than that
    // wall counts as shade.
    internal static float[] Clear={1,.72f,.50f};
    static float Shade(Vector3 open,int kind)
    {var w=Weights[kind];return open.x<0?0:Mathf.Pow(open.x,w[0])*Mathf.Pow(open.y,w[1])*Mathf.Pow(Mathf.Min(1,open.z/Clear[kind]),w[2]);}
    // Takes the grain off without crossing from one patch to another.
    static Color32[] Smooth(Color32[] open,int[] owner)
    {
        var smooth=(Color32[])open.Clone();
        Parallel.For(1,Resolution-1,y=>
        {
            for(int x=1;x<Resolution-1;x++)
            {
                int i=y*Resolution+x,mine=owner[i];if(mine<=0)continue;int r=open[i].r*4,g=open[i].g*4,b=open[i].b*4,weight=4;
                for(int dy=-1;dy<=1;dy++)for(int dx=-1;dx<=1;dx++)
                {
                    int n=i+dy*Resolution+dx;if(dx==0&&dy==0||owner[n]!=mine)continue;int w=dx==0||dy==0?2:1;r+=open[n].r*w;g+=open[n].g*w;b+=open[n].b*w;weight+=w;
                }
                smooth[i]=new Color32((byte)((r+weight/2)/weight),(byte)((g+weight/2)/weight),(byte)((b+weight/2)/weight),open[i].a);
            }
        });
        return smooth;
    }
    static Texture2D Sheet(Color32[] open,string name,BakeReport report)
    {
        var value=new float[open.Length];
        Parallel.For(0,open.Length,i=>{value[i]=open[i].a==0?-1:Shade(new Vector3(open[i].r/255f,open[i].g/255f,open[i].b/255f),255-open[i].a);});
        if(report!=null)
        {
            double sum=0;int count=0;report.minimumAO=1;report.maximumAO=0;
            foreach(float v in value)if(v>=0){sum+=v;count++;if(v<report.minimumAO)report.minimumAO=v;if(v>report.maximumAO)report.maximumAO=v;}
            report.meanAO=(float)(sum/Math.Max(1,count));
        }
        for(int y=0;y<64;y++)for(int x=0;x<64;x++)value[y*Resolution+x]=1;
        Fill(value);var colors=new Color32[value.Length];Parallel.For(0,value.Length,i=>{byte v=(byte)(Mathf.Clamp01(value[i])*255+.5f);colors[i]=new Color32(v,v,v,255);});
        var sheet=new Texture2D(Resolution,Resolution,TextureFormat.RGB24,true,true){name=name,wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Trilinear,anisoLevel=6};
        sheet.SetPixels32(colors);sheet.Apply(true,false);return sheet;
    }
    // Empty texels take the average of the shading round them, so the smaller
    // copies used at a distance never mix in anything foreign.
    static void Fill(float[] value)
    {
        int size=Resolution;var before=(float[])value.Clone();
        Parallel.For(1,size-1,y=>{for(int x=1;x<size-1;x++)
        {
            int i=y*size+x;if(before[i]>=0)continue;float sum=0;int count=0;for(int dy=-1;dy<=1;dy++)for(int dx=-1;dx<=1;dx++){float v=before[i+dy*size+dx];if(v>=0){sum+=v;count++;}}
            if(count>0)value[i]=sum/count;
        }});
        var levels=new List<float[]>{value};
        for(int s=size/2;s>=1;s/=2)
        {
            var fine=levels[levels.Count-1];var coarse=new float[s*s];int half=s;
            Parallel.For(0,half,y=>{for(int x=0;x<half;x++)
            {
                float sum=0;int count=0;for(int k=0;k<4;k++){float v=fine[(y*2+k/2)*half*2+x*2+k%2];if(v>=0){sum+=v;count++;}}
                coarse[y*half+x]=count>0?sum/count:-1;
            }});
            levels.Add(coarse);
        }
        for(int l=levels.Count-2;l>=0;l--)
        {
            var fine=levels[l];var coarse=levels[l+1];int s=size>>l;
            Parallel.For(0,s,y=>{for(int x=0;x<s;x++)if(fine[y*s+x]<0)fine[y*s+x]=coarse[y/2*(s/2)+x/2];});
        }
    }
    // Puts another strength on preview copies of the cars, from the reaches a bake
    // wrote out. Nothing is saved. A line of the list reads:
    //   name  three weights outside  three inside  three in the cab  strength  direct  [clear inside  clear in the cab]
    // strength is how much shading fills in from the sky and lamps' bounce; direct
    // is how much of it falls on lit surfaces too, from 0 to 1.
    internal static string Dress(GameObject[] cars,string folder,string line,List<Object> cleanup)
    {
        var word=line.Split(new[]{' ','\t'},StringSplitOptions.RemoveEmptyEntries);var n=word.Skip(1).Select(s=>float.Parse(s,System.Globalization.CultureInfo.InvariantCulture)).ToArray();Need(n.Length==11||n.Length==13,"A look needs a name and 11 or 13 numbers: "+line);
        var old=Weights;var oldClear=Clear;if(n.Length==13)Clear=new[]{1,n[11],n[12]};Weights=new[]{n.Take(3).ToArray(),n.Skip(3).Take(3).ToArray(),n.Skip(6).Take(3).ToArray()};
        try
        {
            for(int i=0;i<2;i++)
            {
                var raw=new Texture2D(2,2,TextureFormat.RGBA32,false,true);raw.LoadImage(File.ReadAllBytes(Path.Combine(folder,ReachesName("ab"[i].ToString()))));var sheet=Sheet(raw.GetPixels32(),"look",null);Object.DestroyImmediate(raw);cleanup.Add(sheet);
                Texture2D lit=sheet;if(n[10]<1){var p=sheet.GetPixels32();float d=n[10];for(int k=0;k<p.Length;k++){byte v=(byte)(255-(255-p[k].r)*d+.5f);p[k]=new Color32(v,v,v,255);}lit=new Texture2D(Resolution,Resolution,TextureFormat.RGB24,true,true){wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Trilinear,anisoLevel=6};lit.SetPixels32(p);lit.Apply(true,false);cleanup.Add(lit);}
                var dressed=new Dictionary<Material,Material>();
                foreach(var renderer in cars[i].GetComponentsInChildren<Renderer>(true))renderer.sharedMaterials=renderer.sharedMaterials.Select(m=>
                {
                    if(!m||!m.HasProperty("_OcclusionMap")||!m.GetTexture("_OcclusionMap"))return m;Material copy;if(dressed.TryGetValue(m,out copy))return copy;
                    copy=new Material(m);cleanup.Add(copy);copy.SetTexture("_OcclusionMap",sheet);copy.SetTexture("_MainTex",lit);copy.SetFloat("_OcclusionStrength",n[9]);dressed[m]=copy;return copy;
                }).ToArray();
            }
        }
        finally{Weights=old;Clear=oldClear;}
        return word[0];
    }
    [StructLayout(LayoutKind.Explicit)] struct FloatBits{[FieldOffset(0)]public float value;[FieldOffset(0)]public int bits;}
    struct CornerKey:IEquatable<CornerKey>
    {
        public int source,u,v;
        public bool Equals(CornerKey other){return source==other.source&&u==other.u&&v==other.v;}
        public override bool Equals(object value){return value is CornerKey&&Equals((CornerKey)value);}
        public override int GetHashCode(){unchecked{return ((source*397)^u)*397^v;}}
    }
    // GeneratePerTriangleUV leaves the source untouched. Rebuild only seam
    // indexing, copying every source attribute by its original vertex ID. Native
    // GenerateSecondaryUVSet was measured to weld/renormalize tiny differences.
    public static Mesh CreatePreservedUvMesh(Mesh source,string name)
    {
        Class150AOUVValidation.Report ignored;return CreatePreservedUvMesh(source,name,null,out ignored);
    }
    public static Mesh CreatePreservedUvMesh(Mesh source,string name,bool[] receives,out Class150AOUVValidation.Report validation)
    {return CreatePreservedUvMesh(source,name,receives,null,out validation);}
    public static Mesh CreatePreservedUvMesh(Mesh source,string name,bool[] receives,Vector2[] suppliedPacked,out Class150AOUVValidation.Report validation)
    {return CreatePreservedUvMesh(source,name,receives,suppliedPacked,Matrix4x4.identity,out validation);}
    public static Mesh CreatePreservedUvMesh(Mesh source,string name,bool[] receives,Vector2[] suppliedPacked,Matrix4x4 physicalMatrix,out Class150AOUVValidation.Report validation)
    {
        string before=GeometryHash(source);UnwrapParam settings;UnwrapParam.SetDefaults(out settings);settings.packMargin=.008f;settings.hardAngle=1;settings.angleError=.01f;settings.areaError=.01f;
        var packed=suppliedPacked??Unwrapping.GeneratePerTriangleUV(source,settings);
        bool[] neutral=null;validation=receives==null?null:Class150AOUVValidation.Inspect(source,packed,receives,physicalMatrix,out neutral);
        Need(before==GeometryHash(source),"Native per-triangle UV generation mutated source attributes");
        Need(packed.Length==source.triangles.Length,"Native per-triangle AO UV count mismatch");
        var positions=source.vertices;var normals=source.normals;var tangents=source.tangents;var colors=source.colors;
        var originalUV=new List<Vector4>[8];var uv=new List<Vector4>[8];
        for(int channel=0;channel<8;channel++){originalUV[channel]=new List<Vector4>();source.GetUVs(channel,originalUV[channel]);uv[channel]=new List<Vector4>();}
        Need(normals.Length==positions.Length&&originalUV[0].Count==positions.Length,"Missing source normals/albedo UVs");
        var p=new List<Vector3>();var n=new List<Vector3>();var t=new List<Vector4>();var c=new List<Color>();var ao=new List<Vector2>();
        var cache=new Dictionary<CornerKey,int>();var slots=new List<int[]>();int cursor=0;
        for(int sub=0;sub<source.subMeshCount;sub++)
        {
            var triangles=source.GetTriangles(sub);var output=new int[triangles.Length];
            for(int corner=0;corner<triangles.Length;corner++,cursor++)
            {
                int old=triangles[corner];var q=neutral!=null&&neutral[cursor/3]?new Vector2(-1,-1):packed[cursor];var key=new CornerKey{source=old,u=new FloatBits{value=q.x}.bits,v=new FloatBits{value=q.y}.bits};int index;
                if(!cache.TryGetValue(key,out index))
                {
                    index=p.Count;cache[key]=index;p.Add(positions[old]);n.Add(normals[old]);ao.Add(q);
                    if(tangents.Length==positions.Length)t.Add(tangents[old]);if(colors.Length==positions.Length)c.Add(colors[old]);
                    for(int channel=0;channel<8;channel++)if(originalUV[channel].Count==positions.Length)uv[channel].Add(originalUV[channel][old]);
                }
                output[corner]=index;
            }
            slots.Add(output);
        }
        var mesh=new Mesh{name=name,indexFormat=p.Count>65535?IndexFormat.UInt32:IndexFormat.UInt16};
        mesh.SetVertices(p);mesh.SetNormals(n);if(t.Count==p.Count)mesh.SetTangents(t);if(c.Count==p.Count)mesh.SetColors(c);
        for(int channel=0;channel<8;channel++)if(uv[channel].Count==p.Count)mesh.SetUVs(channel,uv[channel]);
        mesh.uv2=ao.ToArray();mesh.subMeshCount=slots.Count;for(int sub=0;sub<slots.Count;sub++)mesh.SetTriangles(slots[sub],sub,false);mesh.RecalculateBounds();
        Need(before==GeometryHash(mesh),"AO indexed reconstruction changed source corners/normals/albedo UV");return mesh;
    }
    static string Level(string name){return name.StartsWith("LOD",StringComparison.Ordinal)&&name.Length>5?name.Substring(5):name;}
    static string GeometryHash(Mesh mesh,bool originalInUV1=false)
    {
        // Unwrap may duplicate seam vertices; triangle positions/normals and
        // original albedo UV values must remain in the exact original order.
        using(var stream=new MemoryStream())using(var writer=new BinaryWriter(stream))
        {
            var p=mesh.vertices;var n=mesh.normals;var uv=originalInUV1?mesh.uv2:mesh.uv;
            for(int sub=0;sub<mesh.subMeshCount;sub++)foreach(int index in mesh.GetTriangles(sub))
            {foreach(float value in new[]{p[index].x,p[index].y,p[index].z,n[index].x,n[index].y,n[index].z,uv[index].x,uv[index].y})writer.Write(value);}
            writer.Flush();using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(stream.ToArray()));
        }
    }
}
