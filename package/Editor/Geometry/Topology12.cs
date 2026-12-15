using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
using Adapter=Raptor.EditorTools.RaptorMeshAdapter;

namespace RaptorMcp
{
    internal static partial class Bridge
    {
        static void RegisterTopology12()
        {
            Add("block_topology","Inspect a block cage by target and optional revision. Counts edge incidence, winding conflicts, isolated vertices and triangulation problems. Reports up to 32 suspect edges. Does not check self-intersections.",false,BlockTopology);
            Add("edge_dissolve","Merge two coplanar triangles into one convex quad. Supply target, edge [vertex,vertex] and optional revision from block_geometry. Material and shared UV coordinates must match. Rebuild the model afterward.",true,DissolveDiagonal);
        }

        static object BlockTopology(JObject a)
        {
            var block=GeoBlock(a,false);
            var mesh=Adapter.LoadCopy(block);
            mesh.Rebuild();
            var edges=new Dictionary<(int lo,int hi),(int count,int balance)>();
            var used=new HashSet<int>();
            int triangles=0,quads=0,other=0;
            foreach(var f in mesh.FaceHandles)
            {
                var loop=mesh.GetFaceVertices(f);
                if(loop.Length==3)triangles++;
                else if(loop.Length==4)quads++;
                else other++;
                for(int i=0;i<loop.Length;i++)
                {
                    int u=loop[i].Index,v=loop[(i+1)%loop.Length].Index;
                    used.Add(u);
                    var key=u<v?(u,v):(v,u);
                    edges.TryGetValue(key,out var pair);
                    edges[key]=(pair.count+1,pair.balance+(u<v?1:-1));
                }
            }
            int vertices=mesh.VertexHandles.Count(),faces=triangles+quads+other;
            int boundary=edges.Values.Count(e=>e.count==1);
            int nonManifold=edges.Values.Count(e=>e.count>2);
            int conflicts=edges.Values.Count(e=>e.count==2 && e.balance!=0);
            var suspect=edges.Where(e=>e.Value.count!=2 || e.Value.balance!=0).Take(32)
                .Select(e=>new {edge=new[]{e.Key.lo,e.Key.hi},incidence=e.Value.count}).ToArray();
            return new {target=Id(block.gameObject),revision=block.Revision,vertices,faces,triangles,quads,other,
                edges=edges.Count,boundaryEdges=boundary,nonManifoldEdges=nonManifold,windingConflicts=conflicts,
                isolatedVertices=vertices-used.Count,badFaces=mesh.BadFaces.Count,eulerCharacteristic=vertices-edges.Count+faces,
                suspect};
        }

        static object DissolveDiagonal(JObject a)
        {
            var block=GeoTopologyBlock(a);
            if(!block.isActiveAndEnabled || block.Modifiers.Count!=0)
                throw new ArgumentException("Choose an active block without modifiers.");
            var mesh=Adapter.LoadCopy(block);
            var (u,v)=GeoEndpoints(mesh,a,"edge");
            var edge=mesh.FindEdgeConnectingVertices(u,v);
            if(!edge.IsValid)throw new ArgumentException("Choose an existing edge.");
            var adjacent=mesh.FaceHandles.Where(f=>{
                var loop=mesh.GetFaceVertices(f);
                int i=Array.IndexOf(loop,u);
                return i>=0 && (loop[(i+1)%loop.Length]==v || loop[(i+loop.Length-1)%loop.Length]==v);
            }).ToArray();
            if(adjacent.Length!=2 || adjacent.Any(f=>mesh.GetFaceVertices(f).Length!=3))
                throw new ArgumentException("Choose an edge shared by two triangles.");
            if(mesh.GetFaceMaterial(adjacent[0])?.Name!=mesh.GetFaceMaterial(adjacent[1])?.Name)
                throw new ArgumentException("Cannot remove a material boundary.");
            var uv=new Dictionary<int,Vector2>();
            foreach(var face in adjacent)
            {
                var loop=mesh.GetFaceVertices(face);
                var tex=mesh.GetFaceTextureCoords(face).Select(Adapter.ToUnityUV).ToArray();
                if(tex.Length!=3)throw new ArgumentException("Missing UV data.");
                for(int i=0;i<3;i++)
                {
                    int k=loop[i].Index;
                    if(!float.IsFinite(tex[i].sqrMagnitude) ||
                       (uv.TryGetValue(k,out var old) && (tex[i]-old).sqrMagnitude>1e-10f))
                        throw new ArgumentException("Cannot remove a UV seam.");
                    uv[k]=tex[i];
                }
            }
            int faces=mesh.FaceHandles.Count(),vertices=mesh.VertexHandles.Count();
            mesh.DissolveEdge(edge);
            if(uv.Count!=4 || mesh.FaceHandles.Count()!=faces-1 || mesh.VertexHandles.Count()!=vertices)
                throw new InvalidOperationException("Unexpected dissolve result.");
            var result=mesh.FaceHandles.Single(f=>adjacent.Contains(f));
            var corners=mesh.GetFaceVertices(result);
            var coords=mesh.GetFaceTextureCoords(result).Select(Adapter.ToUnityUV).ToArray();
            if(corners.Length!=4 || coords.Length!=4 || !uv.Keys.ToHashSet().SetEquals(corners.Select(c=>c.Index)))
                throw new InvalidOperationException("Dissolve did not preserve the four corners.");
            var p=corners.Select(c=>Adapter.SourceToUnity(mesh.GetVertexPosition(c))).ToArray();
            var normal=Vector3.zero;
            for(int i=0;i<4;i++)
            {
                var n=Vector3.Cross((p[(i+1)%4]-p[i]).normalized,(p[(i+2)%4]-p[(i+1)%4]).normalized).normalized;
                if(i==0)normal=n;
                if(!(Vector3.Dot(normal,n)>.999999f) || !(Mathf.Abs(Vector3.Dot(normal,p[i]-p[0]))<=.00001f))
                    throw new ArgumentException("Result must be a planar convex quad.");
                if(!((coords[i]-uv[corners[i].Index]).sqrMagnitude<=1e-10f))
                    throw new InvalidOperationException("Dissolve would alter UV coordinates.");
            }
            return GeoCommit(block,mesh,"Dissolve RAPTOR diagonal");
        }
    }
}
