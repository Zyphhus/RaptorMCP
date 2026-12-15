using System;
using System.Collections.Generic;
using System.Linq;
using HalfEdgeMesh;
using Newtonsoft.Json.Linq;
using Raptor.EditorTools;
using Adapter = Raptor.EditorTools.RaptorMeshAdapter;
using Poly = Sandbox.PolygonMesh;

namespace RaptorMcp
{
    internal static partial class Bridge
    {
        static float GeoWidth(JObject args)
            => GeoLength((float?)args["distance"]??0,"distance")*Adapter.UnitsPerMetre;

        static object GeoVertexBevel(JObject args)
        {
            var block=GeoTopologyBlock(args);
            var mesh=Adapter.LoadCopy(block);
            var vertex=GeoVertex(mesh,args["vertex"]);
            float width=GeoWidth(args);
            mesh.GetEdgesConnectedToVertex(vertex,out var edges);
            foreach(var edge in edges)
            {
                mesh.GetEdgeVertices(edge,out var a,out var b);
                if((mesh.GetVertexPosition(a)-mesh.GetVertexPosition(b)).Length<=width)
                    throw new ArgumentException("Bevel distance must be shorter than all incident edges.");
            }
            if(!mesh.BevelVertices(new[]{vertex},width,out var added) || added.Count==0)
                throw new InvalidOperationException("MeshCore could not bevel this vertex.");
            return GeoCommit(block,mesh,"Bevel RAPTOR vertex");
        }

        static object GeoEdgeBevel(JObject args)
        {
            var block=GeoTopologyBlock(args);
            var mesh=Adapter.LoadCopy(block);
            var (a,b)=GeoEndpoints(mesh,args,"edge");
            var edge=mesh.FindEdgeConnectingVertices(a,b);
            if(!edge.IsValid || mesh.IsEdgeOpen(edge))
                throw new ArgumentException("Choose a shared edge between adjacent vertices.");
            float profile=(float?)args["profile"]??.5f;
            if(!(profile>=0 && profile<=1))throw new ArgumentException("profile must be in [0,1].");
            int segments=args["segments"]==null ? 2 : GeoInteger(args["segments"],"segments",1,12);
            var faces=new List<FaceHandle>();
            var align=new List<FaceHandle>();
            if(!mesh.BevelEdges(new[]{edge},Poly.BevelEdgesMode.RemoveClosedEdges,segments,
                GeoWidth(args),profile,new List<HalfEdgeHandle>(),new List<HalfEdgeHandle>(),faces,align)
                || faces.Count==0)throw new InvalidOperationException("Bevel failed. Try a smaller width.");
            foreach(var f in align)if(f.IsValid)mesh.TextureAlignToGrid(mesh.Transform,f);
            RaptorTexelDensity.ApplyDefault(mesh,align.Where(f=>f.IsValid).ToArray());
            mesh.ComputeFaceTextureParametersFromCoordinates(faces.Where(f=>f.IsValid).ToArray());
            return GeoCommit(block,mesh,"Bevel RAPTOR edge");
        }

        static object GeoInset(JObject args)
        {
            var block=GeoTopologyBlock(args);
            var mesh=Adapter.LoadCopy(block);
            var face=GeoFace(mesh,args);
            int steps=args["steps"]==null ? 0 : GeoInteger(args["steps"],"steps",0,8);
            if(!mesh.InsetFaces(new[]{face},GeoWidth(args),steps,out var result)
                || result.InsetFaces.Count==0 || result.InsetFaces.Any(f=>!f.IsValid))
                throw new InvalidOperationException("Inset failed. Try a smaller width.");
            return GeoCommit(block,mesh,"Inset RAPTOR face");
        }
    }
}
