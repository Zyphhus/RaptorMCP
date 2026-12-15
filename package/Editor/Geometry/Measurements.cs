using System;
using System.Linq;
using HalfEdgeMesh;
using Newtonsoft.Json.Linq;
using Raptor.Components;
using UnityEngine;
using Adapter = Raptor.EditorTools.RaptorMeshAdapter;

namespace RaptorMcp
{
    internal static partial class Bridge
    {
        static void RegisterMeasurements()
        {
            Add("object_bounds","World axis-aligned bounds in metres. For a RAPTOR block or model uses editable vertices including inactive child blocks. For other objects uses child mesh renderer bounds.",false,ObjectBounds);
            Add("object_gap","Measure world axis-aligned bounds separation between target and other. Signed gap vector points toward other. Intersecting boxes do not prove mesh contact. Uses object_bounds sources.",false,ObjectGap);
            Add("face_measure","World-space RAPTOR face measurements from editable vertices. Supply target block, face index and optional revision. Area is square metres projected onto the face plane. Edge lengths and perimeter are metres.",false,FaceMeasure);
        }

        static Bounds MeasurementBounds(GameObject go,out string source)
        {
            var blocks=go.GetComponentsInChildren<RaptorMesh>(true);
            Bounds? bounds=null;
            if(blocks.Length>0)
            {
                source="editable vertices";
                foreach(var block in blocks)
                {
                    if(block.PackVersion!=Adapter.PackVersion || (block.surfaces!=null && block.surfaces.Count>0))
                        throw new ArgumentException("Upgrade legacy blocks in RAPTOR before measuring.");
                    var mesh=Adapter.LoadCopy(block);
                    var matrix=block.transform.localToWorldMatrix;
                    foreach(var v in mesh.VertexHandles)
                    {
                        var p=matrix.MultiplyPoint3x4(Adapter.SourceToUnity(mesh.GetVertexPosition(v)));
                        var b=bounds??new Bounds(p,Vector3.zero);
                        b.Encapsulate(p);
                        bounds=b;
                    }
                }
            }
            else
            {
                source="mesh renderer bounds";
                foreach(var renderer in go.GetComponentsInChildren<Renderer>(true))
                {
                    if(!(renderer is MeshRenderer || renderer is SkinnedMeshRenderer))continue;
                    var b=bounds??renderer.bounds;
                    b.Encapsulate(renderer.bounds);
                    bounds=b;
                }
            }
            if(!bounds.HasValue||!float.IsFinite(bounds.Value.size.sqrMagnitude))
                throw new ArgumentException("No measurable mesh on "+go.name);
            return bounds.Value;
        }

        static object ObjectBounds(JObject a)
        {
            var go=Target(a);
            var b=MeasurementBounds(go,out var source);
            return new {target=Id(go),source,min=V(b.min),max=V(b.max),size=V(b.size),center=V(b.center)};
        }

        static object ObjectGap(JObject a)
        {
            var first=Target(a);
            var second=Target(new JObject {["target"]=a["other"]});
            if(first==second)throw new ArgumentException("Choose two distinct objects.");
            var left=MeasurementBounds(first,out var firstSource);
            var right=MeasurementBounds(second,out var secondSource);
            var gap=Vector3.Max(Vector3.zero,right.min-left.max)-Vector3.Max(Vector3.zero,left.min-right.max);
            return new {target=Id(first),other=Id(second),firstSource,secondSource,
                gap=V(gap),distance=gap.magnitude,centerDelta=V(right.center-left.center),boundsIntersect=left.Intersects(right)};
        }

        static object FaceMeasure(JObject a)
        {
            var block=GeoBlock(a,false);
            var mesh=Adapter.LoadCopy(block);
            var face=GeoFace(mesh,a);
            var ids=mesh.GetFaceVertices(face).ToArray();
            if(ids.Length<3)throw new ArgumentException("Invalid polygon.");
            var matrix=block.transform.localToWorldMatrix;
            var points=ids.Select(v=>matrix.MultiplyPoint3x4(Adapter.SourceToUnity(mesh.GetVertexPosition(v)))).ToArray();
            var areaVector=Vector3.zero;
            var lengths=new float[points.Length];
            for(int i=0;i<points.Length;i++)
            {
                var next=points[(i+1)%points.Length];
                lengths[i]=Vector3.Distance(points[i],next);
                areaVector+=Vector3.Cross(points[i]-points[0],next-points[0]);
            }
            mesh.ComputeFaceNormal(face,out var n);
            var normal=matrix.inverse.transpose.MultiplyVector(Adapter.DirectionToUnity(n)).normalized;
            if(normal==Vector3.zero)throw new ArgumentException("Degenerate face or transform.");
            return new {target=Id(block.gameObject),revision=block.Revision,face=face.Index,
                normal=V(normal),area=.5f*Mathf.Abs(Vector3.Dot(areaVector,normal)),perimeter=lengths.Sum(),
                vertices=ids.Select(v=>v.Index).ToArray(),edgeLengths=lengths,
                deviation=points.Max(p=>Mathf.Abs(Vector3.Dot(p-points[0],normal)))};
        }
    }
}
