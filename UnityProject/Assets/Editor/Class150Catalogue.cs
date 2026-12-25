using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CCL.Types;
using CCL.Types.Catalog;
using CCL.Types.Catalog.Diagram;
using DVLangHelper.Data;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

// Native CCL catalogue data and original icons only; no custom runtime/UI.
public static class Class150Catalogue
{
    const string Generated="Assets/Class150/Generated";
    const string Prefix="ccl/dvrt_class150/catalog/";
    // One line per slot, worded as the game words its own. A native key is reused
    // where the game already says the same thing, so it is translated for free.
    public struct Tech{public TechIcon Icon;public string Words,Native;public Tech(TechIcon icon,string words,string native){Icon=icon;Words=words;Native=native;}}
    public static readonly Tech[] Techs={
        new Tech(TechIcon.InternalCombustionEngine,"I6 Diesel Turbocharged",null),
        new Tech(TechIcon.HydraulicTransmission,"Torque Converter, Fluid Coupling",null),
        new Tech(TechIcon.CompressedAirBrakeSystem,null,"vc/techdesc/air_brake/selflap"),
        new Tech(TechIcon.DynamicBrakeSystem,null,"vc/techdesc/dynamic_brake/dh4"),
        new Tech(TechIcon.ClosedCab,"Frontal Out-Facing",null),
        new Tech(TechIcon.PassengerCompartment,"Seats, Pneumatic Doors",null),
        new Tech(TechIcon.ExternalControlInterface,null,"vc/techdesc/additional_control_interface/de6")
    };
    // Figures are for the complete two-car set and use the scale of the game's own
    // pages; docs/CATALOGUE.md says where each one comes from.
    public static readonly int[] Tonnes={800,150,100};
    static readonly TonnageRating[] Ratings={TonnageRating.Medium,TonnageRating.Bad,TonnageRating.Bad};
    public static readonly int[][] Scores={
        new[]{4,4,3,3,3,4,3,4,4,4}, // learning, brakes, warnings, misuse, remote, controls, storage, reversing, lighting, sound
        new[]{4,2,3,4,4,2},         // energy, repair, sander, wheels, powertrain, collision
        new[]{1,5,3,4,4,5,3,3},     // load, top speed, adhesion, heat, range, cruising, hill climbing, dynamic braking
        new[]{2,3,2,4,4,4,1,3}      // visibility, response, acceleration, its ease, solo braking, compressor, compactness, outside access
    };
    [Serializable]public class Report{public string validation="PASS",car,pageName,units,productionYears,icon;public int width,height,pixelsPerUnit,poweredAxles,diagramLengthMm,diagramWidthMm,diagramHeightMm;public bool runtimeValidated,loadRatings,scores;public string dimensionsBasis;public Vector3 sourceBoundsMin,sourceBoundsMax;}

