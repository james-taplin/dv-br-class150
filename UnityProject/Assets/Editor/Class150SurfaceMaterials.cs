using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

// Editor-only material authoring: generated reference surfaces are resampled to
// explicit 2048px mipmapped tiles and shared by both cars. Native gauge atlases
// and the existing exterior brand/caution artwork are never replaced.
public static class Class150SurfaceMaterials
{
    const string Generated="Assets/Class150/Generated";
    const string Source="Assets/Class150/Art/Textures/Test5/";
    static readonly Dictionary<string,Texture2D> Tiles=new Dictionary<string,Texture2D>();
    [Serializable] public class TileRecord {public string name,source;public int sourceWidth,sourceHeight,width,height;}
    [Serializable] public class Report {public TileRecord[] tiles;public string method;}
    public static void Prepare()
    {
        Class150NormalDetail.Prepare();
        Tiles.Clear();var records=new List<TileRecord>();
        foreach(var pair in new[]{new[]{"paint","paint-grey-2k.png"},new[]{"fabric","moquette-teal-2k.png"},new[]{"floor","floor-charcoal-2k.png"}})
        {
            string path=Source+pair[1];AssetDatabase.ImportAsset(path);
            var importer=(TextureImporter)AssetImporter.GetAtPath(path);
            importer.isReadable=true;importer.npotScale=TextureImporterNPOTScale.None;importer.maxTextureSize=2048;importer.textureCompression=TextureImporterCompression.Uncompressed;importer.SaveAndReimport();
            var source=AssetDatabase.LoadAssetAtPath<Texture2D>(path);if(!source)throw new InvalidOperationException("Missing authored surface "+path);
            var texture=new Texture2D(2048,2048,TextureFormat.RGB24,true,false);texture.name="DVRT_"+pair[0]+"_2K";
            var pixels=new Color32[2048*2048];
            for(int y=0;y<2048;y++)for(int x=0;x<2048;x++)
            {
                float u=(x+.5f)/2048,v=(y+.5f)/2048;
                // A small symmetric edge blend makes a repeat independent of
                // the generated source's exact boundary, without drawing seams.
                float edgeX=Mathf.SmoothStep(0,1,Mathf.Abs(u-.5f)*2);edgeX*=edgeX*edgeX*edgeX;
                float edgeY=Mathf.SmoothStep(0,1,Mathf.Abs(v-.5f)*2);edgeY*=edgeY*edgeY*edgeY;
                var a=source.GetPixelBilinear(u,v);var b=source.GetPixelBilinear(1-u,v);
                var c=source.GetPixelBilinear(u,1-v);var d=source.GetPixelBilinear(1-u,1-v);
                pixels[y*2048+x]=Color.Lerp(Color.Lerp(a,b,edgeX*.5f),Color.Lerp(c,d,edgeX*.5f),edgeY*.5f);
            }
            texture.SetPixels32(pixels);texture.Apply(true,false);texture.wrapMode=TextureWrapMode.Repeat;texture.filterMode=FilterMode.Trilinear;texture.anisoLevel=4;
            // Keep the authored 2K result available for subsequent source work.
            File.WriteAllBytes(Path.Combine(Application.dataPath,"Class150/Generated/"+texture.name+".png"),texture.EncodeToPNG());
            texture.Compress(true);texture.Apply(false,false);AssetDatabase.CreateAsset(texture,Generated+"/"+texture.name+".asset");Tiles[pair[0]]=texture;
            records.Add(new TileRecord{name=texture.name,source=pair[1],sourceWidth=source.width,sourceHeight=source.height,width=texture.width,height=texture.height});
        }
        string output=Environment.GetEnvironmentVariable("CLASS150_BUILD_OUT");
        if(!string.IsNullOrEmpty(output))File.WriteAllText(Path.Combine(output,"surface-textures.json"),JsonUtility.ToJson(new Report{tiles=records.ToArray(),method="Built-in imagegen albedo references; periodic boundary blend and bilinear resampling to2048px, RGB/DXT compression, mipmapped/repeating. Resampling does not create additional source detail."},true));
    }
    public static Material Finish(string name,Color tint,float smoothness,int pattern)
    {
        string path=Generated+"/"+name+".mat";var old=AssetDatabase.LoadAssetAtPath<Material>(path);if(old)return old;
        var mat=new Material(Shader.Find("Standard"));mat.name=name;mat.color=tint;mat.SetFloat("_Glossiness",smoothness);
        mat.mainTexture=Tiles[pattern==3?"fabric":pattern==2?"floor":"paint"];
        mat.mainTextureScale=pattern==3?new Vector2(2,2):Vector2.one;
        Class150NormalDetail.Configure(mat);
        AssetDatabase.CreateAsset(mat,path);return mat;
    }
    public const string WiperBladeName="Class150_WiperBladeRubber";

    public static Material WiperBlade()
    {
        string path=Generated+"/"+WiperBladeName+".mat";
        var existing=AssetDatabase.LoadAssetAtPath<Material>(path);if(existing)return existing;
        var material=new Material(Shader.Find("Standard")){name=WiperBladeName,color=new Color(.040f,.044f,.046f,1f)};
        material.SetFloat("_Metallic",0);
        material.SetFloat("_Glossiness",.18f);
        AssetDatabase.CreateAsset(material,path);
        return material;
    }

