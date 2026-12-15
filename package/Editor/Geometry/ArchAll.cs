using System;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
using HalfEdgeMesh;
using Adapter=Raptor.EditorTools.RaptorMeshAdapter;

namespace RaptorMcp
{
    internal static partial class Bridge
    {
        static void RegisterArchAll()
        {
            Add("edge_arch","Bow one exterior right-angle box edge outward into a circular arc in block-local space. Supply target, edge [v0,v1], height in local metres up to half span. Optional segments 2..24, revision, perpendicular outward direction (default corner bisector). Requires two rectangular faces. Rebuild afterward.",true,ArchEdge);
        }

        static object ArchEdge(JObject a)
        {
            var block=GeoTopologyBlock(a);
            if(!block.isActiveAndEnabled || block.Modifiers.Count!=0 || block.SubdivisionLevel>0)
                throw new ArgumentException("Choose an unmodified active block.");
            var mesh=Adapter.LoadCopy(block);
            var (u,v)=GeoEndpoints(mesh,a,"edge");
            if(!mesh.FindEdgeConnectingVertices(u,v).IsValid)
                throw new ArgumentException("Choose adjacent vertices.");
            Vector3 P(VertexHandle h)=>Adapter.SourceToUnity(mesh.GetVertexPosition(h));
            var start=P(u);var end=P(v);
            var span=Vector3.Distance(start,end);
            var axis=(end-start).normalized;
            int segments=a["segments"]==null?8:GeoInteger(a["segments"],"segments",2,24);
            if(!(span>=segments*.01f && span<=1000f))throw new ArgumentException("Edge span must be .01 m per segment to 1000 m.");
            if(a["height"]==null)throw new ArgumentException("Supply arch height.");
            float rise=LevelNumber(a,"height",0,Mathf.Max(.005f,span*.01f),span*.5f);
            var faces=mesh.FaceHandles.Where(f=>{
                var loop=mesh.GetFaceVertices(f);
                int i=Array.IndexOf(loop,u);
                return i>=0 && (loop[(i+1)%loop.Length]==v || loop[(i+loop.Length-1)%loop.Length]==v);
            }).ToArray();
            if(faces.Length!=2 || faces.Any(f=>mesh.GetFaceVertices(f).Length!=4))
                throw new ArgumentException("Choose an edge between two rectangular faces.");
            var normals=faces.Select(f=>{
                var loop=mesh.GetFaceVertices(f);
                int i=Array.IndexOf(loop,u);
                var atU=P(loop[(i+1)%4]==v?loop[(i+3)%4]:loop[(i+1)%4]);
                var atV=P(loop[(i+2)%4]);
                var away=start-atU;
                if(!(away.magnitude>=.01f && Vector3.Distance(away,end-atV)<.0001f && Mathf.Abs(Vector3.Dot(away.normalized,axis))<.0001f))
                    throw new ArgumentException("Expected rectangular faces.");
                return away.normalized;
            }).ToArray();
            if(Mathf.Abs(Vector3.Dot(normals[0],normals[1]))>.0001f ||
               normals.Any(n=>mesh.VertexHandles.Any(h=>Vector3.Dot(n,P(h)-start)>.0001f)))
                throw new ArgumentException("Expected an outward right-angle corner.");
            var direction=Vec(a,"direction",normals[0]+normals[1]).normalized;
            if(!(direction.sqrMagnitude>.99f && Mathf.Abs(Vector3.Dot(direction,axis))<.0001f &&
                 normals.All(n=>Vector3.Dot(n,direction)>=-.00001f)))
                throw new ArgumentException("Use a perpendicular outward direction.");
            double halfAngle=2*Math.Atan(2*rise/span);
            double radius=span/(2*Math.Sin(halfAngle));
            var added=new VertexHandle[segments-1];
            var points=new Vector3[added.Length];
            var prev=u;
            for(int i=1;i<segments;i++)
            {
                double angle=halfAngle*(2.0*i/segments-1);
                float along=(float)(span*.5+radius*Math.Sin(angle));
                float lift=(float)(radius*(Math.Cos(angle)-Math.Cos(halfAngle)));
                var p=start+axis*along+direction*lift;
                CheckPatternPoint(p);
                if(Vector3.Distance(i==1?start:points[i-2],p)<.001f || Vector3.Distance(p,end)<.001f)
                    throw new ArgumentException("Degenerate arc segment.");
                if(!mesh.AddVertexToEdge(prev,v,1f/(segments-i+1),out var h) || !h.IsValid)
                    throw new InvalidOperationException("Cannot split the edge.");
                added[i-1]=prev=h;
                points[i-1]=p;
            }
            for(int i=0;i<added.Length;i++)mesh.SetVertexPosition(added[i],Adapter.UnityToSource(points[i]));
            if(faces.Any(f=>mesh.GetFaceVertices(f).Length!=segments+3))
                throw new InvalidOperationException("Unexpected arch topology.");
            return GeoCommit(block,mesh,"Arch RAPTOR edge");
        }
    }
}
