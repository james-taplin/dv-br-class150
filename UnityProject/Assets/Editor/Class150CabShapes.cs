using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Kit=Class150Kit;
using Ends=Class150EndShapes;

// The driver's side of the cab: desk, sloping console, plates and lamps, wall
// equipment and seat. All our own modelling, laid out from published photographs
// and built round the game's own levers, switches and gauges. Coordinates are the
// finished right-hand cab: +x to the driver's right, +y up, +z out of the nose.
public static class Class150CabShapes
{
    // ---- set-out shared with the controls, gauges and plaques ----------------------
    public const float DeskTop=2.0425f,DeskFront=9.5050f,ConsoleFoot=9.8819f;
    // The flat where loose items can stand.
    public static readonly Vector3 SupportCentre=new Vector3(.8200f,2.0150f,9.7650f),SupportSize=new Vector3(.7800f,.0550f,.4800f);
    // Sloping console face, 25 degrees from upright: u across the car, v up the slope.
    public const float ConsoleTilt=25f;
    public static readonly Kit.Frame Face=new Kit.Frame(new Vector3(0,2.230565f,9.964342f),Vector3.right,new Vector3(0,.9063078f,.4226183f),new Vector3(0,.4226183f,-.9063078f));
    // Upright strip above the gauges for the light switches. It stands clear of
    // the line from the driver's eye to the top of the speedometer.
    public const float StripZ=10.0200f,SwitchY=2.4050f,SwitchLabelY=2.4350f;
    // Faces of the plates that carry wall controls.
    public const float CorridorPlate=.4220f,StartPlate=1.2555f;
    // Dial centres: x, height up the slope, dial radius, half the square bezel.
    static readonly float[][] Dials=
    {
        new[]{.5750f,.065f,.0500f,.0550f},new[]{.7250f,.065f,.0700f,.0760f},new[]{.8750f,.065f,.0500f,.0550f},new[]{1.0350f,.065f,.0800f,.0860f},
        new[]{.5925f,-.067f,.0425f,.0475f},new[]{.7150f,-.067f,.0450f,.0500f},new[]{.8325f,-.067f,.0375f,.0420f},new[]{.9425f,-.067f,.0375f,.0420f},new[]{1.0525f,-.067f,.0375f,.0420f}
    };
    // Where each plate sits on Class150_CabPrints.png (tools/make_prints.py).
    static class Plates
    {
        const float S=2048f;
        static Vector4 R(float x,float y,float w,float h){return new Vector4(x/S,1-(y+h)/S,(x+w)/S,1-y/S);}
        public static readonly Vector4 Lights=R(16,16,1600,237),Sunflower=R(1632,16,200,200),Indicators=R(16,269,301,742),Status=R(333,269,352,742),
            Power=R(701,269,659,512),TrainBrake=R(1376,269,307,633),EngineBrake=R(1699,269,247,400),Reverser=R(1699,685,178,323),
            Wiper=R(701,797,358,237),Bell=R(1075,797,198,237),Sander=R(16,1050,307,237),Horn=R(339,1050,230,230),
            Radio=R(585,1050,568,224),Reminder=R(1169,1050,269,368),Number=R(1454,1050,300,110);
    }

    static List<Vector2> L(params float[] v){return Class150DoorShapes.L(v);}
    static Vector2 P(float x,float y){return new Vector2(x,y);}
    static readonly Kit.Frame Across=Kit.AlongZ;
    // u runs forward along the car, v up, n across it.
    static readonly Kit.Frame AlongX=new Kit.Frame(Vector3.zero,Vector3.forward,Vector3.up,Vector3.right);
    static readonly Kit.Frame Strip=new Kit.Frame(new Vector3(0,0,StripZ),Vector3.right,Vector3.up,Vector3.back);
    static void Plain(Kit k){k.Map=null;k.Cuts=new float[0];k.CutsZ=new float[0];}
    // Bodies modelled out to Far are drawn in to the side lining, which leans
    // and tapers, and finish 4 mm inside it.
    const float Corridor=.4034f,Far=1.3000f;
    static void Fitted(Kit k)
    {
        k.Map=p=>new Vector3(p.x>Far-.005f?Ends.LiningX(p.y,p.z)+.0040f:p.x,p.y,p.z);
        k.Cuts=Class150DoorShapes.Knees;k.CutsZ=new float[0];
    }

