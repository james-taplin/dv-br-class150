using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
using UnityEngine.Rendering;
#endif

// Editor-only solid modelling for the rebuilt doors, frames and cab interiors.
// Every part is a closed solid with outward faces, bevelled edges, metre UVs and
// weighted smooth normals, so none of it needs reversed copies or repair passes.
// Faces are recorded against plain finish names; the Unity half at the bottom
// turns the result into mesh assets, the rest also runs outside the Editor.
public sealed class Class150Kit
{
    // AddDoorBackFaces and the door builder leave meshes with this suffix alone.
    public const string ClosedSuffix="_closed";

    public struct Frame
    {
        public Vector3 o,u,v,n;
        public Frame(Vector3 o,Vector3 u,Vector3 v,Vector3 n){this.o=o;this.u=u;this.v=v;this.n=n;}
        public Vector3 At(float a,float b,float c){return o+u*a+v*b+n*c;}
        public Vector3 At(Vector2 p,float c){return o+u*p.x+v*p.y+n*c;}
        public Frame Move(Vector3 d){return new Frame(o+d,u,v,n);}
    }
    // Side panels: x is depth in from the body skin, y height, z along the car.
    public static readonly Frame Side=new Frame(Vector3.zero,Vector3.forward,Vector3.up,Vector3.right);
    // Extrusions along the car, across it and upwards.
    public static readonly Frame AlongZ=new Frame(Vector3.zero,Vector3.right,Vector3.up,Vector3.forward);
    public static readonly Frame AlongY=new Frame(Vector3.zero,Vector3.right,Vector3.forward,Vector3.up);

    // Convex face. u is null until the finish step unless artwork was mapped.
    // Faces of one flat cap share a sheet number, so they can be re-cut together.
    sealed class Face{public Vector3[] p;public Vector2[] u;public string material;public int group,sheet;public Vector3 flat;}
    sealed class Group{public Func<Vector3,Vector3> map;public float[] cuts,cutsZ;public bool mirrored;public float smooth;}

    readonly List<Face> faces=new List<Face>();
    readonly List<Group> groups=new List<Group>();
    readonly HashSet<string> zeroUv;
    // Level of detail being built: 0 full, 1 simplified, 2 far.
    public readonly int Lod;
    public bool Fine{get{return Lod==0;}}
    // Position map applied after modelling (bends flat parts to the bodyside).
    public Func<Vector3,Vector3> Map;
    // Heights, and stations along the car, where mapped parts must be cut to
    // follow the bodyside's knees and the taper of the nose.
    public float[] Cuts=new float[0],CutsZ=new float[0];
    public float Smooth=50f;
    public string Material="Wall";
    public int Triangles{get{return faces.Sum(f=>f.p.Length-2);}}

    public Class150Kit(int lod,IEnumerable<string> bodyPaint)
    {
        Lod=lod;zeroUv=new HashSet<string>(bodyPaint??new string[0]);
    }
    public int Seg(int fine){return Lod==0?fine:Lod==1?Mathf.Max(2,(fine+1)/2):Mathf.Max(1,fine/4);}

