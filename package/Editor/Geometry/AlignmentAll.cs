using System;
using System.Linq;
using Newtonsoft.Json.Linq;
using Raptor.Components;
using UnityEditor;
using UnityEngine;
using Adapter=Raptor.EditorTools.RaptorMeshAdapter;

namespace RaptorMcp
{
    internal static partial class Bridge
    {
        static void RegisterAlignmentAll()
        {
            Add("edge_snap","Rotate and translate target block so ordered edge [v0,v1] meets vertices [v0,v1] of reference block. Equal world lengths required. Optional revision and referenceRevision. No welding or scale change.",true,a=>AlignBlockAll(a,"edge"));
            Add("block_rotate_to","Match target block world orientation to reference object ID or path, preserving pivot and scale. Optional revision.",true,a=>AlignBlockAll(a,"rotation"));
            Add("face_plane","Return world point, outward normal and tangent direction for a planar target block face. Supply face index and optional revision. Use with block_align_plane.",false,FaceWorldPlane);
            Add("block_align_plane","Place target block pivot at world point and orient local Y along normal and local Z along tangent direction. Optional revision. Does not change the editor grid.",true,a=>AlignBlockAll(a,"plane"));
        }

        static object FaceWorldPlane(JObject a)
        {
            var b=GeoBlock(a,false);
            if(b.Modifiers.Count>0 || b.SubdivisionLevel>0)throw new ArgumentException("Select an unmodified block.");
            var mesh=Adapter.LoadCopy(b);
            var face=GeoFace(mesh,a);
            var t=b.transform;
            mesh.ComputeFaceNormal(face,out var axis);
            var normal=t.worldToLocalMatrix.transpose.MultiplyVector(Adapter.DirectionToUnity(axis)).normalized;
            var points=mesh.GetFaceVertices(face).Select(v=>t.TransformPoint(Adapter.SourceToUnity(mesh.GetVertexPosition(v)))).ToArray();
            var center=t.TransformPoint(Adapter.SourceToUnity(mesh.GetFaceCenter(face)));
            if(points.Length<3 || normal==Vector3.zero || points.Any(p=>!(Mathf.Abs(Vector3.Dot(normal,p-center))<.001f)))
                throw new ArgumentException("Choose a non-degenerate planar face.");
            var tangent=Vector3.ProjectOnPlane(points[1]-points[0],normal).normalized;
            if(tangent==Vector3.zero)throw new ArgumentException("Invalid face edge.");
            return new {point=V(center),normal=V(normal),direction=V(tangent)};
        }

        static Vector3[] EdgeWorldPair(RaptorMesh b,JObject a,string key)
        {
            if(b.Modifiers.Count>0 || b.SubdivisionLevel>0)throw new ArgumentException("Choose unmodified edges.");
            var mesh=Adapter.LoadCopy(b);
            var (u,v)=GeoEndpoints(mesh,a,key);
            if(!mesh.FindEdgeConnectingVertices(u,v).IsValid)throw new ArgumentException("Expected adjacent vertices.");
            return new[]{u,v}.Select(h=>b.transform.TransformPoint(Adapter.SourceToUnity(mesh.GetVertexPosition(h)))).ToArray();
        }

        static object AlignBlockAll(JObject a,string mode)
        {
            var b=GeoBlock(a,true);
            var t=b.transform;
            if(!b.isActiveAndEnabled || t.childCount!=0 || b.GetComponents<Component>().Length!=2 || PrefabUtility.IsPartOfPrefabInstance(b.gameObject))
                throw new ArgumentException("Choose an active standalone block outside prefabs.");
            for(var parent=t;parent;parent=parent.parent)
            {
                var scale=parent.localScale;
                if((parent.gameObject.hideFlags&HideFlags.NotEditable)!=0 || SceneVisibilityManager.instance.IsHidden(parent.gameObject) ||
                   SceneVisibilityManager.instance.IsPickingDisabled(parent.gameObject) || !(scale.x>0 && scale.y>0 && scale.z>0) ||
                   (parent!=t && (Mathf.Abs(scale.x-scale.y)>.00001f || Mathf.Abs(scale.x-scale.z)>.00001f)))
                    throw new ArgumentException("Check ancestor protection and nonuniform scaling.");
            }
            var position=t.position;
            Quaternion rotation;
            Vector3[] dst=null;
            if(mode=="plane")
            {
                if(a["point"]==null)throw new ArgumentException("Supply a point.");
                position=Vec(a,"point",position);
                var y=Vec(a,"normal",Vector3.zero).normalized;
                var z=Vector3.ProjectOnPlane(Vec(a,"direction",Vector3.zero).normalized,y).normalized;
                if(!(y.sqrMagnitude>.99f && z.sqrMagnitude>.99f))throw new ArgumentException("Use a nonzero normal and nonparallel direction.");
                rotation=Quaternion.LookRotation(z,y);
            }
            else
            {
                if(a["reference"]==null)throw new ArgumentException("Supply reference.");
                var reference=new JObject{["target"]=a["reference"]};
                var other=Target(reference).transform;
                if(other==t || other.IsChildOf(t))throw new ArgumentException("Choose an independent reference.");
                if(mode=="rotation")rotation=other.rotation;
                else
                {
                    if(a["referenceRevision"]!=null)reference["revision"]=a["referenceRevision"];
                    var src=EdgeWorldPair(b,a,"edge");
                    dst=EdgeWorldPair(GeoBlock(reference,false),a,"vertices");
                    var from=src[1]-src[0];var to=dst[1]-dst[0];
                    if(!(from.magnitude>.001f && to.magnitude>.001f && Mathf.Abs(from.magnitude-to.magnitude)<.0005f))
                        throw new ArgumentException("Edges must have equal world lengths.");
                    var turn=Quaternion.FromToRotation(from,to);
                    position=dst[0]+turn*(position-src[0]);
                    rotation=turn*t.rotation;
                }
            }
            CheckPatternPoint(position);
            var result=GeoTransform(new JObject{["target"]=Id(b.gameObject),["position"]=JToken.FromObject(V(position)),
                ["rotation"]=JToken.FromObject(V(rotation.eulerAngles))});
            if(!(Vector3.Distance(t.position,position)<.001f && Quaternion.Angle(t.rotation,rotation)<.1f))
                throw new InvalidOperationException("Could not preserve the requested transform.");
            if(dst!=null)
            {
                var placed=EdgeWorldPair(b,a,"edge");
                for(int i=0;i<2;i++)if(!(Vector3.Distance(placed[i],dst[i])<.001f))
                    throw new InvalidOperationException("Could not align endpoints to 1 mm.");
            }
            return result;
        }
    }
}