    // ---- small parts ----------------------------------------------------------------
    static void Screw(Kit k,Kit.Frame f,float u,float v,float n,float r=.0034f,int s=1,string finish="Alloy")
    {
        if(!k.Fine)return;
        k.Material=finish;k.Lathe(f.At(u,v,n-s*.0004f),f.n*s,L(r,0,r*.9f,.0011f,r*.45f,.0017f),6);
    }
    static void Corners(Kit k,Kit.Frame f,float u0,float v0,float u1,float v1,float inset,float n,float r=.0034f,int s=1,string finish="Alloy")
    {
        foreach(float u in new[]{u0+inset,u1-inset})foreach(float v in new[]{v0+inset,v1-inset})Screw(k,f,u,v,n,r,s,finish);
    }
    static void Print(Kit k,Kit.Frame f,float u0,float v0,float u1,float v1,float n,Vector4 uv,float r=.0045f,float thick=.0009f,string edge="RailWhite",bool flip=false,string sheet="CabPrint")
    {
        k.Printed(f,Kit.Round(u0,v0,u1,v1,r,k.Seg(3)),n-.0008f,n+thick,.0004f,edge,sheet,new Vector4(u0,v0,u1,v1),uv,flip);
    }
    // Pressed louvres in a flat frame; the face looks along s times the normal.
    static void Grille(Kit k,Kit.Frame f,float u0,float v0,float u1,float v1,float n,int s,int slats,string finish)
    {
        k.Material=finish;const float rim=.011f;
        k.Plate(f,Kit.Round(u0,v0,u1,v1,.006f,k.Seg(3)),new IList<Vector2>[]{Kit.Rect(u0+rim,v0+rim,u1-rim,v1-rim)},n-s*.0010f,n+s*.0048f,0,.0014f);
        k.Material="Black";k.Plate(f,Kit.Rect(u0+rim-.001f,v0+rim-.001f,u1-rim+.001f,v1-rim+.001f),null,n-s*.0010f,n+s*.0005f);
        if(!k.Fine)return;
        k.Material=finish;float pitch=(v1-v0-2*rim)/slats;var along=new Kit.Frame(f.o,f.n,f.v,f.u);
        for(int i=0;i<slats;i++)
        {
            float v=v0+rim+(i+.5f)*pitch;
            k.Plate(along,L(n+s*.0003f,v+pitch*.36f,n+s*.0044f,v-pitch*.26f,n+s*.0044f,v-pitch*.26f-.0014f,n+s*.0003f,v+pitch*.36f-.0030f),null,u0+rim-.001f,u1-rim+.001f);
        }
    }
    static void SquareLamp(Kit k,Kit.Frame f,float u,float v,float n,string lens)
    {
        k.Material="Black";k.Plate(f,Kit.Round(u-.0112f,v-.0112f,u+.0112f,v+.0112f,.0016f,2),null,n-.0005f,n+.0036f,0,.0010f);
        k.Material=lens;k.Plate(f,Kit.Round(u-.0088f,v-.0088f,u+.0088f,v+.0088f,.0012f,2),null,n+.0010f,n+.0072f,0,.0014f);
    }
    static void RoundLamp(Kit k,Kit.Frame f,float u,float v,float n,string lens)
    {
        k.Material="Chrome";k.Lathe(f.At(u,v,n-.0005f),f.n,L(.0112f,0,.0112f,.0030f,.0100f,.0046f,.0086f,.0046f),18);
        k.Material=lens;k.Lathe(f.At(u,v,n),f.n,L(.0086f,0,.0086f,.0062f,.0072f,.0090f,.0040f,.0106f,0,.0110f),18);
    }
    static void Toggle(Kit k,Kit.Frame f,float u,float v,float n,float lean=24f)
    {
        k.Material="Chrome";k.Lathe(f.At(u,v,n-.0005f),f.n,L(.0068f,0,.0068f,.0030f,.0046f,.0032f,.0046f,.0066f,.0036f,.0076f),6);
        float a=lean*Mathf.Deg2Rad;var dir=(f.n*Mathf.Cos(a)+f.v*Mathf.Sin(a)).normalized;
        k.Lathe(f.At(u,v,n+.0050f),dir,L(.0016f,0,.0018f,.0060f,.0030f,.0150f,.0031f,.0170f,.0020f,.0186f,0,.0192f),10);
    }
    static void Knob(Kit k,Kit.Frame f,float u,float v,float n,float degrees)
    {
        k.Material="Black";k.Lathe(f.At(u,v,n-.0005f),f.n,L(.0118f,0,.0118f,.0020f,.0100f,.0036f,.0092f,.0150f,.0078f,.0166f,0,.0166f),20);
        float a=degrees*Mathf.Deg2Rad;var u1=f.u*Mathf.Cos(a)+f.v*Mathf.Sin(a);var v1=f.v*Mathf.Cos(a)-f.u*Mathf.Sin(a);
        var turned=new Kit.Frame(f.At(u,v,n),u1,v1,f.n);
        k.Plate(turned,Kit.Round(-.0112f,-.0027f,.0122f,.0027f,.0012f,1),null,.0100f,.0212f,0,.0012f);
        k.Material="RailWhite";k.Plate(turned,Kit.Rect(.0030f,-.0006f,.0112f,.0006f),null,.0205f,.0215f);
    }

