using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

// Lays a car's surfaces out flat on one sheet for the baked shading. Unity's own
// unwrapper gave nearly every facet a patch and a margin to itself: 88% of the
// sheet stayed empty and there was one shading sample to about 17 cm. Here faces
// that meet and point much the same way share a patch, the patches are packed
// close at an even scale, and no texel ever belongs to two of them.
public static class Class150ShadingLayout
{
    public const int Gutter=2;                      // spare texels round every patch
    const float Turn=.6157f;                        // cosine of 52 degrees, the most a face may turn from its patch's first
    const float Weld=2e-5f,Thin=3e-4f,FoldScale=70; // metres, metres, texels per metre for the fold check
    public sealed class Part
    {
        public string name;
        public Vector3[] world;                     // metres
        public int[] corners;                       // three for each face that takes shading, into world
        public float density=1;                     // texels per metre against the rest of the car
        public Vector2[] uv;                        // one for each corner, in texels of the sheet
        public bool[] rim;                          // one for each corner: its patch ends at the edge from it to the next
        public readonly List<Patch> patches=new List<Patch>();
        public float area,flatArea;public int folds;
    }
    public sealed class Patch
    {
        public Part part;public int id;
        public int[] faces;public Vector2[] flat;   // metres, three for each face
        public float width,height;public int x,y,wide,high;
    }
    public struct Sample{public int texel,face,patch;public float u,v;}

    public static List<Patch> Arrange(IList<Part> parts,int size,int reserved,out float scale)
    {
        Parallel.ForEach(parts,Cut);
        var all=parts.SelectMany(p=>p.patches).ToList();
        float low=4,high=2000;
        for(int i=0;i<18;i++){float middle=Mathf.Sqrt(low*high);if(Pack(all,size,reserved,middle))low=middle;else high=middle;}
        scale=low;if(!Pack(all,size,reserved,scale))throw new InvalidOperationException("The car's surfaces do not fit one shading sheet");
        for(int i=0;i<all.Count;i++)all[i].id=i;
        foreach(var part in parts)
        {
            part.uv=new Vector2[part.corners.Length];float r=scale*part.density;
            foreach(var patch in part.patches)for(int i=0;i<patch.faces.Length;i++)for(int k=0;k<3;k++)
                part.uv[patch.faces[i]*3+k]=new Vector2(patch.x+Gutter+.5f+patch.flat[i*3+k].x*r,patch.y+Gutter+.5f+patch.flat[i*3+k].y*r);
        }
        return all;
    }

