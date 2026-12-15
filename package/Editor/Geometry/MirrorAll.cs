using System;
using System.Linq;
using Newtonsoft.Json.Linq;
using Raptor.Components;
using Raptor.EditorTools;
using UnityEditor;
using UnityEngine;
using Adapter=Raptor.EditorTools.RaptorMeshAdapter;

namespace RaptorMcp
{
    internal static partial class Bridge
    {
        static void RegisterMirrorAll()
        {
            Add("block_mirror","Create a reflected standalone sibling across a world plane through point with nonzero normal. Required target, point and normal. Optional name and revision. Retains UV values per vertex. Check placement for overlaps.",true,MirrorBlock);
            Add("face_path_extrude","Extrude a planar outer polygon by 2..17 cumulative block-local offsets in metres, points starting at [0,0,0]. Each segment must advance along the original face normal. Fixed orientation and cross-section. Supply target, face, points and optional revision.",true,ExtrudeFacePath);
        }

        static RaptorMesh PlainMirrorMesh(JObject a)
        {
            var b=GeoTopologyBlock(a);
            if(!b.isActiveAndEnabled || b.Modifiers.Count!=0 || PrefabUtility.IsPartOfPrefabInstance(b.gameObject))
                throw new ArgumentException("Select an active unmodified block outside prefabs.");
            return b;
        }

        static object MirrorBlock(JObject a)
        {
            var b=PlainMirrorMesh(a);
            if(b.transform.childCount!=0 || b.GetComponents<Component>().Any(c=>c!=b && !(c is Transform)))
                throw new ArgumentException("Only standalone blocks can be mirrored.");
            var t=b.transform;
            if(!float.IsFinite(t.localToWorldMatrix.determinant)||Mathf.Abs(t.localToWorldMatrix.determinant)<1e-10f)
                throw new ArgumentException("Invalid block transform.");
            if(a["point"]==null||a["normal"]==null)throw new ArgumentException("Specify point and normal.");
            var point=Vec(a,"point",Vector3.zero);
            CheckPatternPoint(point);
            var normal=Vec(a,"normal",Vector3.zero).normalized;
            if(!(normal.sqrMagnitude>.999f))throw new ArgumentException("Supply a nonzero plane normal.");
            Vector3 Reflect(Vector3 world)=>world-2*Vector3.Dot(world-point,normal)*normal;
            var pos=Reflect(t.position);
            CheckPatternPoint(pos);
            string name=((string)a["name"]??b.name+" Mirror").Trim();
            if(name.Length<1||name.Length>96||name.Contains("/")||name.Any(char.IsControl))throw new ArgumentException("Invalid block name.");
            var mesh=Adapter.LoadCopy(b);
            var uv=mesh.FaceHandles.ToDictionary(f=>f.Index,f=>{
                var values=mesh.GetFaceTextureCoords(f);
                var verts=mesh.GetFaceVertices(f);
                if(values.Length!=verts.Length)throw new ArgumentException("Incomplete UVs.");
                return verts.Select((v,i)=>(v,i)).ToDictionary(x=>x.v.Index,x=>values[x.i]);
            });
            var reflected=mesh.VertexHandles.ToDictionary(v=>v.Index,v=>{
                var world=Reflect(t.TransformPoint(Adapter.SourceToUnity(mesh.GetVertexPosition(v))));
                CheckPatternPoint(world);
                var local=t.InverseTransformVector(world-pos);
                CheckPatternPoint(local);
                return Adapter.UnityToSource(local);
            });
            mesh.FlipAllFaces();
            foreach(var v in mesh.VertexHandles)mesh.SetVertexPosition(v,reflected[v.Index]);
            foreach(var f in mesh.FaceHandles)
                mesh.SetFaceTextureCoords(f,mesh.GetFaceVertices(f).Select(v=>uv[f.Index][v.Index]).ToArray());
            var model=GeoModel(a);
            var copy=UnityEngine.Object.Instantiate(b,t.parent,false);
            Undo.RegisterCreatedObjectUndo(copy.gameObject,"Mirror RAPTOR block");
            Undo.RecordObjects(new UnityEngine.Object[]{copy.transform,copy.gameObject},"Place mirrored block");
            copy.name=GameObjectUtility.GetUniqueNameForSibling(t.parent,name);
            copy.transform.position=pos;
            GeoCommit(copy,mesh,"Reflect RAPTOR mesh");
            return new {target=Id(copy.gameObject),model=Id(model.gameObject),copy.name,position=V(copy.transform.position),
                revision=copy.Revision,vertexCount=reflected.Count,faceCount=uv.Count};
        }

        static object ExtrudeFacePath(JObject a)
        {
            var b=PlainMirrorMesh(a);
            var mesh=Adapter.LoadCopy(b);
            var face=GeoFace(mesh,a);
            var corners=mesh.GetFaceVertices(face);
            if(corners.Length<3 || corners.Length>128 || mesh.GetFaceEdges(face).Any(e=>mesh.IsEdgeOpen(e)))
                throw new ArgumentException("Choose a 3..128 sided face away from open edges.");
            if(a["points"] is not JArray pts || pts.Count<2 || pts.Count>17)throw new ArgumentException("Supply 2..17 points.");
            var path=pts.Select(p=>Vec(new JObject{["point"]=p},"point",Vector3.zero)).ToArray();
            if(path[0].sqrMagnitude!=0)throw new ArgumentException("Begin at [0,0,0].");
            mesh.ComputeFaceNormal(face,out var faceNormal);
            var normal=Adapter.DirectionToUnity(faceNormal).normalized;
            var origin=Adapter.SourceToUnity(mesh.GetVertexPosition(corners[0]));
            var ids=corners.ToHashSet();
            foreach(var vertex in mesh.VertexHandles)
            {
                var p=Adapter.SourceToUnity(mesh.GetVertexPosition(vertex));
                float depth=Vector3.Dot(p-origin,normal);
                if(!(depth<=.00001f) || (ids.Contains(vertex) && depth<-.00001f))
                    throw new ArgumentException("Use a planar outer supporting face.");
                if(ids.Contains(vertex))foreach(var offset in path)CheckPatternPoint(b.transform.TransformPoint(p+offset));
            }
            float total=0;
            int count=mesh.FaceHandles.Count(), vertices=mesh.VertexHandles.Count();
            var material=mesh.GetFaceMaterial(face);
            for(int i=1;i<path.Length;i++)
            {
                var delta=path[i]-path[i-1];
                if(!(Vector3.Dot(delta,normal)>=.001f))throw new ArgumentException("Each segment must advance by at least 1 mm along the face normal.");
                total+=delta.magnitude;
                GeoLength(total,"path length");
                mesh.ExtrudeFaces(new[]{face},out var caps,out var sides,Adapter.UnityToSource(delta));
                if(caps.Count!=1||sides.Count!=corners.Length)throw new InvalidOperationException("Incomplete extrusion.");
                face=caps[0];
                foreach(var f in sides)mesh.SetFaceMaterial(f,material);
                count+=corners.Length;
                vertices+=corners.Length;
            }
            if(mesh.FaceHandles.Count()!=count||mesh.VertexHandles.Count()!=vertices)
                throw new InvalidOperationException("Unexpected extrusion topology.");
            GeoCommit(b,mesh,"Extrude along path");
            return new {target=Id(b.gameObject),revision=b.Revision,face=face.Index,segments=path.Length-1,length=total,
                vertexCount=vertices,faceCount=count};
        }
    }
}
