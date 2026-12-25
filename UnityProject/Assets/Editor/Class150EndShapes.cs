using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Kit=Class150Kit;
using Doors=Class150DoorShapes;

// Vestibule screens, end doors and the complete cab-end room of the Class 150:
// saloon partition, cross vestibule, centre corridor, cab shell and the second
// man's side. One set of closed solids in the exterior prefab, so nothing is
// lined twice. Laid out from published photographs; all modelled from scratch.
public static class Class150EndShapes
{
    const float Low=1.2900f;
    // Finished floor, and the flat ceiling over vestibule, corridor and cab.
    public const float Floor=1.3035f,Ceiling=3.4700f;
    public const float Corridor=.380f,WallThick=.025f;
    // Saloon partition, cab bulkhead, windscreen lining.
    const float SaloonFace=7.664f,VestibuleFace=7.704f,CabRear=8.810f,CabFace=8.850f,Front=10.1500f;
    static List<Vector2> L(params float[] v){return Doors.L(v);}
    static Vector2 P(float x,float y){return new Vector2(x,y);}

    // The nose narrows ahead of z 9.0; the taper is widest at the waist.
    static readonly float[] NoseZ={9.0f,9.1f,9.2f,9.3f,9.5f,9.6f,9.7f,9.8f,9.9f,10.0f,10.1f,10.2f};
    static readonly float[] NoseX={0,.0009f,.0045f,.0082f,.0155f,.0258f,.0397f,.0538f,.0703f,.0865f,.0976f,.1056f};
    static readonly float[] WaistY={1.325f,1.42f,1.5135f,2.0f,3.05f,3.2f,3.33f};
    static readonly float[] WaistX={.70f,.92f,1f,.745f,.225f,.155f,0};
    static float Look(float[] a,float[] b,float v)
    {
        if(v<=a[0])return b[0];
        for(int i=1;i<a.Length;i++)if(v<=a[i])return Mathf.Lerp(b[i-1],b[i],(v-a[i-1])/(a[i]-a[i-1]));
        return b[b.Length-1];
    }
    public static float Taper(float y,float z){return Look(NoseZ,NoseX,z)*Look(WaistY,WaistX,y);}
    public static float LiningX(float y,float z=8f){return Doors.Skin(y)-Doors.Lining-Taper(y,z);}
    static Func<Vector3,Vector3> OnNose(int side)
    {return p=>new Vector3(side*(Doors.Skin(p.y)-Taper(p.y,p.z)-p.x),p.y,p.z);}
    static readonly float[] Stations={9.0f,9.1f,9.2f,9.3f,9.4f,9.5f,9.6f,9.7f,9.8f,9.9f,10.0f,10.1f};
    static void Plain(Kit k){k.Map=null;k.Cuts=new float[0];k.CutsZ=new float[0];}
    static void Sided(Kit k,int side){k.Map=Doors.Across(side);k.Cuts=new float[0];k.CutsZ=new float[0];}
    static void Nosed(Kit k,int side){k.Map=OnNose(side);k.Cuts=Doors.Knees;k.CutsZ=k.Lod>1?new float[0]:Stations;}
    static readonly Kit.Frame AcrossCar=Kit.AlongZ;
    // Walls along the corridor: u runs along the car, v up, n across it.
    static readonly Kit.Frame Lengthways=new Kit.Frame(Vector3.zero,Vector3.forward,Vector3.up,Vector3.right);

    // ---- side vestibules --------------------------------------------------------
    // Screen faces stand 92.5 mm from each doorway, clear of the control pillars.
    public const float ScreenGap=.0925f,ScreenThick=.050f;
    static readonly Vector2 PoleFoot=new Vector2(.425f,Floor),PoleBend=new Vector2(.365f,2.360f),PoleHead=new Vector2(.985f,3.4206f);
    public static void Screen(Kit k,Kit glass,int side,float face,int dir)
    {
        Sided(k,side);
        const float aisle=.462f,top=2.268f;float a=face,b=face+dir*ScreenThick,mid=(a+b)*.5f;
        float inset=.006f;
        var panel=L(aisle,1.298f,LiningX(1.300f)+inset,1.298f,LiningX(1.3208f)+inset,1.3208f,LiningX(1.4143f)+inset,1.4143f,LiningX(1.5135f)+inset,1.5135f,LiningX(top)+inset,top);
        const float r=.050f;int seg=k.Seg(6);
        for(int i=0;i<=seg;i++){float q=(90f+90f*i/seg)*Mathf.Deg2Rad;panel.Add(P(aisle+r+Mathf.Cos(q)*r,top-r+Mathf.Sin(q)*r));}
        k.Material="Laminate";k.Plate(AcrossCar,panel,null,a,b);
        if(k.Lod<2)
        {
            // Alloy capping along the top and down the aisle edge.
            var edge=new List<Vector2>{P(LiningX(top)-.002f,top)};
            for(int i=0;i<=seg;i++){float q=(90f+90f*i/seg)*Mathf.Deg2Rad;edge.Add(P(aisle+r+Mathf.Cos(q)*r,top-r+Mathf.Sin(q)*r));}
            edge.Add(P(aisle,1.3040f));
            float lo=Mathf.Min(a,b),hi=Mathf.Max(a,b);k.Material="Alloy";
            k.Sweep(AcrossCar,edge,false,L(.0040f,lo-.0020f,.0040f,hi+.0020f,.0025f,hi+.0035f,-.0230f,hi+.0035f,-.0245f,hi+.0020f,-.0245f,lo-.0020f,-.0230f,lo-.0035f,.0025f,lo-.0035f));
            foreach(int s in new[]{-1,1})
            {
                float n=s<0?lo:hi;k.Material="Kick";
                k.Plate(AcrossCar,L(aisle+.0245f,Floor,LiningX(1.3208f)-.004f,Floor,LiningX(1.4143f)-.004f,1.4143f,LiningX(1.4600f)-.004f,1.4600f,aisle+.0245f,1.4600f),null,n-s*.001f,n+s*.0022f,0,.001f);
                k.Material="Alloy";
                k.Plate(AcrossCar,Kit.Rect(aisle+.0245f,1.4580f,LiningX(1.4600f)-.004f,1.4700f),null,n-s*.001f,n+s*.0034f,0,.0014f);
            }
            Pole(k,mid);
        }
        if(glass==null)return;
        // Glass filling the space under the sloping rail, clamped to it.
        Sided(glass,side);glass.Material="Glass";
        var along=(PoleHead-PoleBend).normalized;var off=P(along.y,-along.x);var line=PoleBend+off*.046f;
        Func<float,Vector2> onY=y=>line+along*((y-line.y)/along.y);Func<float,Vector2> onX=x=>line+along*((x-line.x)/along.x);
        var pane=new List<Vector2>{P(.505f,top-.006f),P(LiningX(top)-.004f,top-.006f),P(LiningX(3.140f)-.004f,3.140f)};
        pane.AddRange(Fillet(P(LiningX(3.140f)-.004f,3.140f),onY(3.140f),onX(.505f),.045f,glass.Seg(6)));
        pane.AddRange(Fillet(onY(3.140f),onX(.505f),P(.505f,top-.006f),.045f,glass.Seg(6)));
        glass.Plate(AcrossCar,pane,null,mid-.004f,mid+.004f,.0008f,.0008f);
        if(k.Lod>1)return;
        k.Material="Alloy";
        foreach(float s in new[]{.34f,.86f})
        {
            var q=PoleBend+along*s;var hold=q+off*.066f;
            k.Tube(new[]{new Vector3(q.x,q.y,mid)+(Vector3)(off*.012f),new Vector3(hold.x,hold.y,mid)-(Vector3)(off*.012f)},.0075f,8);
            k.Lathe(new Vector3(hold.x,hold.y,mid-.0135f),Vector3.forward,L(.0165f,0,.0180f,.0020f,.0180f,.0250f,.0165f,.0270f),16);
        }
    }
    static IEnumerable<Vector2> Fillet(Vector2 before,Vector2 corner,Vector2 after,float radius,int seg)
    {
        return Kit.Bend(new[]{(Vector3)before,(Vector3)corner,(Vector3)after},radius,seg).Skip(1).Take(seg+1).Select(v=>(Vector2)v);
    }
    static void Pole(Kit k,float z)
    {
        k.Material="PoleRed";
        k.Tube(Kit.Bend(new[]{new Vector3(PoleFoot.x,PoleFoot.y,z),new Vector3(PoleBend.x,PoleBend.y,z),new Vector3(PoleHead.x,PoleHead.y,z)},.170f,k.Seg(10)),.0190f,14);
        k.Material="Alloy";
        var axis=(new Vector3(PoleBend.x-PoleFoot.x,PoleBend.y-PoleFoot.y,0)).normalized;
        k.Lathe(new Vector3(PoleFoot.x,Floor-.001f,z),Vector3.up,L(.0400f,0,.0400f,.0045f,.0370f,.0070f,.0250f,.0070f,.0245f,.0260f,.0195f,.0270f),20);
        k.Lathe(new Vector3(PoleHead.x+.004f,PoleHead.y+.0035f,z),new Vector3(-.776f,-.630f,0),L(.0420f,0,.0420f,.0060f,.0390f,.0090f,.0270f,.0090f,.0255f,.0300f,.0195f,.0310f),20);
        k.Tube(new[]{new Vector3(.374f,2.200f,z),new Vector3(.4615f,2.200f,z)},.0085f,8);
        k.Lathe(new Vector3(.4585f,2.200f,z),Vector3.left,L(.0170f,0,.0170f,.0030f,.0150f,.0050f),14);
    }
    public static void VestibuleFloor(Kit k,float z0,float z1)
    {
        Plain(k);float a=z0-ScreenGap-.004f,b=z1+ScreenGap+.004f,j0=z0-.0035f,j1=z1+.0035f;
        const float inner=1.1520f,wide=1.2800f;k.Material="FloorDark";
        k.Plate(Kit.AlongY,L(-wide,a,wide,a,wide,j0,inner,j0,inner,j1,wide,j1,wide,b,-wide,b,-wide,j1,-inner,j1,-inner,j0,-wide,j0),null,1.2880f,1.3045f);
        foreach(int s in new[]{-1,1})
        {
            float z=s<0?a:b;
            k.Material="Tread";k.Box(new Vector3(-.4590f,1.2920f,z-.026f),new Vector3(.4590f,1.3066f,z+.026f),.0022f);
            k.Material="Yellow";k.Box(new Vector3(-.4570f,1.2930f,z-s*.0040f-.0060f),new Vector3(.4570f,1.3074f,z-s*.0040f+.0060f),.0006f);
        }
    }

