using System;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
using Adapter = Raptor.EditorTools.RaptorMeshAdapter;

namespace RaptorMcp
{
    internal static partial class Bridge
    {
        static void RegisterMeshExpansion()
        {
            Add("face_grid_cut", "Divide one planar convex quad into a rectangular grid. Supply target, face from block_geometry, cutsX and cutsY (0..16 interior cuts along the face's own two edge directions, at least one nonzero), optional revision. Requery geometry and rebuild model after editing.", true, GeoGridCut);
        }

        static object GeoGridCut(JObject args)
        {
            int x=GeoInteger(args["cutsX"],"cutsX",0,16);
            int y=GeoInteger(args["cutsY"],"cutsY",0,16);
            if(x+y==0)throw new ArgumentException("Choose at least one grid cut.");
            var block=GeoTopologyBlock(args);
            var model=GeoModel(args);
            if(!block.isActiveAndEnabled || block.Modifiers.Count!=0 ||
               ((block.hideFlags|block.gameObject.hideFlags|model.hideFlags|model.gameObject.hideFlags)&HideFlags.NotEditable)!=0)
                throw new ArgumentException("Choose an editable active block without modifiers.");
            var mesh=Adapter.LoadCopy(block);
            var face=GeoFace(mesh,args);
            var points=mesh.GetFaceVertices(face).Select(v=>Adapter.SourceToUnity(mesh.GetVertexPosition(v))).ToArray();
            if(points.Length!=4)throw new ArgumentException("Grid cuts require a four-vertex face.");
            Vector3 normal=Vector3.zero;
            for(int i=0;i<4;i++)
            {
                var u=points[(i+1)%4]-points[i];
                var v=points[(i+2)%4]-points[(i+1)%4];
                var cross=Vector3.Cross(u.normalized,v.normalized).normalized;
                if(i==0)normal=cross;
                if(!(Vector3.Dot(normal,cross)>.99999f))
                    throw new ArgumentException("Grid cuts require a planar, convex quad.");
            }
            int expected=mesh.FaceHandles.Count()-1+(x+1)*(y+1);
            mesh.QuadSliceFaces(new[]{face},x,y,60f,null);
            if(mesh.FaceHandles.Count()!=expected)
                throw new InvalidOperationException("Incomplete grid. No geometry committed.");
            int levels=block.SubdivisionLevel;
            if(levels>0 && mesh.FaceHandles.Sum(f=>(long)mesh.GetFaceVertices(f).Length)*(1L<<(2*(levels-1)))>250000)
                throw new ArgumentException("Reduce the subdivision level or number of cuts.");
            return GeoCommit(block,mesh,"Grid cut RAPTOR face");
        }
    }
}