    // ---- patches ---------------------------------------------------------------------
    static long Key(int a,int b){return a<b?((long)a<<32)|(uint)b:((long)b<<32)|(uint)a;}
    static void Cut(Part part)
    {
        var p=part.world;var c=part.corners;int n=c.Length/3;part.patches.Clear();part.folds=0;
        var ids=new int[c.Length];var seen=new Dictionary<long,int>();
        for(int i=0;i<c.Length;i++)
        {
            var q=p[c[i]]/Weld;long key=(((long)Mathf.RoundToInt(q.x)&0x1FFFFF)<<43)|(((long)Mathf.RoundToInt(q.y)&0x1FFFFF)<<22)|((long)Mathf.RoundToInt(q.z)&0x3FFFFF);
            int id;if(!seen.TryGetValue(key,out id)){id=seen.Count;seen[key]=id;}ids[i]=id;
        }
        var normal=new Vector3[n];var area=new float[n];var thin=new bool[n];part.area=0;
        for(int f=0;f<n;f++)
        {
            Vector3 a=p[c[f*3]],b=p[c[f*3+1]],d=p[c[f*3+2]];var cross=Vector3.Cross(b-a,d-a);float m=cross.magnitude;
            float longest=Mathf.Max((b-a).magnitude,Mathf.Max((d-b).magnitude,(a-d).magnitude));
            area[f]=m*.5f;part.area+=area[f];thin[f]=m<=longest*Thin||m<1e-10f;normal[f]=m>1e-14f?cross/m:Vector3.zero;
        }
        var head=new Dictionary<long,int>();var next=new int[c.Length];
        for(int h=0;h<c.Length;h++)
        {
            int a=ids[h],b=ids[h/3*3+(h+1)%3];next[h]=-1;if(a==b)continue;long key=Key(a,b);int first;
            if(head.TryGetValue(key,out first))next[h]=first;head[key]=h;
        }
        // Largest faces first; whatever a fold pushes out of a patch goes to the back.
        var order=Enumerable.Range(0,n).ToArray();Array.Sort(area.Select(a=>-a).ToArray(),order);var pending=new List<int>(order);
        var taken=new bool[n];var faces=new List<int>();
        for(int at=0;at<pending.Count;at++)
        {
            int seed=pending[at];if(taken[seed])continue;
            faces.Clear();faces.Add(seed);taken[seed]=true;var lead=normal[seed];
            for(int i=0;i<faces.Count;i++)for(int e=0;e<3;e++)
            {
                int h=faces[i]*3+e,a=ids[h],b=ids[faces[i]*3+(e+1)%3];if(a==b)continue;
                int best=-1;float like=Turn;int other;if(!head.TryGetValue(Key(a,b),out other))continue;
                for(;other>=0;other=next[other])
                {
                    // Across the edge, wound the same way round, and the straightest carry-on.
                    int g=other/3;if(taken[g]||ids[other]!=b)continue;
                    float dot=thin[g]?Mathf.Max(Turn+.001f,Vector3.Dot(normal[g],lead)):Vector3.Dot(normal[g],lead);
                    if(dot>like){like=dot;best=g;}
                }
                if(best>=0){taken[best]=true;faces.Add(best);}
            }
            foreach(int out_ in Flatten(part,faces,normal,area,thin)){taken[out_]=false;pending.Add(out_);part.folds++;}
        }
        var patch=new int[n];for(int i=0;i<part.patches.Count;i++)foreach(int f in part.patches[i].faces)patch[f]=i;
        part.rim=new bool[c.Length];
        for(int h=0;h<c.Length;h++)
        {
            int f=h/3,a=ids[h],b=ids[f*3+(h+1)%3];if(a==b)continue;
            bool end=true;for(int other=head[Key(a,b)];other>=0&&end;other=next[other])end=other/3==f||patch[other/3]!=patch[f];
            part.rim[h]=end;
        }
    }
    // Flattens one patch and returns the faces that would land on top of another.
    static List<int> Flatten(Part part,List<int> faces,Vector3[] normal,float[] area,bool[] thin)
    {
        var p=part.world;var c=part.corners;var up=Vector3.zero;
        foreach(int f in faces)if(!thin[f])up+=normal[f]*area[f];
        up=up.sqrMagnitude>1e-20f?Unit(up):normal[faces[0]].sqrMagnitude>0?normal[faces[0]]:Vector3.up;
        if(faces.Any(f=>!thin[f]&&Vector3.Dot(normal[f],up)<.2f))up=normal[faces[0]];
        var u=Unit(Vector3.Cross(up,Mathf.Abs(up.y)<.9f?Vector3.up:Vector3.right));var v=Vector3.Cross(up,u);
        var origin=p[c[faces[0]*3]];var flat=new Vector2[faces.Count*3];
        for(int i=0;i<faces.Count;i++)for(int k=0;k<3;k++){var q=p[c[faces[i]*3+k]]-origin;flat[i*3+k]=new Vector2(Vector3.Dot(q,u),Vector3.Dot(q,v));}
        // Turned to its smallest box, lying down.
        float longest=0;var along=Vector2.right;
        for(int i=0;i<flat.Length;i++){var d=flat[i/3*3+(i+1)%3]-flat[i];if(d.sqrMagnitude>longest){longest=d.sqrMagnitude;along=d;}}
        float turn=Mathf.Atan2(along.y,along.x),bestArea=float.MaxValue,best=0;int tries=faces.Count>2?16:faces.Count==2?6:3;
        for(int i=0;i<tries;i++)
        {
            float angle=turn;
            if(i>0){if(faces.Count<=2){var d=flat[(i/3*3+(i+1)%3)]-flat[i];angle=Mathf.Atan2(d.y,d.x);}else angle=turn+i*Mathf.PI/32;}
            float co=Mathf.Cos(angle),si=Mathf.Sin(angle),x0=float.MaxValue,x1=float.MinValue,y0=float.MaxValue,y1=float.MinValue;
            foreach(var q in flat){float x=q.x*co+q.y*si,y=q.y*co-q.x*si;if(x<x0)x0=x;if(x>x1)x1=x;if(y<y0)y0=y;if(y>y1)y1=y;}
            float size=(x1-x0+.02f)*(y1-y0+.02f);if(size<bestArea){bestArea=size;best=y1-y0>x1-x0?angle+Mathf.PI*.5f:angle;}
        }
        {
            float co=Mathf.Cos(best),si=Mathf.Sin(best);var low=new Vector2(float.MaxValue,float.MaxValue);var high=-low;
            for(int i=0;i<flat.Length;i++){var q=flat[i];flat[i]=q=new Vector2(q.x*co+q.y*si,q.y*co-q.x*si);low=Vector2.Min(low,q);high=Vector2.Max(high,q);}
            for(int i=0;i<flat.Length;i++)flat[i]-=low;
            high-=low;var patch=new Patch{part=part,width=high.x,height=high.y};
            var out_=faces.Count>2?Folds(part,faces,flat,high):new List<int>();
            if(out_.Count>0)
            {
                var bad=new HashSet<int>(out_);var keep=Enumerable.Range(0,faces.Count).Where(i=>!bad.Contains(faces[i])).ToArray();
                patch.faces=keep.Select(i=>faces[i]).ToArray();patch.flat=keep.SelectMany(i=>new[]{flat[i*3],flat[i*3+1],flat[i*3+2]}).ToArray();
            }
            else{patch.faces=faces.ToArray();patch.flat=flat;}
            lock(part.patches)part.patches.Add(patch);return out_;
        }
    }
    static List<int> Folds(Part part,List<int> faces,Vector2[] flat,Vector2 size)
    {
        float r=Mathf.Min(FoldScale*part.density,3000/Mathf.Max(.001f,Mathf.Max(size.x,size.y)));int wide=Mathf.CeilToInt(size.x*r)+1,high=Mathf.CeilToInt(size.y*r)+1;
        var grid=new int[wide*high];var bad=new List<int>();float reach=1.5f/r+.002f;reach*=reach;
        for(int i=0;i<faces.Count;i++)
        {
            Vector2 a=flat[i*3]*r,b=flat[i*3+1]*r,c=flat[i*3+2]*r;float twice=Cross(b-a,c-a);if(Mathf.Abs(twice)<1e-6f)continue;
            int y0=Mathf.Max(0,Mathf.CeilToInt(Mathf.Min(a.y,Mathf.Min(b.y,c.y))-.5f)),y1=Mathf.Min(high-1,Mathf.FloorToInt(Mathf.Max(a.y,Mathf.Max(b.y,c.y))-.5f));bool clash=false;
            for(int pass=0;pass<2&&!clash;pass++)for(int y=y0;y<=y1&&!clash;y++)
            {
                float x0,x1;if(!Band(a,b,c,y+.5f,y+.5f,out x0,out x1))continue;
                for(int x=Mathf.Max(0,Mathf.CeilToInt(x0-.5f));x<=Mathf.Min(wide-1,Mathf.FloorToInt(x1-.5f));x++)
                {
                    int cell=y*wide+x;if(pass==1){grid[cell]=i+1;continue;}
                    int other=grid[cell]-1;if(other<0)continue;
                    var q=new Vector2(x+.5f,y+.5f);if((At(part,faces[i],a,b,c,q)-At(part,faces[other],flat[other*3]*r,flat[other*3+1]*r,flat[other*3+2]*r,q)).sqrMagnitude>reach){clash=true;break;}
                }
            }
            if(clash)bad.Add(faces[i]);
        }
        return bad;
    }
    static Vector3 At(Part part,int face,Vector2 a,Vector2 b,Vector2 c,Vector2 q)
    {
        float twice=Cross(b-a,c-a),v=Cross(q-a,c-a)/twice,w=Cross(b-a,q-a)/twice;var p=part.world;var k=part.corners;
        return p[k[face*3]]*(1-v-w)+p[k[face*3+1]]*v+p[k[face*3+2]]*w;
    }
    static float Cross(Vector2 a,Vector2 b){return a.x*b.y-a.y*b.x;}
    static Vector3 Unit(Vector3 v){float m=v.magnitude;return m>1e-20f?v/m:Vector3.up;}
    // How far a flat triangle reaches from side to side between two heights.
    static bool Band(Vector2 a,Vector2 b,Vector2 c,float low,float high,out float x0,out float x1)
    {
        x0=float.MaxValue;x1=float.MinValue;Side(a,b,low,high,ref x0,ref x1);Side(b,c,low,high,ref x0,ref x1);Side(c,a,low,high,ref x0,ref x1);return x0<=x1;
    }
    static void Side(Vector2 a,Vector2 b,float low,float high,ref float x0,ref float x1)
    {
        if(a.y>b.y){var t=a;a=b;b=t;}
        if(b.y<low||a.y>high)return;
        float d=b.y-a.y,from=a.x,to=b.x;
        if(d>1e-9f){if(a.y<low)from=a.x+(b.x-a.x)*(low-a.y)/d;if(b.y>high)to=a.x+(b.x-a.x)*(high-a.y)/d;}
        if(from<x0)x0=from;if(from>x1)x1=from;if(to<x0)x0=to;if(to>x1)x1=to;
    }