    // ---- cab end: fixed shell --------------------------------------------------------
    // Outline of the car's inside at the saloon end, a little way into the lining,
    // and high enough at the shoulders for the vestibule ceiling on its other side.
    static readonly float[] CoveX={1.2470f,1.2380f,1.1660f,1.0780f,.9790f,.9530f,.7970f,.7500f,.4000f,.3000f,.2950f,.2500f,.1800f,.1000f};
    static readonly float[] CoveY={3.2400f,3.3000f,3.3960f,3.4580f,3.4800f,3.4801f,3.6720f,3.6850f,3.8260f,3.8660f,3.8700f,3.8840f,3.8880f,3.8880f};
    static List<Vector2> SaloonOutline(int side)
    {
        // From the floor up one side to the crown.
        var p=new List<Vector2>();
        foreach(float y in new[]{1.296f,1.3208f,1.4143f,1.5135f,3.1950f})p.Add(P(side*(LiningX(y)+.006f),y));
        for(int i=0;i<CoveX.Length;i++)p.Add(P(side*CoveX[i],CoveY[i]));
        return p;
    }
    static List<Vector2> FlatOutline(int side,float z,float inside,float extra)
    {
        // The same for the flat-ceilinged rooms ahead of it.
        // The walls draw in with the nose but the coved ceiling runs on straight, so
        // above the wall this follows the cove: a corner of daylight showed there.
        var p=new List<Vector2>();const float brow=3.1990f;bool nose=Taper(brow,z)>.0005f;
        foreach(float y in new[]{1.296f,1.3208f,1.4143f,1.5135f,nose?brow:3.2050f})p.Add(P(side*(LiningX(y,z)+extra),y));
        if(nose)p.Add(P(side*(LiningX(3.205f)+.004f+extra),brow));
        foreach(var q in Cove())p.Add(P(side*(q.x+extra),q.y+extra));
        p.Add(P(side*inside,Ceiling+extra));return p;
    }
    static List<Vector2> Cove(){return L(1.2220f,3.2900f,1.1600f,3.3860f,1.0720f,3.4480f,.9750f,Ceiling);}