    public static void Configure(CustomCarType type,CustomCarVariant variant,string folder,bool backwards)
    {
        string letter=backwards?"b":"a",iconPath="Assets/Class150/Icons/dvrt_class150_"+letter+"_icon.png";
        var importer=AssetImporter.GetAtPath(iconPath) as TextureImporter;
        if(!importer)throw new InvalidOperationException("Missing authored Class150 icon: "+iconPath);
        importer.textureType=TextureImporterType.Sprite;importer.spriteImportMode=SpriteImportMode.Single;importer.spritePixelsPerUnit=100;importer.alphaIsTransparency=true;importer.mipmapEnabled=false;importer.filterMode=FilterMode.Bilinear;importer.textureCompression=TextureImporterCompression.Uncompressed;importer.npotScale=TextureImporterNPOTScale.None;importer.SaveAndReimport();
        variant.icon=AssetDatabase.LoadAssetAtPath<Sprite>(iconPath);
        if(!variant.icon||variant.icon.rect.width!=284||variant.icon.rect.height!=100)throw new InvalidOperationException("Native-format284x100 icon required.");
        var page=ScriptableObject.CreateInstance<CatalogPage>();page.name=variant.id+"_catalogue";
        page.PageName=TranslationData.Default("Class 150 "+letter.ToUpperInvariant());page.ConsistUnits=backwards?"2/2":"1/2";page.HeaderColour=new Color32(232,196,92,255);page.HasNickname=true;page.Nickname=TranslationData.Default("2-car set");page.ProductionYears="1986-1987";page.Type=VehicleType.Railcar;page.Role1=VehicleRole.PassengerTransport;page.Role2=VehicleRole.None;
        page.ShowLoadRatings=true;page.HidePrice=false;
        page.LoadFlat=Load(0);page.LoadIncline=Load(1);page.LoadInclineWet=Load(2);
        for(int l=0;l<4;l++)
        {
            var list=page.GetScoreList(l);var scores=list.AllScores;if(scores.Length!=Scores[l].Length)throw new InvalidOperationException("Catalogue score list "+l+" has "+scores.Length+" lines.");
            list.TotalScoreDisplay=TotalScoreDisplay.Average;for(int i=0;i<scores.Length;i++){scores[i].ScoreType=ScoreType.Score;scores[i].Value=Scores[l][i];}
        }
        var techs=page.TechList.AllTechs.ToArray();if(techs.Length!=Techs.Length)throw new InvalidOperationException("Catalogue technology slots changed.");
        for(int i=0;i<techs.Length;i++){techs[i].Icon=Techs[i].Icon;techs[i].Description=Key(i);TechEntry.TryToSetAppropriateType(techs[i],VehicleType.Railcar);}
        // Measure the actual authored LOD0 body, including closed source door leaves.
        // Height is the top Y above the DV authoring root datum, not a factory
        // rail-to-roof specification; retain that distinction in the report.
        var bounds=SourceBounds(variant.prefab);
        page.DiagramExtras=new VehicleDiagramExtras{Length=Mathf.RoundToInt(bounds.size.z*1000),Width=Mathf.RoundToInt(bounds.size.x*1000),Height=Mathf.RoundToInt(bounds.max.y*1000),HasFrontBumper=true,HasRearBumper=true};
        var layout=new GameObject(variant.id+"_diagram",typeof(RectTransform));var rect=layout.GetComponent<RectTransform>();rect.sizeDelta=new Vector2(350,150);
        foreach(float x in new[]{-100f,100f})
        {
            var go=new GameObject(x<0?"Left bogie":"Right bogie",typeof(RectTransform));go.transform.SetParent(layout.transform,false);go.transform.localPosition=new Vector3(x,-75,0);go.GetComponent<RectTransform>().sizeDelta=new Vector2(85,40);
            var bogie=go.AddComponent<BogieLayout>();bool powered=backwards?x<0:x>0;bogie.Wheels=new[]{powered,powered};bogie.Pivots=true;bogie.AutoAlign=false;bogie.OnValidate();
        }
        // Two neat rows as on the native pages: cab, saloon and coupled end above, running gear below.
        float s=backwards?-1:1;
        DiagramIcon(layout.transform,"Outward cab",TechIcon.ClosedCab,new Vector2(-137.5f*s,30),backwards);
        DiagramIcon(layout.transform,"Passenger compartment",TechIcon.PassengerCompartment,new Vector2(0,30),false);
        DiagramIcon(layout.transform,"Multiple unit cable",TechIcon.ExternalControlInterface,new Vector2(137.5f*s,30),false);
        DiagramIcon(layout.transform,"Air brake",TechIcon.CompressedAirBrakeSystem,new Vector2(-82.5f*s,-20),false);
        DiagramIcon(layout.transform,"Diesel engine",TechIcon.InternalCombustionEngine,new Vector2(-27.5f*s,-20),false);
        DiagramIcon(layout.transform,"Hydraulic transmission",TechIcon.HydraulicTransmission,new Vector2(27.5f*s,-20),false);
        DiagramIcon(layout.transform,"Hydraulic brake",TechIcon.DynamicBrakeSystem,new Vector2(82.5f*s,-20),false);
        page.DiagramLayout=PrefabUtility.SaveAsPrefabAsset(layout,folder+"/"+variant.id+"_catalogue_diagram.prefab");Object.DestroyImmediate(layout);
        page.OnValidate();AssetDatabase.CreateAsset(page,folder+"/"+page.name+".asset");variant.CatalogPage=page;EditorUtility.SetDirty(variant);
        var output=Environment.GetEnvironmentVariable("CLASS150_BUILD_OUT");if(!string.IsNullOrEmpty(output))File.WriteAllText(Path.Combine(output,variant.id+"_catalogue.json"),JsonUtility.ToJson(new Report{car=variant.id,pageName=page.PageName.Items[0].Value,units=page.ConsistUnits,productionYears=page.ProductionYears,icon=iconPath,width=284,height=100,pixelsPerUnit=100,poweredAxles=2,diagramLengthMm=page.DiagramExtras.Length,diagramWidthMm=page.DiagramExtras.Width,diagramHeightMm=page.DiagramExtras.Height,loadRatings=true,scores=true,sourceBoundsMin=bounds.min,sourceBoundsMax=bounds.max,dimensionsBasis="Actual LOD0 DV model envelope in vehicle-root frame; height is maximum source Y above authoring root datum. Not factory or surveyed rail-to-roof dimensions. Load ratings, scores and price follow the game's own page scale; see docs/CATALOGUE.md."},true));
    }
    public static void ConfigureTranslations(CustomCarPack pack)
    {
        var extra=ScriptableObject.CreateInstance<ExtraTranslations>();extra.name="Class150 catalogue translations";extra.CSV_Url="";
        var terms=pack.ExtraTranslations&&pack.ExtraTranslations.Terms!=null?pack.ExtraTranslations.Terms.ToList():new List<ExtraTranslations.TermData>();
        for(int i=0;i<Techs.Length;i++)if(Techs[i].Native==null)terms.Add(new ExtraTranslations.TermData{Term=Key(i),Data=TranslationData.Default(Techs[i].Words)});
        extra.Terms=terms.ToArray();extra.OnValidate();AssetDatabase.CreateAsset(extra,Generated+"/Class150CatalogueTranslations.asset");pack.ExtraTranslations=extra;EditorUtility.SetDirty(pack);
    }
    public static string Key(int i){return Techs[i].Native??Prefix+"tech"+(i+1);}
    static LoadRating Load(int i){return new LoadRating{Tonnage=Tonnes[i],Rating=Ratings[i]};}
    static Bounds SourceBounds(GameObject prefab)
    {
        bool found=false;var bounds=new Bounds();
        foreach(var filter in prefab.GetComponentsInChildren<MeshFilter>(true))
        {
            if(!filter.name.StartsWith("LOD0_")||filter.name.EndsWith("_inside")||!filter.sharedMesh)continue;
            foreach(var vertex in filter.sharedMesh.vertices)
            {
                var point=prefab.transform.InverseTransformPoint(filter.transform.TransformPoint(vertex));
                if(found)bounds.Encapsulate(point);else{bounds=new Bounds(point,Vector3.zero);found=true;}
            }
        }
        if(!found||bounds.size.x<2||bounds.size.z<19||bounds.max.y<3.5f)throw new InvalidOperationException("Could not measure positive Class150 source model envelope.");
        return bounds;
    }
    static void DiagramIcon(Transform parent,string name,TechIcon icon,Vector2 position,bool flip)
    {
        var go=new GameObject(name,typeof(RectTransform));go.transform.SetParent(parent,false);go.transform.localPosition=position;go.GetComponent<RectTransform>().sizeDelta=new Vector2(45,45);var item=go.AddComponent<TechnologyIcon>();item.Icon=icon;item.Flip=flip;item.AutoAlign=false;
    }
}