    // ---- outlines ---------------------------------------------------------
    public static Vector2 P(float x,float y){return new Vector2(x,y);}
    public static List<Vector2> Rect(float u0,float v0,float u1,float v1)
    {
        if(u1<u0){float t=u0;u0=u1;u1=t;}if(v1<v0){float t=v0;v0=v1;v1=t;}
        return new List<Vector2>{P(u0,v0),P(u1,v0),P(u1,v1),P(u0,v1)};
    }
    // Rounded rectangle, counter-clockwise. A corner radius of zero is square.
    public static List<Vector2> Round(float u0,float v0,float u1,float v1,float r,int seg)
    {return Round(u0,v0,u1,v1,r,r,r,r,seg);}
    public static List<Vector2> Round(float u0,float v0,float u1,float v1,float bl,float br,float tr,float tl,int seg)
    {
        if(u1<u0){float t=u0;u0=u1;u1=t;t=bl;bl=br;br=t;t=tl;tl=tr;tr=t;}
        if(v1<v0){float t=v0;v0=v1;v1=t;}
        var list=new List<Vector2>();
        Corner(list,P(u0+bl,v0+bl),bl,180,seg);Corner(list,P(u1-br,v0+br),br,270,seg);
        Corner(list,P(u1-tr,v1-tr),tr,0,seg);Corner(list,P(u0+tl,v1-tl),tl,90,seg);
        return list;
    }
    static void Corner(List<Vector2> list,Vector2 c,float r,float from,int seg)
    {
        if(r<=1e-6f){list.Add(c);return;}
        for(int i=0;i<=seg;i++)
        {
            float a=(from+90f*i/seg)*Mathf.Deg2Rad;
            list.Add(c+P((float)Math.Cos(a),(float)Math.Sin(a))*r);
        }
    }
    public static List<Vector2> Circle(float u,float v,float r,int seg)
    {
        return Enumerable.Range(0,seg).Select(i=>{double a=2*Math.PI*i/seg;return P(u+(float)Math.Cos(a)*r,v+(float)Math.Sin(a)*r);}).ToList();
    }
    static Vector2 Right(Vector2 d){return P(d.y,-d.x);}
    // Mitred offset to the right of travel: outward for counter-clockwise loops.
    public static List<Vector2> Offset(IList<Vector2> path,float distance,bool closed=true)
    {
        var result=new List<Vector2>(path.Count);
        for(int i=0;i<path.Count;i++)
        {
            Vector2 n=Mitre(path,i,closed);
            result.Add(path[i]+n*distance);
        }
        // Drawn in further than its own corner radius, an outline turns inside
        // out there and the part overlaps itself. Stop instead of shipping it.
        for(int i=0;i<path.Count-(closed?0:1);i++)
        {
            int j=(i+1)%path.Count;var now=result[j]-result[i];
            if(now.sqrMagnitude>1e-11f&&Vector2.Dot(now,path[j]-path[i])<0)
                throw new InvalidOperationException("Outline folds when offset by "+distance.ToString("0.0000")+" near ("+path[i].x.ToString("0.0000")+", "+path[i].y.ToString("0.0000")+")");
        }
        return result;
    }
    // Outline drawn in towards its middle, corners merging where they run out
    // of room. Returns one point for every point of the outline.
    static List<Vector2> Inset(List<Vector2> outline,float distance)
    {
        var at=new List<Vector2>(outline);var of=Enumerable.Range(0,outline.Count).ToArray();
        for(float left=distance;left>1e-7f&&at.Count>2;)
        {
            int n=at.Count;var move=Enumerable.Range(0,n).Select(i=>Mitre(at,i,true)).ToArray();float step=left;
            for(int i=0;i<n;i++)
            {
                var edge=at[(i+1)%n]-at[i];float length=edge.magnitude;if(length<1e-7f)continue;
                float rate=Vector2.Dot(move[(i+1)%n]-move[i],edge/length);if(rate>1e-5f)step=Mathf.Min(step,length/rate);
            }
            for(int i=0;i<n;i++)at[i]-=move[i]*step;
            left-=step;
            var kept=new List<Vector2>();var into=new int[n];
            for(int i=0;i<n;i++){if(kept.Count==0||(at[i]-kept[kept.Count-1]).sqrMagnitude>1e-10f)kept.Add(at[i]);into[i]=kept.Count-1;}
            if(kept.Count>1&&(kept[0]-kept[kept.Count-1]).sqrMagnitude<=1e-10f)
            {int last=kept.Count-1;kept.RemoveAt(last);for(int i=0;i<n;i++)if(into[i]==last)into[i]=0;}
            for(int i=0;i<of.Length;i++)of[i]=into[of[i]];
            if(kept.Count==n&&step<=1e-7f)break;
            at=kept;
        }
        return of.Select(i=>at[i]).ToList();
    }
    static Vector2 Mitre(IList<Vector2> path,int i,bool closed)
    {
        int count=path.Count;
        Vector2 before=i>0||closed?(path[i]-path[(i+count-1)%count]).normalized:Vector2.zero;
        Vector2 after=i<count-1||closed?(path[(i+1)%count]-path[i]).normalized:Vector2.zero;
        if(before==Vector2.zero)return Right(after);
        if(after==Vector2.zero)return Right(before);
        var n=(Right(before)+Right(after));
        if(n.sqrMagnitude<1e-8f)return Right(before);
        n.Normalize();
        float cos=Vector2.Dot(n,Right(before));
        return n/Mathf.Max(.33f,cos);
    }
    public static float Area(IList<Vector2> c)
    {
        double a=0;for(int i=0;i<c.Count;i++){var p=c[i];var q=c[(i+1)%c.Count];a+=(double)p.x*q.y-(double)q.x*p.y;}
        return (float)(a*.5);
    }
    // How far an outline can be drawn in before one of its edges runs out.
    static float Room(List<Vector2> c)
    {
        float room=float.MaxValue;var move=c.Select((q,i)=>Mitre(c,i,true)).ToList();
        for(int i=0;i<c.Count;i++)
        {
            int j=(i+1)%c.Count;var edge=c[j]-c[i];float length=edge.magnitude;if(length<1e-7f)continue;
            float rate=Vector2.Dot(move[j]-move[i],edge/length);if(rate>1e-5f)room=Mathf.Min(room,length/rate);
        }
        return room;
    }
    static float Longest(List<Vector2> c)
    {float m=0;for(int i=0;i<c.Count;i++)m=Mathf.Max(m,(c[(i+1)%c.Count]-c[i]).magnitude);return m;}
    static List<Vector2> Clean(IList<Vector2> c)
    {
        var r=new List<Vector2>();
        foreach(var p in c)if(r.Count==0||(p-r[r.Count-1]).sqrMagnitude>1e-11f)r.Add(p);
        while(r.Count>1&&(r[0]-r[r.Count-1]).sqrMagnitude<=1e-11f)r.RemoveAt(r.Count-1);
        if(Area(r)<0)r.Reverse();
        return r;
    }

    // ---- solids -----------------------------------------------------------
    int Begin()
    {
        groups.Add(new Group{map=Map,cuts=Cuts??new float[0],cutsZ=CutsZ??new float[0],smooth=Smooth});
        return groups.Count-1;
    }
    int sheets;
    void Add(int g,string material,Vector3 a,Vector3 b,Vector3 c,int sheet=0)
    {
        faces.Add(new Face{p=new[]{a,b,c},material=material??Material,group=g,sheet=sheet});
    }
    void Quad(int g,string material,Vector3 a,Vector3 b,Vector3 c,Vector3 d)
    {faces.Add(new Face{p=new[]{a,b,c,d},material=material??Material,group=g});}
    // A closed solid encloses positive volume when its faces point outwards.
    void Close(int g,int first)
    {
        double volume=0;var o=faces[first].p[0];
        for(int i=first;i<faces.Count;i++)for(int k=1;k+1<faces[i].p.Length;k++)
        {
            var a=faces[i].p[0]-o;var b=faces[i].p[k]-o;var c=faces[i].p[k+1]-o;
            volume+=(double)a.x*((double)b.y*c.z-(double)b.z*c.y)-(double)a.y*((double)b.x*c.z-(double)b.z*c.x)+(double)a.z*((double)b.x*c.y-(double)b.y*c.x);
        }
        if(volume<0)for(int i=first;i<faces.Count;i++)Turn(faces[i]);
    }
    static void Turn(Face f){Array.Reverse(f.p);if(f.u!=null)Array.Reverse(f.u);}

