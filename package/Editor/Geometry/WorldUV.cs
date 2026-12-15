using System;
using System.Linq;
using HalfEdgeMesh;
using Newtonsoft.Json.Linq;
using UnityEngine;
using Adapter = Raptor.EditorTools.RaptorMeshAdapter;
using Poly = Sandbox.PolygonMesh;

namespace RaptorMcp
{
    internal static partial class Bridge
    {
        static void RegisterWorldUV()
        {
            Add("uv_project","World planar UVs for 1..128 distinct faces on one editable block. Optional revision guard. axis auto uses the dominant normal per face. x projects ZY, y projects XZ, z projects XY. tileSize metres per repeat (1). Optional world origin, rotation degrees CCW and offset [u,v] repeats. Use the same settings across neighboring blocks.",true,ProjectWorldUV);
            Add("uv_inspect","Measure UV area, bounds and equivalent repeatsPerMeter on 1..128 distinct faces of a target block. Optional revision and square resolution in pixels (default 1024) for estimated texelsPerMeter. Assumes planar faces and ignores material tiling.",false,InspectWorldUV);
        }

        static FaceHandle[] UVSelection(Poly mesh,JObject a)
        {
            if(a["faces"] is not JArray list || list.Count<1 || list.Count>128 ||
                list.Any(t=>t.Type!=JTokenType.Integer))
                throw new ArgumentException("Supply 1..128 integer face indices from block_geometry.");
            var indices=list.Select(t=>(int)t).ToArray();
            if(indices.Distinct().Count()!=indices.Length)
                throw new ArgumentException("Repeated face index.");
            var available=mesh.FaceHandles.ToDictionary(f=>f.Index);
            return indices.Select(i=>available.TryGetValue(i,out var f)?f:
                throw new ArgumentException("Missing face "+i+". Read block_geometry again.")).ToArray();
        }

        static Vector3[] UVWorldPolygon(Poly mesh,FaceHandle face,Matrix4x4 matrix,out Vector3 twiceArea)
        {
            var p=mesh.GetFaceVertices(face).Select(v=>matrix.MultiplyPoint3x4(
                Adapter.SourceToUnity(mesh.GetVertexPosition(v)))).ToArray();
            twiceArea=Vector3.zero;
            for(int i=1;i+1<p.Length;i++)
                twiceArea+=Vector3.Cross(p[i]-p[0],p[i+1]-p[0]);
            if(!float.IsFinite(twiceArea.magnitude)||twiceArea.magnitude<1e-10f)
                throw new ArgumentException("Degenerate world face "+face.Index);
            return p;
        }

        static object ProjectWorldUV(JObject a)
        {
            var block=GeoBlock(a,true);
            var mesh=Adapter.LoadCopy(block);
            var matrix=block.transform.localToWorldMatrix;
            string axis=((string)a["axis"]??"auto").ToLowerInvariant();
            if(axis!="auto"&&axis!="x"&&axis!="y"&&axis!="z")
                throw new ArgumentException("Expected axis auto, x, y or z.");
            var origin=Vec(a,"origin",Vector3.zero);
            var offset=a["offset"]==null ? Vector2.zero : GeoPair(a["offset"],"offset");
            float tile=LevelNumber(a,"tileSize",1,.001f,10000);
            float angle=LevelNumber(a,"rotation",0,-36000,36000)*Mathf.Deg2Rad;
            float s=Mathf.Sin(angle),c=Mathf.Cos(angle);
            foreach(var face in UVSelection(mesh,a))
            {
                var points=UVWorldPolygon(mesh,face,matrix,out var normal);
                float x=Mathf.Abs(normal.x),y=Mathf.Abs(normal.y),z=Mathf.Abs(normal.z);
                string project=axis=="auto"?(y>=x&&y>=z?"y":x>=z?"x":"z"):axis;
                float projected=project=="x"?x:project=="y"?y:z;
                if(projected<normal.magnitude*.0001f)
                    throw new ArgumentException("Projection collapses face "+face.Index+". Use auto or a different axis.");
                var uv=points.Select(world=>{
                    var p=(world-origin)/tile;
                    float u=project=="x"?p.z:p.x, v=project=="y"?p.z:p.y;
                    var q=offset+new Vector2(c*u-s*v,s*u+c*v);
                    if(!float.IsFinite(q.sqrMagnitude)||Mathf.Max(Mathf.Abs(q.x),Mathf.Abs(q.y))>1000000)
                        throw new ArgumentException("UV magnitude too large. Move origin nearer or increase tileSize.");
                    return new Sandbox.Vector2(q.x,-q.y);
                }).ToArray();
                mesh.SetFaceTextureCoords(face,uv);
            }
            return GeoCommit(block,mesh,"World UV projection");
        }

        static object InspectWorldUV(JObject a)
        {
            var block=GeoBlock(a,false);
            var mesh=Adapter.LoadCopy(block);
            var matrix=block.transform.localToWorldMatrix;
            if(a["resolution"]!=null && a["resolution"].Type!=JTokenType.Integer)
                throw new ArgumentException("Resolution must be a square texture side length in pixels.");
            int resolution=(int)LevelNumber(a,"resolution",1024,1,65536);
            var items=UVSelection(mesh,a).Select(face=>{
                var points=UVWorldPolygon(mesh,face,matrix,out var area);
                var uv=mesh.GetFaceTextureCoords(face).Select(Adapter.ToUnityUV).ToArray();
                if(uv.Length!=points.Length || uv.Any(p=>!float.IsFinite(p.sqrMagnitude)))
                    throw new ArgumentException("Invalid UV polygon on face "+face.Index);
                double sum=0;
                for(int i=1;i+1<uv.Length;i++)
                {
                    var p=uv[i]-uv[0];var q=uv[i+1]-uv[0];
                    sum+=(double)p.x*q.y-(double)p.y*q.x;
                }
                var min=uv.Aggregate(Vector2.Min);var max=uv.Aggregate(Vector2.Max);
                double worldArea=area.magnitude*.5,uvArea=Math.Abs(sum)*.5;
                double repeatsPerMeter=Math.Sqrt(uvArea/worldArea);
                return new {face=face.Index,worldArea,uvArea,repeatsPerMeter,
                    texelsPerMeter=resolution*repeatsPerMeter,min=new[]{min.x,min.y},max=new[]{max.x,max.y}};
            }).ToArray();
            return new {target=Id(block.gameObject),revision=block.Revision,resolution,items};
        }
    }
}