    // ---- desk -------------------------------------------------------------------------
    public static void Desk(Kit k)
    {
        // One top from the corridor wall to the bodyside, front edge rounded.
        Fitted(k);k.Material="DeskPaint";
        var section=L(10.1520f,1.9900f,9.5120f,1.9900f,9.5070f,1.9915f,DeskFront,1.9960f);
        const float r=.0190f;int seg=k.Seg(6);
        for(int i=0;i<=seg;i++){float a=Mathf.PI*.5f*i/seg;section.Add(P(DeskFront+r-Mathf.Cos(a)*r,DeskTop-r+Mathf.Sin(a)*r));}
        section.Add(P(10.1520f,DeskTop));
        k.Plate(AlongX,section,null,Corridor,Far);
        k.Plate(AlongX,L(9.5620f,1.9280f,9.5780f,1.9280f,9.5780f,1.9920f,9.5620f,1.9920f),null,.4600f,1.1500f,.0015f,.0015f);
        // Cupboards either side of an open knee space.
        k.Material="CabPaint";
        k.Plate(AlongX,Kit.Rect(9.6100f,1.2980f,10.1520f,1.9920f),null,Corridor,.4740f,0,.0030f);
        k.Plate(AlongX,Kit.Rect(9.6000f,1.2980f,10.1520f,1.9920f),null,1.1360f,Far,.0030f,0);
        Plain(k);
        k.Material="CabGrey";k.Plate(Across,Kit.Rect(.4700f,1.2980f,1.1400f,1.9920f),null,10.0300f,10.0700f);
        k.Plate(AlongX,L(9.7900f,1.2980f,10.0320f,1.2980f,10.0320f,1.4350f,10.0150f,1.4350f,9.7900f,1.3200f),null,.4900f,1.1200f,.0020f,.0020f);
        if(k.Lod>1)return;
        // Cupboard door with a carriage-key lock, and the heater behind the feet.
        k.Material="CabPaint";k.Plate(Across,Kit.Round(1.1490f,1.3700f,1.2840f,1.9300f,.008f,k.Seg(3)),null,9.6010f,9.5948f,0,.0022f);
        Grille(k,Across,.6000f,1.5200f,1.0100f,1.7600f,10.0300f,-1,9,"CabGrey");
        if(!k.Fine)return;
        k.Material="Alloy";k.Lathe(new Vector3(1.1660f,1.6800f,9.5952f),Vector3.back,L(.0130f,0,.0130f,.0030f,.0115f,.0042f,.0045f,.0042f,.0045f,.0020f),14);
        foreach(float y in new[]{1.4700f,1.8300f})k.Tube(new[]{new Vector3(1.2860f,y-.030f,9.5945f),new Vector3(1.2860f,y+.030f,9.5945f)},.0050f,8);
        // Sloping footrest: ribbed tread, and the vigilance pedal hinged on it.
        var slope=new Kit.Frame(new Vector3(0,1.3200f,9.7900f),Vector3.right,new Vector3(0,.4551f,.8904f),new Vector3(0,.8904f,-.4551f));
        k.Material="Tread";k.Plate(slope,Kit.Round(.5100f,.0120f,.8900f,.2380f,.006f,2),null,-.0010f,.0025f,0,.0010f);
        k.Material="Kick";for(int i=0;i<6;i++)k.Plate(slope,Kit.Rect(.5220f,.0240f+i*.0360f,.8780f,.0400f+i*.0360f),null,.0015f,.0042f,0,.0010f);
        k.Material="Alloy";k.Plate(slope,Kit.Rect(.9480f,.0240f,1.0520f,.0560f),null,-.0010f,.0240f,0,.0015f);
        k.Material="Black";k.Plate(slope,Kit.Round(.9300f,.0160f,1.0700f,.2300f,.010f,3),null,.0230f,.0330f,.0015f,.0025f);
        k.Material="Kick";for(int i=0;i<5;i++)k.Plate(slope,Kit.Rect(.9420f,.0340f+i*.0400f,1.0580f,.0480f+i*.0400f),null,.0320f,.0352f,0,.0010f);
        DeskPlates(k);
    }
    // Engraved plates under the desk controls, .9 mm thick. Pivots pass through
    // them into the desk; the handles that sweep over them stay clear.
    static void DeskPlates(Kit k)
    {
        var f=Kit.AlongY;const float n=DeskTop;
        Print(k,f,.9620f,9.7120f,1.1680f,9.8720f,n,Plates.Power);
        Print(k,f,.4740f,9.8040f,.5860f,9.8780f,n,Plates.Wiper);
        Print(k,f,.6690f,9.8040f,.7310f,9.8780f,n,Plates.Bell);
        Print(k,f,.8160f,9.8040f,.9120f,9.8780f,n,Plates.Sander);
        k.Printed(f,Kit.Circle(.8200f,9.5600f,.0360f,40),n-.0008f,n+.0009f,.0004f,"RailWhite","CabPrint",new Vector4(.7840f,9.5240f,.8560f,9.5960f),Plates.Horn);
        Scale(k,.6700f,9.7000f,148f,232f,.0880f,.1500f,.1500f,.1182f,.0959f,.1978f,Plates.TrainBrake);
        Scale(k,.9400f,9.6650f,124f,202f,.0480f,.1040f,.1040f,.0390f,.0772f,.1250f,Plates.EngineBrake);
        Scale(k,1.0700f,9.6450f,-70f,30f,.0420f,.0700f,-.0144f,.0658f,.0556f,.1009f,Plates.Reverser);
        foreach(var p in new[]{P(.9680f,9.7180f),P(1.1620f,9.7180f),P(.9680f,9.8660f),P(1.1620f,9.8660f)})Screw(k,f,p.x,p.y,n+.0009f,.0026f);
    }
    // Curved scale cut to the sweep of a handle. Angles run anticlockwise from
    // the driver's right; cu and cv place the pivot on the printed panel.
    static void Scale(Kit k,float x,float z,float from,float to,float r0,float r1,float cu,float cv,float w,float h,Vector4 uv)
    {
        int seg=k.Seg(28);var outline=new List<Vector2>();
        for(int i=0;i<=seg;i++){float a=Mathf.Lerp(from,to,(float)i/seg)*Mathf.Deg2Rad;outline.Add(P(x+Mathf.Cos(a)*r1,z+Mathf.Sin(a)*r1));}
        for(int i=seg;i>=0;i--){float a=Mathf.Lerp(from,to,(float)i/seg)*Mathf.Deg2Rad;outline.Add(P(x+Mathf.Cos(a)*r0,z+Mathf.Sin(a)*r0));}
        k.Printed(Kit.AlongY,outline,DeskTop-.0008f,DeskTop+.0009f,.0004f,"RailWhite","CabPrint",new Vector4(x-cu,z-cv,x-cu+w,z-cv+h),uv);
    }