    // Flat plate with a free outline and holes, standing between two depths.
    // Either face edge can be bevelled; each face and the edge can differ.
    public void Plate(Frame f,IList<Vector2> outline,IList<IList<Vector2>> holes,float n0,float n1,
        float bevel0=0,float bevel1=0,string face0=null,string face1=null,string edge=null)
    {
        int g=Begin(),first=faces.Count;
        if(n1<n0){float t=n0;n0=n1;n1=t;t=bevel0;bevel0=bevel1;bevel1=t;var s=face0;face0=face1;face1=s;}
        var outer=Clean(outline);
        var inner=(holes??new IList<Vector2>[0]).Select(h=>{var c=Clean(h);c.Reverse();return c;}).ToList();
        if(Lod>0){bevel0=Lod>1?0:bevel0;bevel1=Lod>1?0:bevel1;}
        // An edge a thousand times longer than its bevel cannot be shaded.
        var loops=new[]{outer}.Concat(inner).ToList();
        float least=Mathf.Min(.0009f*loops.Max(l=>Longest(l)),Mathf.Min((n1-n0)*.45f,.9f*loops.Min(l=>Room(l))));
        if(bevel0>0)bevel0=Mathf.Max(bevel0,least);if(bevel1>0)bevel1=Mathf.Max(bevel1,least);
        Cap(g,f,outer,inner,n0,bevel0,face0??Material,true);
        Cap(g,f,outer,inner,n1,bevel1,face1??Material,false);
        foreach(var loop in new[]{outer}.Concat(inner))
        {
            var rings=new List<KeyValuePair<List<Vector2>,float>>();
            if(bevel0>0)rings.Add(new KeyValuePair<List<Vector2>,float>(Offset(loop,-bevel0),n0));
            rings.Add(new KeyValuePair<List<Vector2>,float>(loop,n0+bevel0));
            rings.Add(new KeyValuePair<List<Vector2>,float>(loop,n1-bevel1));
            if(bevel1>0)rings.Add(new KeyValuePair<List<Vector2>,float>(Offset(loop,-bevel1),n1));
            for(int r=0;r+1<rings.Count;r++)
            {
                string m=bevel0>0&&r==0?face0??Material:bevel1>0&&r==rings.Count-2?face1??Material:edge??face1??Material;
                for(int i=0;i<loop.Count;i++)
                {
                    int j=(i+1)%loop.Count;var a=rings[r];var b=rings[r+1];
                    Quad(g,m,f.At(a.Key[i],a.Value),f.At(a.Key[j],a.Value),f.At(b.Key[j],b.Value),f.At(b.Key[i],b.Value));
                }
            }
        }
        Close(g,first);
    }
    void Cap(int g,Frame f,List<Vector2> outer,List<List<Vector2>> holes,float n,float bevel,string material,bool reverse)
    {
        var o=bevel>0?Offset(outer,-bevel):outer;var h=bevel>0?holes.Select(x=>Offset(x,-bevel)).ToList():holes;
        List<Vector2> points;sheets++;
        foreach(var t in Triangulate(o,h,out points))
        {
            var a=f.At(points[t[0]],n);var b=f.At(points[t[1]],n);var c=f.At(points[t[2]],n);
            if(reverse)Add(g,material,a,c,b,sheets);else Add(g,material,a,b,c,sheets);
        }
    }
    // Outline stacked at several depths: x is how far it is drawn in, y depth.
    // Cushions, domed covers and anything with more than one bevel.
    public void Stack(Frame f,IList<Vector2> outline,IList<Vector2> layers)
    {
        int g=Begin(),first=faces.Count;var loop=Clean(outline);var none=new List<List<Vector2>>();
        var use=Lod>1?new List<Vector2>{P(layers.Min(q=>q.x),layers[0].y),P(layers.Min(q=>q.x),layers[layers.Count-1].y)}
            :Lod>0&&layers.Count>4?layers.Where((q,i)=>i==0||i==layers.Count-1||i%2==0||q.x<=1e-6f).ToList():layers.ToList();
        var rings=use.Select(q=>Mathf.Abs(q.x)<1e-7f?loop:q.x<0?Offset(loop,-q.x):Inset(loop,q.x)).ToList();
        Cap(g,f,Clean(rings[0]),none,use[0].y,0,Material,true);
        Cap(g,f,Clean(rings[rings.Count-1]),none,use[use.Count-1].y,0,Material,false);
        for(int r=0;r+1<rings.Count;r++)for(int i=0;i<loop.Count;i++)
        {
            int j=(i+1)%loop.Count;
            Quad(g,Material,f.At(rings[r][i],use[r].y),f.At(rings[r][j],use[r].y),f.At(rings[r+1][j],use[r+1].y),f.At(rings[r+1][i],use[r+1].y));
        }
        Close(g,first);
    }
    // Plate whose n1 face carries artwork. area is what the print covers, in
    // the frame's own u and v; uv is its place on the sheet. flip mirrors it,
    // for faces the viewer sees with u running to the left.
    public void Printed(Frame f,IList<Vector2> outline,float n0,float n1,float bevel,string edge,string print,Vector4 area,Vector4 uv,bool flip=false)
    {
        int first=faces.Count;Plate(f,outline,null,n0,n1,0,bevel,edge,print,edge);
        Func<Vector3,Vector2> map=p=>
        {
            float u=(Vector3.Dot(p-f.o,f.u)-area.x)/(area.z-area.x),v=(Vector3.Dot(p-f.o,f.v)-area.y)/(area.w-area.y);
            return P(Mathf.LerpUnclamped(uv.x,uv.z,flip?1-u:u),Mathf.LerpUnclamped(uv.y,uv.w,v));
        };
        for(int i=first;i<faces.Count;i++)if(faces[i].material==print)faces[i].u=faces[i].p.Select(map).ToArray();
    }
    // Rectangular block with every edge chamfered.
    public void Box(Vector3 min,Vector3 max,float bevel=.003f)
    {
        var lo=Vector3.Min(min,max);var hi=Vector3.Max(min,max);
        float b=Lod>1?0:Mathf.Min(bevel,Mathf.Min(hi.x-lo.x,Mathf.Min(hi.y-lo.y,hi.z-lo.z))*.45f);
        Plate(AlongZ,Round(lo.x,lo.y,hi.x,hi.y,b,1),null,lo.z,hi.z,b,b);
    }
    // Profile (x outward to the right of travel, y depth) carried round a path.
    public void Sweep(Frame f,IList<Vector2> path,bool closed,IList<Vector2> profile)
    {
        int g=Begin(),first=faces.Count;var section=Clean(profile);
        var rings=section.Select(q=>Offset(path,q.x,closed)).ToList();
        int spans=closed?path.Count:path.Count-1;
        for(int k=0;k<section.Count;k++)
        {
            int m=(k+1)%section.Count;
            for(int i=0;i<spans;i++)
            {
                int j=(i+1)%path.Count;
                Quad(g,Material,f.At(rings[k][i],section[k].y),f.At(rings[m][i],section[m].y),f.At(rings[m][j],section[m].y),f.At(rings[k][j],section[k].y));
            }
        }
        if(!closed)
        {
            List<Vector2> points;var tris=Triangulate(section,new List<List<Vector2>>(),out points);
            foreach(int end in new[]{0,path.Count-1})foreach(var t in tris)
            {
                var a=f.At(rings[t[0]][end],section[t[0]].y);var b=f.At(rings[t[1]][end],section[t[1]].y);var c=f.At(rings[t[2]][end],section[t[2]].y);
                if(end==0)Add(g,Material,a,c,b);else Add(g,Material,a,b,c);
            }
        }
        Close(g,first);
    }
    // Round bar along a path, with bevelled ends.
    public void Tube(IList<Vector3> path,float radius,int sides)
    {
        int g=Begin(),first=faces.Count;sides=Lod==0?sides:Mathf.Max(4,sides/(Lod+1));
        var pts=new List<Vector3>();foreach(var p in path)if(pts.Count==0||(p-pts[pts.Count-1]).sqrMagnitude>1e-10f)pts.Add(p);
        var t0=(pts[1]-pts[0]).normalized;
        var axis=Vector3.Cross(t0,Mathf.Abs(t0.y)<.9f?Vector3.up:Vector3.right).normalized;
        var rings=new List<Vector3[]>();Vector3 previous=t0;
        Action<Vector3,Vector3,Vector3,float> ring=(c,x,y,r)=>rings.Add(Enumerable.Range(0,sides).Select(i=>{double a=2*Math.PI*i/sides;return c+(x*(float)Math.Cos(a)+y*(float)Math.Sin(a))*r;}).ToArray());
        float lip=Mathf.Min(radius*.35f,.004f);
        for(int i=0;i<pts.Count;i++)
        {
            var before=i>0?(pts[i]-pts[i-1]).normalized:(pts[1]-pts[0]).normalized;
            var after=i<pts.Count-1?(pts[i+1]-pts[i]).normalized:before;
            var tangent=(before+after).normalized;
            axis=(axis-tangent*Vector3.Dot(axis,tangent)).normalized;
            var other=Vector3.Cross(tangent,axis);
            if(i==0&&Lod<2)ring(pts[0],axis,other,radius-lip);
            ring(i==0&&Lod<2?pts[0]+tangent*lip:i==pts.Count-1&&Lod<2?pts[i]-tangent*lip:pts[i],axis,other,radius);
            if(i==pts.Count-1&&Lod<2)ring(pts[i],axis,other,radius-lip);
            previous=tangent;
        }
        for(int r=0;r+1<rings.Count;r++)for(int i=0;i<sides;i++)
        {int j=(i+1)%sides;Quad(g,null,rings[r][i],rings[r][j],rings[r+1][j],rings[r+1][i]);}
        for(int i=1;i+1<sides;i++)
        {
            Add(g,null,rings[0][0],rings[0][i+1],rings[0][i]);
            var last=rings[rings.Count-1];Add(g,null,last[0],last[i],last[i+1]);
        }
        Close(g,first);
    }
    // Polyline with each inner corner rounded to the given radius.
    public static List<Vector3> Bend(IList<Vector3> path,float radius,int seg)
    {
        var r=new List<Vector3>{path[0]};
        for(int i=1;i+1<path.Count;i++)
        {
            var a=(path[i-1]-path[i]).normalized;var b=(path[i+1]-path[i]).normalized;
            float angle=Mathf.Acos(Mathf.Clamp(Vector3.Dot(a,b),-1,1));
            if(Mathf.PI-angle<.02f){r.Add(path[i]);continue;}
            float cut=radius/Mathf.Tan(angle*.5f);
            cut=Mathf.Min(cut,.49f*Mathf.Min((path[i-1]-path[i]).magnitude,(path[i+1]-path[i]).magnitude));
            float rr=cut*Mathf.Tan(angle*.5f);
            var centre=path[i]+(a+b).normalized*(rr/Mathf.Sin(angle*.5f));
            var from=path[i]+a*cut-centre;var to=path[i]+b*cut-centre;
            float sweep=Mathf.Acos(Mathf.Clamp(Vector3.Dot(from.normalized,to.normalized),-1,1));
            for(int k=0;k<=seg;k++)
            {
                float t=(float)k/seg;
                r.Add(centre+(from*Mathf.Sin((1-t)*sweep)+to*Mathf.Sin(t*sweep))/Mathf.Sin(sweep));
            }
        }
        r.Add(path[path.Count-1]);return r;
    }
    // Turned part: profile is (radius, height) along the axis.
    public void Lathe(Vector3 o,Vector3 axis,IList<Vector2> profile,int sides)
    {
        int g=Begin(),first=faces.Count;sides=Lod==0?sides:Mathf.Max(5,sides/(Lod+1));
        axis=axis.normalized;var x=Vector3.Cross(axis,Mathf.Abs(axis.y)<.9f?Vector3.up:Vector3.right).normalized;var y=Vector3.Cross(axis,x);
        var p=profile.ToList();
        if(p[0].x>1e-6f)p.Insert(0,P(0,p[0].y));if(p[p.Count-1].x>1e-6f)p.Add(P(0,p[p.Count-1].y));
        Func<Vector2,int,Vector3> at=(q,i)=>{double a=2*Math.PI*i/sides;return o+axis*q.y+(x*(float)Math.Cos(a)+y*(float)Math.Sin(a))*q.x;};
        for(int k=0;k+1<p.Count;k++)for(int i=0;i<sides;i++)
        {
            int j=(i+1)%sides;
            if(p[k].x<1e-6f)Add(g,null,at(p[k],0),at(p[k+1],i),at(p[k+1],j));
            else if(p[k+1].x<1e-6f)Add(g,null,at(p[k],i),at(p[k+1],0),at(p[k],j));
            else Quad(g,null,at(p[k],i),at(p[k+1],i),at(p[k+1],j),at(p[k],j));
        }
        Close(g,first);
    }
    // ---- single faces (glass, printed panels) ------------------------------
    public void Sheet(Frame f,IList<Vector2> outline,IList<IList<Vector2>> holes,float n,Vector3 facing)
    {
        int g=Begin();List<Vector2> points;sheets++;
        var inner=(holes??new IList<Vector2>[0]).Select(h=>{var c=Clean(h);c.Reverse();return c;}).ToList();
        foreach(var t in Triangulate(Clean(outline),inner,out points))
        {
            var a=f.At(points[t[0]],n);var b=f.At(points[t[1]],n);var c=f.At(points[t[2]],n);
            if(Vector3.Dot(Vector3.Cross(b-a,c-a),facing)<0){var s=b;b=c;c=s;}
            Add(g,null,a,b,c,sheets);
        }
    }
    // Printed panel: corners listed as seen, anticlockwise from the lower left.
    public void Decal(Vector3 lowerLeft,Vector3 right,Vector3 up,Vector3 facing,Vector4 uv,string material)
    {
        int g=Begin();var a=lowerLeft;var b=a+right;var c=b+up;var d=a+up;
        var ua=P(uv.x,uv.y);var ub=P(uv.z,uv.y);var uc=P(uv.z,uv.w);var ud=P(uv.x,uv.w);
        Action<Vector3,Vector3,Vector3,Vector2,Vector2,Vector2> add=(p,q,r,up0,uq,ur)=>
        {
            if(Vector3.Dot(Vector3.Cross(q-p,r-p),facing)<0){var s=q;q=r;r=s;var t=uq;uq=ur;ur=t;}
            faces.Add(new Face{p=new[]{p,q,r},u=new[]{up0,uq,ur},material=material,group=g});
        };
        add(a,b,c,ua,ub,uc);add(a,c,d,ua,uc,ud);
    }