    public static void Shell(Kit k,Kit glass)
    {
        SaloonPartition(k,glass);CabFloor(k);RoomCeiling(k);
        foreach(int side in new[]{-1,1}){SideLining(k,side);CorridorWall(k,side);FrontLining(k,side);}
        Bulkhead(k);
        if(k.Lod==0)Dressing(k);
    }
    static List<Vector2> Notched(float half,float top,float r,int seg)
    {
        // Doorway outline from its left foot over the top to the right foot.
        var p=new List<Vector2>{P(-half,1.296f)};
        for(int i=0;i<=seg;i++){float q=(180f-90f*i/seg)*Mathf.Deg2Rad;p.Add(P(-half+r+Mathf.Cos(q)*r,top-r+Mathf.Sin(q)*r));}
        for(int i=0;i<=seg;i++){float q=(90f-90f*i/seg)*Mathf.Deg2Rad;p.Add(P(half-r+Mathf.Cos(q)*r,top-r+Mathf.Sin(q)*r));}
        p.Add(P(half,1.296f));return p;
    }
    static void SaloonPartition(Kit k,Kit glass)
    {
        Plain(k);const float half=.420f,top=3.245f;int seg=k.Seg(6);
        var outline=SaloonOutline(1);var left=SaloonOutline(-1);left.Reverse();outline.AddRange(left);
        outline.AddRange(Notched(half,top,.060f,seg));
        var windows=new[]{1,-1}.Select(s=>(IList<Vector2>)Kit.Round(s*.575f,2.130f,s*1.125f,3.040f,.070f,k.Seg(7))).ToArray();
        k.Material="Laminate";k.Plate(AcrossCar,outline,windows,SaloonFace,VestibuleFace);
        foreach(var w in windows)RivetedGlass(k,glass,AcrossCar,w,SaloonFace,VestibuleFace);
        if(k.Lod>1)return;
        // Low sun found its way along the seam between the ceiling and this wall as
        // a row of bright dots. A collar in the space above the ceiling stops it.
        var over=L(1.0900f,3.3300f,.8050f,3.6800f,.7560f,3.6930f,.4060f,3.8340f,.3060f,3.8740f,.2500f,3.8920f,.1000f,3.8960f);
        var arc=over.Concat(over.AsEnumerable().Reverse().Select(p=>P(-p.x,p.y))).ToList();
        k.Plate(AcrossCar,arc.Concat(Kit.Offset(arc,.0500f,false).AsEnumerable().Reverse()).ToList(),null,7.5000f,7.7000f);
        // Alloy lining to the opening, kick panels, joint strips, exit signs.
        var arch=Notched(half,top,.060f,seg);k.Material="Alloy";
        k.Sweep(AcrossCar,Enumerable.Reverse(arch).ToList(),false,L(-.0035f,SaloonFace-.0020f,-.0020f,SaloonFace-.0038f,.0280f,SaloonFace-.0038f,.0295f,SaloonFace-.0020f,.0295f,VestibuleFace+.0020f,.0280f,VestibuleFace+.0038f,-.0020f,VestibuleFace+.0038f,-.0035f,VestibuleFace+.0020f));
        foreach(int side in new[]{-1,1})foreach(int s in new[]{-1,1})
        {
            Sided(k,side);float n=s<0?SaloonFace:VestibuleFace;
            KickToLining(k,half+.0295f,8f,s<0?.004f:.006f,n,s);
        }
        Plain(k);
        foreach(int s in new[]{-1,1})Sign(k,0,3.345f,s<0?SaloonFace:VestibuleFace,s,.300f,.100f,Doors.Print.Exit);
    }
    // Kick panel with an alloy top strip on a wall face.
    static void KickPanel(Kit k,Kit.Frame f,float a,float b,float n,int s,float low=Floor,float high=1.4600f)
    {
        k.Material="Kick";k.Plate(f,Kit.Rect(a,low,b,high),null,n-s*.0010f,n+s*.0022f,0,.0010f);
        k.Material="Alloy";k.Plate(f,Kit.Rect(a,high-.0020f,b,high+.0100f),null,n-s*.0016f,n+s*.0034f,0,.0014f);
    }
    // The same on a wall across the car, its outer end following the lining:
    // cut square it ran on into the space the open crew doors slide in.
    static void KickToLining(Kit k,float a,float z,float shy,float n,int s)
    {
        const float high=1.4600f;var panel=L(a,high,a,Floor);
        foreach(float y in new[]{Floor,1.3208f,1.4143f,high})panel.Add(P(LiningX(y,z)-shy,y));
        k.Material="Kick";k.Plate(AcrossCar,panel,null,n-s*.0010f,n+s*.0022f,0,.0010f);
        k.Material="Alloy";k.Plate(AcrossCar,Kit.Rect(a,high-.0020f,LiningX(high,z)-shy,high+.0100f),null,n-s*.0016f,n+s*.0034f,0,.0014f);
    }
    // Printed plate on a face across the car, readable from the side it faces.
    static void Sign(Kit k,float x,float y,float n,int s,float w,float h,Vector4 print,string plate="Black")
    {
        k.Material=plate;k.Plate(AcrossCar,Kit.Round(x-w*.5f,y-h*.5f,x+w*.5f,y+h*.5f,.005f,1),null,n-s*.0010f,n+s*.0050f,0,.0012f);
        // Looking along -z the right hand is -x; looking along +z it is +x.
        var right=Vector3.right*(s<0?1:-1);
        k.Decal(new Vector3(x,y,n+s*.0058f)-right*(w*.5f-.004f)-Vector3.up*(h*.5f-.004f),right*(w-.008f),Vector3.up*(h-.008f),Vector3.forward*s,print,"Print");
    }
    // Wired glass between flat riveted frames on both faces of a partition.
    static void RivetedGlass(Kit k,Kit glass,Kit.Frame f,IList<Vector2> window,float n0,float n1)
    {
        if(k.Lod<2)
        {
            k.Material="Alloy";var w=window.ToList();
            k.Sweep(f,w,true,L(.0300f,n0-.0008f,.0290f,n0-.0030f,-.0010f,n0-.0030f,-.0040f,n0-.0010f,-.0040f,n0+.0100f,.0010f,n0+.0100f,.0010f,n0-.0008f));
            k.Sweep(f,w,true,L(.0300f,n1+.0008f,.0290f,n1+.0030f,-.0010f,n1+.0030f,-.0040f,n1+.0010f,-.0040f,n1-.0100f,.0010f,n1-.0100f,.0010f,n1+.0008f));
            if(k.Fine)foreach(int s in new[]{-1,1})
                foreach(var p in Along(Kit.Offset(w,.0145f),.098f))
                    k.Lathe(f.At(p,s<0?n0-.0028f:n1+.0028f),f.n*s,L(.0042f,0,.0036f,.0014f,.0016f,.0020f),6);
        }
        if(glass==null)return;
        glass.Map=k.Map;glass.Cuts=k.Cuts;glass.CutsZ=k.CutsZ;glass.Material="WiredGlass";
        glass.Plate(f,Kit.Offset(window.ToList(),.0010f),null,(n0+n1)*.5f-.0030f,(n0+n1)*.5f+.0030f);
    }
    static IEnumerable<Vector2> Along(List<Vector2> loop,float spacing)
    {
        float total=0;for(int i=0;i<loop.Count;i++)total+=(loop[(i+1)%loop.Count]-loop[i]).magnitude;
        int count=Mathf.Max(4,Mathf.RoundToInt(total/spacing));float step=total/count,next=step*.5f,at=0;
        for(int i=0;i<loop.Count;i++)
        {
            var a=loop[i];var b=loop[(i+1)%loop.Count];float len=(b-a).magnitude;
            while(next<=at+len){yield return Vector2.Lerp(a,b,(next-at)/len);next+=step;}
            at+=len;
        }
    }
    static void CabFloor(Kit k)
    {
        Plain(k);
        var right=new List<Vector2>();
        foreach(float z in new[]{SaloonFace-.003f}.Concat(k.Lod>1?new[]{9f,10.0f}:Stations).Concat(new[]{Front+.010f}))right.Add(P(LiningX(1.3200f,z)+.006f,z));
        var outline=new List<Vector2>(right);outline.AddRange(Enumerable.Reverse(right).Select(p=>P(-p.x,p.y)));
        k.Material="FloorDark";k.Plate(Kit.AlongY,outline,null,Low,Floor);
        if(k.Lod>1)return;
        k.Material="Tread";k.Box(new Vector3(-.4160f,1.2920f,SaloonFace-.004f),new Vector3(.4160f,1.3062f,VestibuleFace+.004f),.0022f);
        if(!k.Fine)return;
        // Lift-out floor hatches, each in a thin alloy frame.
        foreach(var h in new[]{new Vector4(-.62f,7.93f,.62f,8.58f),new Vector4(-.27f,9.02f,.27f,9.72f)})
        {
            var hole=Kit.Round(h.x,h.y,h.z,h.w,.020f,3);
            k.Plate(Kit.AlongY,Kit.Offset(hole,.0110f),new IList<Vector2>[]{hole},1.3000f,1.3046f,0,.0007f);
            foreach(int s in new[]{-1,1})
            {
                float z=(h.y+h.w)*.5f,x=(h.x+h.z)*.5f+s*((h.z-h.x)*.5f-.085f);
                k.Lathe(new Vector3(x,1.3030f,z),Vector3.up,L(.0210f,0,.0210f,.0014f,.0195f,.0020f,.0120f,.0020f,.0110f,.0013f),18);
            }
        }
    }
    static void RoomCeiling(Kit k)
    {
        Plain(k);
        foreach(int side in new[]{-1,1})
        {
            var under=new List<Vector2>{P(side*(LiningX(3.205f)+.004f),3.2010f)};under.AddRange(Cove().Select(p=>P(side*p.x,p.y)));under.Add(P(0,Ceiling));
            var over=under.Select((p,i)=>i==0?P(p.x+side*.012f,p.y):i==under.Count-1?P(0,p.y+.012f):P(p.x+side*.006f,p.y+.011f)).Reverse();
            k.Material="Laminate";k.Plate(AcrossCar,under.Concat(over).ToList(),null,VestibuleFace-.002f,Front+.010f);
        }
        if(k.Lod>1)return;
        // Joint strips over the bulkhead line and down the corridor's sides.
        k.Material="Alloy";
        k.Plate(Kit.AlongY,Kit.Rect(-1.02f,8.268f,1.02f,8.284f),null,Ceiling-.0030f,Ceiling+.0040f,.0020f,0);
    }
    // Cab side window: z against height, 5 mm inside the glass edge.
    static List<Vector2> CabWindow(int seg){return Kit.Round(9.0790f,2.2960f,9.5360f,2.9940f,.040f,seg);}
    static void SideLining(Kit k,int side)
    {
        Nosed(k,side);k.Material="Laminate";var d=Doors.Crew(side);const float n0=.0880f,n1=Doors.Lining;
        // Vestibule walls stop at the crew doorway; the header covers the top.
        k.Plate(Kit.Side,Kit.Rect(VestibuleFace-.004f,1.296f,d.z0,3.2050f),null,n0,n1);
        k.Plate(Kit.Side,Kit.Rect(d.z1,1.296f,CabRear+.004f,3.2050f),null,n0,n1);
        k.Plate(Kit.Side,Kit.Rect(d.z0-.002f,3.1880f,d.z1+.002f,3.2050f),null,n0,n1);
        k.Material="CabPaint";
        var window=CabWindow(k.Seg(6));
        k.Plate(Kit.Side,Kit.Rect(CabRear+.004f,1.296f,Front+.006f,3.2050f),new IList<Vector2>[]{Kit.Offset(window,.0200f)},n0,n1);
        if(k.Lod>1)return;
        // Slim alloy frame lapping the lining, with a black seal at the glass.
        k.Material="Alloy";
        k.Sweep(Kit.Side,window,true,L(.0290f,n1-.0010f,.0290f,n1+.0030f,.0270f,n1+.0050f,.0035f,n1+.0050f,.0008f,n1+.0022f,.0008f,.0560f,.0070f,.0560f,.0070f,n1-.0010f));
        k.Material="Rubber";
        k.Sweep(Kit.Side,window,true,L(.0050f,.0610f,-.0030f,.0600f,-.0062f,.0560f,-.0068f,.0365f,.0180f,.0365f,.0180f,.0610f));
        KickPanel(k,Kit.Side,VestibuleFace+.002f,d.z0-.026f,n1,1);
        KickPanel(k,Kit.Side,CabFace+.002f,Front-.004f,n1,1);
    }
    static void CorridorWall(Kit k,int side)
    {
        Sided(k,side);float x0=Corridor,x1=Corridor+WallThick;
        k.Material="Laminate";
        k.Plate(Lengthways,Kit.Rect(CabRear+.004f,1.296f,10.2580f,Ceiling+.006f),null,x0,x1,0,0,"Laminate","CabPaint","Laminate");
        if(k.Lod>1)return;
        k.Material="Alloy";
        foreach(float z in new[]{9.300f,9.760f})k.Plate(Lengthways,Kit.Rect(z-.011f,1.4680f,z+.011f,Ceiling-.001f),null,x0-.0030f,x0+.0015f,.0018f,0);
        // Corner angle where the corridor opens into the vestibule.
        k.Plate(Kit.AlongY,L(x0-.0030f,CabRear-.0030f,x0+.0250f,CabRear-.0030f,x0+.0250f,CabRear+.0030f,x0+.0030f,CabRear+.0030f,x0+.0030f,CabRear+.0250f,x0-.0030f,CabRear+.0250f),null,Floor,Ceiling-.0005f);
        KickPanel(k,Lengthways,CabRear+.0250f,10.0900f,x0,-1);
        KickPanel(k,Lengthways,CabFace+.0040f,Front-.004f,x1,1);
        if(side<0)
        {
            // Dark curved handrail on the wall opposite the swinging door.
            k.Material="Black";
            k.Tube(Kit.Bend(new[]{new Vector3(x0,2.180f,8.98f),new Vector3(x0-.052f,2.180f,8.98f),new Vector3(x0-.052f,2.180f,10.02f),new Vector3(x0,2.180f,10.02f)},.045f,k.Seg(6)),.0150f,12);
            foreach(float z in new[]{8.98f,10.02f})k.Lathe(new Vector3(x0+.001f,2.180f,z),Vector3.left,L(.0300f,0,.0300f,.0050f,.0270f,.0070f,.0160f,.0070f),16);
        }
    }
    // Bulkhead between vestibule and cab, with the driver's doorway.
    public const float LeafHinge=.455f,LeafLatch=1.2220f,LeafLow=1.3130f,LeafHigh=3.2050f;
    static void Bulkhead(Kit k)
    {
        const float jamb=.4340f,latch=1.2280f,head=3.2110f;
        foreach(int side in new[]{-1,1})
        {
            Sided(k,side);var right=FlatOutline(1,CabRear,Corridor+.010f,.006f);
            List<Vector2> outline;
            if(side>0)
            {
                outline=L(Corridor+.010f,1.296f,jamb,1.296f,jamb,head,latch,head,latch,1.296f);outline.AddRange(right);
            }
            else{outline=L(Corridor+.010f,1.296f);outline.AddRange(right);}
            k.Material="Laminate";
            k.Plate(AcrossCar,outline,null,CabRear,CabFace,0,0,"Laminate","CabPaint","Alloy");
            if(k.Lod>1)continue;
            if(side>0)
            {
                // Flat alloy architrave on both faces and a stop on the cab side.
                k.Material="Alloy";
                var arch=L(latch,Floor,latch,head,jamb,head,jamb,Floor);
                k.Sweep(AcrossCar,arch,false,L(.0010f,CabRear-.0030f,.0300f,CabRear-.0030f,.0300f,CabRear+.0010f,.0010f,CabRear+.0010f));
                k.Sweep(AcrossCar,arch,false,L(-.0110f,CabFace+.0010f,-.0110f,CabFace+.0100f,-.0090f,CabFace+.0120f,.0290f,CabFace+.0120f,.0310f,CabFace+.0100f,.0310f,CabFace-.0010f,.0010f,CabFace-.0010f,.0010f,CabFace+.0010f));
            }
            else
            {
                // Second man's side: a locked equipment cupboard, not a doorway.
                foreach(int s in new[]{-1,1})
                {
                    float n=s<0?CabRear:CabFace;
                    // Dark meeting strip just under the door faces, so neither the wall nor the door edges show.
                    k.Material="Rubber";k.Plate(AcrossCar,Kit.Rect(.8400f,1.5240f,.8500f,3.1360f),null,n-s*.001f,n+s*.0112f);
                    foreach(int half in new[]{0,1})
                    {
                        float a=half==0?.470f:.848f,b=half==0?.842f:1.216f;
                        k.Material=s<0?"Laminate":"CabPaint";
                        k.Plate(AcrossCar,Kit.Round(a,1.520f,b,3.140f,.012f,k.Seg(3)),null,n-s*.001f,n+s*.0140f,0,.0025f);
                        float lockX=half==0?b-.045f:a+.045f;k.Material="Alloy";
                        foreach(float y in new[]{2.060f,2.700f})k.Lathe(new Vector3(lockX,y,n+s*.0135f),Vector3.forward*s,L(.0130f,0,.0130f,.0030f,.0115f,.0042f,.0045f,.0042f,.0045f,.0020f),14);
                        float hingeX=half==0?a-.004f:b+.004f;
                        foreach(float y in new[]{1.700f,2.330f,2.960f})k.Tube(new[]{new Vector3(hingeX,y-.040f,n+s*.0060f),new Vector3(hingeX,y+.040f,n+s*.0060f)},.0065f,8);
                    }
                }
                KickToLining(k,Corridor+.028f,8f,.006f,CabRear,-1);
            }
        }
        Plain(k);
        if(k.Lod<2)
        {
            Sign(k,-1.030f,2.420f,CabRear-.0140f,-1,.180f,.060f,Doors.Print.NoEntry,"Alloy");
            Sign(k,-.655f,2.440f,CabRear-.0140f,-1,.090f,.084f,Doors.Print.Warning,"Alloy");
        }
    }
    static readonly Vector2 GlassLow=new Vector2(.5663f,2.4466f),GlassHigh=new Vector2(1.1709f,3.4177f);
    static void FrontLining(Kit k,int side)
    {
        Sided(k,side);const float back=10.1650f;int seg=k.Seg(8);
        var glass=Kit.Round(GlassLow.x,GlassLow.y,GlassHigh.x,GlassHigh.y,.140f,seg);
        var outline=L(Corridor+.010f,1.296f);outline.AddRange(FlatOutline(1,Front,Corridor+.010f,.004f));
        k.Material="CabPaint";k.Plate(AcrossCar,outline,new IList<Vector2>[]{Kit.Offset(glass,.0160f)},Front,back);
        // The lining turns in towards the glass and meets a slim black gasket.
        k.Sweep(AcrossCar,glass,true,L(.0240f,Front+.0010f,.0240f,Front-.0020f,.0222f,Front-.0038f,.0085f,Front-.0038f,.0030f,Front-.0018f,-.0010f,Front+.0040f,-.0150f,10.2370f,-.0085f,10.2370f,.0065f,Front+.0110f,.0065f,Front+.0010f));
        k.Material="Rubber";
        k.Sweep(AcrossCar,glass,true,L(-.0090f,10.2350f,-.0140f,10.2300f,-.0190f,10.2288f,-.0262f,10.2320f,-.0305f,10.2400f,-.0310f,10.2600f,-.0090f,10.2600f));
        if(k.Lod<2)KickToLining(k,Corridor+WallThick+.004f,Front,.004f,Front,-1);
    }