    // ---- console ----------------------------------------------------------------------
    static float SlopeZ(float y){return Face.o.z+(y-Face.o.y)*(Face.v.z/Face.v.y);}
    // Top of the ledge behind the strip, falling gently to the windscreen.
    static float LedgeY(float z){return Mathf.Lerp(2.4490f,2.4130f,(z-10.0300f)/(10.1520f-10.0300f));}
    public static void Console(Kit k)
    {
        Fitted(k);k.Material="DeskPaint";const float low=DeskTop-.0010f,foot=2.0538f,lip=2.3680f;
        k.Plate(AlongX,L(10.1520f,low,ConsoleFoot,low,ConsoleFoot,foot,SlopeZ(lip),lip,StripZ+.0015f,lip,StripZ,lip+.0015f,StripZ,2.4450f,StripZ+.0012f,2.4478f,StripZ+.0040f,2.4490f,10.0300f,2.4490f,10.1520f,LedgeY(10.1520f)),null,Corridor,Far);
        k.Material="Black";
        k.Plate(AlongX,L(ConsoleFoot-.0020f,low,ConsoleFoot-.0020f,DeskTop+.0026f,ConsoleFoot-.0008f,DeskTop+.0040f,ConsoleFoot+.0020f,DeskTop+.0040f,ConsoleFoot+.0020f,low),null,Corridor,Far);
        Plain(k);
        foreach(var d in Dials)
        {
            // Square bezel; its hole laps the edge of the dial by 1.5 mm.
            float x=d[0],t=d[1],h=d[3];k.Material="Black";
            k.Plate(Face,Kit.Round(x-h,t-h,x+h,t+h,.008f,k.Seg(3)),new IList<Vector2>[]{Kit.Circle(x,t,d[2]-.0015f,k.Fine?40:14)},-.0010f,.0115f,0,.0022f);
            float s=h-(d[2]>.05f?.0095f:.0078f),r=d[2]>.05f?.0040f:.0030f;
            foreach(int a in new[]{-1,1})foreach(int b in new[]{-1,1})Screw(k,Face,x+a*s,t+b*s,.0115f,r);
        }
        if(!k.Fine)return;
        // Light switches on their own strip.
        Print(k,Strip,.5000f,2.3705f,1.0000f,2.4445f,0,Plates.Lights);
        Corners(k,Strip,.5000f,2.3705f,1.0000f,2.4445f,.0060f,.0009f,.0026f);
        Print(k,Strip,1.0980f,2.3900f,1.1920f,2.4244f,0,Plates.Number,.003f,.0009f,"Alloy");
        // Left: indicators and small switches.
        const float u=.4180f,v=-.1060f,top=.0009f;
        Print(k,Face,u,v,u+.0940f,v+.2320f,0,Plates.Indicators);
        Corners(k,Face,u,v,u+.0940f,v+.2320f,.0062f,top,.0026f);
        RoundLamp(k,Face,u+.0270f,v+.2020f,top,"ButtonRed");RoundLamp(k,Face,u+.0670f,v+.2020f,top,"Orange");
        SquareLamp(k,Face,u+.0270f,v+.1475f,top,"ButtonRed");SquareLamp(k,Face,u+.0670f,v+.1475f,top,"ButtonRed");
        foreach(float y in new[]{.0880f,.0360f})foreach(float x in new[]{.0270f,.0670f})Toggle(k,Face,u+x,v+y,top,y>.05f&&x<.05f?24f:-24f);
        // Right: heating, signal and coupling.
        const float w=1.1140f;
        Print(k,Face,w,v,w+.1100f,v+.2320f,0,Plates.Status);
        Corners(k,Face,w,v,w+.1100f,v+.2320f,.0062f,top,.0026f);
        Knob(k,Face,w+.0310f,v+.1960f,top,150f);Knob(k,Face,w+.0790f,v+.1960f,top,225f);
        SquareLamp(k,Face,w+.0310f,v+.1440f,top,"ButtonGreen");RoundLamp(k,Face,w+.0790f,v+.1440f,top,"Yellow");
        SquareLamp(k,Face,w+.0310f,v+.0960f,top,"ButtonRed");Toggle(k,Face,w+.0790f,v+.0960f,top);
        SquareLamp(k,Face,w+.0310f,v+.0400f,top,"ButtonBlue");
        k.Material="Chrome";k.Lathe(Face.At(w+.0790f,v+.0420f,top),Face.n,L(.0125f,0,.0125f,.0030f,.0110f,.0044f,.0072f,.0044f,.0072f,.0066f),18);
        k.Material="Black";k.Plate(Face,Kit.Rect(w+.0784f,v+.0372f,w+.0796f,v+.0468f),null,top+.0050f,top+.0070f);
        foreach(float x in new[]{.4120f,1.2320f})foreach(float t in new[]{-.1700f,.1420f})Screw(k,Face,x,t,0,.0042f);
        Ledge(k);
    }
    static void Ledge(Kit k)
    {
        // Black rubber cup for the demister hose.
        const float z=10.0900f;var normal=new Vector3(0,.9591f,.2830f);
        k.Material="Rubber";k.Lathe(new Vector3(.6000f,LedgeY(z)-.0005f,z),normal,L(.0480f,0,.0480f,.0060f,.0450f,.0110f,.0400f,.0130f,.0365f,.0110f,.0350f,.0050f,.0150f,.0040f,.0130f,.0080f,0,.0085f),30);
        // Cab radio at the bodyside end, clear of the windscreen.
        k.Material="Black";k.Plate(Across,Kit.Round(1.0690f,2.4300f,1.2130f,2.5080f,.005f,3),null,10.0950f,10.0320f,0,.0030f);
        var face=new Kit.Frame(new Vector3(0,0,10.0320f),Vector3.right,Vector3.up,Vector3.back);
        Print(k,face,1.0705f,2.4505f,1.2115f,2.5065f,0,Plates.Radio,.003f,.0008f,"Black");
        k.Material="ButtonRed";k.Lathe(face.At(1.0850f,2.4925f,.0006f),face.n,L(.0078f,0,.0078f,.0030f,.0062f,.0044f,0,.0050f),16);
        k.Material="Yellow";k.Lathe(face.At(1.0850f,2.4680f,.0006f),face.n,L(.0078f,0,.0078f,.0030f,.0062f,.0044f,0,.0050f),16);
    }

