using System;
using System.Linq;
using HalfEdgeMesh;
using Newtonsoft.Json.Linq;
using Raptor.Components;
using Raptor.EditorTools;
using UnityEditor;
using UnityEngine;
using Adapter=Raptor.EditorTools.RaptorMeshAdapter;
using Poly=Sandbox.PolygonMesh;

namespace RaptorMcp
{
    internal static partial class Bridge
    {
        static void RegisterMeshAll()
        {
            const string hint=" Use target and optional revision from block_geometry. Edge IDs are pairs of vertex indices. Requery after edits.";
            Add("face_open","Remove one interior face by face index to create a boundary loop."+hint,true,a=>EditBoundary(a,"open"));
            Add("hole_fill","Cap a boundary loop containing edge using the adjacent material and native grid UVs."+hint,true,a=>EditBoundary(a,"fill"));
            Add("edge_bridge","Bridge two distinct open edges (edge and vertices) on different faces of one block."+hint,true,a=>EditBoundary(a,"bridge"));
            Add("edge_collapse","Merge connected vertices at their midpoint by collapsing edge. Use only on closed cages. Check resulting shape for intersections."+hint,true,a=>EditBoundary(a,"collapse"));
            Add("edge_normals","Set smoothing mode default, hard or soft for a shared edge. Rendered smoothing also depends on block settings."+hint,true,a=>EditBoundary(a,"normals"));
            Add("uv_weld","Match UVs across edge. Specify fixed face index. Applies a similarity transform to its same-material neighbor only."+hint,true,a=>EditBoundary(a,"uv"));
            Add("face_hide","Hide face index in native mesh editing. Leaves topology intact."+hint,true,a=>ChangeFaceVisibility(a,false));
            Add("face_unhide_all","Clear all hidden face flags on the target."+hint,true,a=>ChangeFaceVisibility(a,true));
        }

        static object ChangeFaceVisibility(JObject a,bool clear)
        {
            var b=GeoBlock(a,true);
            if(!b.isActiveAndEnabled || b.Modifiers.Count!=0)throw new ArgumentException("Select an active unmodified cage.");
            var hidden=b.HiddenFaces.ToHashSet();
            if(clear)hidden.Clear();
            else
            {
                var mesh=Adapter.LoadCopy(b);
                hidden.Add(GeoFace(mesh,a).Index);
                if(hidden.Count>=mesh.FaceHandles.Count())throw new ArgumentException("Keep at least one visible face.");
            }
            Undo.RecordObject(b,"Set RAPTOR hidden faces");
            b.SetHiddenFaces(hidden.OrderBy(x=>x).ToArray());
            PrefabUtility.RecordPrefabInstancePropertyModifications(b);
            EditorUtility.SetDirty(b);
            RaptorModelEditor.Rebuild(GeoModel(a));
            return new {target=Id(b.gameObject),hidden=b.HiddenFaces,revision=b.Revision};
        }