    // ---- packing ---------------------------------------------------------------------
    // Rows of patches of nearly the same height, each put in the lowest row with room.
    static bool Pack(List<Patch> all,int size,int reserved,float scale)
    {
        foreach(var q in all)
        {
            float r=scale*q.part.density;q.wide=Mathf.CeilToInt(q.width*r)+1+2*Gutter;q.high=Mathf.CeilToInt(q.height*r)+1+2*Gutter;
            if(q.wide>size||q.high>size)return false;
        }
        var order=all.ToArray();Array.Sort(order,(a,b)=>a.high!=b.high?b.high.CompareTo(a.high):b.wide.CompareTo(a.wide));
        var top=new List<int>();var used=new List<int>();int foot=0;
        foreach(var q in order)
        {
            int row=-1;
            for(int i=top.Count-1,look=0;i>=0&&look<160;i--,look++)if(used[i]+q.wide<=size){row=i;break;}
            if(row<0)
            {
                if(foot+q.high>size)return false;
                row=top.Count;top.Add(foot);used.Add(foot<reserved?reserved:0);foot+=q.high;
                if(used[row]+q.wide>size)return false;
            }
            q.x=used[row];q.y=top[row];used[row]+=q.wide;
        }
        return true;
    }

    // ---- samples ---------------------------------------------------------------------
    // One for every texel a patch covers or that lies within a texel of it, where
    // on the patch it stands for. No patch is too small to get one.
    public static List<Sample> Samples(Part part,int size,float scale)
    {
        var found=new List<Sample>[part.patches.Count];
        Parallel.For(0,part.patches.Count,index=>
        {
            var patch=part.patches[index];int wide=patch.wide,high=patch.high;float r=scale*part.density;
            var face=new int[wide*high];var away=new float[wide*high];var us=new float[wide*high];var vs=new float[wide*high];
            var shift=new Vector2(Gutter+.5f,Gutter+.5f);const float reach=1f;
            for(int i=0;i<patch.faces.Length;i++)
            {
                Vector2 a=patch.flat[i*3]*r+shift,b=patch.flat[i*3+1]*r+shift,c=patch.flat[i*3+2]*r+shift;float twice=Cross(b-a,c-a);
                int y0=Mathf.Max(0,Mathf.CeilToInt(Mathf.Min(a.y,Mathf.Min(b.y,c.y))-reach-.5f)),y1=Mathf.Min(high-1,Mathf.FloorToInt(Mathf.Max(a.y,Mathf.Max(b.y,c.y))+reach-.5f));
                for(int y=y0;y<=y1;y++)
                {
                    float x0,x1;if(!Band(a,b,c,y+.5f-reach,y+.5f+reach,out x0,out x1))continue;
                    for(int x=Mathf.Max(0,Mathf.CeilToInt(x0-reach-.5f));x<=Mathf.Min(wide-1,Mathf.FloorToInt(x1+reach-.5f));x++)
                    {
                        int cell=y*wide+x;if(face[cell]>0&&away[cell]<=0)continue;
                        float u,v,d;Nearest(a,b,c,twice,new Vector2(x+.5f,y+.5f),out u,out v,out d);
                        if(d>reach||face[cell]>0&&d>=away[cell])continue;
                        face[cell]=i+1;away[cell]=d;us[cell]=u;vs[cell]=v;
                    }
                }
            }
            var list=new List<Sample>();
            for(int cell=0;cell<face.Length;cell++)if(face[cell]>0)
                list.Add(new Sample{texel=(patch.y+cell/wide)*size+patch.x+cell%wide,face=patch.faces[face[cell]-1],patch=patch.id,u=us[cell],v=vs[cell]});
            if(list.Count==0)throw new InvalidOperationException("A patch of "+part.name+" has no shading sample");
            found[index]=list;
        });
        var all=new List<Sample>(found.Sum(l=>l.Count));foreach(var list in found)all.AddRange(list);return all;
    }
    // Weights of the second and third corners at the point of the triangle nearest q.
    static void Nearest(Vector2 a,Vector2 b,Vector2 c,float twice,Vector2 q,out float u,out float v,out float distance)
    {
        u=v=0;
        if(Mathf.Abs(twice)>1e-7f)
        {
            u=Cross(q-a,c-a)/twice;v=Cross(b-a,q-a)/twice;
            if(u>=-1e-4f&&v>=-1e-4f&&u+v<=1.0001f){u=Mathf.Clamp01(u);v=Mathf.Clamp(v,0,1-u);distance=0;return;}
        }
        float best=float.MaxValue;
        for(int side=0;side<3;side++)
        {
            Vector2 from=side==0?a:side==1?b:c,to=side==0?b:side==1?c:a,d=to-from;float t=d.sqrMagnitude>1e-14f?Mathf.Clamp01(Vector2.Dot(q-from,d)/d.sqrMagnitude):0,far=(from+d*t-q).sqrMagnitude;
            if(far>=best)continue;best=far;
            if(side==0){u=t;v=0;}else if(side==1){u=1-t;v=t;}else{u=0;v=1-t;}
        }
        distance=Mathf.Sqrt(best);
    }

