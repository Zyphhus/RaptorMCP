using System;
using System.Linq;
using HalfEdgeMesh;
using Newtonsoft.Json.Linq;
using Raptor.Components;
using Raptor.EditorTools;
using UnityEditor;
using UnityEngine;
using Adapter = Raptor.EditorTools.RaptorMeshAdapter;
using Poly = Sandbox.PolygonMesh;

namespace RaptorMcp
{
    internal static partial class Bridge
    {
        static partial void RegisterAdvancedGeometry()
        {
            Add("block_cut", "Plane-cut target block at local point [x,y,z] metres (default origin) with required normal [x,y,z]. keep=both adds edges, positive/negative keeps that half capped, split creates two capped blocks. Optional material path on caps. Requery geometry after cutting.", true, GeoCut);
            Add("edge_split", "Insert a vertex along target block edge [vertexA,vertexB] from block_geometry. fraction defaults to 0.5 and must be strictly between 0 and 1. Optional revision.", true, GeoEdgeSplit);
            Add("face_split", "Connect two non-adjacent vertices on a convex target block face. Supply face index and vertices [a,b] from block_geometry. Optional revision.", true, GeoFaceSplit);
            Add("face_inset", "Inset target block face index. Positive distance in local metres, steps 0..8 extra rings (default 0), optional revision. MeshCore may clamp the width.", true, GeoInset);
            Add("edge_bevel", "Round a target block edge [vertexA,vertexB] from block_geometry. distance local metres, segments 1..12 (default 2), profile 0..1 (default 0.5), optional revision.", true, GeoEdgeBevel);
            Add("vertex_bevel", "Bevel a target block vertex index from block_geometry by positive distance in local metres. Optional revision.", true, GeoVertexBevel);
            Add("block_detail", "Adjust target RAPTOR block smoothing angle in degrees (smoothing 0..180) or non-destructive subdivision level (subdivision 0..5). Rebuilds the model.", true, GeoDetail);
        }

        static int GeoInteger(JToken token, string key, int min, int max)
        {
            if (token?.Type!=JTokenType.Integer || (int)token<min || (int)token>max)
                throw new ArgumentException($"{key} must be an integer in [{min}, {max}].");
            return (int)token;
        }

        static VertexHandle GeoVertex(Poly mesh,JToken id)
        {
            int index=GeoInteger(id,"vertex",0,int.MaxValue);
            foreach(var v in mesh.VertexHandles)
                if(v.Index==index) return v;
            throw new ArgumentException("Unknown vertex index. Requery block_geometry.");
        }

        static (VertexHandle a,VertexHandle b) GeoEndpoints(Poly mesh,JObject args,string key)
        {
            if(args[key] is not JArray pair || pair.Count!=2)
                throw new ArgumentException(key+" must contain two vertex indices.");
            var a=GeoVertex(mesh,pair[0]);
            var b=GeoVertex(mesh,pair[1]);
            if(a==b)throw new ArgumentException("Choose different vertices.");
            return (a,b);
        }

        // Avoid leaving invalid face-indexed annotations when topology changes.
        static RaptorMesh GeoTopologyBlock(JObject args)
        {
            var block=GeoBlock(args,true);
            if(block.HiddenFaces.Length!=0 || block.HotspotLocks.Length!=0)
                throw new InvalidOperationException("Unhide faces and release hotspot locks before changing topology.");
            return block;
        }

        static object GeoEdgeSplit(JObject args)
        {
            var block=GeoTopologyBlock(args);
            var mesh=Adapter.LoadCopy(block);
            var (a,b)=GeoEndpoints(mesh,args,"edge");
            float fraction=(float?)args["fraction"]??.5f;
            if(!(fraction>0 && fraction<1))throw new ArgumentException("Require 0 < fraction < 1.");
            if(!mesh.FindEdgeConnectingVertices(a,b).IsValid)
                throw new ArgumentException("Choose adjacent vertices for edge.");
            if(!mesh.AddVertexToEdge(a,b,fraction,out var vertex) || !vertex.IsValid)
                throw new InvalidOperationException("Cannot split this edge.");
            return GeoCommit(block,mesh,"Split RAPTOR edge");
        }

        static object GeoFaceSplit(JObject args)
        {
            var block=GeoTopologyBlock(args);
            var mesh=Adapter.LoadCopy(block);
            var face=GeoFace(mesh,args);
            var (a,b)=GeoEndpoints(mesh,args,"vertices");
            var corners=mesh.GetFaceVertices(face);
            if(!corners.Contains(a) || !corners.Contains(b) || mesh.FindEdgeConnectingVertices(a,b).IsValid)
                throw new ArgumentException("Choose two non-adjacent vertices of the supplied face.");
            if(!mesh.ConnectVertices(a,b,out var edge) || !edge.IsValid)
                throw new InvalidOperationException("Cannot connect these vertices.");
            return GeoCommit(block,mesh,"Split RAPTOR face");
        }

        static object GeoDetail(JObject args)
        {
            var block=GeoBlock(args,true);
            if(args["smoothing"]==null && args["subdivision"]==null)
                throw new ArgumentException("Supply smoothing, subdivision or both.");
            float angle=(float?)args["smoothing"]??block.SmoothingAngle;
            if(!(angle>=0 && angle<=180))throw new ArgumentException("smoothing must be between 0 and 180.");
            int levels=args["subdivision"]==null ? block.SubdivisionLevel :
                GeoInteger(args["subdivision"],"subdivision",0,RaptorMesh.MaxSubdivision);
            var mesh=Adapter.LoadCopy(block);
            if(levels>0 && mesh.FaceHandles.Sum(f=>(long)mesh.GetFaceVertices(f).Length)*(1L<<(2*(levels-1)))>250000)
                throw new ArgumentException("Projected subdivision exceeds 250000 faces. Use fewer levels.");
            Undo.RecordObject(block,"Set RAPTOR block detail");
            block.SetSmoothingAngle(angle);
            block.SetSubdivisionLevel(levels);
            PrefabUtility.RecordPrefabInstancePropertyModifications(block);
            EditorUtility.SetDirty(block);
            RaptorModelEditor.Rebuild(block.GetComponentInParent<RaptorModel>());
            return new { target=Id(block.gameObject), smoothing=block.SmoothingAngle, subdivision=block.SubdivisionLevel };
        }
    }
}