    // ---- walls and windscreen ------------------------------------------------------------
    static void Housing(Kit k,float z0,float y0,float z1,float y1,float x0,float x1,int s)
    {
        k.Material="CabGrey";k.Plate(AlongX,Kit.Round(z0,y0,z1,y1,.010f,k.Seg(4)),null,x0,x1,0,.0030f);
        Corners(k,AlongX,z0,y0,z1,y1,.0105f,x1,.0036f,s);
    }
    public static void Walls(Kit k)
    {
        if(k.Lod>1)return;
        Plain(k);
        // Fuse switches and brake isolator on the corridor wall.
        Housing(k,9.0100f,2.4650f,9.1900f,2.9200f,Corridor,CorridorPlate,1);
        Housing(k,9.1900f,1.5250f,9.3300f,1.7150f,Corridor,CorridorPlate,1);
        // Engine start and stop box on the pillar, upright on the leaning wall.
        Fitted(k);Housing(k,8.9380f,2.4450f,9.0320f,2.9050f,Far,StartPlate,-1);Plain(k);
        // Windscreen side: reminder box, warning unit and fan.
        k.Material="CabGrey";k.Plate(Across,Kit.Round(.4280f,2.4960f,.5120f,2.6110f,.005f,k.Seg(3)),null,10.1520f,10.1060f,0,.0030f);
        Fitted(k);k.Plate(AlongX,Kit.Round(10.0200f,2.6000f,10.0900f,2.8800f,.006f,k.Seg(3)),null,Far,1.1480f,0,.0040f);Plain(k);
        Fan(k);
        // Roller blind above the windscreen.
        k.Material="Black";k.Tube(new[]{new Vector3(.5480f,3.4030f,10.1130f),new Vector3(1.1960f,3.4030f,10.1130f)},.0190f,16);
        if(!k.Fine)return;
        k.Plate(Across,Kit.Rect(.5650f,3.3640f,1.1790f,3.3760f),null,10.1265f,10.1335f,.0015f,.0015f);
        k.Plate(Across,Kit.Rect(.5680f,3.3700f,1.1760f,3.4050f),null,10.1295f,10.1307f);
        k.Material="Alloy";foreach(float x in new[]{.5470f,1.1970f})k.Plate(AlongX,Kit.Round(10.0900f,3.3820f,10.1520f,3.4240f,.008f,3),null,x-.0015f,x+.0015f);
        var front=new Kit.Frame(new Vector3(0,0,10.1060f),Vector3.right,Vector3.up,Vector3.back);
        Print(k,front,.4300f,2.4980f,.5100f,2.6090f,0,Plates.Reminder,.004f,.0008f,"CabGrey");
        Corners(k,front,.4300f,2.4980f,.5100f,2.6090f,.0060f,.0008f,.0026f);
        k.Material="Black";k.Lathe(front.At(.4700f,2.5520f,.0004f),front.n,L(.0170f,0,.0170f,.0030f,.0155f,.0044f,.0130f,.0044f),22);
        k.Material="ButtonRed";k.Lathe(front.At(.4700f,2.5520f,.0010f),front.n,L(.0130f,0,.0130f,.0110f,.0112f,.0140f,.0060f,.0152f,0,.0155f),22);
        // Speaker over the black and yellow disc.
        var warn=new Kit.Frame(new Vector3(0,0,10.0200f),Vector3.right,Vector3.up,Vector3.back);
        k.Material="Black";k.Lathe(warn.At(1.1900f,2.8060f,-.0005f),warn.n,L(.0250f,0,.0250f,.0026f,.0232f,.0042f,.0212f,.0042f,.0205f,.0018f),26);
        k.Material="Alloy";for(int i=-3;i<=3;i++){float half=Mathf.Sqrt(.0200f*.0200f-i*i*.0052f*.0052f);k.Plate(warn,Kit.Rect(1.1900f-half,2.8060f+i*.0052f-.0011f,1.1900f+half,2.8060f+i*.0052f+.0011f),null,.0010f,.0030f);}
        k.Material="Black";k.Lathe(warn.At(1.1900f,2.7100f,-.0005f),warn.n,L(.0255f,0,.0255f,.0030f,.0240f,.0050f,.0215f,.0050f,.0208f,.0016f),28);
        k.Printed(warn,Kit.Circle(1.1900f,2.7100f,.0212f,28),-.0005f,.0021f,0,"Black","CabPrint",new Vector4(1.1688f,2.6888f,1.2112f,2.7312f),Plates.Sunflower);
        Corners(k,warn,1.1500f,2.6020f,1.2300f,2.8780f,.0100f,0,.0036f);
        Notices(k);Breakers(k);
    }
    static void Fan(Kit k)
    {
        // Guard, hub and blades of the driver's fan in the corner.
        var f=new Kit.Frame(new Vector3(1.1540f,3.0300f,10.0200f),Vector3.right,Vector3.up,Vector3.back);
        k.Material="Black";k.Lathe(f.At(0,0,-.0600f),f.n,L(.0200f,0,.0280f,.0060f,.0280f,.0400f,.0160f,.0480f),18);
        k.Tube(Kit.Bend(new[]{f.At(0,0,-.0480f),f.At(0,-.0600f,-.0480f),f.At(.0860f,-.0600f,-.0480f)},.018f,k.Seg(4)),.0075f,10);
        if(!k.Fine){k.Lathe(f.At(0,0,-.0100f),f.n,L(.0640f,0,.0640f,.0200f),16);return;}
        for(int b=0;b<4;b++)
        {
            float a=(b*90+20)*Mathf.Deg2Rad;var u=f.u*Mathf.Cos(a)+f.v*Mathf.Sin(a);var v=f.v*Mathf.Cos(a)-f.u*Mathf.Sin(a);
            var blade=new Kit.Frame(f.At(0,0,-.0040f),u,(v+f.n*.45f).normalized,(f.n-v*.45f).normalized);
            k.Plate(blade,L(.0100f,-.0070f,.0340f,-.0190f,.0510f,-.0150f,.0540f,.0060f,.0400f,.0170f,.0100f,.0070f),null,-.0007f,.0007f);
        }
        k.Lathe(f.At(0,0,-.0150f),f.n,L(.0140f,0,.0140f,.0260f,.0110f,.0290f),16);
        // Wire guard: rings on a shallow dome, joined by spokes.
        Func<float,float> dome=r=>.0230f-r*r*4.2f;
        foreach(float r in new[]{.0190f,.0340f,.0490f,.0640f})
        {
            int n=r<.03f?16:24;var ring=Enumerable.Range(0,n+1).Select(i=>{float a=2*Mathf.PI*i/n;return f.At(Mathf.Cos(a)*r,Mathf.Sin(a)*r,dome(r));}).ToList();
            k.Tube(ring,r>.06f?.0024f:.0014f,5);
        }
        for(int i=0;i<12;i++)
        {
            float a=i*30*Mathf.Deg2Rad;Func<float,Vector3> at=r=>f.At(Mathf.Cos(a)*r,Mathf.Sin(a)*r,dome(r));
            k.Tube(new[]{at(.0170f),at(.0420f),at(.0640f),f.At(Mathf.Cos(a)*.0640f,Mathf.Sin(a)*.0640f,-.0200f)},.0013f,4);
        }
        var back=Enumerable.Range(0,25).Select(i=>{float a=2*Mathf.PI*i/24;return f.At(Mathf.Cos(a)*.0640f,Mathf.Sin(a)*.0640f,-.0200f);}).ToList();k.Tube(back,.0024f,5);
        for(int i=0;i<4;i++){float a=(i*90+45)*Mathf.Deg2Rad;k.Tube(new[]{f.At(Mathf.Cos(a)*.0270f,Mathf.Sin(a)*.0270f,-.0300f),f.At(Mathf.Cos(a)*.0640f,Mathf.Sin(a)*.0640f,-.0200f)},.0018f,5);}
    }
    static void Notices(Kit k)
    {
        var f=AlongX;const float wall=Ends.Corridor+Ends.WallThick;
        // Isolating switches, with a cock on each mark.
        const float z=9.6200f,y=3.0100f,w=.3600f,h=.1800f;
        Print(k,f,z,y,z+w,y+h,wall,Class150DoorShapes.Print.Isolation,.004f,.0020f,"Alloy",false,"Print");
        for(int row=0;row<2;row++)for(int i=0;i<4;i++)
        {
            float u=z+(90+i*140)*w/600,v=y+h-(128+row*124)*h/300;
            k.Material="Black";k.Lathe(f.At(u,v,wall+.0018f),f.n,L(.0135f,0,.0135f,.0050f,.0118f,.0072f),18);
            k.Material="ButtonRed";k.Plate(new Kit.Frame(f.At(u,v,0),f.u*.866f+f.v*.5f,f.v*.866f-f.u*.5f,f.n),Kit.Round(-.0120f,-.0030f,.0120f,.0030f,.0014f,1),null,wall+.0080f,wall+.0150f,0,.0012f);
        }
        // Two clipboards.
        Board(k,9.6200f,2.6500f,.1400f,.1800f,wall,Class150DoorShapes.Print.Notice);
        Board(k,9.8000f,2.6500f,.1520f,.1800f,wall,Class150DoorShapes.Print.Chart);
    }
    static void Board(Kit k,float z,float y,float w,float h,float wall,Vector4 uv)
    {
        k.Material="Black";k.Plate(AlongX,Kit.Round(z-.008f,y-.010f,z+w+.008f,y+h+.026f,.006f,2),null,wall-.0010f,wall+.0036f,0,.0010f);
        Print(k,AlongX,z,y,z+w,y+h,wall+.0036f,uv,.001f,.0006f,"RailWhite",false,"Print");
        k.Material="Chrome";float c=z+w*.5f;
        k.Plate(AlongX,Kit.Round(c-.0400f,y+h-.0060f,c+.0400f,y+h+.0120f,.003f,2),null,wall+.0030f,wall+.0080f,0,.0016f);
        k.Tube(new[]{AlongX.At(c-.0220f,y+h+.0100f,wall+.0085f),AlongX.At(c+.0220f,y+h+.0100f,wall+.0085f)},.0040f,8);
    }
    static void Breakers(Kit k)
    {
        // Circuit breakers and a grille over the driver's door, facing the desk.
        const float x=.5000f,y=3.2530f,w=.4200f,h=.2100f,wall=8.8500f;
        Print(k,Across,x,y,x+w,y+h,wall,Class150DoorShapes.Print.Breakers,.004f,.0020f,"Alloy",true,"Print");
        for(int row=0;row<3;row++)for(int i=0;i<7;i++)
        {
            float u=x+w-(52+i*83)*w/600,v=y+h-(96+row*84)*h/300;bool off=row==2&&i>4;
            k.Material="Black";k.Plate(Across,Kit.Round(u-.0120f,v-.0130f,u+.0120f,v+.0130f,.0014f,1),null,wall+.0015f,wall+.0130f,0,.0014f);
            k.Material=off?"ButtonRed":"RailWhite";
            var lean=new Kit.Frame(new Vector3(u,v,wall+.0100f),Vector3.right,new Vector3(0,off?-.34f:.34f,.94f).normalized,new Vector3(0,-.94f,off?-.34f:.34f).normalized);
            k.Plate(lean,Kit.Rect(-.0034f,0,.0034f,.0125f),null,-.0022f,.0022f,.0006f,.0006f);
        }
        Grille(k,Across,.9560f,3.2640f,1.1120f,3.3960f,wall,1,8,"CabGrey");
    }