    // ---- triangulation -----------------------------------------------------
    static double Cross(Vector2 a,Vector2 b,Vector2 c){return ((double)b.x-a.x)*((double)c.y-a.y)-((double)b.y-a.y)*((double)c.x-a.x);}
    static bool Hits(Vector2 a,Vector2 b,Vector2 c,Vector2 d)
    {
        const double e=1e-12;
        double p=Cross(a,b,c),q=Cross(a,b,d),r=Cross(c,d,a),s=Cross(c,d,b);
        return ((p>e&&q<-e)||(p<-e&&q>e))&&((r>e&&s<-e)||(r<-e&&s>e));
    }
    static bool Inside(Vector2 p,Vector2 a,Vector2 b,Vector2 c)
    {
        const double e=-1e-12;
        return Cross(a,b,p)>=e&&Cross(b,c,p)>=e&&Cross(c,a,p)>=e;
    }
    static List<int[]> Triangulate(List<Vector2> outer,List<List<Vector2>> holes,out List<Vector2> points)
    {
        var pts=new List<Vector2>(outer);var loop=Enumerable.Range(0,outer.Count).ToList();
        foreach(var hole in holes.OrderByDescending(h=>h.Max(p=>p.x)))
        {
            int start=pts.Count;pts.AddRange(hole);
            var ring=Enumerable.Range(start,hole.Count).ToList();
            var pairs=new List<KeyValuePair<float,int[]>>();
            for(int i=0;i<loop.Count;i++)for(int j=0;j<ring.Count;j++)
                pairs.Add(new KeyValuePair<float,int[]>((pts[loop[i]]-pts[ring[j]]).sqrMagnitude,new[]{i,j}));
            int[] bridge=null;
            foreach(var pair in pairs.OrderBy(p=>p.Key))
            {
                var a=pts[loop[pair.Value[0]]];var b=pts[ring[pair.Value[1]]];bool clear=true;
                for(int i=0;i<loop.Count&&clear;i++)clear=!Hits(a,b,pts[loop[i]],pts[loop[(i+1)%loop.Count]]);
                foreach(var h in holes)for(int i=0;i<h.Count&&clear;i++)clear=!Hits(a,b,h[i],h[(i+1)%h.Count]);
                if(clear){bridge=pair.Value;break;}
            }
            if(bridge==null)throw new InvalidOperationException("No bridge to hole");
            var merged=new List<int>();
            merged.AddRange(loop.Take(bridge[0]+1));
            for(int k=0;k<=ring.Count;k++)merged.Add(ring[(bridge[1]+k)%ring.Count]);
            merged.AddRange(loop.Skip(bridge[0]));
            loop=merged;
        }
        var result=new List<int[]>();int guard=0;
        while(loop.Count>3)
        {
            int best=-1;double score=-1;
            for(int i=0;i<loop.Count;i++)
            {
                int ia=loop[(i+loop.Count-1)%loop.Count],ib=loop[i],ic=loop[(i+1)%loop.Count];
                var a=pts[ia];var b=pts[ib];var c=pts[ic];double area=Cross(a,b,c);
                if(area<=1e-13)continue;
                bool ear=true;
                for(int k=0;k<loop.Count&&ear;k++)
                {
                    int q=loop[k];if(q==ia||q==ib||q==ic)continue;var p=pts[q];
                    if(p==a||p==b||p==c)continue;
                    if(Inside(p,a,b,c))ear=false;
                }
                if(!ear)continue;
                // Prefer well shaped triangles: area over longest side squared.
                double longest=Math.Max((a-b).sqrMagnitude,Math.Max((b-c).sqrMagnitude,(c-a).sqrMagnitude));
                double s=area/longest;if(s>score){score=s;best=i;}
            }
            if(best<0)
            {
                // Only straight or doubled-back corners are left to drop.
                best=Enumerable.Range(0,loop.Count).OrderBy(i=>Math.Abs(Cross(pts[loop[(i+loop.Count-1)%loop.Count]],pts[loop[i]],pts[loop[(i+1)%loop.Count]]))).First();
                loop.RemoveAt(best);if(++guard>400)throw new InvalidOperationException("Outline could not be triangulated");
                continue;
            }
            result.Add(new[]{loop[(best+loop.Count-1)%loop.Count],loop[best],loop[(best+1)%loop.Count]});
            loop.RemoveAt(best);
        }
        if(loop.Count==3&&Cross(pts[loop[0]],pts[loop[1]],pts[loop[2]])>1e-13)result.Add(loop.ToArray());
        Relax(pts,result);
        points=pts;return result;
    }
    // Area over longest side squared: zero for a needle, .43 when equilateral.
    static double Shape(Vector2 a,Vector2 b,Vector2 c)
    {
        double area=Cross(a,b,c);if(area<=1e-13)return -1;
        return area*.5/Math.Max((a-b).sqrMagnitude,Math.Max((b-c).sqrMagnitude,(c-a).sqrMagnitude));
    }
    // Swaps the diagonal of every pair that would be better shaped the other
    // way. Each swap improves the worst triangle of its pair, so it settles.
    static void Relax(List<Vector2> pts,List<int[]> tris,List<int> band=null)
    {
        for(int pass=0;pass<80;pass++)
        {
            var edges=new Dictionary<long,int>();var used=new bool[tris.Count];bool changed=false;
            for(int t=0;t<tris.Count;t++)for(int i=0;i<3;i++)edges[(long)tris[t][i]*1000003+tris[t][(i+1)%3]]=t;
            for(int t=0;t<tris.Count;t++)for(int i=0;i<3&&!used[t];i++)
            {
                int a=tris[t][i],b=tris[t][(i+1)%3],c=tris[t][(i+2)%3],o;
                if(!edges.TryGetValue((long)b*1000003+a,out o)||used[o]||o==t||band!=null&&band[o]!=band[t])continue;
                int d=tris[o].First(q=>q!=a&&q!=b);
                double now=Math.Min(Shape(pts[a],pts[b],pts[c]),Shape(pts[b],pts[a],pts[d]));
                double then=Math.Min(Shape(pts[a],pts[d],pts[c]),Shape(pts[d],pts[b],pts[c]));
                if(then<=now+1e-7)continue;
                tris[t]=new[]{a,d,c};tris[o]=new[]{d,b,c};used[t]=used[o]=changed=true;
            }
            if(!changed)return;
        }
    }

