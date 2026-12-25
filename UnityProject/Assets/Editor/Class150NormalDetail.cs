using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

// Editor-only, explicitly selected native Standard detail normals. AO stays UV0;
// these maps follow the existing tiled paint UV1 and its unchanged detail ST.
public static class Class150NormalDetail
{
    const string Folder="Assets/Class150/Art/NormalDetail";
    const string Generated="Assets/Class150/Generated";
    public const float PaintStrength=.10f,FabricStrength=.20f;
    static readonly Dictionary<string,Texture2D> Maps=new Dictionary<string,Texture2D>();
    public static string Family(string name)
    {
        if(name=="dvrt_class150_a_desk_finish"||name=="dvrt_class150_b_desk_finish")return "paint";
        if(name=="dvrt_class150_a_seat_fabric"||name=="dvrt_class150_b_seat_fabric")return "fabric";
        return null;
    }
    public static string MapPath(string family){return Folder+"/Class150_"+family+"_detail_normal.png";}
    public static float Strength(string family){return family=="paint"?PaintStrength:FabricStrength;}
    public static void Prepare()
    {
        Maps.Clear();if(!AssetDatabase.IsValidFolder(Folder))AssetDatabase.CreateFolder("Assets/Class150/Art","NormalDetail");
        foreach(string family in new[]{"paint","fabric"})
        {
            const int size=1024;var height=new float[size*size];int[] grainU={213,117,-193,281,59,-137,241,-79},grainV={47,251,173,-83,-263,229,151,-293};
            for(int y=0;y<size;y++)for(int x=0;x<size;x++)
            {
                float u=(x+.5f)/size,v=(y+.5f)/size,h=0;
                if(family=="paint")
                {
                    // Periodic band-limited isotropic finish grain, no colour
                    // or geometry changes and no invented dents or panel seams.
                    for(int k=0;k<grainU.Length;k++)h+=Mathf.Sin(2*Mathf.PI*(grainU[k]*u+grainV[k]*v)+k*.713f)/(1+k*.13f);
                }
                else
                {
                    // A fine interlaced yarn profile. Existing seat paint UV/ST
                    // gives about2mm yarn spacing; mips remove distant weave.
                    float a=2*Mathf.PI*256*u,b=2*Mathf.PI*256*v;
                    h=.65f*Mathf.Cos(a)+.43f*Mathf.Cos(b)+.17f*Mathf.Sin(a*.5f)*Mathf.Sin(b*.5f);
                }
                height[y*size+x]=h;
            }
            double squared=0;var dx=new float[height.Length];var dy=new float[height.Length];
            for(int y=0;y<size;y++)for(int x=0;x<size;x++)
            {int i=y*size+x;dx[i]=(height[y*size+(x+1)%size]-height[y*size+(x+size-1)%size])*.5f;dy[i]=(height[((y+1)%size)*size+x]-height[((y+size-1)%size)*size+x])*.5f;squared+=dx[i]*dx[i]+dy[i]*dy[i];}
            float gain=(family=="paint"?.12f:.35f)/(float)Math.Sqrt(squared/height.Length);var pixels=new Color32[height.Length];
            for(int i=0;i<pixels.Length;i++){var n=new Vector3(-dx[i]*gain,-dy[i]*gain,1).normalized;pixels[i]=new Color(n.x*.5f+.5f,n.y*.5f+.5f,n.z*.5f+.5f,1);}
            Maps[family]=ImportNormal(MapPath(family),size,pixels);
        }
    }
    public static Texture2D ImportNormal(string path,int size,Color32[] pixels)
    {
        var temp=new Texture2D(size,size,TextureFormat.RGBA32,false,true);temp.SetPixels32(pixels);temp.Apply(false,false);var bytes=temp.EncodeToPNG();Object.DestroyImmediate(temp);
        if(!File.Exists(path)||!File.ReadAllBytes(path).SequenceEqual(bytes))File.WriteAllBytes(path,bytes);
        AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
        var importer=(TextureImporter)AssetImporter.GetAtPath(path);importer.textureType=TextureImporterType.NormalMap;importer.convertToNormalmap=false;importer.sRGBTexture=false;importer.mipmapEnabled=true;importer.isReadable=true;importer.wrapMode=TextureWrapMode.Repeat;importer.filterMode=FilterMode.Trilinear;importer.anisoLevel=4;importer.maxTextureSize=1024;importer.npotScale=TextureImporterNPOTScale.None;importer.textureCompression=TextureImporterCompression.CompressedHQ;importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }
    public static void Configure(Material material)
    {
        string family=Family(material.name);if(family==null)return;
        Texture2D map;if(!Maps.TryGetValue(family,out map))throw new InvalidOperationException("Normal detail Prepare was not run");
        material.SetTexture("_DetailNormalMap",map);material.SetFloat("_DetailNormalMapScale",Strength(family));material.SetFloat("_BumpScale",0);material.SetFloat("_UVSec",0);material.EnableKeyword("_NORMALMAP");
    }
    // The AO extra-map gate only permits these managed maps on these four
    // finishes. Unknown detail/base normals and all other extra maps still fail.
    public static bool Managed(Material material)
    {
        string family=Family(material.name);if(family==null)return false;
        var map=material.GetTexture("_DetailNormalMap");if(!map||AssetDatabase.GetAssetPath(map)!=MapPath(family))return false;
        var importer=AssetImporter.GetAtPath(MapPath(family)) as TextureImporter;
        return importer&&importer.textureType==TextureImporterType.NormalMap&&!importer.sRGBTexture&&material.IsKeywordEnabled("_NORMALMAP")&&Mathf.Abs(material.GetFloat("_DetailNormalMapScale")-Strength(family))<1e-7f&&material.GetFloat("_BumpScale")==0&&material.GetFloat("_UVSec")==0;
    }
    public static void PrepareMesh(MeshFilter filter,Material[] materials)
    {
        if(!materials.Any(m=>m&&Managed(m)))return;
        var old=filter.sharedMesh;var copy=Object.Instantiate(old);copy.name=old.name+"_paint_tangents";
        var p=copy.vertices;var n=copy.normals;var uv=copy.uv;var triangles=copy.triangles;
        if(n.Length!=p.Length||uv.Length!=p.Length)throw new InvalidOperationException("Missing paint coordinates for detail normal "+filter.name);
        // This is deliberately BEFORE AO remapping, while UV0 is still paint.
        // Unity's native generator changes only tangent data; geometry/normals stay exact.
        copy.RecalculateTangents();
        if(!copy.vertices.SequenceEqual(p)||!copy.normals.SequenceEqual(n)||!copy.uv.SequenceEqual(uv)||!copy.triangles.SequenceEqual(triangles))throw new InvalidOperationException("Tangent generation mutated geometry "+filter.name);
        CheckBasis(copy,0,materials.Select(m=>m&&Managed(m)).ToArray());
        AssetDatabase.CreateAsset(copy,Generated+"/"+Guid.NewGuid().ToString("N")+"_paint_tangents.asset");filter.sharedMesh=copy;
    }
    public static Vector4[] FromPaintUV(Mesh mesh,int channel)
    {
        var scratch=Object.Instantiate(mesh);scratch.hideFlags=HideFlags.DontSave;
        try{var uv=new List<Vector2>();scratch.GetUVs(channel,uv);if(uv.Count!=scratch.vertexCount)throw new InvalidOperationException("Missing normal paint UV channel");scratch.SetUVs(0,uv);scratch.RecalculateTangents();return scratch.tangents;}
        finally{Object.DestroyImmediate(scratch);}
    }
    // grained: which slots carry the fine-grain map; nothing else reads tangents.
    public static void CheckBasis(Mesh mesh,int channel,bool[] grained,bool curved=false)
    {
        var p=mesh.vertices;var n=mesh.normals;var t=mesh.tangents;var uv=new List<Vector2>();mesh.GetUVs(channel,uv);
        if(t.Length!=p.Length||n.Length!=p.Length||uv.Count!=p.Length)throw new InvalidOperationException("Normal basis channel missing "+mesh.name);
        for(int i=0;i<t.Length;i++){var tangent=new Vector3(t[i].x,t[i].y,t[i].z);if(float.IsNaN(tangent.x)||Mathf.Abs(tangent.magnitude-1)>.002f||Mathf.Abs(Vector3.Dot(tangent,n[i]))>.002f||Mathf.Abs(Mathf.Abs(t[i].w)-1)>.001f)throw new InvalidOperationException("Invalid normal tangent "+mesh.name);}
        // Where cushions and bevels curve, a shared corner averages its faces.
        float follow=curved||mesh.name.Contains(Class150Kit.ClosedSuffix)?.95f:.995f;
        if(grained.Length!=mesh.subMeshCount||!grained.Any(g=>g))throw new InvalidOperationException("No grained slot on "+mesh.name);
        var triangles=Enumerable.Range(0,mesh.subMeshCount).Where(s=>grained[s]).SelectMany(s=>mesh.GetTriangles(s)).ToArray();
        for(int j=0;j<triangles.Length;j+=3)
        {
            int a=triangles[j],b=triangles[j+1],c=triangles[j+2];var e=p[b]-p[a];var f=p[c]-p[a];var u=uv[b]-uv[a];var v=uv[c]-uv[a];float det=u.x*v.y-u.y*v.x;
            if(Mathf.Abs(det)<1e-12f||Vector3.Cross(e,f).sqrMagnitude<1e-16f)continue;
            var derivative=(e*v.y-f*u.y)/det;var bitangent=(f*u.x-e*v.x)/det;
            foreach(int i in new[]{a,b,c})
            {
                var projected=(derivative-n[i]*Vector3.Dot(n[i],derivative)).normalized;var tangent=new Vector3(t[i].x,t[i].y,t[i].z);
                if(Vector3.Dot(projected,tangent)<follow||Mathf.Sign(Vector3.Dot(Vector3.Cross(n[i],tangent),bitangent))!=Mathf.Sign(t[i].w))throw new InvalidOperationException("Tangent does not follow paint UV "+mesh.name);
            }
        }
    }
    public static void CheckSavedPair(string output)
    {
        int meshes=0,materials=0;var names=new HashSet<string>();
        foreach(string letter in new[]{"a","b"})foreach(string kind in new[]{"template","interior"})
        {
            string path="Assets/_CCL_CARS/Class 150 "+letter.ToUpperInvariant()+"/dvrt_class150_"+letter+"_"+kind+".prefab";var root=PrefabUtility.LoadPrefabContents(path);
            try{foreach(var f in root.GetComponentsInChildren<MeshFilter>(true)){var renderer=f.GetComponent<MeshRenderer>();if(!renderer||!renderer.sharedMaterials.Any(m=>m&&m.GetTexture("_DetailNormalMap")))continue;CheckBasis(f.sharedMesh,1,renderer.sharedMaterials.Select(m=>m&&m.GetTexture("_DetailNormalMap")).ToArray(),true);meshes++;foreach(var m in renderer.sharedMaterials.Where(m=>m&&m.GetTexture("_DetailNormalMap"))){if(!m.IsKeywordEnabled("_NORMALMAP")||!m.IsKeywordEnabled("_DETAIL_MULX2")||m.GetFloat("_UVSec")!=1||m.GetTexture("_BumpMap"))throw new InvalidOperationException("Final native detail normal wiring failed");names.Add(AssetDatabase.GetAssetPath(m));}}}
            finally{PrefabUtility.UnloadPrefabContents(root);}
        }
        // Desk, console and seat in each cab: all curved parts, whose names the bake replaced.
        materials=names.Count;if(meshes!=6||materials!=4)throw new InvalidOperationException("Unexpected selected normal coverage "+meshes+"/"+materials);
        File.WriteAllText(Path.Combine(output,"native-detail-normal-data.json"),"{\"validation\":\"PASS\",\"meshes\":"+meshes+",\"materials\":"+materials+",\"aoUV\":0,\"normalPaintUV\":1,\"method\":\"Unity Mesh.RecalculateTangents on original paint UV0 before AO; per-triangle derivative and handedness verified on retained UV1 after AO. Geometric normals preserved.\"}");
    }
    public static void ValidateSavedStandalone()
    {
        try{string output=Environment.GetEnvironmentVariable("CLASS150_NORMAL_DATA_OUT");Directory.CreateDirectory(output);CheckSavedPair(output);UnityEditor.EditorApplication.Exit(0);}
        catch(Exception error){Debug.LogException(error);UnityEditor.EditorApplication.Exit(1);}
    }
}