    public static Material NativeGlassPreview()
    {
        const string name="Class150_NativeGlassPreview";
        string path=Generated+"/"+name+".mat";
        var existing=AssetDatabase.LoadAssetAtPath<Material>(path);if(existing)return existing;
        var material=new Material(Shader.Find("Standard")){name=name,color=new Color(.22f,.22f,.20f,20f/255f)};
        material.SetFloat("_Mode",3);
        material.SetFloat("_SrcBlend",(float)UnityEngine.Rendering.BlendMode.One);
        material.SetFloat("_DstBlend",(float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        material.SetFloat("_ZWrite",0);
        material.SetFloat("_Glossiness",.35f);
        material.SetOverrideTag("RenderType","Transparent");
        material.EnableKeyword("_ALPHAPREMULTIPLY_ON");
        material.renderQueue=3000;
        AssetDatabase.CreateAsset(material,path);
        return material;
    }

    public static Material SealRubber()
    {
        string path=Generated+"/Class150_SealRubber.mat";var old=AssetDatabase.LoadAssetAtPath<Material>(path);if(old)return old;
        var mat=new Material(Shader.Find("Standard"));mat.name="Class150_SealRubber";mat.color=new Color(.055f,.060f,.062f,1);
        mat.SetFloat("_Metallic",0);mat.SetFloat("_Glossiness",.20f);AssetDatabase.CreateAsset(mat,path);return mat;
    }
    public static void ConfigureSource(Material mat)
    {
        if(mat.mainTexture||mat.renderQueue>=2450)return; // Original decals and glass.
        string name=mat.name;mat.mainTexture=Tiles["paint"];
        mat.SetFloat("_Glossiness",Mathf.Min(mat.GetFloat("_Glossiness"),.38f));
        // Pale laminate walls and a lighter ceiling. At .92 they were mid-grey.
        if(name=="Wall"||name=="Material")
        {mat.color=name=="Wall"?new Color(1.28f,1.27f,1.225f):new Color(1.34f,1.335f,1.31f);mat.SetFloat("_Glossiness",.16f);}
        else if(name=="Cream"||name=="White"||name=="Emergency White")
        {mat.color=new Color(.92f,.91f,.88f);mat.SetFloat("_Glossiness",.14f);}
        else if(name=="Light Floor"||name=="Dark Floor")
        {mat.mainTexture=Tiles["floor"];mat.color=name=="Light Floor"?new Color(.96f,.98f,1f):new Color(.63f,.67f,.69f);mat.SetFloat("_Glossiness",.12f);}
        else if(name=="Seat Blue"||name=="blue")
        {mat.mainTexture=Tiles["fabric"];mat.color=Color.white;mat.mainTextureScale=new Vector2(2,2);mat.SetFloat("_Glossiness",.07f);}
        else if(name=="Seat Accent")
        {mat.mainTexture=Tiles["fabric"];mat.color=new Color(1.5f,.33f,.29f);mat.mainTextureScale=new Vector2(2,2);mat.SetFloat("_Glossiness",.07f);}
        else if(name.StartsWith("Button Silver")||name.StartsWith("Silver Gold")||name=="Reflector")
        {mat.color=new Color(1.06f,1.08f,1.10f);mat.SetFloat("_Glossiness",.35f);}
        // The paint tile averages about .52 sRGB. Retain a light body albedo,
        // without the previous boost to .78 before ambient/direct lighting.
        else if(name=="Body") {mat.color=new Color(1.34f,1.35f,1.36f);mat.SetFloat("_Glossiness",.25f);}
        else if(name=="Body Red"||name=="Red")mat.color=new Color(1.45f,.045f,.035f);
        else if(name=="Front Yellow")mat.color=new Color(1.51f,.98f,.265f);
        else if(name=="Orange"||name=="Orange.001"||name=="Dark Yellow")mat.color*=1.65f;
        else if(name=="Roof Black"||name.StartsWith("Roof Black.")) {mat.color=new Color(.19f,.21f,.22f);mat.SetFloat("_Glossiness",.13f);}
        else if(name=="Body Grey")mat.color=new Color(.24f,.27f,.29f);
        // The engine casings under the floor came in metallic purple.
        else if(name=="Metallic Purple")mat.color=new Color(.40f,.41f,.42f);
        else if(name=="Black Plastic"||name.StartsWith("Black Plastic."))mat.color=new Color(.16f,.17f,.175f);
        EditorUtility.SetDirty(mat);
    }
    public static void MapBoxUV(Transform part,Vector3 size)
    {
        var filter=part.GetComponent<MeshFilter>();var mesh=UnityEngine.Object.Instantiate(filter.sharedMesh);mesh.name=part.name+"_metre_uv";
        var p=mesh.vertices;var n=mesh.normals;var uv=new Vector2[p.Length];
        for(int i=0;i<p.Length;i++)
        {
            var v=Vector3.Scale(p[i],size);var normal=n[i];
            uv[i]=Mathf.Abs(normal.y)>.5f?new Vector2(v.x,v.z):Mathf.Abs(normal.x)>.5f?new Vector2(v.z,v.y):new Vector2(v.x,v.y);
        }
        mesh.uv=uv;mesh.RecalculateTangents();AssetDatabase.CreateAsset(mesh,Generated+"/"+Guid.NewGuid().ToString("N")+"_finish_uv.asset");filter.sharedMesh=mesh;
    }
}
