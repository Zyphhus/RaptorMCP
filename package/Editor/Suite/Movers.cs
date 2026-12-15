using System;
using System.Linq;
using Newtonsoft.Json.Linq;
using Raptor.Components;
using Raptor.EditorTools;
using RaptorLogic;
using UnityEditor;
using UnityEngine;
using DynamicCollision = Raptor.Logic.LogicDynamicCollision;
using DynamicParts = Raptor.Logic.LogicMakeDynamic;

namespace RaptorMcp
{
    internal static partial class Bridge
    {
        static void RegisterMovers()
        {
            Add("door_setup","Convert one editable block target into a sliding door with a world delta [x,y,z] in metres. Optional revision. Returns mover target and logicId. Connect object.moveTo to drive it.",true,a=>SetupMover(a,false));
            Add("elevator_setup","Convert one editable block target into a lift moving vertically by signed height in metres. Optional revision. Returns mover target and logicId. Connect object.moveTo to drive it.",true,a=>SetupMover(a,true));
            Add("mover_inspect","Read a moving part owner target, world start, world end, delta and collision hull count in Edit Mode.",false,a=>ExistingMover(a,false));
            Add("mover_edit","Set a moving part owner target's end offset delta [x,y,z] in world metres. Leaves the rest pose and graph unchanged.",true,a=>ExistingMover(a,true));
        }

        static Vector3 MoverDelta(JObject a,bool lift)
        {
            Vector3 d=lift?Vector3.up*LogicNumber(a,"height"):Vec(a,"delta",Vector3.zero);
            if(!float.IsFinite(d.sqrMagnitude)||d.magnitude<.001f)
                throw new ArgumentException("Provide nonzero travel of at least 1 mm.");
            return d;
        }

        static object SetupMover(JObject a,bool lift)
        {
            var delta=MoverDelta(a,lift);
            var block=GeoBlock(a,true);
            if(!block.isActiveAndEnabled || block.transform.childCount!=0 ||
               block.GetComponents<Component>().Any(c=>!(c is Transform)&&!(c is RaptorMesh)))
                throw new ArgumentException("Choose one active standalone RAPTOR block.");
            var selected=Selection.objects;
            try
            {
                var owner=DynamicParts.MakeMovingPart(new[]{block.gameObject},out string reason);
                if(!owner)throw new InvalidOperationException(reason??"RAPTOR could not convert the block.");
                var model=block.GetComponentInParent<RaptorModel>();
                if(!model || !model.transform.IsChildOf(owner.transform))throw new InvalidOperationException("Moving geometry is missing.");
                DynamicCollision.Refresh(model);
                if(!MoverHulls(owner).Any())throw new InvalidOperationException("No moveable collision hull. Try simpler geometry.");
                PreserveFreshId(owner);
                return MoverInfo(owner,delta);
            }
            finally {Selection.objects=selected;}
        }

        static MeshCollider[] MoverHulls(RaptorLogicObject owner)
        {
            var root=owner.transform.Find(DynamicCollision.RootName);
            if(!root)return Array.Empty<MeshCollider>();
            return root.GetComponentsInChildren<MeshCollider>().Where(c=>c.enabled&&c.convex&&!c.isTrigger&&c.sharedMesh).ToArray();
        }

        static object ExistingMover(JObject a,bool edit)
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Inspect the rest pose in Edit Mode.");
            var owner=Target(a).GetComponent<RaptorLogicObject>();
            if(!owner)throw new ArgumentException("Supply the moving Logic owner target.");
            return MoverInfo(owner,edit?MoverDelta(a,false):(Vector3?)null);
        }

        static object MoverInfo(RaptorLogicObject owner,Vector3? request)
        {
            var cap=CatalogDynamic.MoveRecord(owner.capabilities);
            if(cap==null)throw new ArgumentException("Target has no Moving part capability.");
            var t=owner.transform;
            var parent=t.parent;
            // RAPTOR stores the endpoint relative to the rest pose in parent space.
            if(request.HasValue)
            {
                if(!string.IsNullOrEmpty(owner.BlueprintGuid)||!owner.isActiveAndEnabled||
                   !RaptorBlockEdits.CanEdit(new Component[]{t})||PrefabUtility.IsPartOfImmutablePrefab(owner)||
                   ((owner.hideFlags|owner.gameObject.hideFlags)&HideFlags.NotEditable)!=0)
                    throw new InvalidOperationException("Mover is protected, disabled or blueprint-linked.");
                var offset=parent?parent.InverseTransformVector(request.Value):request.Value;
                if(!float.IsFinite(offset.sqrMagnitude)||Mathf.Max(Mathf.Abs(offset.x),Mathf.Abs(offset.y),Mathf.Abs(offset.z))>500 ||
                   (parent&&(parent.TransformVector(offset)-request.Value).magnitude>.001f))
                    throw new ArgumentException("Each parent-space travel component must fit within ±500 m with invertible scale.");
                Undo.RegisterCompleteObjectUndo(owner,"Configure moving part");
                LogicProperties.Set(cap.props,CatalogMovers.PEndX,LogicValue.Number(offset.x));
                LogicProperties.Set(cap.props,CatalogMovers.PEndY,LogicValue.Number(offset.y));
                LogicProperties.Set(cap.props,CatalogMovers.PEndZ,LogicValue.Number(offset.z));
                LogicDirty(owner);
            }
            float ReadOffset(string key,float fallback=0)=>LogicProperties.TryGet(cap.props,key,out var v)?(float)v.number:fallback;
            var local=new Vector3(ReadOffset(CatalogMovers.PEndX),ReadOffset(CatalogMovers.PEndY,2),ReadOffset(CatalogMovers.PEndZ));
            var delta=parent?parent.TransformVector(local):local;
            var part=owner.GetComponentInChildren<RaptorModel>();
            return new {target=Id(owner.gameObject),logicId=owner.LogicId,model=part?Id(part.gameObject):null,
                start=V(t.position),end=V(t.position+delta),delta=V(delta),hulls=MoverHulls(owner).Length};
        }
    }
}