    // ---- driver's seat -----------------------------------------------------------------------
    public static readonly Vector3 SeatPivot=new Vector3(.8550f,1.7850f,9.1000f);
    public static void Seat(Kit k)
    {
        Plain(k);const float x=.8550f;
        k.Material="SeatCloth";
        var pan=Kit.Round(x-.2250f,8.9750f,x+.2250f,9.3200f,.0300f,.0300f,.0750f,.0750f,k.Seg(6));
        k.Stack(Kit.AlongY,pan,L(.0160f,1.7250f,.0050f,1.7300f,0,1.7420f,0,1.7940f,.0050f,1.8120f,.0170f,1.8260f,.0360f,1.8350f,.0700f,1.8400f));
        // Back in two quilted sections, leaning five degrees.
        const float c=.9961947f,s=.0871557f;var back=new Kit.Frame(new Vector3(x,1.8250f,8.9850f),Vector3.right,new Vector3(0,c,-s),new Vector3(0,s,c));
        foreach(var v in new[]{P(.0060f,.3180f),P(.3240f,.6400f)})
            k.Stack(back,Kit.Round(-.2150f,v.x,.2150f,v.y,v.x<.1f?.030f:.012f,v.x<.1f?.030f:.012f,v.x<.1f?.012f:.055f,v.x<.1f?.012f:.055f,k.Seg(5)),
                L(0,-.0380f,0,.0140f,.0045f,.0280f,.0150f,.0380f,.0340f,.0440f,.0700f,.0470f));
        k.Material="Black";
        k.Plate(back,Kit.Round(-.2080f,.0020f,.2080f,.6340f,.0450f,k.Seg(5)),null,-.0500f,-.0370f,.0040f,0);
        k.Plate(Kit.AlongY,Kit.Round(x-.2050f,8.9900f,x+.2050f,9.2900f,.020f,k.Seg(3)),null,1.6900f,1.7280f,.0040f,0);
        // Gaitered column on a slide.
        var bellows=new List<Vector2>{P(.0560f,1.3480f)};int folds=k.Fine?9:1;
        for(int i=0;i<folds;i++){float y0=1.3520f+i*.3340f/folds,d=.3340f/folds;bellows.Add(P(.0600f,y0));bellows.Add(P(.0760f,y0+d*.5f));}
        bellows.Add(P(.0600f,1.6860f));bellows.Add(P(.0560f,1.6910f));
        k.Material="Rubber";k.Smooth=30f;k.Lathe(new Vector3(x,0,9.1300f),Vector3.up,bellows,18);k.Smooth=50f;
        k.Material="Kick";k.Box(new Vector3(x-.1700f,1.3000f,8.9500f),new Vector3(x+.1700f,1.3120f,9.3200f),.0030f);
        k.Box(new Vector3(x-.1100f,1.3260f,9.0200f),new Vector3(x+.1100f,1.3500f,9.2400f),.0040f);
        if(k.Lod>1)return;
        k.Material="Alloy";foreach(float r in new[]{-.1320f,.1320f})k.Box(new Vector3(x+r-.0140f,1.3100f,8.9700f),new Vector3(x+r+.0140f,1.3280f,9.3000f),.0030f);
        // Armrest folded up on the left, recliner and height levers on the right.
        var arm=new Kit.Frame(new Vector3(x,1.9400f,8.9900f),new Vector3(0,s,c),new Vector3(0,c,-s),Vector3.left);
        k.Material="Black";k.Stack(arm,Kit.Round(-.0280f,.0300f,.0320f,.3400f,.0280f,k.Seg(5)),L(.0070f,.2200f,0,.2270f,0,.2580f,.0050f,.2650f,.0140f,.2690f));
        if(!k.Fine)return;
        k.Material="Alloy";k.Lathe(arm.At(.0020f,0,.2050f),arm.n,L(.0240f,0,.0240f,.0220f,.0210f,.0250f,.0090f,.0250f,.0090f,.0300f),18);
        k.Plate(arm,Kit.Round(-.0100f,-.0100f,.0140f,.0700f,.0080f,3),null,.2120f,.2210f,0,.0015f);
        var right=new Vector3(x+.2050f,1.8700f,8.9950f);
        k.Material="Black";k.Lathe(right,Vector3.right,L(.0300f,0,.0300f,.0180f,.0260f,.0230f,.0100f,.0240f),18);
        k.Material="Chrome";
        k.Tube(Kit.Bend(new[]{new Vector3(x+.2200f,1.8700f,8.9950f),new Vector3(x+.2350f,1.8700f,8.9950f),new Vector3(x+.2420f,1.9000f,9.1000f)},.012f,4),.0050f,8);
        k.Tube(Kit.Bend(new[]{new Vector3(x+.1900f,1.7080f,9.2000f),new Vector3(x+.2420f,1.7080f,9.2000f),new Vector3(x+.2520f,1.7180f,9.2800f)},.012f,4),.0050f,8);
        k.Material="Black";
        k.Lathe(new Vector3(x+.2415f,1.8985f,9.0940f),new Vector3(.07f,.27f,.96f),L(.0040f,0,.0092f,.0050f,.0104f,.0110f,.0088f,.0175f,.0040f,.0212f,0,.0220f),12);
        k.Lathe(new Vector3(x+.2515f,1.7170f,9.2740f),new Vector3(.12f,.12f,.98f),L(.0040f,0,.0092f,.0050f,.0104f,.0110f,.0088f,.0175f,.0040f,.0212f,0,.0220f),12);
    }
    public static void All(Kit k){Desk(k);Console(k);Walls(k);Plain(k);}
}
