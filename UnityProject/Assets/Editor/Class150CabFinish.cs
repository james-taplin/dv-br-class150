using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using CCL.Types.Proxies.Indicators;

public static class Class150CabFinish
{
    static void Surface(Material material,string map,float smoothness)
    {
        var path="Assets/Class150/Art/CabFinish/"+map+".png";
        var importer=(TextureImporter)AssetImporter.GetAtPath(path);
        if(importer==null)throw new InvalidOperationException(path);
        if(importer.anisoLevel!=8||importer.textureCompression!=TextureImporterCompression.CompressedHQ){
            importer.maxTextureSize=2048;importer.mipmapEnabled=true;importer.anisoLevel=8;
            importer.filterMode=FilterMode.Trilinear;importer.textureCompression=TextureImporterCompression.CompressedHQ;
            importer.SaveAndReimport();
        }
        var texture=AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if(texture.width!=2048||texture.height!=2048)throw new InvalidOperationException(map);
        material.mainTexture=texture;material.mainTextureScale=Vector2.one;
        material.color=Color.white;material.SetFloat("_Glossiness",smoothness);
        EditorUtility.SetDirty(material);
    }

    // Desk paint and seat cloth are made per car: their relief maps go by name.
    public static Material Finish(string id,string name)
    {
        if(name=="DeskPaint")return Class150SurfaceMaterials.Finish(id+"_desk_finish",new Color(.73f,.785f,.82f),.34f,0);
        if(name!="SeatCloth")return Class150Rebuild.Finish(name);
        var cloth=Class150SurfaceMaterials.Finish(id+"_seat_fabric",Color.white,.07f,3);
        if(!cloth.mainTexture||cloth.mainTexture.name!="Check")Surface(cloth,"Check",.07f);
        return cloth;
    }
    // Far enough away, neither the relief nor the check can be made out.
    public static Material Plain(string name)
    {return Class150Rebuild.Finish(name=="DeskPaint"?"CabGrey":name=="SeatCloth"?"FarCloth":name);}

    public static void Plaques(Transform fit)
    {
        var labels=new GameObject("DH4 control plaques").transform;
        labels.SetParent(fit,false);
        void Label(string key,Vector3 point,Quaternion rotation){
            string id="car/"+key;
            if(!LabelLocalizer.DefaultOptions.Contains(id))throw new InvalidOperationException(id);
            var t=new GameObject(key).transform;t.SetParent(labels,false);
            t.localPosition=point+rotation*Vector3.back*.0016f;t.localRotation=rotation;
            var l=t.gameObject.AddComponent<LabelLocalizer>();l.key=id;l.ModelType=LabelModelType.Flush;
        }
        void Top(string key,float x,float z){
            Label(key,new Vector3(x,Class150CabShapes.DeskTop,z),Quaternion.Euler(90,0,0));
        }
        Top("train_brake",.67f,9.602f);Top("ind_brake",.94f,9.589f);
        Top("horn",.82f,9.611f);Top("reverser",1.09f,9.569f);
        Top("throttle",1.09f,9.738f);Top("dyn_brake",1.004f,9.728f);
        Top("wiper",.53f,9.793f);Top("bell",.70f,9.8f);Top("sander",.87f,9.793f);
        string[] lights={"cab_lights","headlights_front","headlights_rear"};
        for(int i=0;i<3;i++)Label(lights[i],new Vector3(.580f+i*.17f,Class150CabShapes.SwitchLabelY,Class150CabShapes.StripZ),Quaternion.identity);
        var right=Quaternion.Euler(0,90,0);var left=Quaternion.Euler(0,-90,0);
        Label("starter",new Vector3(Class150CabShapes.StartPlate,2.825f,8.99f),right);
        Label("fuel_cutoff",new Vector3(Class150CabShapes.StartPlate,2.605f,8.99f),right);
        Label("br_electrics",new Vector3(Class150CabShapes.CorridorPlate,2.865f,9.1f),left);
        Label("br_starter",new Vector3(Class150CabShapes.CorridorPlate,2.645f,9.1f),left);
        Label("brake_cutout",new Vector3(Class150CabShapes.CorridorPlate,1.68f,9.26f),left);
        string[] meters={"temp","turbine_rpm","fuel","oil","sand"};
        float[] xs={.5925f,.715f,.8325f,.9425f,1.0525f};
        for(int i=0;i<xs.Length;i++)Label(meters[i],Class150CabShapes.Face.At(xs[i],-.133f,0),Quaternion.Euler(Class150CabShapes.ConsoleTilt,0,0));
    }
}
