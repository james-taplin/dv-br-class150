using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEngine;

// Read-only native Mesh-array comparison before any door separation or AO.
// Exact corner records include local position/normal/tangent/color and all UVs.
public static class Class150RHDSourceProbe
{
    [Serializable] public sealed class Result
    {
        public string validation="FAIL",method="Exact native local corner attributes; rear original-index vertices and wholly rear triangle winding. No tolerance and no runtime/game claim.";
        public int originalRearVertices,missingRearVertices,originalRearTriangles,missingRearTriangles;
    }
    static string[] Corners(Mesh mesh)
    {
        var p=mesh.vertices;var n=mesh.normals;var t=mesh.tangents;var c=mesh.colors;
        var uv=new List<Vector4>[8];for(int k=0;k<8;k++){uv[k]=new List<Vector4>();mesh.GetUVs(k,uv[k]);}
        var result=new string[p.Length];
        using(var sha=SHA256.Create())for(int i=0;i<p.Length;i++)using(var stream=new MemoryStream())using(var writer=new BinaryWriter(stream))
        {
            writer.Write(p[i].x);writer.Write(p[i].y);writer.Write(p[i].z);
            if(n.Length==p.Length){writer.Write(n[i].x);writer.Write(n[i].y);writer.Write(n[i].z);}
            if(t.Length==p.Length){writer.Write(t[i].x);writer.Write(t[i].y);writer.Write(t[i].z);writer.Write(t[i].w);}
            if(c.Length==p.Length){writer.Write(c[i].r);writer.Write(c[i].g);writer.Write(c[i].b);writer.Write(c[i].a);}
            for(int k=0;k<8;k++)if(uv[k].Count==p.Length){var v=uv[k][i];writer.Write(v.x);writer.Write(v.y);writer.Write(v.z);writer.Write(v.w);}
            writer.Flush();result[i]=BitConverter.ToString(sha.ComputeHash(stream.ToArray()));
        }
        return result;
    }
    static string Triangle(string a,string b,string c)
    {
        string x=a+b+c,y=b+c+a,z=c+a+b;
        return string.CompareOrdinal(x,y)<0?(string.CompareOrdinal(x,z)<0?x:z):(string.CompareOrdinal(y,z)<0?y:z);
    }
    public static Result Verify(Mesh original,Mesh reconstructed,Matrix4x4 toBody,float boundary)
    {
        var result=new Result();var oldPositions=original.vertices;var old= Corners(original);var next=Corners(reconstructed);
        var available=next.GroupBy(x=>x).ToDictionary(g=>g.Key,g=>g.Count());var rearVertices=new HashSet<int>();
        var triangles=new Dictionary<string,int>();
        for(int sub=0;sub<reconstructed.subMeshCount;sub++)
        {
            var indices=reconstructed.GetTriangles(sub);
            for(int i=0;i<indices.Length;i+=3){string key=sub+":"+Triangle(next[indices[i]],next[indices[i+1]],next[indices[i+2]]);int count;triangles.TryGetValue(key,out count);triangles[key]=count+1;}
        }
        for(int sub=0;sub<original.subMeshCount;sub++)
        {
            var indices=original.GetTriangles(sub);
            for(int i=0;i<indices.Length;i+=3)
            {
                bool rear=true;for(int j=0;j<3;j++){int index=indices[i+j];bool here=toBody.MultiplyPoint3x4(oldPositions[index]).z<boundary;if(here)rearVertices.Add(index);else rear=false;}
                if(!rear)continue;
                result.originalRearTriangles++;string key=sub+":"+Triangle(old[indices[i]],old[indices[i+1]],old[indices[i+2]]);int count;
                if(!triangles.TryGetValue(key,out count)||count==0)result.missingRearTriangles++;else triangles[key]=count-1;
            }
        }
        foreach(int i in rearVertices)
        {
            result.originalRearVertices++;int count;if(!available.TryGetValue(old[i],out count)||count==0)result.missingRearVertices++;else available[old[i]]=count-1;
        }
        if(result.missingRearVertices!=0||result.missingRearTriangles!=0)throw new InvalidOperationException("RHD modified untouched rear source attributes: "+original.name+" vertices="+result.missingRearVertices+" triangles="+result.missingRearTriangles);
        result.validation="PASS";return result;
    }
}