        static object EditBoundary(JObject a,string op)
        {
            var b=GeoTopologyBlock(a);
            if(!b.isActiveAndEnabled || b.Modifiers.Count!=0)throw new ArgumentException("Select an active unmodified cage.");
            var mesh=Adapter.LoadCopy(b);
            int faces=mesh.FaceHandles.Count(),vertices=mesh.VertexHandles.Count();
            HalfEdgeHandle Edge(string field)
            {
                var (u,v)=GeoEndpoints(mesh,a,field);
                var h=mesh.FindEdgeConnectingVertices(u,v);
                if(!h.IsValid)throw new ArgumentException("Not an existing edge.");
                return h;
            }
            int desiredFaces=faces;
            if(op=="open")
            {
                var face=GeoFace(mesh,a);
                if(faces<4 || mesh.GetFaceEdges(face).Any(e=>mesh.IsEdgeOpen(e)))
                    throw new ArgumentException("Choose a face away from open edges.");
                mesh.RemoveFaces(new[]{face});
                desiredFaces--;
            }
            else
            {
                var e=Edge("edge");
                if(mesh.IsEdgeOpen(e)!=(op=="bridge" || op=="fill"))
                    throw new ArgumentException("Boundary state is incompatible with this operation.");
                switch(op)
                {
                    case "fill":
                        if(!mesh.CreateFaceInEdgeLoop(e,out var fill) || !fill.IsValid)
                            throw new ArgumentException("Could not fill this open loop.");
                        var loop=mesh.GetFaceVertices(fill).ToHashSet();
                        if(mesh.FaceHandles.Any(f=>f!=fill && loop.SetEquals(mesh.GetFaceVertices(f))))
                            throw new ArgumentException("A face already spans the same boundary.");
                        desiredFaces++;
                        break;
                    case "bridge":
                        var other=Edge("vertices");
                        var (first,second)=GeoEndpoints(mesh,a,"edge");
                        var (third,fourth)=GeoEndpoints(mesh,a,"vertices");
                        var corners=new[]{first,second,third,fourth}.ToHashSet();
                        if(corners.Count!=4 || !mesh.IsEdgeOpen(other)
                            || mesh.FaceHandles.Any(f=>corners.IsSubsetOf(mesh.GetFaceVertices(f))))
                            throw new ArgumentException("Choose disjoint open edges on different faces.");
                        // For a four-edge hole both side edges already exist. BridgeEdges
                        // tries to create new sides. Use the boundary-loop path instead.
                        bool Open(VertexHandle x,VertexHandle y)
                        {
                            var side=mesh.FindEdgeConnectingVertices(x,y);
                            return side.IsValid && mesh.IsEdgeOpen(side);
                        }
                        bool rim=(Open(first,third)&&Open(second,fourth)) || (Open(first,fourth)&&Open(second,third));
                        FaceHandle bridge;
                        bool built=rim?mesh.CreateFaceInEdgeLoop(e,out bridge):mesh.BridgeEdges(e,other,out bridge);
                        if(!built || !bridge.IsValid || !corners.SetEquals(mesh.GetFaceVertices(bridge)))
                            throw new ArgumentException("Cannot bridge these boundaries.");
                        desiredFaces++;
                        break;
                    case "collapse":
                        if(vertices<=4 || mesh.HalfEdgeHandles.Any(h=>mesh.IsEdgeOpen(h)))
                            throw new ArgumentException("Choose a closed cage with at least five vertices.");
                        if(!mesh.CollapseEdge(e,out var merged,out _) || !merged.IsValid ||
                           mesh.HalfEdgeHandles.Any(h=>mesh.IsEdgeOpen(h)))
                            throw new ArgumentException("Cannot collapse this edge.");
                        vertices--;
                        desiredFaces=mesh.FaceHandles.Count();
                        if(desiredFaces<4 || desiredFaces>faces || faces-desiredFaces>2)throw new ArgumentException("Invalid face count.");
                        break;
                    case "normals":
                        var mode=(string)a["mode"] switch {
                            "default"=>Poly.EdgeSmoothMode.Default,"hard"=>Poly.EdgeSmoothMode.Hard,"soft"=>Poly.EdgeSmoothMode.Soft,
                            _=>throw new ArgumentException("Use default, hard or soft.")
                        };
                        mesh.SetEdgeSmoothing(e,mode);
                        break;
                    case "uv":
                        WeldSeam(mesh,a);
                        break;
                }
            }
            if(mesh.FaceHandles.Count()!=desiredFaces || mesh.VertexHandles.Count()!=vertices)
                throw new ArgumentException("Unexpected topology change.");
            foreach(var f in mesh.FaceHandles)
            {
                var ring=mesh.GetFaceVertices(f);
                if(ring.Length<3 || ring.Distinct().Count()!=ring.Length)throw new ArgumentException("Invalid face loop.");
                for(int i=0;i<ring.Length;i++)
                    if(!((mesh.GetVertexPosition(ring[i])-mesh.GetVertexPosition(ring[(i+1)%ring.Length])).Length>1e-6f))
                        throw new ArgumentException("Degenerate edge.");
            }
            return GeoCommit(b,mesh,"RAPTOR mesh "+op);
        }

        static void WeldSeam(Poly mesh,JObject a)
        {
            var fixedFace=GeoFace(mesh,a);
            var (u,v)=GeoEndpoints(mesh,a,"edge");
            var pair=mesh.FaceHandles.Where(f=>{
                var loop=mesh.GetFaceVertices(f);
                int i=Array.IndexOf(loop,u);
                return i>=0 && (loop[(i+1)%loop.Length]==v || loop[(i+loop.Length-1)%loop.Length]==v);
            }).ToArray();
            if(pair.Length!=2 || !pair.Contains(fixedFace))throw new ArgumentException("Fixed face must share the edge.");
            var moving=pair.Single(f=>f!=fixedFace);
            if(mesh.GetFaceMaterial(fixedFace)?.Name!=mesh.GetFaceMaterial(moving)?.Name)
                throw new ArgumentException("Cannot weld across different materials.");
            Vector2 UV(FaceHandle f,VertexHandle x)=>Adapter.ToUnityUV(mesh.GetFaceTextureCoords(f)[Array.IndexOf(mesh.GetFaceVertices(f),x)]);
            var origin=UV(moving,u);
            var dest=UV(fixedFace,u);
            var src=UV(moving,v)-origin;
            var dst=UV(fixedFace,v)-dest;
            if(!(src.sqrMagnitude>1e-12f && dst.sqrMagnitude>1e-12f))throw new ArgumentException("Degenerate UV edge.");
            float c=Vector2.Dot(src,dst)/src.sqrMagnitude;
            float s=(src.x*dst.y-src.y*dst.x)/src.sqrMagnitude;
            var uv=mesh.GetFaceTextureCoords(moving).Select(raw=>{
                var p=Adapter.ToUnityUV(raw)-origin;
                var q=dest+new Vector2(c*p.x-s*p.y,s*p.x+c*p.y);
                if(!float.IsFinite(q.sqrMagnitude))throw new ArgumentException("Invalid UV result.");
                return new Sandbox.Vector2(q.x,-q.y);
            }).ToArray();
            mesh.SetFaceTextureCoords(moving,uv);
        }
    }
}
