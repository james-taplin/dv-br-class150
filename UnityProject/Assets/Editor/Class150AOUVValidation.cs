using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

// Private editor authoring validation; mathematical UV overlap independent of AO rays.
public static class Class150AOUVValidation
{
    public const double CollapsedUVArea=1e-14,OverlapAreaTolerance=1e-12;
    public const float MaximumNeutralMinimumAltitude=.02f,MaximumNeutralAreaFraction=.001f;
    public const int MaximumNeutralTriangles=5000;
    public const float MaximumCoincidenceDistance=.00025f,MinimumNormalDot=.99756405f;public const double MaximumOverlapUVArea=1e-6;
    [Serializable] public sealed class Overlap{public bool thin;public int firstSubmesh,firstTriangle,secondSubmesh,secondTriangle;public double uvArea;public float maximumDistance,minimumNormalDot;public Vector2[] firstUV,secondUV;public Vector3[] firstPositions,secondPositions,firstNormals,secondNormals;}
    [Serializable] public sealed class Report
    {
        public string validation="FAIL",method="128-square UV broadphase, strict SAT and clipped positive-area intersection. World point and inverse-transpose normal compatibility tested at every overlap polygon vertex plus centroid; sampling coincidence requires <=0.25mm, normal angle<=4deg, overlap UVarea<=1e-6; numerical UV-area tolerance 1e-12. Native collapsed receiving faces (UV area <=1e-14), and the thinner of two faces the layout lays over each other if it is under the same 20 mm width limit, map to reserved neutral AO.";
        public bool surveyOnly;public Overlap[] overlaps;public int receivingTriangles,neutralTriangles,degenerateSourceTriangles,candidatePairs,coincidentOverlaps,thinOverlaps,divergentOverlaps;public float maximumOverlapDistance,minimumOverlapNormalDot=1;public double maximumOverlapUVArea;
        public string metricFrame="physical renderer local-to-world";public float localReceivingArea,localNeutralArea,localNeutralMaximumTriangleArea,localNeutralLongestEdge,localNeutralMaximumMinimumAltitude;public float receivingArea,neutralArea,neutralMaximumTriangleArea,neutralLongestEdge,neutralMaximumMinimumAltitude,maximumCoincidentDistance,minimumCoincidentNormalDot=1;
        public float hardAngle=1,angleError=.01f,areaError=.01f,packMargin=.008f;
    }
    public static bool AcceptSamplingCoincidence(float worldDistance,float normalDot,double uvArea)
    {return !float.IsNaN(worldDistance)&&!float.IsInfinity(worldDistance)&&!float.IsNaN(normalDot)&&!float.IsInfinity(normalDot)&&!double.IsNaN(uvArea)&&!double.IsInfinity(uvArea)&&worldDistance<=MaximumCoincidenceDistance&&normalDot>=MinimumNormalDot&&uvArea<=MaximumOverlapUVArea;}
    // Distance between two faces of the main body that Unity's own unwrap laid over each other.
    const float CapturedDefaultOverlapDistance=1.2385f;
    public static bool CheckNegativeControls()
    {
        float actualDistance=CapturedDefaultOverlapDistance;
        if(actualDistance<1.23f||AcceptSamplingCoincidence(actualDistance,1,1e-8))throw new InvalidOperationException("Negative control: captured actual default MainBody 1.2385m overlap must fail even with matching normals/tiny UV footprint");
        if(AcceptSamplingCoincidence(0,-1,1e-8))throw new InvalidOperationException("Negative control: opposite-facing coincident surfaces must fail");
        if(AcceptSamplingCoincidence(0,1,1e-4))throw new InvalidOperationException("Negative control: broad coincident UV overlap must fail");
        if(!AcceptSamplingCoincidence(.000178173f,.99852275f,2.0107e-7))throw new InvalidOperationException("Positive control: full-survey bounded sub-sample native seam must pass");
        return true;
    }
    struct D2
    {
        public double x,y;public D2(double x,double y){this.x=x;this.y=y;}
        public static D2 operator +(D2 a,D2 b){return new D2(a.x+b.x,a.y+b.y);}public static D2 operator -(D2 a,D2 b){return new D2(a.x-b.x,a.y-b.y);}public static D2 operator *(D2 a,double b){return new D2(a.x*b,a.y*b);}
    }
    sealed class Face{public int index,sub,triangle;public float altitude;public Action lose;public D2[] uv;public Vector3[] p,n;public double minX,minY,maxX,maxY;}
    static double Cross(D2 a,D2 b){return a.x*b.y-a.y*b.x;}
    static double Area(IList<D2> polygon){double area=0;for(int i=0;i<polygon.Count;i++)area+=Cross(polygon[i],polygon[(i+1)%polygon.Count]);return Math.Abs(area)*.5;}
    static float Longest(Vector3[] q){return Mathf.Max((q[1]-q[0]).magnitude,Mathf.Max((q[2]-q[1]).magnitude,(q[0]-q[2]).magnitude));}
    static bool StrictSAT(D2[] a,D2[] b)
    {
        foreach(var tri in new[]{a,b})for(int edge=0;edge<3;edge++)
        {
            var d=tri[(edge+1)%3]-tri[edge];double length=Math.Sqrt(d.x*d.x+d.y*d.y);if(length<1e-20)continue;double x=-d.y/length,y=d.x/length;
            var pa=a.Select(v=>v.x*x+v.y*y).ToArray();var pb=b.Select(v=>v.x*x+v.y*y).ToArray();if(Math.Min(pa.Max(),pb.Max())-Math.Max(pa.Min(),pb.Min())<=1e-12)return false;
        }
        return true;
    }
    static List<D2> Clip(D2[] a,D2[] b)
    {
        var polygon=a.ToList();double sign=Cross(b[1]-b[0],b[2]-b[0])>=0?1:-1;
        for(int edge=0;edge<3;edge++)
        {
            if(polygon.Count==0)break;var q=b[edge];var direction=b[(edge+1)%3]-q;var next=new List<D2>();var previous=polygon[polygon.Count-1];double pd=sign*Cross(direction,previous-q);
            foreach(var current in polygon)
            {
                double cd=sign*Cross(direction,current-q);if((pd>=-1e-15)!=(cd>=-1e-15))next.Add(previous+(current-previous)*(pd/(pd-cd)));if(cd>=-1e-15)next.Add(current);previous=current;pd=cd;
            }
            polygon=next;
        }
        return polygon;
    }
    static Vector3 Sample(Face face,D2 p,bool normal)
    {
        var a=face.uv[0]-face.uv[2];var b=face.uv[1]-face.uv[2];var d=p-face.uv[2];double den=Cross(a,b),u=Cross(d,b)/den,v=Cross(a,d)/den;var values=normal?face.n:face.p;
        var value=values[0]*(float)u+values[1]*(float)v+values[2]*(float)(1-u-v);return normal?value.normalized:value;
    }
    public static Report Inspect(Mesh source,Vector2[] packed,bool[] receives,out bool[] neutral)
    {return Inspect(source,packed,receives,Matrix4x4.identity,out neutral);}
    public static Report Inspect(Mesh source,Vector2[] packed,bool[] receives,Matrix4x4 physicalMatrix,out bool[] neutral,bool surveyOnly=false)
    {
        if(packed.Length!=source.triangles.Length)throw new InvalidOperationException("Native packed corner count mismatch");
        var r=new Report{surveyOnly=surveyOnly};var overlaps=new List<Overlap>();neutral=new bool[packed.Length/3];var localPositions=source.vertices;var p=localPositions.Select(v=>physicalMatrix.MultiplyPoint3x4(v)).ToArray();var normalMatrix=physicalMatrix.inverse.transpose;var n=source.normals.Select(v=>normalMatrix.MultiplyVector(v).normalized).ToArray();var faces=new List<Face>();int cursor=0,faceIndex=0;
        for(int sub=0;sub<source.subMeshCount;sub++)
        {
            var triangles=source.GetTriangles(sub);
            for(int t=0;t<triangles.Length;t+=3,cursor+=3,faceIndex++)
            {
                if(!receives[sub])continue;var ids=new[]{triangles[t],triangles[t+1],triangles[t+2]};var xyz=ids.Select(i=>p[i]).ToArray();float area=Vector3.Cross(xyz[1]-xyz[0],xyz[2]-xyz[0]).magnitude*.5f;r.receivingTriangles++;r.receivingArea+=area;var localXYZ=ids.Select(i=>localPositions[i]).ToArray();float localArea=Vector3.Cross(localXYZ[1]-localXYZ[0],localXYZ[2]-localXYZ[0]).magnitude*.5f;r.localReceivingArea+=localArea;
                var uv=new[]{new D2(packed[cursor].x,packed[cursor].y),new D2(packed[cursor+1].x,packed[cursor+1].y),new D2(packed[cursor+2].x,packed[cursor+2].y)};
                if(uv.Any(v=>double.IsNaN(v.x)||double.IsNaN(v.y)||v.x< -1e-7||v.y< -1e-7||v.x>1.0000001||v.y>1.0000001))throw new InvalidOperationException("Native packed UV outside finite unit bounds");
                float longestEdge=Longest(xyz),localLongestEdge=Longest(localXYZ),minimumAltitude=2*area/Mathf.Max(1e-12f,longestEdge);
                // No room of its own in the layout: no baked shading, within the car's limits.
                Action lose=()=>
                {
                    r.neutralTriangles++;r.neutralArea+=area;r.localNeutralArea+=localArea;r.localNeutralMaximumTriangleArea=Mathf.Max(r.localNeutralMaximumTriangleArea,localArea);r.localNeutralLongestEdge=Mathf.Max(r.localNeutralLongestEdge,localLongestEdge);r.localNeutralMaximumMinimumAltitude=Mathf.Max(r.localNeutralMaximumMinimumAltitude,2*localArea/Mathf.Max(1e-12f,localLongestEdge));
                    r.neutralMaximumTriangleArea=Mathf.Max(r.neutralMaximumTriangleArea,area);r.neutralLongestEdge=Mathf.Max(r.neutralLongestEdge,longestEdge);r.neutralMaximumMinimumAltitude=Mathf.Max(r.neutralMaximumMinimumAltitude,minimumAltitude);
                };
                if(Area(uv)<=CollapsedUVArea)
                {
                    neutral[faceIndex]=true;if(area<=1e-12){r.degenerateSourceTriangles++;continue;}
                    lose();
                    if(!surveyOnly&&minimumAltitude>MaximumNeutralMinimumAltitude)throw new InvalidOperationException("Native collapsed triangle exceeds bounded thin-feature width: "+minimumAltitude+" m, area "+area+" m2, sub"+sub+" tri"+t/3);
                    continue;
                }
                faces.Add(new Face{index=faceIndex,altitude=minimumAltitude,lose=lose,sub=sub,triangle=t/3,uv=uv,p=xyz,n=ids.Select(i=>n[i]).ToArray(),minX=uv.Min(v=>v.x),minY=uv.Min(v=>v.y),maxX=uv.Max(v=>v.x),maxY=uv.Max(v=>v.y)});
            }
        }
        var cells=new Dictionary<int,List<int>>();
        for(int index=0;index<faces.Count;index++)
        {
            var a=faces[index];int x0=Math.Max(0,Math.Min(127,(int)Math.Floor(a.minX*128))),x1=Math.Max(0,Math.Min(127,(int)Math.Floor(a.maxX*128))),y0=Math.Max(0,Math.Min(127,(int)Math.Floor(a.minY*128))),y1=Math.Max(0,Math.Min(127,(int)Math.Floor(a.maxY*128)));var candidates=new HashSet<int>();
            for(int y=y0;y<=y1;y++)for(int x=x0;x<=x1;x++){List<int> values;if(cells.TryGetValue(y*128+x,out values))foreach(int value in values)candidates.Add(value);}
            foreach(int other in candidates)
            {
                var b=faces[other];if(neutral[b.index])continue;if(Math.Min(a.maxX,b.maxX)-Math.Max(a.minX,b.minX)<=1e-12||Math.Min(a.maxY,b.maxY)-Math.Max(a.minY,b.minY)<=1e-12)continue;r.candidatePairs++;if(!StrictSAT(a.uv,b.uv))continue;var polygon=Clip(a.uv,b.uv);if(Area(polygon)<=OverlapAreaTolerance)continue;
                var center=new D2(polygon.Average(v=>v.x),polygon.Average(v=>v.y));polygon.Add(center);float maxDistance=0,minDot=1;
                foreach(var q in polygon){maxDistance=Mathf.Max(maxDistance,Vector3.Distance(Sample(a,q,false),Sample(b,q,false)));minDot=Mathf.Min(minDot,Vector3.Dot(Sample(a,q,true),Sample(b,q,true)));}
                double overlapArea=Area(polygon.Take(polygon.Count-1).ToArray());r.maximumOverlapUVArea=Math.Max(r.maximumOverlapUVArea,overlapArea);r.maximumOverlapDistance=Mathf.Max(r.maximumOverlapDistance,maxDistance);r.minimumOverlapNormalDot=Mathf.Min(r.minimumOverlapNormalDot,minDot);overlaps.Add(new Overlap{firstSubmesh=a.sub,firstTriangle=a.triangle,secondSubmesh=b.sub,secondTriangle=b.triangle,uvArea=overlapArea,maximumDistance=maxDistance,minimumNormalDot=minDot,firstUV=a.uv.Select(v=>new Vector2((float)v.x,(float)v.y)).ToArray(),secondUV=b.uv.Select(v=>new Vector2((float)v.x,(float)v.y)).ToArray(),firstPositions=a.p,secondPositions=b.p,firstNormals=a.n,secondNormals=b.n});
                if(!AcceptSamplingCoincidence(maxDistance,minDot,overlapArea))
                {
                    var thin=a.altitude<=b.altitude?a:b;
                    if(thin.altitude<=MaximumNeutralMinimumAltitude)
                    {neutral[thin.index]=true;thin.lose();r.thinOverlaps++;overlaps[overlaps.Count-1].thin=true;if(thin==a)break;continue;}
                    r.divergentOverlaps++;if(!surveyOnly)throw new InvalidOperationException("Native AO UV physical/normal overlap: sub"+a.sub+" tri"+a.triangle+" vs sub"+b.sub+" tri"+b.triangle+", distance "+maxDistance+" normalDot "+minDot);
                }
                else{r.coincidentOverlaps++;r.maximumCoincidentDistance=Mathf.Max(r.maximumCoincidentDistance,maxDistance);r.minimumCoincidentNormalDot=Mathf.Min(r.minimumCoincidentNormalDot,minDot);}
            }
            if(!neutral[a.index])for(int y=y0;y<=y1;y++)for(int x=x0;x<=x1;x++){int key=y*128+x;List<int> values;if(!cells.TryGetValue(key,out values)){values=new List<int>();cells[key]=values;}values.Add(index);}
        }
        r.overlaps=overlaps.ToArray();r.validation=surveyOnly?"SURVEY_COMPLETE":"PASS";return r;
    }
}
