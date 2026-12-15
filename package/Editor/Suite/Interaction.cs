using System;
using Newtonsoft.Json.Linq;
using Raptor.EditorTools;
using RaptorLogic;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RaptorMcp
{
    internal static partial class Bridge
    {
        static void RegisterInteractions()
        {
            Add("logic_switch_create","Create a visible cube switch. Supply mover Logic ID and world centre position. Optional name, rotation, size, prompt, range in metres and seconds per move. Switching on sends the mover to end, off to start.",true,a=>CreateInteraction(a,false));
            Add("logic_trigger_create","Create a player detection volume. Supply mover Logic ID and world centre position. Optional name, rotation, size (box dimensions, default 2 m each) and seconds per move. First entry drives to end, last exit to start.",true,a=>CreateInteraction(a,true));
        }

        static object CreateInteraction(JObject a,bool volume)
        {
            var mover=LogicString(a,"mover");
            LogicRequireObject(mover);
            var recipient=LogicResolveGraph(new JObject {["logicId"]=mover});
            if(!recipient.isActiveAndEnabled || !recipient.HasCapability(CatalogMovers.Cap))
                throw new ArgumentException("Choose an active Logic object with the moving capability.");
            var position=LevelPosition(a);
            CheckPatternPoint(position);
            var size=Vec(a,"size",volume?Vector3.one*2:new Vector3(.3f,.3f,.12f));
            for(int i=0;i<3;i++)
                if(size[i]<.05f || size[i]>200)throw new ArgumentException("Dimensions must be 0.05..200 m.");
            var rotation=Quaternion.Euler(Vec(a,"rotation",Vector3.zero));
            var seconds=LevelNumber(a,"seconds",1,.05f,600);
            string name=a["name"]==null?(volume?"Mover Trigger":"Mover Switch"):LogicString(a,"name").Trim();
            if(name.Length>128 || name.Contains("/"))throw new ArgumentException("Use a short name without slashes.");
            var cap=new LogicCapabilityRecord {kind=volume?CatalogVolumes.Cap:CatalogUsable.Cap};
            void Prop(string port,LogicValue value)=>cap.props.Add(new LogicPropertyValue {port=port,value=value});
            if(volume)
            {
                Prop(CatalogVolumes.PWidth,LogicValue.Number(size.x));
                Prop(CatalogVolumes.PHeight,LogicValue.Number(size.y));
                Prop(CatalogVolumes.PDepth,LogicValue.Number(size.z));
            }
            else
            {
                Prop(CatalogUsable.PKind,LogicValue.Chip("switch"));
                Prop(CatalogUsable.PPrompt,LogicValue.Text(a["prompt"]==null?"Use":LogicString(a,"prompt")));
                Prop(CatalogUsable.PRange,LogicValue.Number(LevelNumber(a,"range",2,.5f,10)));
            }

            var graph=new LogicGraphData();
            string Require(LogicEditResult r)
            {
                if(!r.ok)throw new InvalidOperationException(r.reason??"Invalid Logic graph.");
                return r.id;
            }
            void Link(bool forward)
            {
                float y=forward?0:360;
                var kind=volume?(forward?CatalogVolumes.Occupied:CatalogVolumes.Emptied):CatalogUsable.Switched;
                var source=Require(LogicGraphEdits.AddNode(graph,kind,new Vector2(0,y)));
                if(!volume)Require(LogicGraphEdits.SetInline(graph,source,"state",LogicValue.Chip(forward?"on":"off")));
                var action=Require(LogicGraphEdits.AddNode(graph,CatalogMovers.MoveTo,new Vector2(380,y)));
                Require(LogicGraphEdits.SetInline(graph,action,"object",LogicValue.Object(mover)));
                Require(LogicGraphEdits.SetInline(graph,action,"to",LogicValue.Chip(forward?"end":"start")));
                Require(LogicGraphEdits.SetInline(graph,action,"seconds",LogicValue.Number(seconds)));
                Require(LogicGraphEdits.Connect(graph,source,"out",action,"in"));
            }
            Link(true);
            Link(false);
            var parent=RaptorGameplayContainers.Resolve(null,SceneManager.GetActiveScene(),"RAPTOR Logic");
            if(!parent.gameObject.activeInHierarchy || parent.lossyScale!=Vector3.one || !RaptorBlockEdits.CanEdit(new Component[]{parent}))
                throw new ArgumentException("Requires an editable, active RAPTOR Logic root at unit scale.");
            const string label="Create mover control";
            var go=volume?new GameObject(name):GameObject.CreatePrimitive(PrimitiveType.Cube);
            Undo.RegisterCreatedObjectUndo(go,label);
            go.name=GameObjectUtility.GetUniqueNameForSibling(parent,name);
            Undo.SetTransformParent(go.transform,parent,label);
            go.transform.SetPositionAndRotation(position,rotation);
            go.transform.localScale=volume?Vector3.one:size;
            var owner=Undo.AddComponent<RaptorLogicObject>(go);
            Undo.RecordObject(owner,label);
            owner.AssignLogicId(LogicIds.MintLogicId());
            owner.SetBrain(false);
            owner.capabilities.Add(cap);
            owner.graph=graph;
            LogicDirty(owner);
            PreserveFreshId(owner);
            return new {target=Id(go),go.name,logicId=owner.LogicId,mover,seconds,nodes=graph.nodes.Count,wires=graph.wires.Count};
        }
    }
}

