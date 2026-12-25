using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// The Class 150's bodyside doors modelled as they are built: thin leaves that
// follow the bodyside and run inside the cavity between skin and lining, with
// their own seals, glazing, frames, headers, thresholds and one button plate.
// Proportions follow published photographs of the class; every surface here is
// modelled from scratch. Pure geometry, shared by the builder and the viewer.
public static class Class150DoorShapes
{
    public const float Floor=1.29643f;
    // Finishes painted with the bodyside keep zero UVs so the weathering pass
    // projects the same wear across body and door.
    public static readonly string[] BodyPaint={"BodyRed","BodyWhite"};

    // Outer skin measured on the imported body: x against height.
    public static readonly float[] SkinY={1.1721f,1.2612f,1.3208f,1.4143f,1.5135f,3.2002f,3.2439f};
    static readonly float[] SkinX={1.3297f,1.3797f,1.4097f,1.4328f,1.4436f,1.3413f,1.3386f};
    public static readonly float[] Knees={1.3208f,1.4143f,1.5135f,2.3600f,3.2002f};
    // Lining stands this far inside the skin at every height that matters here.
    public const float Lining=.0975f;
    public static float Skin(float y)
    {
        int i=1;while(i<SkinY.Length-1&&y>SkinY[i])i++;
        return Mathf.LerpUnclamped(SkinX[i-1],SkinX[i],(y-SkinY[i-1])/(SkinY[i]-SkinY[i-1]));
    }
    public static Func<Vector3,Vector3> OnSide(int side,float centre)
    {return p=>new Vector3(side*(Skin(p.y)-p.x),p.y,centre+p.z);}
    public static Func<Vector3,Vector3> Across(int side)
    {return p=>new Vector3(side*p.x,p.y,p.z);}

    public sealed class Doorway
    {
        public string name;public int side;public bool crew;
        // Clear opening in the body skin, and the hole the old split left.
        public float z0,z1,top,radius=.100f,holeZ0,holeZ1,holeTop;
        // Width of the control pillar that fits beside each jamb.
        public float pillarLow,pillarHigh;
        public float Centre{get{return(z0+z1)*.5f;}}
        public float Half{get{return(z1-z0)*.5f;}}
    }
    public static Doorway Passenger(int side,bool front)
    {
        float a=front?3.0246f:-4.3314f,b=front?4.4314f:-2.94145f;
        return new Doorway{name="Passenger"+(side<0?"Left":"Right")+(front?"Front":"Rear"),side=side,z0=a,z1=b,top=3.1955f,
            holeZ0=a,holeZ1=b,holeTop=3.1955f,pillarLow=.086f,pillarHigh=.086f};
    }
    public static Doorway Crew(int side)
    {
        return new Doorway{name="Cab"+(side<0?"Left":"Right"),side=side,crew=true,z0=8.0395f,z1=8.7385f,top=3.190f,
            holeZ0=8.0497f,holeZ1=8.7303f,holeTop=3.2443f};
    }
    public static IEnumerable<Doorway> All()
    {
        foreach(int side in new[]{-1,1}){yield return Passenger(side,true);yield return Passenger(side,false);yield return Crew(side);}
    }

    // Leaf planes, as depth in from the skin.
    public const float LeafOut=.0400f,LeafIn=.0740f;
    const float LeafLow=1.3130f,LeafHigh=3.2180f;
    const float PassengerPocket=.020f;
    // Travel leaves the leading rubber just showing in the opening.
    public static float Travel(Doorway d){return d.crew?.668f:d.Half-.026f;}

    public static List<Vector2> L(params float[] v){var r=new List<Vector2>();for(int i=0;i<v.Length;i+=2)r.Add(new Vector2(v[i],v[i+1]));return r;}
    public static IList<Vector2>[] Holes(params IList<Vector2>[] h){return h;}