    // ---- luggage rack ends in the saloon ---------------------------------------------
    // Slabs along the car: gangway end, both sides of each vestibule, cab end.
    public static readonly float[][] RackSlabs={new[]{-10.068f,-10.012f},new[]{-4.809f,-4.754f},new[]{-2.627f,-2.570f},new[]{2.729f,2.785f},new[]{4.652f,4.684f},new[]{7.654f,7.685f}};
    // A low upstand at the front of the shelf that sweeps up in a hollow curve to
    // the cove, leaving the upper front corner of the rack open. It stands a few
    // millimetres proud of the shelf, whose own ends stay inside it.
    public static void RackEnds(Kit k,string car)
    {
        k.Material="RackEnd";
        foreach(var slab in RackSlabs)foreach(int side in new[]{-1,1})
        {
            // The cab-end bracket stops short of the new partition.
            Sided(k,side);bool cab=slab[0]>7f;
            var front=new Vector2(.7370f,3.2600f);var lip=new Vector2(front.x,3.3600f);var cove=new Vector2(.8600f,3.5727f);var pull=new Vector2(cove.x,lip.y);
            var outline=new List<Vector2>{front,new Vector2(1.2460f,3.1580f),new Vector2(1.0030f,3.5410f),new Vector2(.9000f,3.5980f)};
            int n=k.Seg(10);for(int i=n;i>=0;i--){float u=(float)i/n;outline.Add((1-u)*(1-u)*lip+2*u*(1-u)*pull+u*u*cove);}
            k.Plate(AcrossCar,outline,null,slab[0],cab?7.6600f:slab[1],.0030f,.0030f);
        }
        // The lining and the cove above it never met: a slot runs the length of the
        // car, behind the racks except for a short way either side of each doorway.
        // A moulding covers it there. Car B's cove starts higher on the left.
        k.Material="Wall";
        foreach(var gap in new[]{new[]{-4.8000f,-4.4150f},new[]{-2.9600f,-2.5800f},new[]{2.7400f,3.0050f},new[]{4.4500f,4.6750f}})foreach(int side in new[]{-1,1})
        {
            Sided(k,side);
            k.Plate(AcrossCar,car=="B"&&side<0?
                L(1.2436f,3.1540f,1.2540f,3.1436f,1.2570f,3.1600f,1.2130f,3.2890f,1.2090f,3.2870f,1.2030f,3.2790f,1.2060f,3.2700f,1.2350f,3.2050f):
                L(1.2436f,3.1540f,1.2540f,3.1436f,1.2570f,3.1600f,1.2400f,3.2230f,1.2384f,3.2210f,1.2336f,3.2130f,1.2350f,3.2050f),null,gap[0],gap[1]);
        }
        foreach(int side in new[]{-1,1})
        {
            Sided(k,side);
            // Ahead of the cab's side window you could look between lining and skin.
            k.Material="CabPaint";k.Plate(AcrossCar,L(1.2550f,1.9500f,1.3435f,1.9500f,1.3380f,2.3000f,1.3275f,3.0500f,1.2380f,3.0500f),null,10.0300f,10.0400f);
        }
        Plain(k);
    }

