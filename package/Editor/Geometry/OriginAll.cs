using System;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;
using Raptor.EditorTools;
using Adapter=Raptor.EditorTools.RaptorMeshAdapter;

namespace RaptorMcp
{
    internal static partial class Bridge
    {
        static void RegisterOriginAll()
        {
            Add("block_origin","Move standalone block pivot to local bounds centre by default, or supply world position, local vertex index or reference object ID for its pivot. Keeps world geometry. Optional revision. Rebuilds model.",true,a=>ChangeBlockFrame(a,false));
            Add("block_freeze","Bake standalone block local rotation and positive scale into geometry. Preserve pivot, world vertices and face UVs. Optional revision. Rebuilds model.",true,a=>ChangeBlockFrame(a,true));
        }

        static object ChangeBlockFrame(JObject a,bool freeze)
        {
            var b=GeoTopologyBlock(a);
            var t=b.transform;
            var model=GeoModel(a);
            if(!b.isActiveAndEnabled || b.Modifiers.Count>0 || b.SubdivisionLevel>0 || t.childCount!=0 ||
               PrefabUtility.IsPartOfPrefabInstance(b.gameObject) || b.GetComponents<Component>().Length!=2)
                throw new ArgumentException("Choose an active, unmodified standalone block outside prefabs.");
            for(var ancestor=t;ancestor;ancestor=ancestor.parent)
            {
                if((ancestor.gameObject.hideFlags&HideFlags.NotEditable)!=0 ||
                    SceneVisibilityManager.instance.IsHidden(ancestor.gameObject) ||
                    SceneVisibilityManager.instance.IsPickingDisabled(ancestor.gameObject))
                    throw new ArgumentException("Block or ancestor is protected.");
                for(int i=0;i<3;i++)if(!(ancestor.localScale[i]>=.0001f))
                    throw new ArgumentException("Use positive, nonsingular transforms.");
            }
            var mesh=Adapter.LoadCopy(b);
            var vertices=mesh.VertexHandles.ToArray();
            if(vertices.Length==0)throw new ArgumentException("Empty mesh.");
            var local=vertices.Select(v=>Adapter.SourceToUnity(mesh.GetVertexPosition(v))).ToArray();
            var world=local.Select(v=>t.TransformPoint(v)).ToArray();
            var old=t.position;
            var pivot=old;
            if(!freeze)
            {
                if(new[]{"position","reference","vertex"}.Count(k=>a[k]!=null)>1)
                    throw new ArgumentException("Pick one origin mode.");
                if(a["position"]!=null)pivot=Vec(a,"position",old);
                else if(a["reference"]!=null)pivot=Target(new JObject{["target"]=a["reference"]}).transform.position;
                else if(a["vertex"]!=null)pivot=t.TransformPoint(Adapter.SourceToUnity(mesh.GetVertexPosition(GeoVertex(mesh,a["vertex"]))));
                else
                {
                    var bounds=new Bounds(local[0],Vector3.zero);
                    foreach(var v in local)bounds.Encapsulate(v);
                    pivot=t.TransformPoint(bounds.center);
                }
            }
            CheckPatternPoint(pivot);
            bool changed=freeze?(t.localRotation!=Quaternion.identity || t.localScale!=Vector3.one):(pivot-old).sqrMagnitude>1e-12f;
            if(changed)
            {
                var label=freeze?"Freeze RAPTOR block frame":"Move RAPTOR origin";
                Undo.RecordObjects(new UnityEngine.Object[]{t,b},label);
                var rotation=t.localRotation;
                var scale=t.localScale;
                var shift=t.InverseTransformPoint(pivot);
                if(freeze){t.localRotation=Quaternion.identity;t.localScale=Vector3.one;}
                else t.position=pivot;
                mesh.SetTransform(Adapter.TextureFrameOf(b));
                for(int i=0;i<vertices.Length;i++)
                {
                    var next=freeze?rotation*Vector3.Scale(local[i],scale):local[i]-shift;
                    CheckPatternPoint(next);
                    mesh.SetVertexPosition(vertices[i],Adapter.UnityToSource(next));
                }
                mesh.ComputeFaceTextureParametersFromCoordinates();
                GeoCommit(b,mesh,label);
                var saved=Adapter.LoadCopy(b);
                for(int i=0;i<vertices.Length;i++)
                {
                    var actual=t.TransformPoint(Adapter.SourceToUnity(saved.GetVertexPosition(vertices[i])));
                    if(!(Vector3.Distance(actual,world[i])<=.001f))
                        throw new InvalidOperationException("Geometry could not be preserved to 1 mm.");
                }
                RaptorModelEditor.Rebuild(model);
            }
            return new {target=Id(b.gameObject),revision=b.Revision,changed,previous=V(old),position=V(t.position),
                rotation=V(t.localEulerAngles),scale=V(t.localScale),vertices=vertices.Length};
        }
    }
}