    // ---- leaves -------------------------------------------------------------
    // fore: +1 for the leaf nearer the cab, -1 for the other one.
    public static void PassengerLeaf(Class150Kit k,Doorway d,int fore)
    {
        k.Map=OnSide(d.side,d.Centre);k.Cuts=Knees;float t=fore;
        Leaf(k,t*.019f,t*(d.Half+PassengerPocket),t*.152f,t*.540f);
        Nose(k,t*.0015f,t*.0290f);
        if(k.Lod<2)
        {
            // Striped edge marking beside the seam, outside and in.
            foreach(bool inside in new[]{false,true})
            {
                float face=inside?LeafIn+.0016f:LeafOut-.0016f,y0=inside?1.72f:2.30f,y1=3.02f;
                k.Material="Yellow";
                k.Plate(Class150Kit.Side,Class150Kit.Rect(t*.036f,y0,t*.076f,y1),null,inside?LeafIn-.001f:face,inside?face:LeafOut+.001f);
                float z=t*.0375f,w=t*.037f;
                k.Decal(new Vector3(face+(inside?.0008f:-.0008f),y0+.002f,z),new Vector3(0,0,w),new Vector3(0,y1-y0-.004f,0),inside?Vector3.right:Vector3.left,Print.Hazard(y1-y0),"Print");
            }
            Kick(k,t*.040f,t*(d.Half-.004f));
        }
    }
    public static void CrewLeaf(Class150Kit k,Doorway d)
    {
        k.Map=OnSide(d.side,d.Centre);k.Cuts=Knees;
        float back=-(d.Half+.020f),front=d.Half+.014f;
        Leaf(k,back,front-.012f,-.236f,.236f,k.Lod<2?Class150Kit.Round(.262f,1.945f,.306f,2.075f,.010f,k.Seg(4)):null);
        Nose(k,front-.0225f,front);
        if(k.Lod<2)
        {
            Kick(k,-(d.Half-.006f),d.Half-.020f);
            FlushPull(k,Class150Kit.Side,.284f,2.010f,LeafOut,LeafIn);
            k.Material="Alloy";
            k.Lathe(new Vector3(LeafOut+.001f,1.880f,.284f),Vector3.left,L(.014f,0,.014f,.0030f,.0125f,.0040f,.005f,.0040f,.005f,.0025f),14);
        }
    }
    // Recessed cup with a pull bar on both faces of a leaf. The leaf needs a
    // matching 44 x 130 mm hole; nothing projects more than 3 mm.
    public static void FlushPull(Class150Kit k,Class150Kit.Frame f,float u,float v,float n0,float n1)
    {
        var cup=Class150Kit.Round(u-.0205f,v-.0635f,u+.0205f,v+.0635f,.0085f,k.Seg(4));float mid=(n0+n1)*.5f;
        k.Material="Black";
        k.Plate(f,Class150Kit.Offset(cup,.0100f),Holes(cup),n0-.0026f,n0+.0010f,.0012f,0);
        k.Plate(f,Class150Kit.Offset(cup,.0100f),Holes(cup),n1-.0010f,n1+.0026f,0,.0012f);
        k.Plate(f,Class150Kit.Offset(cup,.0030f),Holes(cup),n0,n1);
        k.Plate(f,Class150Kit.Offset(cup,.0020f),null,mid-.0020f,mid+.0020f);
        k.Material="Alloy";
        foreach(float n in new[]{n0+.0065f,n1-.0065f})k.Tube(new[]{f.At(u,v-.066f,n),f.At(u,v+.066f,n)},.0052f,8);
    }
    static void Leaf(Class150Kit k,float a,float b,float w0,float w1,IList<Vector2> pull=null)
    {
        var window=Class150Kit.Round(w0,2.166f,w1,3.006f,.085f,k.Seg(9));
        k.Material="Laminate";
        k.Plate(Class150Kit.Side,Class150Kit.Rect(a,LeafLow,b,LeafHigh),pull==null?Holes(window):Holes(window,pull),LeafOut,LeafIn,.0012f,.0012f,"BodyRed","Laminate","Alloy");
        Glazing(k,Class150Kit.Side,window,LeafOut,LeafIn);
        if(k.Lod<2)
        {
            k.Material="Rubber";float end=b>a?.0008f:-.0008f;
            k.Plate(Class150Kit.Side,Class150Kit.Rect(a+end,LeafLow-.0045f,b-end,LeafLow+.011f),null,LeafOut-.0010f,LeafIn+.0010f);
        }
    }
    // Rubber glazing strip lapping both faces, with a pane each side.
    public static void Glazing(Class150Kit k,Class150Kit.Frame f,List<Vector2> window,float n0,float n1)
    {
        float mid=(n0+n1)*.5f;k.Material="Rubber";
        if(k.Lod<2)
        {
            k.Sweep(f,window,true,L(.0135f,n0-.0002f,.0125f,n0-.0026f,.0090f,n0-.0036f,-.0020f,n0-.0040f,-.0150f,n0+.0010f,-.0175f,n0+.0040f,-.0175f,mid,-.0010f,mid,-.0010f,n0-.0002f));
            k.Sweep(f,window,true,L(.0135f,n1+.0002f,.0125f,n1+.0026f,.0090f,n1+.0036f,-.0020f,n1+.0040f,-.0150f,n1-.0010f,-.0175f,n1-.0040f,-.0175f,mid,-.0010f,mid,-.0010f,n1+.0002f));
        }
        else k.Sweep(f,window,true,L(.012f,n0-.002f,-.016f,n0-.002f,-.016f,n1+.002f,.012f,n1+.002f));
        var pane=Class150Kit.Offset(window,-.012f);
        k.Material="Glass";
        k.Sheet(f,pane,null,mid-.0045f,-f.n);
        k.Sheet(f,pane,null,mid+.0045f,f.n);
    }
    // Rounded rubber along a leading edge.
    static void Nose(Class150Kit k,float a,float b)
    {
        k.Material="Rubber";float lo=Mathf.Min(a,b),hi=Mathf.Max(a,b);
        k.Plate(Class150Kit.AlongY,Class150Kit.Round(LeafOut-.0030f,lo,LeafIn+.0030f,hi,.0095f,k.Seg(4)),null,LeafLow-.0040f,LeafHigh);
    }
    static void Kick(Class150Kit k,float a,float b)
    {
        k.Material="Kick";
        k.Plate(Class150Kit.Side,Class150Kit.Rect(a,LeafLow+.012f,b,1.600f),null,LeafIn-.001f,LeafIn+.0022f,0,.001f);
        k.Material="Alloy";
        k.Plate(Class150Kit.Side,Class150Kit.Rect(a,1.598f,b,1.612f),null,LeafIn-.001f,LeafIn+.0036f,0,.0014f);
    }
    // Lever handle and keyhole on a rounded back plate. dir: way the lever
    // points along the frame's u axis; face: side of the leaf it stands on.
    public static void LeverPlate(Class150Kit k,Class150Kit.Frame f,float u,float v,float n,int face,int dir,string plate="Alloy")
    {
        if(k.Lod>1)return;
        k.Material=plate;
        k.Plate(f,Class150Kit.Round(u-.024f,v-.105f,u+.024f,v+.075f,.010f,k.Seg(4)),null,n-face*.001f,n+face*.0045f,0,.0015f);
        k.Material="Alloy";var axis=f.n*face;
        k.Lathe(f.At(u,v,n+face*.0040f),axis,L(.0165f,0,.0165f,.006f,.0140f,.008f,.0095f,.0085f,.0095f,.034f),16);
        k.Tube(Class150Kit.Bend(new[]{f.At(u,v,n+face*.030f),f.At(u,v,n+face*.043f),f.At(u+dir*.115f,v,n+face*.043f),f.At(u+dir*.128f,v-.010f,n+face*.040f)},.012f,k.Seg(4)),.0085f,10);
        k.Material="Black";
        k.Lathe(f.At(u,v-.068f,n+face*.0040f),axis,L(.0085f,0,.0085f,.0012f,.0070f,.0018f),12);
    }

