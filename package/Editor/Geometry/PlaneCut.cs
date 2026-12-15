using System;
using System.Collections.Generic;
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
        static object GeoCut(JObject args)
        {
            var block=GeoTopologyBlock(args);
            string keep=(string)args["keep"]??"both";
            if(keep!="both" && keep!="positive" && keep!="negative" && keep!="split")
                throw new ArgumentException("keep must be both, positive, negative or split.");
            Vector3 point=Vec(args,"point",Vector3.zero);
            Vector3 normal=Vec(args,"normal",Vector3.zero).normalized;
            if(normal==Vector3.zero)throw new ArgumentException("Supply a nonzero plane normal.");
            if(keep=="both" && args["material"]!=null)
                throw new ArgumentException("both creates no caps, so omit material.");
            Material capMaterial=GeoMaterial(args);
            if(keep=="split" && (block.transform.childCount!=0 ||
                block.GetComponents<Component>().Any(c=>!(c is Transform) && !(c is RaptorMesh))))
                throw new ArgumentException("Split only standalone blocks without extra components or children.");

            // Prepare and validate both sides before an object is created or changed.
            Poly primary=GeoClip(block,point,keep=="negative"?-normal:normal,keep!="both",capMaterial);
            Poly secondary=keep=="split" ? GeoClip(block,point,-normal,true,capMaterial) : null;
            object first=GeoCommit(block,primary,"Cut RAPTOR block");
            if(secondary==null)return new {keep,first};
            var parent=block.transform.parent;
            var unique=GameObjectUtility.GetUniqueNameForSibling(parent,block.name+" Cut");
            var copy=UnityEngine.Object.Instantiate(block.gameObject,parent,false);
            copy.name=unique;
            Undo.RegisterCreatedObjectUndo(copy,"Split RAPTOR block");
            object second=GeoCommit(copy.GetComponent<RaptorMesh>(),secondary,"Split RAPTOR block");
            return new {keep,first,second};
        }

        static Poly GeoClip(RaptorMesh block,Vector3 point,Vector3 normal,bool cap,Material material)
        {
            var mesh=Adapter.LoadCopy(block);
            var plane=new Sandbox.Plane(Adapter.UnityToSource(point),Adapter.DirectionToSource(normal));
            var vertices=mesh.VertexHandles.ToArray();
            if(!vertices.Any(v=>plane.GetDistance(mesh.GetVertexPosition(v))>.01f) ||
               !vertices.Any(v=>plane.GetDistance(mesh.GetVertexPosition(v))<-.01f))
                throw new ArgumentException("Plane must pass through the interior of the block.");

            var caps=new List<FaceHandle>();
            var edges=new List<HalfEdgeHandle>();
            mesh.ClipFacesByPlaneAndCap(mesh.FaceHandles.ToArray(),plane,cap,cap,edges,caps);
            if(!mesh.FaceHandles.Any() || (cap?caps.Count==0:edges.Count==0))
                throw new InvalidOperationException("No cut made. Use a plane crossing a closed block away from existing edges.");
            if(cap)
            {
                foreach(var f in caps)
                {
                    if(material)mesh.SetFaceMaterial(f,Adapter.FaceMaterialFor(material));
                    mesh.TextureAlignToGrid(mesh.Transform,f);
                }
                RaptorTexelDensity.ApplyDefault(mesh,caps);
            }
            mesh.ComputeFaceTextureCoordinatesFromParameters();
            mesh.Rebuild();
            if(mesh.BadFaces.Count!=0)throw new InvalidOperationException("Cut left untriangulable faces.");
            return mesh;
        }
    }
}
