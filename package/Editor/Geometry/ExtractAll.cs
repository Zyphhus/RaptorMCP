using System;
using System.Linq;
using Newtonsoft.Json.Linq;
using Raptor.Components;
using UnityEditor;
using UnityEngine;
using Adapter=Raptor.EditorTools.RaptorMeshAdapter;

namespace RaptorMcp
{
    internal static partial class Bridge
    {
        static void RegisterExtractAll()
        {
            Add("face_extract","Copy one face of a standalone target into an editable sibling block in place. Pass face index and optional revision, name and detach flag. Default detach=false leaves overlapping polygons until moved. detach=true opens the original at an interior face. Requery geometry.",true,ExtractOneFace);
        }

        static object ExtractOneFace(JObject a)
        {
            var b=PlainMirrorMesh(a);
            if(b.transform.childCount!=0 || b.GetComponents<Component>().Any(c=>c!=b && !(c is Transform)))
                throw new ArgumentException("Only standalone blocks can be separated.");
            if(a["detach"]!=null && a["detach"].Type!=JTokenType.Boolean)
                throw new ArgumentException("detach must be boolean.");
            bool detach=(bool?)a["detach"]??false;
            string name=((string)a["name"]??b.name+" Face").Trim();
            if(name.Length<1||name.Length>96||name.Contains("/")||name.Any(char.IsControl))throw new ArgumentException("Invalid block name.");
            var mesh=Adapter.LoadCopy(b);
            var face=GeoFace(mesh,a);
            if(mesh.FaceHandles.Count()<2 || (detach && (mesh.FaceHandles.Count()<4 || mesh.GetFaceEdges(face).Any(e=>mesh.IsEdgeOpen(e)))))
                throw new ArgumentException("Choose a multi-face block. Detach requires an interior face and at least four faces.");
            var original=mesh.GetFaceVertices(face);
            var coords=mesh.GetFaceTextureCoords(face);
            if(original.Length<3 || original.Length>256 || coords.Length!=original.Length || original.Distinct().Count()!=original.Length)
                throw new ArgumentException("Choose a simple polygon with 3..256 vertices and complete UVs.");
            var model=GeoModel(a);
            var patch=Adapter.LoadCopy(b);
            var keep=GeoFace(patch,a);
            patch.RemoveFaces(patch.FaceHandles.Where(f=>f!=keep).ToArray());
            if(patch.FaceHandles.Count()!=1 || patch.VertexHandles.Count()!=original.Length)
                throw new InvalidOperationException("Cannot isolate the face cleanly.");
            var result=patch.FaceHandles.Single();
            var vertices=patch.GetFaceVertices(result);
            var uv=patch.GetFaceTextureCoords(result);
            if(vertices.Length!=original.Length || uv.Length!=vertices.Length ||
               mesh.GetFaceMaterial(face)?.Name!=patch.GetFaceMaterial(result)?.Name)
                throw new InvalidOperationException("Face attributes changed.");
            int start=Array.FindIndex(original,v=>v.Index==vertices[0].Index);
            for(int i=0;i<vertices.Length;i++)
            {
                int j=(i+Math.Max(0,start))%original.Length;
                if(start<0 || original[j].Index!=vertices[i].Index ||
                    !(Adapter.ToUnityUV(coords[j])-Adapter.ToUnityUV(uv[i])).Equals(Vector2.zero))
                    throw new InvalidOperationException("Face ordering or UVs changed.");
            }
            if(detach)
            {
                int n=mesh.FaceHandles.Count();
                mesh.RemoveFaces(new[]{face});
                if(mesh.FaceHandles.Count()!=n-1)throw new InvalidOperationException("Could not detach the selected face.");
            }
            var copy=UnityEngine.Object.Instantiate(b,b.transform.parent,false);
            Undo.RegisterCreatedObjectUndo(copy.gameObject,"Extract RAPTOR face");
            Undo.RecordObject(copy.gameObject,"Name extracted face");
            copy.name=GameObjectUtility.GetUniqueNameForSibling(b.transform.parent,name);
            GeoCommit(copy,patch,"Store extracted RAPTOR face");
            if(detach)GeoCommit(b,mesh,"Detach RAPTOR face");
            return new {target=Id(copy.gameObject),model=Id(model.gameObject),copy.name,revision=copy.Revision,detached=detach,
                source=Id(b.gameObject),sourceRevision=b.Revision,face=result.Index,vertexCount=vertices.Length};
        }
    }
}
