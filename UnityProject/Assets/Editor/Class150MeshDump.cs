using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

// Editor-only diagnosis. Writes every rendered mesh of a car, in its own art
// frame (cab at +Z), so the offline checks can run without building a bundle.
public static class Class150MeshDump
{
    public static void Write(string path,GameObject car)
    {
        var frame=car.transform.Find("Model/Class150Body").worldToLocalMatrix;
        using(var file=new BinaryWriter(File.Create(path),Encoding.UTF8))
        foreach(var filter in car.GetComponentsInChildren<MeshFilter>(true))
        {
            var renderer=filter.GetComponent<MeshRenderer>();var mesh=filter.sharedMesh;
            if(!renderer||!mesh||mesh.vertexCount==0||!mesh.isReadable)continue;
            string node=filter.name;for(var t=filter.transform.parent;t&&t!=car.transform;t=t.parent)node=t.name+"/"+node;
            file.Write(node);file.Write(filter.name);file.Write(mesh.name);
            file.Write(filter.gameObject.activeInHierarchy&&renderer.enabled);file.Write((int)renderer.shadowCastingMode);file.Write(renderer.receiveShadows);
            var toFrame=frame*filter.transform.localToWorldMatrix;var turn=toFrame.inverse.transpose;
            var points=mesh.vertices;var normals=mesh.normals;var uv=mesh.uv;var uv2=mesh.uv2;
            file.Write(points.Length);file.Write(normals.Length>0);file.Write(uv.Length>0);file.Write(uv2.Length>0);
            foreach(var p in points)Put(file,toFrame.MultiplyPoint3x4(p));
            foreach(var n in normals)Put(file,turn.MultiplyVector(n).normalized);
            foreach(var v in uv){file.Write(v.x);file.Write(v.y);}
            foreach(var v in uv2){file.Write(v.x);file.Write(v.y);}
            var materials=renderer.sharedMaterials;file.Write(mesh.subMeshCount);
            for(int s=0;s<mesh.subMeshCount;s++)
            {
                file.Write(s<materials.Length&&materials[s]?materials[s].name:"-");
                var t=mesh.GetTriangles(s);file.Write(t.Length);foreach(int i in t)file.Write(i);
            }
        }
    }
    static void Put(BinaryWriter file,Vector3 v){file.Write(v.x);file.Write(v.y);file.Write(v.z);}
}