    // ---- saloon windows ------------------------------------------------------------
    // Middle of each pane, how x runs with height and along the car, half its width
    // and height, and how far in from the glass the surround stands.
    static readonly float[][] Panes=
    {
        new[]{1.3314f,2.5928f,-8.6011f,-.0554f,.00328f,.8915f,.4050f,.0715f},new[]{1.3356f,2.5930f,-6.2439f,-.0591f,.00111f,.9000f,.4060f,.0655f},
        new[]{1.3380f,2.5939f,-1.1008f,-.0606f,0,.9010f,.4065f,.0655f},new[]{1.3380f,2.5938f,1.1823f,-.0606f,0,.8995f,.4065f,.0655f},new[]{1.3382f,2.5924f,6.2925f,-.0606f,0,.9005f,.4060f,.0655f}
    };
    static Kit.Frame PaneFrame(float[] w)
    {return new Kit.Frame(new Vector3(w[0],w[1],w[2]),new Vector3(w[4],0,1).normalized,new Vector3(w[3],1,0).normalized,new Vector3(-1,w[3],w[4]).normalized);}
    // Where a corner of the lining belongs: the edge of the source's hole stood in
    // front of the glass in places, so it is taken back under the flat of the surround.
    public static Vector3 ClearOfPane(Vector3 p)
    {
        const float round=.0800f,under=.0280f;float side=Mathf.Sign(p.x);var q=new Vector3(p.x*side,p.y,p.z);
        foreach(var w in Panes)
        {
            var f=PaneFrame(w);var r=q-f.o;float a=Vector3.Dot(r,f.u),b=Vector3.Dot(r,f.v),n=Vector3.Dot(r,f.n);
            if(n<.040f||n>.075f)continue;
            float x=Mathf.Abs(a)-(w[5]-round),y=Mathf.Abs(b)-(w[6]-round);var over=new Vector2(Mathf.Max(x,0),Mathf.Max(y,0));
            float d=FromPane(w,a,b);if(d<-.030f||d>under-.001f)continue;
            var away=over.sqrMagnitude>1e-8f?over.normalized:x>y?Vector2.right:Vector2.up;
            q+=f.u*(Mathf.Sign(a)*away.x*(under-d))+f.v*(Mathf.Sign(b)*away.y*(under-d));return new Vector3(q.x*side,q.y,q.z);
        }
        return p;
    }
    // How far a point lies outside the round-cornered outline of a pane.
    static float FromPane(float[] w,float a,float b)
    {float x=Mathf.Abs(a)-(w[5]-.0800f),y=Mathf.Abs(b)-(w[6]-.0800f);return new Vector2(Mathf.Max(x,0),Mathf.Max(y,0)).magnitude+Mathf.Min(Mathf.Max(x,y),0)-.0800f;}
    // With both ends clear, a long edge can still cut across the corner of a pane.
    // 1 for one that does and runs along the car, 2 for one that runs up and down.
    public static int CrossesPane(Vector3 from,Vector3 to)
    {
        if(from.x*to.x<=0)return 0;from.x=Mathf.Abs(from.x);to.x=Mathf.Abs(to.x);
        foreach(var w in Panes)
        {
            var f=PaneFrame(w);Vector3 p=from-f.o,q=to-f.o;float n0=Vector3.Dot(p,f.n),n1=Vector3.Dot(q,f.n);if(Mathf.Min(n0,n1)<.040f||Mathf.Max(n0,n1)>.075f)continue;
            float a0=Vector3.Dot(p,f.u),a1=Vector3.Dot(q,f.u),b0=Vector3.Dot(p,f.v),b1=Vector3.Dot(q,f.v),least=1;
            for(int i=0;i<=60;i++)least=Mathf.Min(least,FromPane(w,Mathf.Lerp(a0,a1,i/60f),Mathf.Lerp(b0,b1,i/60f)));
            if(least>-.030f&&least<.0195f)return Mathf.Abs(a1-a0)>Mathf.Abs(b1-b0)?1:2;
        }
        return 0;
    }
    // Where an end of such an edge goes: straight out from the side it runs along.
    public static Vector3 SquareToPane(Vector3 p,int way)
    {
        const float clear=.0205f;float side=Mathf.Sign(p.x);var q=new Vector3(p.x*side,p.y,p.z);
        foreach(var w in Panes)
        {
            var f=PaneFrame(w);var r=q-f.o;float a=Vector3.Dot(r,f.u),b=Vector3.Dot(r,f.v),n=Vector3.Dot(r,f.n);
            if(n<.040f||n>.075f||Mathf.Abs(a)>w[5]+.1f||Mathf.Abs(b)>w[6]+.1f)continue;
            if((way&1)!=0&&Mathf.Abs(b)<w[6]+clear)q+=f.v*(Mathf.Sign(b)*(w[6]+clear)-b);
            if((way&2)!=0&&Mathf.Abs(a)<w[5]+clear)q+=f.u*(Mathf.Sign(a)*(w[5]+clear)-a);
            return new Vector3(q.x*side,q.y,q.z);
        }
        return p;
    }
    // The source cut a rough hole in the lining 15 to 59 mm bigger than each pane
    // and left the space between them open to the back of the body skin. A moulded
    // surround covers the edge, runs out to the glass and ends in a black gasket.
    public static void WindowFrames(Kit k,string car)
    {
        foreach(int side in new[]{-1,1})for(int i=car=="B"&&side<0?1:0;i<Panes.Length;i++)
        {
            Sided(k,side);var w=Panes[i];float front=w[7];var f=PaneFrame(w);
            var pane=Kit.Round(-w[5],-w[6],w[5],w[6],.0800f,k.Seg(7));
            k.Material="Black";
            if(k.Lod==0)k.Sweep(f,pane,true,L(-.0120f,.0006f,-.0115f,.0045f,-.0085f,.0075f,-.0040f,.0085f,.0060f,.0085f,.0060f,.0006f));
            else k.Sweep(f,pane,true,L(-.0120f,.0006f,-.0095f,.0080f,.0060f,.0080f,.0060f,.0006f));
            k.Material="Laminate";float foot=front-.0170f;
            if(k.Lod==0)k.Sweep(f,pane,true,L(-.0040f,.0070f,.0060f,front-.0155f,.0076f,front-.0085f,.0106f,front-.0036f,.0150f,front-.0008f,.0200f,front,.0605f,front,.0650f,front-.0014f,.0680f,front-.0052f,.0680f,foot));
            else k.Sweep(f,pane,true,L(-.0040f,.0070f,.0070f,front-.0110f,.0190f,front,.0620f,front,.0680f,front-.0050f,.0680f,foot));
        }
        Plain(k);
    }