    // ---- fixed frames ---------------------------------------------------------
    static List<Vector2> Opening(Doorway d,float low,int seg)
    {
        // Anticlockwise round the opening, so offsets run into the bodyside.
        float h=d.Half,r=d.radius;var p=new List<Vector2>{new Vector2(h,low)};
        foreach(int sign in new[]{1,-1})for(int i=0;i<=seg;i++)
        {
            float a=(sign>0?90f*i/seg:90f+90f*i/seg)*Mathf.Deg2Rad;
            p.Add(new Vector2(sign*(h-r)+Mathf.Cos(a)*r,d.top-r+Mathf.Sin(a)*r));
        }
        p.Add(new Vector2(-h,low));return p;
    }
    public static void Frame(Class150Kit k,Doorway d)
    {
        k.Map=OnSide(d.side,d.Centre);k.Cuts=Knees;
        Fillers(k,d);
        var path=Opening(d,1.3005f,k.Seg(9));
        k.Material="Rubber";
        if(k.Lod<2)k.Sweep(Class150Kit.Side,path,false,L(.0130f,-.0004f,.0118f,-.0034f,.0080f,-.0050f,-.0040f,-.0052f,-.0095f,-.0030f,-.0115f,.0020f,-.0115f,.0290f,-.0085f,.0335f,.0040f,.0335f,.0040f,.0036f,.0130f,.0036f));
        else k.Sweep(Class150Kit.Side,path,false,L(.0110f,-.0030f,-.0110f,-.0030f,-.0110f,.0335f,.0110f,.0335f));
        Threshold(k,d);
        if(k.Lod>1)return;
        // Inner jambs: alloy angles over the cut edge of the lining, one side of
        // the slot the leaf runs in. The rubber above is the other side.
        k.Material="Alloy";
        foreach(int t in new[]{-1,1})
            k.Plate(Class150Kit.AlongY,Class150Kit.Round(.0790f,t*(d.Half-.012f),Lining+.0065f,t*(d.Half+.024f),.0025f,1),null,1.3030f,3.186f);
        if(d.crew)
        {
            // The channel the leading rubber closes into, seen while the door is open.
            k.Material="Black";k.Plate(Class150Kit.AlongY,Class150Kit.Rect(.0325f,d.Half+.0170f,.0800f,d.Half+.0205f),null,1.3010f,3.2300f);
            CrewSurround(k,d);
        }
        else PassengerSurround(k,d);
    }
    // Body panels the old split carried off with the leaves: the rounded top
    // corners, and above the crew doors the whole strip up to the rain gutter.
    static void Fillers(Class150Kit k,Doorway d)
    {
        int seg=k.Seg(9);float h=d.Half,r=d.radius,c=d.top-r;
        float a=d.holeZ0-d.Centre,b=d.holeZ1-d.Centre;
        k.Material="BodyWhite";
        Func<int,float,List<Vector2>> arc=(sign,edge)=>
        {
            // Quarter arc from the jamb side up to the crown, trimmed at the hole.
            var list=new List<Vector2>();float start=Mathf.Acos(Mathf.Clamp((Mathf.Abs(edge)-(h-r))/r,0,1));
            for(int i=0;i<=seg;i++){float q=Mathf.Lerp(start,Mathf.PI*.5f,(float)i/seg);list.Add(new Vector2(sign*(h-r+Mathf.Cos(q)*r),c+Mathf.Sin(q)*r));}
            return list;
        };
        var right=arc(1,b);var left=arc(-1,a);var pieces=new List<List<Vector2>>();
        if(d.holeTop-d.top<.002f)
        {
            right.Add(new Vector2(b,d.holeTop));left.Add(new Vector2(a,d.holeTop));
            pieces.Add(right);pieces.Add(left);
        }
        else
        {
            var one=new List<Vector2>(right);left.Reverse();one.AddRange(left);
            one.Add(new Vector2(a,d.holeTop));one.Add(new Vector2(b,d.holeTop));pieces.Add(one);
        }
        foreach(var piece in pieces)
        {
            k.Plate(Class150Kit.Side,piece,null,0,.0030f);
            // A lap behind the skin so the joint can never show daylight.
            if(k.Lod<2)k.Plate(Class150Kit.Side,Class150Kit.Offset(piece,Class150Kit.Area(piece)>0?.009f:-.009f),null,.0028f,.0060f);
        }
    }
    static void Threshold(Class150Kit k,Doorway d)
    {
        // Profile across the doorway in real x, then run along it.
        var map=k.Map;var cuts=k.Cuts;k.Map=Across(d.side);k.Cuts=new float[0];
        float a=d.z0-.004f,b=d.z1+.004f,inner=1.150f;
        var tread=new List<Vector2>{new Vector2(inner,1.2850f),new Vector2(1.3325f,1.2850f),new Vector2(1.3325f,1.3066f)};
        if(k.Fine)
        {
            // Ribbed alloy tread plate.
            const float pitch=.0135f;
            for(float x=1.3225f;x-pitch>inner+.010f;x-=pitch)
            {tread.Add(new Vector2(x,1.3066f));tread.Add(new Vector2(x-.0012f,1.3052f));tread.Add(new Vector2(x-.0040f,1.3052f));tread.Add(new Vector2(x-.0052f,1.3066f));}
        }
        tread.Add(new Vector2(inner+.002f,1.3066f));tread.Add(new Vector2(inner,1.3050f));
        k.Material="Tread";k.Plate(Class150Kit.AlongZ,tread,null,a,b);
        k.Material="Black";k.Plate(Class150Kit.AlongZ,Class150Kit.Rect(1.3315f,1.2850f,1.3765f,1.2995f),null,a,b);
        k.Material="Yellow";
        k.Plate(Class150Kit.AlongZ,L(1.3755f,1.2700f,1.4170f,1.2700f,1.4215f,1.2745f,1.4215f,1.3020f,1.4170f,1.3066f,1.3755f,1.3066f),null,a,b);
        k.Map=map;k.Cuts=cuts;
    }
    static void PassengerSurround(Class150Kit k,Doorway d)
    {
        float h=d.Half;
        foreach(int t in new[]{-1,1})
        {
            // Control pillar between the jamb and the draught screen.
            float width=t<0?d.pillarLow:d.pillarHigh,from=h+.026f,to=h+width;
            k.Material="Grey";
            k.Plate(Class150Kit.AlongY,Class150Kit.Round(Lining-.010f,t*from,.1520f,t*to,0,.011f,.011f,0,k.Seg(4)),null,1.3030f,3.160f);
        }
        // One two-button plate per doorway, on the pillar nearest the saloon's
        // middle, and a short red pull on the other pillar.
        int control=d.Centre>0?-1:1;float middle=h+(.026f+(control<0?d.pillarLow:d.pillarHigh))*.5f;
        ButtonPlate(k,Class150Kit.Side,control*middle,2.430f,.1520f,1,.046f);
        float other=-control*(h+(.026f+(control<0?d.pillarHigh:d.pillarLow))*.5f);
        k.Material="PoleRed";
        k.Tube(Class150Kit.Bend(new[]{new Vector3(.150f,2.120f,other),new Vector3(.192f,2.120f,other),new Vector3(.192f,2.420f,other),new Vector3(.150f,2.420f,other)},.018f,k.Seg(5)),.0105f,10);
        Header(k,d,d.z0-d.pillarLow,d.z1+d.pillarHigh);
    }
    static void CrewSurround(Class150Kit k,Doorway d)
    {
        Header(k,d,d.z0-.045f,d.z1+.045f);
        // One plate, on the vestibule wall just behind the door's pocket side.
        ButtonPlate(k,Class150Kit.Side,-(d.Half+.105f),2.430f,Lining,1,.056f);
        // Body-mounted handrails either side of the door.
        k.Material="RailWhite";
        foreach(int t in new[]{-1,1})
        {
            float z=t*(d.Half+.062f);
            k.Tube(Class150Kit.Bend(new[]{new Vector3(.002f,1.560f,z),new Vector3(-.052f,1.560f,z),new Vector3(-.052f,2.700f,z),new Vector3(.002f,2.700f,z)},.026f,k.Seg(5)),.0125f,12);
            foreach(float y in new[]{1.560f,2.700f})
                k.Lathe(new Vector3(.0010f,y,z),Vector3.left,L(.026f,0,.026f,.004f,.022f,.0065f,.0130f,.0065f),16);
        }
    }
    // Sloped cover over the door gear, from the lining up into the cove.
    static void Header(Class150Kit k,Doorway d,float a,float b)
    {
        var map=k.Map;var cuts=k.Cuts;k.Map=Across(d.side);k.Cuts=new float[0];
        k.Material="Laminate";
        var section=L(1.2600f,3.1500f,1.1480f,3.1500f,1.1370f,3.1540f,1.1290f,3.1620f,1.0400f,3.3240f);
        section.AddRange(d.crew?L(1.0100f,3.4760f,1.2300f,3.4760f,1.2600f,3.3420f):L(1.0400f,3.3420f,1.2600f,3.3420f));
        k.Plate(Class150Kit.AlongZ,section,null,a,b,.0015f,.0015f);
        // Panel joint, release handle cover and door-closing lamp on the slope.
        var up=new Vector3(1.0400f-1.1290f,3.3240f-3.1620f,0).normalized;var outward=new Vector3(-up.y,up.x,0);
        if(outward.x>0)outward=-outward;
        var origin=new Vector3(1.1290f,3.1620f,d.Centre);
        var slope=new Class150Kit.Frame(origin,Vector3.forward,up,outward);
        k.Material="Alloy";
        k.Plate(Class150Kit.AlongZ,L(1.1430f,3.1455f,1.1310f,3.1500f,1.1220f,3.1600f,1.1250f,3.1640f,1.1330f,3.1545f,1.1440f,3.1505f),null,a+.001f,b-.001f);
        float at=(d.crew?.0f:.26f)*(d.Centre>0?1:-1);
        k.Material="Laminate";
        k.Plate(slope,Class150Kit.Round(at-.085f,.030f,at+.085f,.118f,.008f,k.Seg(3)),null,-.002f,.010f,0,.002f);
        // Right as seen by someone facing the panel from inside the car.
        var right=Vector3.forward*(d.side>0?-1:1);
        k.Decal(slope.At(at-(d.side>0?-1:1)*.078f,.036f,.0108f),right*.156f,up*.076f,outward,Print.DoorRelease,"Print");
        k.Material="Orange";
        k.Lathe(slope.At(at-.150f*(d.Centre>0?1:-1),.074f,-.001f),outward,L(.018f,0,.018f,.004f,.0150f,.0085f,.0080f,.0115f),16);
        k.Map=map;k.Cuts=cuts;
    }
    // Black plate with two round yellow-ringed buttons and a warning label.
    public static void ButtonPlate(Class150Kit k,Class150Kit.Frame f,float u,float v,float n,int face,float width)
    {
        if(k.Lod>1)return;
        float w=width*.5f;k.Material="Black";
        k.Plate(f,Class150Kit.Round(u-w,v-.082f,u+w,v+.082f,.007f,k.Seg(4)),null,n-face*.002f,n+face*.0060f,0,.0018f);
        foreach(int i in new[]{1,-1})
        {
            var c=f.At(u,v+i*.034f,n+face*.0055f);var axis=f.n*face;
            k.Material="Yellow";k.Lathe(c,axis,L(.0195f,0,.0195f,.0045f,.0180f,.0062f,.0150f,.0062f,.0150f,.0020f),20);
            k.Material=i>0?"ButtonGreen":"ButtonRed";k.Lathe(c+axis*.0006f,axis,L(.0142f,0,.0142f,.0070f,.0125f,.0092f,.0060f,.0098f),18);
        }
        k.Material="Alloy";
        foreach(int i in new[]{1,-1})k.Lathe(f.At(u,v+i*.0735f,n+face*.0055f),f.n*face,L(.0032f,0,.0032f,.0010f,.0018f,.0017f),8);
    }

