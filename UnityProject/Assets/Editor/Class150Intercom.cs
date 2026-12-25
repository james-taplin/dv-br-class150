using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

// Owned static decorative geometry. Native Standard only; no game components,
// controls, colliders, audio, runtime scripts or imported/generated images.
public static class Class150Intercom
{
    const string Generated="Assets/Class150/Generated";
    // On the cab face of the corridor wall, beside the driver.
    static readonly Vector3 Mount=new Vector3(.405f,2.67f,9.45f);
    [Serializable] public sealed class Report
    {
        public string car,placement="Left inner wall as seen seated facing outward; final right-hand cab art frame, face normal+X.";
        public Vector3 boundsMin,boundsMax,mount=Mount;
        public int triangles,vertices,materialSlots,renderers=1;
        public float clearanceAboveLowerSeal;
        public bool functional=false,colliders=false,runtimeScripts=false;
        public string appearance="Compact moulded black Bakelite wall housing and sculpted vertical handset in two cradles, speaker slots, small recessed face detail, two fixings and hanging coiled rubber lead. Original geometry, not a specific prototype phone claim.";
    }
    // Call AFTER Class150RightHandCab.ConfigureInterior. Both cars' DriverCab
    // frames then use these same local coordinates; B's parent owns its yaw180.
    public static Report BuildAfterRightHandCab(Transform fit,string id)
    {
        Need(Mathf.Abs(Class150EndShapes.Corridor+Class150EndShapes.WallThick-Mount.x)<.0005f,"Intercom must sit on the corridor wall");
        Need(!fit.Find("Left wall Bakelite intercom"),"Intercom already authored");
        var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(Generated+"/Class150_static_intercom.asset");
        if(!mesh){mesh=CreateMesh();AssetDatabase.CreateAsset(mesh,Generated+"/Class150_static_intercom.asset");}
        var root=new GameObject("Left wall Bakelite intercom");root.transform.SetParent(fit,false);root.transform.localPosition=Mount;
        root.AddComponent<MeshFilter>().sharedMesh=mesh;var renderer=root.AddComponent<MeshRenderer>();
        renderer.sharedMaterials=new[]{Finish("bakelite",new Color(.020f,.018f,.016f),.36f,0),Finish("recess",new Color(.006f,.007f,.007f),.16f,0),Finish("fixings",new Color(.10f,.105f,.11f),.30f,.55f),Finish("cord",new Color(.012f,.014f,.014f),.19f,0)};
        renderer.shadowCastingMode=ShadowCastingMode.On;renderer.receiveShadows=true;
        var points=mesh.vertices.Select(v=>v+Mount).ToArray();var min=new Vector3(points.Min(v=>v.x),points.Min(v=>v.y),points.Min(v=>v.z));var max=new Vector3(points.Max(v=>v.x),points.Max(v=>v.y),points.Max(v=>v.z));
        // Keep the housing and cord inside the trim surrounding the solid panel.
        Need(min.y>2.302f&&max.y<3.088f&&min.z>9.212f&&max.z<9.838f,"Intercom crosses the measured partition trim");
        Need(min.x>=.404f&&max.x<.52f,"Intercom must project from the left wall into the cab");
        Need(max.z<9.546f,"Intercom reaches the train-brake swept envelope");
        var report=new Report{car=id,boundsMin=min,boundsMax=max,triangles=mesh.triangles.Length/3,vertices=mesh.vertexCount,materialSlots=mesh.subMeshCount,clearanceAboveLowerSeal=min.y-2.302f};
        string output=Environment.GetEnvironmentVariable("CLASS150_BUILD_OUT");if(!string.IsNullOrEmpty(output))File.WriteAllText(Path.Combine(output,id+"_intercom.json"),JsonUtility.ToJson(report,true));return report;
    }
    static Material Finish(string name,Color tint,float smoothness,float metallic)
    {
        string path=Generated+"/Class150_intercom_"+name+".mat";var material=AssetDatabase.LoadAssetAtPath<Material>(path);if(material)return material;
        material=new Material(Shader.Find("Standard")){name="Class150_intercom_"+name,color=tint};material.SetFloat("_Metallic",metallic);material.SetFloat("_Glossiness",smoothness);AssetDatabase.CreateAsset(material,path);return material;
    }
    static Mesh CreateMesh()
    {
        var parts=new Parts();
        // LocalX is outward from the wall; Y is up; Z is forward along the wall.
        parts.Box("Moulded wall housing",new Vector3(.018f,0,0),new Vector3(.036f,.180f,.150f),.008f,0);
        parts.Box("Speaker faceplate",new Vector3(.040f,.026f,.034f),new Vector3(.006f,.086f,.074f),.004f,0);
        parts.Box("Upper handset cradle",new Vector3(.044f,.065f,-.045f),new Vector3(.030f,.013f,.050f),.004f,0);
        parts.Box("Lower handset cradle",new Vector3(.044f,-.065f,-.045f),new Vector3(.030f,.013f,.050f),.004f,0);
        parts.Add(Handset(),Vector3.zero,0);
        // Dark shallow recesses suggest a small speaker grille without a new
        // texture or geometric hole through the solid wall housing.
        for(int row=-2;row<=2;row++)
        {float width=Mathf.Abs(row)==2?.034f:.046f;parts.Box("Speaker slot",new Vector3(.044f,.029f+row*.008f,.034f),new Vector3(.0015f,.0023f,width),.0003f,1);}
        parts.Add(Cylinder("Lower face detail",.010f,.004f,16),new Vector3(.038f,-.051f,.034f),1);
        foreach(float sign in new[]{-1f,1f})
        {
            parts.Add(Cylinder("Wall fixing",.0022f,.0014f,12),new Vector3(.0365f,sign*.068f,.060f),2);
            parts.Box("Fixing slot",new Vector3(.0374f,sign*.068f,.060f),new Vector3(.00035f,.0006f,.0028f),.0001f,1);
        }
        var lead=new List<Vector3>{new Vector3(.064f,-.098f,-.045f),new Vector3(.013f,-.125f,-.045f)};
        const int turns=11,steps=turns*10;
        for(int i=0;i<=steps;i++){float t=(float)i/steps,angle=t*turns*Mathf.PI*2;lead.Add(new Vector3(.006f+Mathf.Cos(angle)*.002f,-.133f-t*.108f,-.045f+Mathf.Sin(angle)*.0035f));}
        // Below the handset, tuck the lead against the wall behind the wheel.
        // Return outwards only above its measured topY2.027.
        lead.Add(new Vector3(.006f,-.246f,-.039f));lead.Add(new Vector3(.006f,-.242f,-.024f));lead.Add(new Vector3(.006f,-.220f,-.013f));lead.Add(new Vector3(.006f,-.166f,.005f));lead.Add(new Vector3(.006f,-.125f,.020f));lead.Add(new Vector3(.043f,-.100f,.027f));lead.Add(new Vector3(.041f,-.091f,.030f));
        parts.Add(Cylinder("Cord strain relief",.004f,.008f,12),new Vector3(.038f,-.089f,.030f),3);
        parts.Add(Tube("Coiled intercom lead",lead,.00125f,6),Vector3.zero,3);
        return parts.Build();
    }
    static Mesh Handset()
    {
        // A continuous elliptical dog-bone shell: broad receiver/mouthpiece
        // ends taper into the curved, narrower palm grip, without boxy joins.
        float[] y={-.100f,-.096f,-.088f,-.076f,-.060f,-.045f,-.026f,0,.026f,.045f,.060f,.076f,.088f,.096f,.100f};
        float[] rx={.007f,.014f,.020f,.022f,.020f,.014f,.0115f,.011f,.0115f,.014f,.020f,.022f,.020f,.014f,.007f};
        float[] rz={.009f,.019f,.025f,.026f,.024f,.017f,.0135f,.013f,.0135f,.017f,.024f,.026f,.025f,.019f,.009f};
        const int sides=16;var p=new List<Vector3>();var uv=new List<Vector2>();var triangles=new List<int>();
        for(int ring=0;ring<y.Length;ring++)for(int side=0;side<sides;side++)
        {float a=side*Mathf.PI*2/sides;float arch=.055f+.014f*(1-y[ring]*y[ring]/.01f);p.Add(new Vector3(arch+Mathf.Cos(a)*rx[ring],y[ring],-.045f+Mathf.Sin(a)*rz[ring]));uv.Add(new Vector2(side*.003f,y[ring]));}
        for(int ring=0;ring<y.Length-1;ring++)for(int side=0;side<sides;side++)
        {int a=ring*sides+side,b=ring*sides+(side+1)%sides,c=a+sides,d=b+sides;triangles.AddRange(new[]{a,c,b,b,c,d});}
        foreach(int end in new[]{0,y.Length-1})
        {int centre=p.Count;p.Add(new Vector3(.055f,y[end],-.045f));uv.Add(Vector2.zero);for(int side=0;side<sides;side++){int a=end*sides+side,b=end*sides+(side+1)%sides;triangles.AddRange(end==0?new[]{centre,a,b}:new[]{centre,b,a});}}
        var mesh=new Mesh{name="Sculpted Bakelite handset"};mesh.SetVertices(p);mesh.SetUVs(0,uv);mesh.SetTriangles(triangles,0);mesh.RecalculateNormals();mesh.RecalculateBounds();return mesh;
    }
    static Mesh Cylinder(string name,float radius,float depth,int sides)
    {
        var p=new List<Vector3>();var n=new List<Vector3>();var uv=new List<Vector2>();var tri=new List<int>();
        for(int end=0;end<2;end++)for(int side=0;side<sides;side++)
        {float a=side*Mathf.PI*2/sides;var normal=new Vector3(0,Mathf.Cos(a),Mathf.Sin(a));p.Add(normal*radius+Vector3.right*(end==0?-depth*.5f:depth*.5f));n.Add(normal);uv.Add(new Vector2(side*radius,depth*end));}
        for(int side=0;side<sides;side++){int a=side,b=(side+1)%sides,c=a+sides,d=b+sides;tri.AddRange(new[]{a,b,c,c,b,d});}
        for(int end=0;end<2;end++)
        {int centre=p.Count;var normal=end==0?Vector3.left:Vector3.right;p.Add(normal*depth*.5f);n.Add(normal);uv.Add(Vector2.zero);for(int side=0;side<sides;side++){float a=side*Mathf.PI*2/sides;p.Add(normal*depth*.5f+new Vector3(0,Mathf.Cos(a)*radius,Mathf.Sin(a)*radius));n.Add(normal);uv.Add(new Vector2(Mathf.Cos(a)*radius,Mathf.Sin(a)*radius));}for(int side=0;side<sides;side++){int a=centre+1+side,b=centre+1+(side+1)%sides;tri.AddRange(end==0?new[]{centre,b,a}:new[]{centre,a,b});}}
        var mesh=new Mesh{name=name};mesh.SetVertices(p);mesh.SetNormals(n);mesh.SetUVs(0,uv);mesh.SetTriangles(tri,0);mesh.RecalculateBounds();return mesh;
    }
    static Mesh Tube(string name,List<Vector3> path,float radius,int sides)
    {
        var p=new List<Vector3>();var n=new List<Vector3>();var uv=new List<Vector2>();var tri=new List<int>();
        for(int ring=0;ring<path.Count;ring++)
        {var tangent=(path[Mathf.Min(ring+1,path.Count-1)]-path[Mathf.Max(ring-1,0)]).normalized;var first=Vector3.Cross(tangent,Mathf.Abs(tangent.z)<.9f?Vector3.forward:Vector3.up).normalized;var second=Vector3.Cross(tangent,first).normalized;for(int side=0;side<sides;side++){float a=side*Mathf.PI*2/sides;var normal=first*Mathf.Cos(a)+second*Mathf.Sin(a);p.Add(path[ring]+normal*radius);n.Add(normal);uv.Add(new Vector2(side*radius,ring*.002f));}}
        for(int ring=0;ring<path.Count-1;ring++)for(int side=0;side<sides;side++){int a=ring*sides+side,b=ring*sides+(side+1)%sides,c=a+sides,d=b+sides;tri.AddRange(new[]{a,b,c,b,d,c});}
        var mesh=new Mesh{name=name};mesh.SetVertices(p);mesh.SetNormals(n);mesh.SetUVs(0,uv);mesh.SetTriangles(tri,0);mesh.RecalculateBounds();return mesh;
    }
    sealed class Parts
    {
        readonly List<Vector3> p=new List<Vector3>(),n=new List<Vector3>();readonly List<Vector2> uv=new List<Vector2>();readonly List<int>[] triangles={new List<int>(),new List<int>(),new List<int>(),new List<int>()};
        public void Box(string name,Vector3 position,Vector3 size,float radius,int slot){Add(Class150SealPolish.RoundedBox(name,size,radius),position,slot);}
        public void Add(Mesh mesh,Vector3 position,int slot){int offset=p.Count;p.AddRange(mesh.vertices.Select(v=>v+position));n.AddRange(mesh.normals);uv.AddRange(mesh.uv);triangles[slot].AddRange(mesh.triangles.Select(i=>i+offset));Object.DestroyImmediate(mesh);}
        public Mesh Build(){var mesh=new Mesh{name="Class150 static Bakelite intercom"};mesh.SetVertices(p);mesh.SetNormals(n);mesh.SetUVs(0,uv);mesh.subMeshCount=4;for(int sub=0;sub<4;sub++)mesh.SetTriangles(triangles[sub],sub,false);mesh.RecalculateBounds();mesh.RecalculateTangents();return mesh;}
    }
    static void Need(bool condition,string message){if(!condition)throw new InvalidOperationException(message);}
}