    // Faces whose middle is shaded from somewhere other than where they are. Faces
    // lying exactly on one another may share texels: they see the same thing.
    public static int Missed(Part part,IList<Sample> samples,int size,float scale)
    {
        var at=new Dictionary<int,int>(samples.Count);for(int i=0;i<samples.Count;i++)at[samples[i].texel]=i;
        var p=part.world;var c=part.corners;float r=scale*part.density;int missed=0;
        for(int f=0;f<c.Length/3;f++)
        {
            Vector2 a=part.uv[f*3],b=part.uv[f*3+1],d=part.uv[f*3+2],q=(a+b+d)/3;int index;
            if(!at.TryGetValue((int)q.y*size+(int)q.x,out index)){missed++;continue;}
            var s=samples[index];int g=s.face*3;var there=p[c[g]]*(1-s.u-s.v)+p[c[g+1]]*s.u+p[c[g+2]]*s.v;
            float real=Vector3.Cross(p[c[f*3+1]]-p[c[f*3]],p[c[f*3+2]]-p[c[f*3]]).magnitude*r*r,lean=real>1e-6f?Mathf.Clamp(Mathf.Abs(Cross(b-a,d-a))/real,.2f,1):.2f;
            if(((p[c[f*3]]+p[c[f*3+1]]+p[c[f*3+2]])/3-there).magnitude>.025f+1.5f/(r*lean))missed++;
        }
        return missed;
    }

