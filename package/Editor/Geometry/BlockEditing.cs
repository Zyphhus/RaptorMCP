using System;
using System.Linq;
using HalfEdgeMesh;
using Newtonsoft.Json.Linq;
using Raptor.Components;
using UnityEngine;
using UnityEditor;
using Adapter = Raptor.EditorTools.RaptorMeshAdapter;
using Poly = Sandbox.PolygonMesh;

namespace RaptorMcp
{
    internal static partial class Bridge
    {
        static RaptorMesh GeoBlock(JObject a,bool edit)
        {
            var block=Target(a).GetComponent<RaptorMesh>();
            if (!block) throw new ArgumentException("Target a RAPTOR block, not its model.");
            if (block.PackVersion!=Adapter.PackVersion || (block.surfaces!=null && block.surfaces.Count>0)) throw new ArgumentException("Open and upgrade this block in RAPTOR before using it.");
            if (a["revision"]!=null && (int)a["revision"]!=block.Revision)
                throw new InvalidOperationException("Block changed. Request block_geometry again.");
            if (edit)
            {
                GeoModel(a);
                if (!string.IsNullOrEmpty(block.InstanceGroup))
                    throw new InvalidOperationException("Make the block unique in RAPTOR before editing.");
            }
            return block;
        }

        static FaceHandle GeoFace(Poly mesh,JObject a)
        {
            if (a["face"]?.Type != JTokenType.Integer) throw new ArgumentException("Supply integer face.");
            int index=(int)a["face"];
            foreach(var face in mesh.FaceHandles) if(face.Index==index) return face;
            throw new ArgumentException("Unknown face index. Query block_geometry.");
        }

        static object GeoRead(JObject a)
        {
            var block=GeoBlock(a,false);
            var mesh=Adapter.LoadCopy(block);
            int start=(int?)a["offset"] ?? 0, limit=(int?)a["limit"] ?? 128;
            if(start<0 || limit<1 || limit>512)throw new ArgumentException("offset >= 0, limit 1..512.");
            var vertices=mesh.VertexHandles.Skip(start).Take(limit).Select(v => new {
                vertex=v.Index, position=V(Adapter.SourceToUnity(mesh.GetVertexPosition(v)))
            }).ToArray();
            var faces=mesh.FaceHandles.Skip(start).Take(limit).Select(f=>{
                mesh.ComputeFaceNormal(f,out var normal);
                return new {face=f.Index, vertices=mesh.GetFaceVertices(f).Select(v=>v.Index).ToArray(),
                    uv=mesh.GetFaceTextureCoords(f).Select(Adapter.ToUnityUV).Select(p=>new[]{p.x,p.y}).ToArray(),
                    center=V(Adapter.SourceToUnity(mesh.GetFaceCenter(f))),
                    normal=V(Adapter.DirectionToUnity(normal)), material=mesh.GetFaceMaterial(f)?.Name};
            }).ToArray();
            return new {target=Id(block.gameObject), revision=block.Revision,space="block local metres",
                vertexCount=mesh.VertexHandles.Count(),faceCount=mesh.FaceHandles.Count(),offset=start,vertices,faces};
        }

        static object GeoCommit(RaptorMesh block, Poly mesh, string label)
        {
            mesh.Rebuild();
            if (mesh.BadFaces.Count>0) throw new ArgumentException("Geometry contains faces that cannot be triangulated. Inspect the block or reduce the edit.");
            Adapter.Store(block,mesh,label);
            PrefabUtility.RecordPrefabInstancePropertyModifications(block);
            return new {target=Id(block.gameObject),revision=block.Revision,
                vertexCount=mesh.VertexHandles.Count(),faceCount=mesh.FaceHandles.Count()};
        }

        static object GeoEdit(JObject a)
        {
            var block=GeoBlock(a,true);
            var mesh=Adapter.LoadCopy(block);
            Vector3 delta=Vec(a,"delta",Vector3.zero);
            GeoLength(delta.magnitude,"delta magnitude");
            if ((a["face"]==null)==(a["vertex"]==null))
                throw new ArgumentException("Choose one vertex or face to translate.");
            if(a["vertex"]!=null && a["vertex"].Type!=JTokenType.Integer)
                throw new ArgumentException("vertex must be an integer.");
            var vertices=a["face"]!=null?mesh.GetFaceVertices(GeoFace(mesh,a)):
                mesh.VertexHandles.Where(v=>v.Index==(int)a["vertex"]).ToArray();
            if(vertices.Length==0)throw new ArgumentException("Unknown vertex. Query block_geometry.");
            var offset=Adapter.UnityToSource(delta);
            foreach(var v in vertices)mesh.SetVertexPosition(v,mesh.GetVertexPosition(v)+offset);
            foreach(var f in mesh.FaceHandles)
            {
                var corners=mesh.GetFaceVertices(f);
                if(!corners.Any(vertices.Contains))continue;
                Vector3 area=Vector3.zero;
                var origin=Adapter.SourceToUnity(mesh.GetVertexPosition(corners[0]));
                for(int i=0;i<corners.Length;i++)
                {
                    var p=Adapter.SourceToUnity(mesh.GetVertexPosition(corners[i]));
                    var q=Adapter.SourceToUnity(mesh.GetVertexPosition(corners[(i+1)%corners.Length]));
                    if((p-q).sqrMagnitude<1e-10f) throw new ArgumentException("Move collapses an edge.");
                    area+=Vector3.Cross(p-origin,q-origin);
                }
                if(area.sqrMagnitude<1e-16f)throw new ArgumentException("Move collapses a face.");
            }
            return GeoCommit(block,mesh,"Move block vertices");
        }

        static object GeoPaint(JObject a)
        {
            var block=GeoBlock(a,true);
            var mesh=Adapter.LoadCopy(block);
            var material=GeoMaterial(a);
            if(!material)throw new ArgumentException("material is required.");
            bool all=(bool?)a["allFaces"] ?? false;
            if(all && a["face"]!=null)throw new ArgumentException("Supply face or allFaces, not both.");
            var paint=Adapter.FaceMaterialFor(material);
            var faces=all ? mesh.FaceHandles.ToArray() : new[]{GeoFace(mesh,a)};
            foreach(var f in faces)mesh.SetFaceMaterial(f,paint);
            return GeoCommit(block,mesh,"Paint block faces");
        }

        static object GeoExtrude(JObject a)
        {
            var block=GeoBlock(a,true);
            var mesh=Adapter.LoadCopy(block);
            var face=GeoFace(mesh,a);
            float distance=GeoLength((float?)a["distance"]??0,"distance");
            mesh.ComputeFaceNormal(face,out var normal);
            var paint=mesh.GetFaceMaterial(face);
            mesh.ExtrudeFaces(new[]{face},out var caps,out var sides,normal*(distance*Adapter.UnitsPerMetre));
            if (caps.Count==0 || sides.Count==0)throw new InvalidOperationException("No extrusion generated.");
            foreach(var f in sides) mesh.SetFaceMaterial(f,paint);
            return GeoCommit(block,mesh,"Extrude block face");
        }
    }
}
