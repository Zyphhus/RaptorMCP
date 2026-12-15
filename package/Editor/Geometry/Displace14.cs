using System;
using System.Collections.Generic;
using System.Linq;
using HalfEdgeMesh;
using Newtonsoft.Json.Linq;
using UnityEngine;
using Adapter=Raptor.EditorTools.RaptorMeshAdapter;

namespace RaptorMcp
{
    internal static partial class Bridge
    {
        static void RegisterDisplace14()
        {
            const string hint=" Supply target, revision, planar quad face and an interior grid vertex from block_geometry, signed amplitude and positive radius in local metres. Smooth radial falloff holds the perimeter fixed. One pass per flat patch. Amplitude limited to 75% of the shortest patch edge.";
            Add("face_displace_preview","Calculate displacement without changing the block."+hint,false,a=>Displace14(a,false));
            Add("face_displace","Displace editable cage vertices along the local face normal. Rebuild the model afterward."+hint,true,a=>Displace14(a,true));
        }

        static object Displace14(JObject a,bool apply)
        {
            if(a["revision"]?.Type!=JTokenType.Integer||a["vertex"]?.Type!=JTokenType.Integer||
                a["amplitude"]==null||a["radius"]==null)throw new ArgumentException("Supply revision, vertex, amplitude and radius.");
            float amplitude=LevelNumber(a,"amplitude",0,-50,50);
            float radius=LevelNumber(a,"radius",0,.001f,1000);
            if(Mathf.Abs(amplitude)<.0001f)throw new ArgumentException("Choose a non-zero amplitude of at least 0.1 mm.");
            var block=GeoTopologyBlock(a);
            if(!block.isActiveAndEnabled || block.Modifiers.Count!=0 || block.SubdivisionLevel>0)
                throw new ArgumentException("Choose an unmodified active block without subdivision.");
            var mesh=Adapter.LoadCopy(block);
            var seed=GeoFace(mesh,a);
            Vector3 Pos(VertexHandle v)=>Adapter.SourceToUnity(mesh.GetVertexPosition(v));
            var origin=Pos(mesh.GetFaceVertices(seed)[0]);
            mesh.ComputeFaceNormal(seed,out var sourceNormal);
            var normal=Adapter.DirectionToUnity(sourceNormal).normalized;
            float Height(VertexHandle v)=>Vector3.Dot(Pos(v)-origin,normal);
            // An off-plane vertex cannot lie within the swept slab, even on a different shell.
            foreach(var v in mesh.VertexHandles)
            {
                float h=Height(v)*Mathf.Sign(amplitude);
                if(h>.00001f && h<=Mathf.Abs(amplitude)+.0001f)
                    throw new ArgumentException("Displacement crosses another vertex plane. Reduce amplitude.");
            }
            var rings=mesh.FaceHandles.ToDictionary(f=>f,f=>mesh.GetFaceVertices(f));
            var edgeFaces=new Dictionary<(int,int),List<FaceHandle>>();
            (int,int) Key(VertexHandle x,VertexHandle y)=>x.Index<y.Index?(x.Index,y.Index):(y.Index,x.Index);
            foreach(var pair in rings)
            {
                var ring=pair.Value;
                for(int i=0;i<ring.Length;i++)
                {
                    var k=Key(ring[i],ring[(i+1)%ring.Length]);
                    if(!edgeFaces.TryGetValue(k,out var linked))edgeFaces[k]=linked=new List<FaceHandle>();
                    linked.Add(pair.Key);
                }
            }
            var patch=new HashSet<FaceHandle>();
            var seen=new HashSet<FaceHandle>();
            var pending=new Queue<FaceHandle>();
            pending.Enqueue(seed);
            float shortest=float.PositiveInfinity;
            while(pending.Count>0)
            {
                var f=pending.Dequeue();
                if(!seen.Add(f))continue;
                var ring=rings[f];
                if(ring.Length!=4||ring.Any(v=>Mathf.Abs(Height(v))>.00001f))continue;
                mesh.ComputeFaceNormal(f,out var n);
                if(!(Vector3.Dot(normal,Adapter.DirectionToUnity(n).normalized)>.99999f))continue;
                if(!patch.Add(f)||patch.Count>512)throw new ArgumentException("Choose a grid of at most 512 quads.");
                for(int i=0;i<4;i++)
                {
                    var u=ring[i]; var v=ring[(i+1)%4];
                    shortest=Mathf.Min(shortest,Vector3.Distance(Pos(u),Pos(v)));
                    foreach(var adjacent in edgeFaces[Key(u,v)])pending.Enqueue(adjacent);
                }
            }
            if(!patch.Contains(seed))throw new ArgumentException("Start with a planar quad grid from face_grid_cut.");
            if(!(Mathf.Abs(amplitude)<=shortest*.75f))throw new ArgumentException("Amplitude exceeds 75% of shortest patch edge.");
            var interior=new HashSet<VertexHandle>(patch.SelectMany(f=>rings[f]));
            foreach(var pair in rings)
                if(!patch.Contains(pair.Key))interior.ExceptWith(pair.Value);
            var neighbors=new Dictionary<VertexHandle,int>();
            foreach(var f in patch)
            {
                var ring=rings[f];
                for(int i=0;i<4;i++)
                {
                    var u=ring[i]; var v=ring[(i+1)%4];
                    if(edgeFaces[Key(u,v)].Count!=2){interior.Remove(u);interior.Remove(v);}
                    neighbors.TryGetValue(u,out var count);neighbors[u]=count+1;
                }
            }
            interior.RemoveWhere(v=>neighbors[v]!=4);
            int vertex=(int)a["vertex"];
            var anchors=interior.Where(v=>v.Index==vertex).ToArray();
            if(anchors.Length!=1)throw new ArgumentException("Choose an interior vertex shared by four planar grid faces.");
            var center=Pos(anchors[0]);
            var changes=interior.OrderBy(v=>v.Index).Select(v=>{
                float t=Mathf.Clamp01(1-Vector3.Distance(Pos(v),center)/radius);
                return (v,amount:amplitude*t*t*(3-2*t));
            }).Where(x=>Mathf.Abs(x.amount)>.000001f).ToArray();
            foreach(var change in changes)
            {
                var p=Pos(change.v)+normal*change.amount;
                CheckPatternPoint(p);
                mesh.SetVertexPosition(change.v,Adapter.UnityToSource(p));
            }
            mesh.Rebuild();
            if(mesh.BadFaces.Count!=0 || mesh.FaceHandles.Count()!=rings.Count)throw new ArgumentException("Invalid displaced mesh.");
            foreach(var f in patch)
            {
                mesh.ComputeFaceNormal(f,out var n);
                if(!(Vector3.Dot(normal,Adapter.DirectionToUnity(n).normalized)>.5f))throw new ArgumentException("Too steep. Reduce amplitude.");
            }
            if(apply)GeoCommit(block,mesh,"Displace RAPTOR grid");
            return new{target=Id(block.gameObject),revision=block.Revision,applied=apply,normal=V(normal),quads=patch.Count,
                moved=changes.Length,offsets=changes.Select(x=>new {vertex=x.v.Index,distance=x.amount}).ToArray()};
        }
    }
}