    // Regions of the printed atlas (see tools/make_prints.py), as u0,v0,u1,v1.
    public static class Print
    {
        const float S=1024f;
        static Vector4 R(float x,float y,float w,float h){return new Vector4(x/S,1-(y+h)/S,(x+w)/S,1-y/S);}
        // 64 px wide, repeats every 128 px of height for each 0.16 m.
        public static Vector4 Hazard(float metres){float h=Mathf.Min(960,metres/.16f*128f);return R(4,32,56,h);}
        public static readonly Vector4 DoorRelease=R(80,16,312,152);
        public static readonly Vector4 Exit=R(80,184,312,104);
        public static readonly Vector4 Warning=R(80,304,120,112);
        public static readonly Vector4 KeepClear=R(216,304,176,176);
        public static readonly Vector4 NoEntry=R(80,496,312,104);
        public static readonly Vector4 Alarm=R(80,616,312,120);
        public static readonly Vector4 Toilet=R(80,752,200,252);
        public static readonly Vector4 Vacant=R(296,752,96,47);
        public static readonly Vector4 Breakers=R(408,16,600,300);
        public static readonly Vector4 Isolation=R(408,332,600,300);
        public static readonly Vector4 Notice=R(408,648,280,360);
        public static readonly Vector4 Chart=R(704,648,304,360);
    }
}
