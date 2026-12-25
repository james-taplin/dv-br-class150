using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CCL.Types;
using CCL.Types.Catalog;
using CCL.Types.Catalog.Diagram;
using UnityEngine;
using Object=UnityEngine.Object;

public static class Class150CatalogueProbe
{
    [Serializable]public class PageResult{public string car,page,units;public int width,height,ppu,bogies,poweredAxles,techSlots,registeredDescriptions;public bool scoresHidden,roundTrip;}
    [Serializable]public class Result{public string validation="FAIL",method,error;public bool runtimeValidated;public PageResult[] pages;}
    public static Result Run(CustomCarPack pack,string output)
    {
        var rows=new List<PageResult>();var result=new Result{method="Native CCL catalogue/icon/diagram references, seven technology lines (native keys or registered text), load ratings, all scores with averages, shown price, and real CatalogPage custom-serialization OnValidate/AfterImport round trip. Native booklet layout/world generation not executed."};
        try
        {
            Require(pack.Cars.Length==2,"Exactly two canonical car types required.");var variants=pack.Cars.SelectMany(x=>x.liveries).ToArray();Require(variants.Length==2&&variants.Select(x=>x.id).Distinct().Count()==2,"Catalogue must not add duplicate livery variants.");
            Require(variants[0].CatalogPage!=variants[1].CatalogPage&&variants[0].icon!=variants[1].icon,"A/B need distinct native pages and icons.");
            var terms=pack.ExtraTranslations.Terms.ToDictionary(x=>x.Term,x=>x.Data.Items[0].Value);
            foreach(var variant in variants)
            {
                var page=variant.CatalogPage;bool b=variant.id.EndsWith("_b");
                Require(variant.icon&&variant.icon.rect.width==284&&variant.icon.rect.height==100&&variant.icon.pixelsPerUnit==100,"Native-format icon284x100/PPU100 required.");
                Require(page.PageName.Items[0].Value=="Class 150 "+(b?"B":"A")&&page.ConsistUnits==(b?"2/2":"1/2"),"A/B catalogue identity or unit numbering mismatch.");
                Require(page.Type==VehicleType.Railcar&&page.Role1==VehicleRole.PassengerTransport&&page.ShowLoadRatings&&!page.HidePrice&&page.LoadFlat.Tonnage==Class150Catalogue.Tonnes[0]&&page.LoadIncline.Tonnage==Class150Catalogue.Tonnes[1]&&page.LoadInclineWet.Tonnage==Class150Catalogue.Tonnes[2],"Native passenger railcar metadata/ratings mismatch.");
                Require(page.AllScoreLists.Select((x,i)=>x.TotalScoreDisplay==TotalScoreDisplay.Average&&x.AllScores.All(y=>y.ScoreType==ScoreType.Score)&&x.AllScores.Select(y=>y.Value).SequenceEqual(Class150Catalogue.Scores[i])).All(y=>y),"Every catalogue score must be shown with its average.");
                Require(page.DiagramExtras.Length>0&&page.DiagramExtras.Width>0&&page.DiagramExtras.Height>0,"Positive native model diagram dimensions required.");
                var bogies=page.DiagramLayout.GetComponentsInChildren<BogieLayout>();Require(bogies.Length==2&&bogies.All(x=>x.Wheels.Length==2&&x.Pivots)&&bogies.Sum(x=>x.Wheels.Count(y=>y))==2,"Diagram needs four axles, powered inner bogie only.");
                var powered=bogies.Single(x=>x.Wheels.All(y=>y));Require(b?powered.transform.localPosition.x<0:powered.transform.localPosition.x>0,"A/B inner powered bogie orientation mismatch.");
                var techs=page.TechList.AllTechs.ToArray();Require(techs.Length==7&&techs.All(x=>x.Icon!=TechIcon.None&&x.Type.StartsWith("vc/techtype/"))&&techs.Select((x,i)=>x.Description==Class150Catalogue.Key(i)&&(Class150Catalogue.Techs[i].Native!=null||terms.ContainsKey(x.Description))).All(y=>y),"Every technology slot requires a native icon/type and registered description.");
                foreach(var diagram in page.DiagramLayout.GetComponentsInChildren<DiagramComponent>())Require(diagram.RectTransform.sizeDelta.x>0&&diagram.RectTransform.sizeDelta.y>0&&Mathf.Abs(diagram.transform.localPosition.x)<=175&&Mathf.Abs(diagram.transform.localPosition.y)<=75,"Native diagram component has invalid size/position.");
                var copy=Object.Instantiate(page);copy.AfterImport();Require(copy.PageName.Items[0].Value==page.PageName.Items[0].Value&&copy.TechList.AllTechs.Select(x=>x.Description).SequenceEqual(techs.Select(x=>x.Description))&&copy.ShowLoadRatings&&copy.AllScoreLists.Select((x,i)=>x.AllScores.Select(y=>y.Value).SequenceEqual(Class150Catalogue.Scores[i])).All(y=>y),"Native catalogue custom serialization lost page/technology data.");Object.DestroyImmediate(copy);
                rows.Add(new PageResult{car=variant.id,page=page.PageName.Items[0].Value,units=page.ConsistUnits,width=284,height=100,ppu=100,bogies=2,poweredAxles=2,techSlots=7,registeredDescriptions=Class150Catalogue.Techs.Count(x=>x.Native==null),scoresHidden=false,roundTrip=true});
            }
            result.validation="PASS";
        }
        catch(Exception error){result.error=error.ToString();}
        result.pages=rows.ToArray();File.WriteAllText(Path.Combine(output,"native-catalogue-data-probe.json"),JsonUtility.ToJson(result,true));return result;
    }
    static void Require(bool pass,string message){if(!pass)throw new InvalidOperationException(message);}
}