    // ---- fittings that do not move -------------------------------------------------
    static void Dressing(Kit k)
    {
        Plain(k);
        // Framed ceiling lights over the vestibule, the corridor and both cabs.
        Light(k,VestibuleLamp,false);Light(k,CorridorLamp,false);Light(k,DriverLamp,true);
        Light(k,new Vector4(-DriverLamp.x,DriverLamp.y,DriverLamp.z,DriverLamp.w),true);
        // Passenger alarm on the saloon partition, by the opening.
        foreach(int side in new[]{1})
        {
            Sided(k,side);k.Material="PoleRed";
            k.Plate(AcrossCar,Kit.Round(.4620f,2.6900f,.5380f,2.8100f,.008f,3),null,VestibuleFace-.001f,VestibuleFace+.0260f,0,.0030f);
            k.Material="Alloy";
            k.Tube(Kit.Bend(new[]{new Vector3(.4800f,2.7180f,VestibuleFace+.0220f),new Vector3(.4800f,2.7180f,VestibuleFace+.0430f),new Vector3(.5200f,2.7180f,VestibuleFace+.0430f),new Vector3(.5200f,2.7180f,VestibuleFace+.0220f)},.0070f,3),.0045f,8);
        }
        Plain(k);
        Sign(k,.4980f,2.6450f,VestibuleFace,1,.088f,.036f,Doors.Print.Alarm,"Alloy");
        SecondMan(k);
    }
    // The covers over the vestibule and corridor light up, so they are fitted by
    // Class150PassengerLighting as separate parts.
    public static readonly Vector4 VestibuleLamp=new Vector4(0,8.050f,.560f,.200f),CorridorLamp=new Vector4(0,9.500f,.200f,.560f),DriverLamp=new Vector4(.800f,9.300f,.300f,.200f);
    static List<Vector2> LampHole(float w,float d){const float rim=.018f;return Kit.Round(rim-w*.5f,rim-d*.5f,w*.5f-rim,d*.5f-rim,.006f,3);}
    static Kit.Frame Under(Vector4 lamp){return new Kit.Frame(new Vector3(lamp.x,Ceiling,lamp.y),Vector3.right,Vector3.forward,Vector3.down);}
    public static void LampCover(Kit k,Vector4 lamp,float proud=0)
    {k.Material="CabLamp";k.Plate(Under(lamp),Kit.Offset(LampHole(lamp.z,lamp.w),proud>0?-.0025f:.0010f),null,.0020f,.0140f+proud,0,proud>0?.0015f:.0030f);}
    static void Light(Kit k,Vector4 lamp,bool cover)
    {
        // Hangs under the ceiling: alloy frame round a shallow opal cover.
        var down=Under(lamp);float w=lamp.z,d=lamp.w;
        k.Material="Alloy";k.Plate(down,Kit.Round(-w*.5f,-d*.5f,w*.5f,d*.5f,.018f,4),new IList<Vector2>[]{LampHole(w,d)},-.001f,.0170f,0,.0030f);
        if(cover)LampCover(k,lamp);
        k.Material="Black";
        foreach(int a in new[]{-1,1})foreach(int b in new[]{-1,1})k.Lathe(down.At(a*(w*.5f-.009f),b*(d*.5f-.009f),.0165f),Vector3.down,L(.0036f,0,.0030f,.0010f),6);
    }
    static void SecondMan(Kit k)
    {
        Sided(k,-1);
        // Tip-up seat on the bulkhead, seen through the left windscreen.
        k.Material="CabCloth";
        k.Plate(AcrossCar,Kit.Round(.640f,1.960f,1.060f,2.400f,.050f,5),null,CabFace+.030f,CabFace+.095f,.004f,.018f);
        k.Plate(Kit.AlongY,Kit.Round(.640f,CabFace+.060f,1.060f,CabFace+.400f,.050f,5),null,1.765f,1.835f,.012f,.018f);
        k.Material="Black";
        k.Box(new Vector3(.620f,1.745f,CabFace+.012f),new Vector3(1.080f,1.767f,CabFace+.370f),.004f);
        foreach(float x in new[]{.660f,1.040f})k.Tube(Kit.Bend(new[]{new Vector3(x,1.480f,CabFace+.016f),new Vector3(x,1.500f,CabFace+.060f),new Vector3(x,1.748f,CabFace+.330f)},.05f,4),.0120f,10);
        // Cupboard and shelf under the windscreen.
        k.Material="CabGrey";
        k.Box(new Vector3(.440f,Floor,9.850f),new Vector3(1.140f,2.060f,10.146f),.006f);
        k.Material="Black";k.Box(new Vector3(.428f,2.060f,9.832f),new Vector3(1.152f,2.086f,10.148f),.006f);
        k.Material="CabGrey";
        foreach(int i in new[]{0,1}){float a=.462f+i*.338f;k.Plate(AcrossCar,Kit.Round(a,1.400f,a+.318f,2.020f,.008f,3),null,9.8420f,9.8520f,.0025f,0);
            k.Material="Alloy";k.Lathe(new Vector3(a+(i==0?.282f:.036f),1.760f,9.8425f),Vector3.back,L(.0130f,0,.0130f,.0030f,.0115f,.0042f,.0045f,.0042f,.0045f,.0020f),14);k.Material="CabGrey";}
        // Fire extinguisher in its bracket by the corridor wall.
        k.Material="PoleRed";k.Lathe(new Vector3(.490f,1.420f,9.320f),Vector3.up,L(.0500f,0,.0600f,.0100f,.0620f,.0300f,.0620f,.3900f,.0520f,.4350f,.0260f,.4620f,.0220f,.4700f),22);
        k.Material="Black";k.Lathe(new Vector3(.490f,1.888f,9.320f),Vector3.up,L(.0200f,0,.0200f,.0280f,.0120f,.0340f),12);
        k.Tube(Kit.Bend(new[]{new Vector3(.490f,1.905f,9.320f),new Vector3(.560f,1.905f,9.320f),new Vector3(.562f,1.660f,9.330f)},.040f,5),.0080f,8);
        k.Material="Alloy";k.Box(new Vector3(.402f,1.660f,9.250f),new Vector3(.432f,1.690f,9.390f),.003f);
        // Grab rail beside the windscreen.
        k.Material="Alloy";
        k.Tube(Kit.Bend(new[]{new Vector3(.500f,2.550f,Front),new Vector3(.500f,2.550f,Front-.050f),new Vector3(.500f,3.050f,Front-.050f),new Vector3(.500f,3.050f,Front)},.025f,5),.0100f,10);
        Plain(k);
    }