    // ---- proof on shapes with a known answer -----------------------------------------
    public static void Check()
    {
        const int size=512;
        // A closed box, a sheet with a sloping lip, the same sheet twice over, a sliver
        // and a ramp that winds one and a half times round, over itself.
        var p=new List<Vector3>();var t=new List<int>();
        Action<Vector3,Vector3,Vector3,Vector3> quad=(a,b,c,d)=>{int k=p.Count;p.AddRange(new[]{a,b,c,d});t.AddRange(new[]{k,k+1,k+2,k,k+2,k+3});};
        for(int axis=0;axis<3;axis++)foreach(int s in new[]{-1,1})
        {
            Vector3 n=Vector3.zero,u=Vector3.zero,v=Vector3.zero;n[axis]=s;u[(axis+1)%3]=1;v[(axis+2)%3]=s;var o=n*.5f;
            quad(o-u*.5f-v*.5f,o+u*.5f-v*.5f,o+u*.5f+v*.5f,o-u*.5f+v*.5f);
        }
        quad(new Vector3(2,0,0),new Vector3(2,0,1),new Vector3(3,0,1),new Vector3(3,0,0));
        quad(new Vector3(3,0,0),new Vector3(3,0,1),new Vector3(3.04f,.04f,1),new Vector3(3.04f,.04f,0));
        quad(new Vector3(2,0,0),new Vector3(2,0,1),new Vector3(3,0,1),new Vector3(3,0,0));
        quad(new Vector3(5,0,0),new Vector3(5,0,2),new Vector3(5.0001f,0,2),new Vector3(5.0001f,0,0));
        int ramp=t.Count/3;Func<int,float,Vector3> step=(i,r)=>new Vector3(8+Mathf.Cos(i*Mathf.PI/12)*r,i*.02f,Mathf.Sin(i*Mathf.PI/12)*r);
        for(int i=0;i<36;i++)quad(step(i,.5f),step(i+1,.5f),step(i+1,1),step(i,1));
        var part=new Part{name="known shapes",world=p.ToArray(),corners=t.ToArray()};float scale;var patches=Arrange(new[]{part},size,16,out scale);
        var samples=Samples(part,size,scale);var owner=new int[size*size];
        foreach(var s in samples){if(owner[s.texel]!=0&&owner[s.texel]!=s.patch+1)throw new InvalidOperationException("Two patches share a texel");owner[s.texel]=s.patch+1;}
        for(int y=0;y<16;y++)for(int x=0;x<16;x++)if(owner[y*size+x]!=0)throw new InvalidOperationException("A patch lies on the reserved corner");
        int missed=Missed(part,samples,size,scale);if(missed>0)throw new InvalidOperationException(missed+" faces are shaded from the wrong place");
        if(part.folds==0||patches.Count(q=>q.faces.Any(f=>f>=ramp))<2)throw new InvalidOperationException("A surface winding over itself was not split");
        for(int f=0;f<t.Count/3;f++)
        {
            // Every face keeps its size to within what turning it flat may cost.
            float real=Vector3.Cross(p[t[f*3+1]]-p[t[f*3]],p[t[f*3+2]]-p[t[f*3]]).magnitude*scale*scale,flat=Mathf.Abs(Cross(part.uv[f*3+1]-part.uv[f*3],part.uv[f*3+2]-part.uv[f*3]));
            if(flat>real*1.02f+.1f||flat<real*Turn*.98f-.1f)throw new InvalidOperationException("Shading scale is uneven on face "+f+": "+flat+" for "+real);
        }
    }
}