    // ---- result --------------------------------------------------------------
    public sealed class Raw
    {
        public readonly List<Vector3> positions=new List<Vector3>(),normals=new List<Vector3>();
        public readonly List<Vector2> uv=new List<Vector2>();
        public readonly List<string> materials=new List<string>();
        public readonly List<List<int>> triangles=new List<List<int>>();
    }
    struct Key:IEquatable<Key>
    {
        int g,x,y,z;
        public Key(int g,Vector3 p){this.g=g;x=Mathf.RoundToInt(p.x*50000);y=Mathf.RoundToInt(p.y*50000);z=Mathf.RoundToInt(p.z*50000);}
        public bool Equals(Key o){return g==o.g&&x==o.x&&y==o.y&&z==o.z;}
        public override bool Equals(object o){return o is Key&&Equals((Key)o);}
        public override int GetHashCode(){return ((g*397^x)*397^y)*397^z;}
    }
    // Points reached by different cuts differ in the last few microns. One
    // shared position per point keeps every seam closed.
    sealed class Weld
    {
        const float Cell=.001f,Near=.00006f;
        readonly Dictionary<Key,List<Vector3>> cells=new Dictionary<Key,List<Vector3>>();
        static Key At(int x,int y,int z){return new Key(0,new Vector3(x*.00002f,y*.00002f,z*.00002f));}
        public Vector3 Share(Vector3 p)
        {
            for(float x=-Near;x<=Near;x+=2*Near)for(float y=-Near;y<=Near;y+=2*Near)for(float z=-Near;z<=Near;z+=2*Near)
            {
                List<Vector3> found;
                if(!cells.TryGetValue(At(Mathf.FloorToInt((p.x+x)/Cell),Mathf.FloorToInt((p.y+y)/Cell),Mathf.FloorToInt((p.z+z)/Cell)),out found))continue;
                foreach(var q in found)if((q-p).sqrMagnitude<Near*Near)return q;
            }
            var own=At(Mathf.FloorToInt(p.x/Cell),Mathf.FloorToInt(p.y/Cell),Mathf.FloorToInt(p.z/Cell));
            List<Vector3> list;if(!cells.TryGetValue(own,out list))cells[own]=list=new List<Vector3>();
            list.Add(p);return p;
        }
    }
    // A corner this close to a cut counts as lying on it. The surface bends a
    // hair early there instead of leaving a needle nobody can shade.
    const float Snap=.0012f;
    static float Level(float value,float cut){float d=value-cut;return Mathf.Abs(d)<Snap?0:d;}
    static List<Face> Split(List<Face> work,float[] cuts,int axis)
    {
        foreach(float y in cuts)
        {
            var next=new List<Face>();
            foreach(var f in work)
            {
                float lo=f.p.Min(q=>q[axis]),hi=f.p.Max(q=>q[axis]);
                if(lo>=y-Snap||hi<=y+Snap){next.Add(f);continue;}
                foreach(int side in new[]{-1,1})
                {
                    var p=new List<Vector3>();var u=new List<Vector2>();int n=f.p.Length;
                    for(int i=0;i<n;i++)
                    {
                        int j=(i+1)%n;float da=Level(f.p[i][axis],y)*side,db=Level(f.p[j][axis],y)*side;
                        if(da>=0){p.Add(f.p[i]);if(f.u!=null)u.Add(f.u[i]);}
                        if(!(da>0&&db<0||da<0&&db>0))continue;
                        // Same end order for both neighbours of an edge.
                        var a=f.p[i];var b=f.p[j];bool swap=a.x!=b.x?a.x>b.x:a.y!=b.y?a.y>b.y:a.z>b.z;
                        if(swap){var t0=a;a=b;b=t0;}
                        float t=(y-a[axis])/(b[axis]-a[axis]);var q=Vector3.LerpUnclamped(a,b,t);q[axis]=y;p.Add(q);
                        if(f.u!=null)u.Add(Vector2.LerpUnclamped(f.u[swap?j:i],f.u[swap?i:j],t));
                    }
                    if(p.Count>2)next.Add(new Face{p=p.ToArray(),u=f.u==null?null:u.ToArray(),material=f.material,group=f.group,sheet=f.sheet});
                }
            }
            work=next;
        }
        return work;
    }
    static Vector3 Normal(Vector3[] p)
    {
        var n=Vector3.zero;for(int i=1;i+1<p.Length;i++)n+=Vector3.Cross(p[i]-p[0],p[i+1]-p[0]);return n;
    }
    static double Shape(Vector3 a,Vector3 b,Vector3 c,Vector3 up)
    {
        var x=Vector3.Cross(b-a,c-a);double area=Math.Sqrt((double)x.x*x.x+(double)x.y*x.y+(double)x.z*x.z)*.5;
        double longest=Math.Max((a-b).sqrMagnitude,Math.Max((b-c).sqrMagnitude,(c-a).sqrMagnitude));
        return longest<1e-18?-1:area/longest*(Vector3.Dot(x,up)<0?-1:1);
    }
    // Best shaped corners first; for a four sided face that is its better diagonal.
    public static List<int[]> Corners(Vector3[] p)
    {
        var loop=Enumerable.Range(0,p.Length).ToList();var result=new List<int[]>();var up=Normal(p);
        while(loop.Count>3)
        {
            int n=loop.Count,best=0;double score=-9;
            for(int i=0;i<n;i++)
            {
                var a=p[loop[(i+n-1)%n]];var c=p[loop[(i+1)%n]];double s=Shape(a,p[loop[i]],c,up);
                if(n==4)s=Math.Min(s,Shape(a,c,p[loop[(i+2)%n]],up));
                if(s>score+1e-3){score=s;best=i;}
            }
            result.Add(new[]{loop[(best+n-1)%n],loop[best],loop[(best+1)%n]});loop.RemoveAt(best);
        }
        result.Add(loop.ToArray());return result;
    }
    // Triangles of one flat cap after cutting, reshaped between the cuts.
    static List<Face> Recut(List<Face> pieces,Group g)
    {
        var up=Vector3.zero;foreach(var f in pieces)up+=Normal(f.p);
        int axis=Mathf.Abs(up.x)>=Mathf.Abs(up.y)&&Mathf.Abs(up.x)>=Mathf.Abs(up.z)?0:Mathf.Abs(up.y)>=Mathf.Abs(up.z)?1:2;bool turn=up[axis]<0;
        var ids=new Dictionary<Vector3,int>();var at=new List<Vector3>();var uv=new List<Vector2>();var flat=new List<Vector2>();var tris=new List<int[]>();var band=new List<int>();
        foreach(var f in pieces)
        {
            var own=new int[f.p.Length];
            for(int i=0;i<own.Length;i++)if(!ids.TryGetValue(f.p[i],out own[i]))
            {
                own[i]=at.Count;ids[f.p[i]]=own[i];at.Add(f.p[i]);uv.Add(f.u==null?Vector2.zero:f.u[i]);
                var q=f.p[i];flat.Add(axis==0?P(q.y,q.z):axis==1?P(q.z,q.x):P(q.x,q.y));
            }
            float y=f.p.Average(q=>q.y),z=f.p.Average(q=>q.z);int b=g.cuts.Count(c=>c<y)*100+g.cutsZ.Count(c=>c<z);
            foreach(var t in Corners(f.p))
            {var q=new[]{own[t[0]],own[t[1]],own[t[2]]};if(turn)Array.Reverse(q);if(Cross(flat[q[0]],flat[q[1]],flat[q[2]])<=1e-13)continue;tris.Add(q);band.Add(b);}
        }
        Relax(flat,tris,band);var first=pieces[0];
        return tris.Select(t=>{if(turn)Array.Reverse(t);return new Face{p=t.Select(i=>at[i]).ToArray(),u=first.u==null?null:t.Select(i=>uv[i]).ToArray(),material=first.material,group=first.group,sheet=first.sheet};}).ToList();
    }
    // Vector3.normalized gives up on faces smaller than 5 mm2; this does not.
    public static Vector3 Unit(Vector3 v)
    {
        double m=Math.Sqrt((double)v.x*v.x+(double)v.y*v.y+(double)v.z*v.z);
        return m>1e-15?new Vector3((float)(v.x/m),(float)(v.y/m),(float)(v.z/m)):Vector3.zero;
    }
    static Vector2 Metre(Vector3 p,Vector3 n)
    {
        float x=Mathf.Abs(n.x),y=Mathf.Abs(n.y),z=Mathf.Abs(n.z);
        return y>x&&y>z?P(p.x,p.z):x>=z?P(p.z,p.y):P(p.x,p.y);
    }
    public Raw Finish(Vector3 pivot)
    {
        foreach(var g in groups)if(g.map!=null)
        {
            var o=g.map(new Vector3(.02f,2f,.1f));const float d=.01f;
            var x=g.map(new Vector3(.02f+d,2f,.1f))-o;var y=g.map(new Vector3(.02f,2f+d,.1f))-o;var z=g.map(new Vector3(.02f,2f,.1f+d))-o;
            g.mirrored=Vector3.Dot(Vector3.Cross(x,y),z)<0;
        }
        var list=new List<Face>();var weld=new Weld();
        for(int start=0,end;start<faces.Count;start=end)
        {
            end=start+1;while(faces[start].sheet>0&&end<faces.Count&&faces[end].sheet==faces[start].sheet)end++;
            var g=groups[faces[start].group];var pieces=faces.GetRange(start,end-start);
            if(g.map!=null)
            {
                pieces=Split(Split(pieces,g.cuts,1),g.cutsZ,2);
                if(faces[start].sheet>0&&pieces.Count>end-start)pieces=Recut(pieces,g);
            }
            foreach(var f in pieces)
            {
                var facing=Normal(f.p);bool plain=zeroUv.Contains(f.material);
                var uv=f.u??f.p.Select(q=>plain?Vector2.zero:Metre(q,facing)).ToArray();
                var at=f.p.Select(q=>weld.Share((g.map==null?q:g.map(q))-pivot)).ToArray();
                if(g.mirrored){at=at.Reverse().ToArray();uv=uv.Reverse().ToArray();}
                foreach(var t in Corners(at))
                {
                    var r=new Face{p=t.Select(q=>at[q]).ToArray(),u=t.Select(q=>uv[q]).ToArray(),material=f.material,group=f.group};
                    r.flat=Vector3.Cross(r.p[1]-r.p[0],r.p[2]-r.p[0]);
                    if(r.flat.sqrMagnitude>=1e-16f)list.Add(r);
                }
            }
        }
        var corners=new Dictionary<Key,List<Face>>();
        foreach(var f in list)foreach(var p in f.p)
        {
            var k=new Key(f.group,p);List<Face> at;
            if(!corners.TryGetValue(k,out at))corners[k]=at=new List<Face>();at.Add(f);
        }
        var raw=new Raw();var index=new Dictionary<string,int>();
        foreach(var f in list)
        {
            int slot=raw.materials.IndexOf(f.material);
            if(slot<0){slot=raw.materials.Count;raw.materials.Add(f.material);raw.triangles.Add(new List<int>());}
            float cos=Mathf.Cos(groups[f.group].smooth*Mathf.Deg2Rad);var own=Unit(f.flat);
            var p=f.p;var u=f.u;
            for(int i=0;i<3;i++)
            {
                var n=Vector3.zero;
                foreach(var other in corners[new Key(f.group,p[i])])
                    if(Vector3.Dot(Unit(other.flat),own)>=cos)n+=other.flat;
                n=Unit(n);if(n==Vector3.zero)n=own;
                string key=f.group+"|"+slot+"|"+Mathf.RoundToInt(p[i].x*50000)+","+Mathf.RoundToInt(p[i].y*50000)+","+Mathf.RoundToInt(p[i].z*50000)
                    +"|"+Mathf.RoundToInt(n.x*400)+","+Mathf.RoundToInt(n.y*400)+","+Mathf.RoundToInt(n.z*400)+"|"+Mathf.RoundToInt(u[i].x*4000)+","+Mathf.RoundToInt(u[i].y*4000);
                int id;
                if(!index.TryGetValue(key,out id))
                {id=raw.positions.Count;index[key]=id;raw.positions.Add(p[i]);raw.normals.Add(n);raw.uv.Add(u[i]);}
                raw.triangles[slot].Add(id);
            }
        }
        return raw;
    }

#if UNITY_EDITOR
    // Creates the mesh asset and its renderer under parent. Pivot is in the
    // modelling frame; parent is expected to sit at that pivot.
    public GameObject Attach(Transform parent,string name,Vector3 pivot,Func<string,Material> finish,string folder,string asset=null)
    {
        if(faces.Count==0)throw new InvalidOperationException("Nothing modelled for "+name);
        var raw=Finish(pivot);
        var mesh=new Mesh{name=name+ClosedSuffix,indexFormat=raw.positions.Count>65535?IndexFormat.UInt32:IndexFormat.UInt16};
        mesh.SetVertices(raw.positions);mesh.SetNormals(raw.normals);mesh.SetUVs(0,raw.uv);
        mesh.subMeshCount=raw.triangles.Count;
        for(int i=0;i<raw.triangles.Count;i++)mesh.SetTriangles(raw.triangles[i],i,false);
        mesh.RecalculateBounds();mesh.RecalculateTangents();
        string path=folder+"/"+(asset??name).Replace(' ','_')+ClosedSuffix+".asset";
        if(AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(path))throw new InvalidOperationException("Mesh already built: "+path);
        AssetDatabase.CreateAsset(mesh,path);
        var go=new GameObject(name);go.transform.SetParent(parent,false);
        go.AddComponent<MeshFilter>().sharedMesh=mesh;
        go.AddComponent<MeshRenderer>().sharedMaterials=raw.materials.Select(finish).ToArray();
        return go;
    }
#endif
}