    // ---- doors across the car ------------------------------------------------------------
    // Leaf shapes are given closed, in car coordinates.
    public static void PartitionLeaf(Kit k,Kit glass)
    {
        Plain(k);const float n0=8.8110f,n1=8.8490f;
        var window=Kit.Round(.600f,2.130f,1.070f,3.030f,.075f,k.Seg(8));
        k.Material="Laminate";
        k.Plate(AcrossCar,Kit.Rect(LeafHinge,LeafLow,LeafLatch,LeafHigh),new IList<Vector2>[]{window},n0,n1,.0012f,.0012f,"Laminate","CabPaint","Alloy");
        // Half-round hinge stile turning about the pin.
        k.Material="Alloy";k.Plate(Kit.AlongY,Kit.Circle(LeafHinge,8.8300f,.0190f,k.Lod==0?20:10),null,LeafLow,LeafHigh);
        RivetedGlass(k,glass,AcrossCar,window,n0,n1);
        if(k.Lod>1)return;
        foreach(int s in new[]{-1,1})
        {
            float n=s<0?n0:n1;KickPanel(k,AcrossCar,.486f,1.206f,n,s,LeafLow+.010f,1.600f);
            Doors.LeverPlate(k,AcrossCar,1.150f,2.030f,n,s,-1);
        }
        Sign(k,.835f,1.900f,n0,-1,.190f,.063f,Doors.Print.NoEntry,"Alloy");
    }
    // Yellow gangway door in the nose. Flush pulls: it folds against the wall.
    public const float FrontLow=1.3850f,FrontHigh=3.3480f;
    public static void FrontLeaf(Kit k)
    {
        Plain(k);const float a=-.3520f,b=.3600f,n0=10.2120f,n1=10.2570f;
        var pull=Kit.Round(-.3000f,2.0450f,-.2560f,2.1750f,.010f,k.Seg(4));
        k.Material="Laminate";
        k.Plate(AcrossCar,Kit.Rect(a,FrontLow,b,FrontHigh),k.Lod<2?new IList<Vector2>[]{pull}:null,n0,n1,.0015f,.0030f,"Laminate","FrontYellow","FrontYellow");
        if(k.Lod>1)return;
        Doors.FlushPull(k,AcrossCar,-.2780f,2.1100f,n0,n1);
        // Pressed stiffening panel outside, kick panel and signs inside.
        k.Material="FrontYellow";
        k.Plate(AcrossCar,Kit.Round(-.2150f,1.5200f,.2900f,3.2300f,.040f,k.Seg(5)),null,n1-.0010f,n1+.0045f,0,.0035f);
        KickPanel(k,AcrossCar,a+.012f,b-.012f,n0,-1,FrontLow+.012f,1.640f);
        Sign(k,.020f,2.600f,n0,-1,.240f,.080f,Doors.Print.NoEntry,"Alloy");
    }
    public static void FrontDoorway(Kit k)
    {
        Plain(k);
        var hole=Kit.Rect(-.3440f,1.3770f,.3530f,3.3380f);
        k.Material="Black";
        k.Plate(AcrossCar,Kit.Rect(-.4250f,1.2700f,.4250f,3.4400f),new IList<Vector2>[]{hole},10.2600f,10.2860f,0,.0030f);
        // Dark valance closing the recess under the headlights.
        k.Material="Underframe";
        foreach(int side in new[]{-1,1})
        {
            k.Box(new Vector3(side*.400f,1.2580f,10.2250f),new Vector3(side*.9000f,1.5260f,10.2610f),.0010f);
            k.Box(new Vector3(side*.8980f,1.3142f,10.2250f),new Vector3(side*1.1835f,1.5136f,10.2600f),.0010f);
        }
        if(k.Lod>1)return;
        // Seal the leaf closes on, header panel and the step up to the gangway.
        k.Material="Rubber";
        k.Sweep(AcrossCar,hole,true,L(-.0060f,10.2590f,.0060f,10.2575f,.0060f,10.2650f,-.0060f,10.2650f));
        k.Material="Laminate";k.Box(new Vector3(-Corridor-.004f,3.3560f,10.1700f),new Vector3(Corridor+.004f,Ceiling+.045f,10.2600f),.0030f);
        // The ceiling stops 10 mm short of that panel; this closes the slit from above.
        k.Box(new Vector3(-Corridor-.004f,Ceiling+.0010f,10.1500f),new Vector3(Corridor+.004f,Ceiling+.0440f,10.1720f),.0010f);
        Sign(k,0,3.4130f,10.1700f,-1,.300f,.092f,Doors.Print.Exit);
        Step(k,10.1100f,10.2600f,-1,Corridor+.004f,-.3440f,.3530f);
    }
    // Raised sill at an end door: dark riser, ribbed tread, yellow nosing.
    static void Step(Kit k,float a,float b,int faces,float half,float x0,float x1)
    {
        const float top=1.3700f;k.Material="Kick";
        k.Box(new Vector3(-half,Low,a),new Vector3(half,top,b),.0020f);
        k.Material="Tread";float edge=faces<0?a:b;
        if(k.Fine)for(float z=Mathf.Min(a,b)+.0315f;z<Mathf.Max(a,b)-.016f;z+=.0140f)k.Box(new Vector3(-half+.012f,top-.001f,z),new Vector3(half-.012f,top+.0030f,z+.0070f),.0011f);
        k.Material="Yellow";k.Box(new Vector3(-half+.001f,top-.022f,edge+faces*.0024f),new Vector3(half-.001f,top+.0036f,edge-faces*.0240f),.0022f);
    }
    // Grey laminate door at the inter-car gangway, opening into the saloon.
    public const float RearLow=1.3800f,RearHigh=3.2550f;
    public static void RearLeaf(Kit k,Kit glass)
    {
        Plain(k);const float a=-.3520f,b=.3600f,n0=-10.3030f,n1=-10.2630f;
        var window=Kit.Round(-.2350f,2.0800f,.0450f,3.0400f,.060f,k.Seg(7));
        k.Material="Laminate";
        k.Plate(AcrossCar,Kit.Rect(a,RearLow,b,RearHigh),new IList<Vector2>[]{window},n0,n1,.0012f,.0012f,"Laminate","Laminate","Alloy");
        RivetedGlass(k,glass,AcrossCar,window,n0,n1);
        if(k.Lod>1)return;
        foreach(int s in new[]{-1,1})KickPanel(k,AcrossCar,a+.012f,b-.012f,s<0?n0:n1,s,RearLow+.010f,1.660f);
        Doors.LeverPlate(k,AcrossCar,.2900f,2.2300f,n1,1,-1,"PoleRed");
    }
    public static void RearDoorway(Kit k)
    {
        Plain(k);var hole=Kit.Rect(-.3560f,1.3720f,.3660f,3.2620f);
        k.Material="Grey";
        k.Plate(AcrossCar,Kit.Rect(-.4800f,1.2800f,.4800f,3.3700f),new IList<Vector2>[]{hole},-10.2620f,-10.2100f);
        if(k.Lod>1)return;
        // Laminate surround over the cut edge of the end wall, alloy inside it.
        k.Material="Laminate";
        k.Plate(AcrossCar,Kit.Round(-.5200f,1.2800f,.5200f,3.4300f,.010f,k.Seg(3)),new IList<Vector2>[]{Kit.Offset(hole,.0240f)},-10.2140f,-10.2040f,0,.0025f);
        k.Material="Alloy";
        k.Plate(AcrossCar,Kit.Offset(hole,.0270f),new IList<Vector2>[]{hole},-10.2130f,-10.2000f,0,.0030f);
        k.Material="Rubber";
        k.Sweep(AcrossCar,hole,true,L(-.0060f,-10.2610f,.0060f,-10.2625f,.0060f,-10.2550f,-.0060f,-10.2550f));
        Sign(k,.0050f,3.3600f,-10.2040f,1,.300f,.100f,Doors.Print.Exit);
        Step(k,-10.3200f,-10.1200f,1,.3650f,-.356f,.366f);
        // The saloon floor stops short of the end wall; carry it through.
        k.Material="FloorLight";k.Box(new Vector3(-1.3000f,1.2700f,-10.2200f),new Vector3(1.3000f,1.3058f,-9.9700f),.0030f);
    }

