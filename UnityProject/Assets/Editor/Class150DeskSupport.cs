using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

// Item support follows the finished RHD desk exactly. The CCL [items] partition
// assigns item collision; no walkable/seat/player collider is added.
public static class Class150DeskSupport
{
    [Serializable] public sealed class Report
    {
        public string validation="PASS",car,partition="[colliders]/[items]";
        public Vector3 centreCar,size,upCar;
        public int supportingRays;
        public bool gameplayValidated=false;
    }
    public static void Configure(GameObject exteriorAsset,GameObject interior,string output,string id)
    {
        var cab=interior.transform.Find("DriverCab");
        string path=AssetDatabase.GetAssetPath(exteriorAsset);
        var exterior=PrefabUtility.LoadPrefabContents(path);
        try
        {
            var items=exterior.transform.Find("[colliders]/[items]");
            if(!items)throw new InvalidOperationException("Missing native item partition");
            var support=new GameObject("Desk item support").transform;support.SetParent(items,false);
            var centre=interior.transform.InverseTransformPoint(cab.TransformPoint(Class150CabShapes.SupportCentre));
            support.position=exterior.transform.TransformPoint(centre);
            support.rotation=exterior.transform.rotation*Quaternion.Inverse(interior.transform.rotation)*cab.rotation;
            support.localScale=Vector3.one;
            var collider=support.gameObject.AddComponent<BoxCollider>();collider.size=Class150CabShapes.SupportSize;
            Physics.SyncTransforms();
            var report=new Report{car=id,centreCar=centre,size=collider.size,upCar=exterior.transform.InverseTransformDirection(support.up)};
            foreach(float x in new[]{-.4f,0f,.4f})foreach(float z in new[]{-.4f,0f,.4f})
            {
                var origin=support.TransformPoint(new Vector3(x*collider.size.x,collider.size.y*.5f+.1f,z*collider.size.z));
                RaycastHit hit;
                if(!collider.Raycast(new Ray(origin,-support.up),out hit,.2f)||Mathf.Abs(hit.distance-.1f)>.0001f)
                    throw new InvalidOperationException("Desk item support misses measured top surface");
                report.supportingRays++;
            }
            if(!support.IsChildOf(items)||collider.isTrigger)throw new InvalidOperationException("Invalid item support ownership");
            PrefabUtility.SaveAsPrefabAsset(exterior,path);
            File.WriteAllText(Path.Combine(output,id+"_desk-item-support.json"),JsonUtility.ToJson(report,true));
        }
        finally{PrefabUtility.UnloadPrefabContents(exterior);}
    }
}