    // ---- car B's toilet ------------------------------------------------------------------
    // Curved sliding door in the rounded corner of the toilet. Plans are x and z,
    // walking to the right as seen from the saloon: the face of the old door, and
    // the outside of the wall round it.
    static readonly Vector2[] ToiletFace={Kit.P(-.124f,-7.728f),Kit.P(-.161f,-7.638f),Kit.P(-.208f,-7.560f),Kit.P(-.266f,-7.496f),Kit.P(-.330f,-7.439f),Kit.P(-.398f,-7.388f),Kit.P(-.473f,-7.345f),Kit.P(-.558f,-7.314f),Kit.P(-.653f,-7.297f)};
    static readonly Vector2[] ToiletWall={Kit.P(-.097f,-7.796f),Kit.P(-.097f,-7.696f),Kit.P(-.135f,-7.606f),Kit.P(-.182f,-7.528f),Kit.P(-.240f,-7.463f),Kit.P(-.303f,-7.406f),Kit.P(-.372f,-7.356f),Kit.P(-.447f,-7.312f),Kit.P(-.532f,-7.282f),Kit.P(-.627f,-7.264f),Kit.P(-.727f,-7.2643f)};
    // Wraps parts modelled flat (x out from the wall, z along it) round a plan.
    static void Wrapped(Kit k,Vector2[] plan,float[] along)
    {
        int n=plan.Length;var side=new Vector2[n-1];var corner=new Vector2[n];
        for(int i=1;i<n;i++){var d=plan[i]-plan[i-1];along[i]=along[i-1]+d.magnitude;d=d.normalized;side[i-1]=Kit.P(d.y,-d.x);}
        for(int i=0;i<n;i++)
        {var a=side[Mathf.Max(0,i-1)];var b=side[Mathf.Min(n-2,i)];corner[i]=(a+b)/(1+Vector2.Dot(a,b));}
        k.Map=p=>
        {
            int i=0;while(i<n-2&&p.z>along[i+1])i++;float f=(p.z-along[i])/(along[i+1]-along[i]);
            var q=Vector2.LerpUnclamped(plan[i],plan[i+1],f)+Vector2.Lerp(corner[i],corner[i+1],f)*p.x;return new Vector3(q.x,p.y,q.y);
        };
        k.Cuts=new float[0];k.CutsZ=along;
    }
    public static void ToiletDoor(Kit k)
    {
        const float head=3.3790f,leaf=.0120f,grip=.0560f;var f=Kit.Side;var along=new float[ToiletFace.Length];Wrapped(k,ToiletFace,along);float wide=along[along.Length-1];
        k.Material="ToiletDoor";
        k.Plate(f,Kit.Rect(.0100f,Floor+.0120f,wide-.0100f,head-.0100f),null,-.0100f,leaf,0,.0015f,"Black","ToiletDoor","Alloy");
        k.Material="Rubber";
        foreach(float at in new[]{0,wide-.0085f})k.Plate(f,Kit.Rect(at,Floor+.0040f,at+.0085f,head),null,-.0100f,.0060f,0,.0010f);
        k.Plate(f,Kit.Rect(.0085f,head-.0085f,wide-.0085f,head),null,-.0100f,.0060f,0,.0010f);
        k.Material="Alloy";
        k.Plate(new Kit.Frame(Vector3.zero,Vector3.forward,Vector3.right,Vector3.up),Kit.Rect(0,-.0100f,wide,.0446f),null,Floor-.0010f,Floor+.0035f,0,.0012f);
        KickPanel(k,f,.0220f,wide-.0220f,leaf,1,Floor+.0240f,1.5600f);
        // Upright pull at the leading edge, with the lock's indicator above it.
        k.Material="Alloy";
        foreach(float y in new[]{2.0300f,2.3300f})k.Lathe(f.At(grip,y,leaf-.0005f),f.n,L(.0150f,0,.0150f,.0040f,.0130f,.0055f),16);
        k.Tube(Kit.Bend(new[]{f.At(grip,2.0300f,leaf+.0010f),f.At(grip,2.0300f,.0520f),f.At(grip,2.3300f,.0520f),f.At(grip,2.3300f,leaf+.0010f)},.0160f,k.Seg(4)),.0095f,12);
        k.Printed(f,Kit.Round(.0170f,2.4400f,.0950f,2.4800f,.0040f,k.Seg(3)),leaf-.0010f,leaf+.0030f,.0010f,"Alloy","Print",new Vector4(.0200f,2.4425f,.0920f,2.4775f),Doors.Print.Vacant);
        float mid=wide*.5f;
        k.Printed(f,Kit.Round(mid-.0800f,2.7800f,mid+.0800f,2.9800f,.0060f,k.Seg(3)),leaf-.0010f,leaf+.0030f,.0010f,"Alloy","Print",new Vector4(mid-.0770f,2.7830f,mid+.0770f,2.9770f),Doors.Print.Toilet);
        // Trim round the opening, on the outside of the wall.
        var wall=new float[ToiletWall.Length];Wrapped(k,ToiletWall,wall);float a=wall[1],b=wall[wall.Length-2];
        k.Material="Alloy";k.Sweep(f,new[]{Kit.P(b,Floor-.0030f),Kit.P(b,head),Kit.P(a,head),Kit.P(a,Floor-.0030f)},false,L(-.0020f,-.0010f,.0280f,-.0010f,.0280f,.0030f,.0262f,.0048f,-.0002f,.0048f,-.0020f,.0030f));
        Plain(k);
    }
}
