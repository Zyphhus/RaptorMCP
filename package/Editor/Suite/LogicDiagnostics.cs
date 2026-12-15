using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using RaptorLogic;
using UnityEditor;
using UnityEngine;

namespace RaptorMcp
{
    internal static partial class Bridge
    {
        static void RegisterDiagnostics()
        {
            Add("logic_compile","Compile a copy of one graph with RAPTOR's native compiler. Supply logicId or target, optional ticksPerSecond 1..240 (default 30). Returns hash, problems and disabled node IDs without running gameplay.",false,CompileLogic);
            Add("logic_references","Inspect direct object links in node targets and inline Object pins for one Logic owner. Reports missing or ambiguous active-scene destinations. Excludes dynamic values and event routing.",false,LogicReferences);
            Add("blueprint_detach","Make one linked Logic instance independently editable without changing the asset or graph. Supply logicId or target and its current blueprint guid.",true,DetachBlueprint);
        }

        static object CompileLogic(JObject a)
        {
            var owner=LogicResolveGraph(a);
            var graph=owner.graph.Clone();
            var program=LogicCompiler.Compile(graph,LevelNumber(a,"ticksPerSecond",30,1,240));
            var disabled=graph.nodes.Where(n=>program.IsNodeDisabled(n.id)).Select(n=>n.id).ToArray();
            return new {logicId=owner.LogicId,nodes=program.NodeCount,ticksPerSecond=program.TicksPerSecond,
                hash=program.ContentHash.ToString("x16"),disabled,
                problems=program.Problems.Select(p=>new {p.nodeId,p.reason}).ToArray()};
        }

        static object LogicReferences(JObject a)
        {
            var owner=LogicResolveGraph(a);
            var owners=LogicReader.Owners().Cast<RaptorLogicObject>().ToLookup(o=>o.LogicId);
            var links=new List<object>();
            int unresolved=0;
            foreach(var node in owner.graph.nodes)
            {
                void Link(string pin,string id)
                {
                    if(string.IsNullOrEmpty(id)||id==LogicValue.NobodyToken)return;
                    if(id==LogicValue.ThisToken)id=owner.LogicId;
                    var matches=owners[id].ToArray();
                    var dest=matches.Length==1?matches[0]:null;
                    if(!dest)unresolved++;
                    links.Add(new {node=node.id,node.kind,pin,logicId=id,matches=matches.Length,
                        target=dest?Id(dest.gameObject):null,name=dest?dest.gameObject.name:null,
                        active=dest&&dest.isActiveAndEnabled});
                }
                if(LogicCatalog.TryGet(node.kind,out var kind)&&kind.target==LogicTargetKind.Object)
                    Link(null,node.target);
                foreach(var input in node.inline)
                    if(input.value.type==LogicType.Object)Link(input.pin,input.value.text);
            }
            return new {logicId=owner.LogicId,links,unresolved};
        }

        static object DetachBlueprint(JObject a)
        {
            var owner=LogicResolveGraph(a);
            var guid=BlueprintGuidArg(a);
            if(!string.Equals(owner.BlueprintGuid,guid,StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Blueprint link changed or missing. Read blueprint_instances again.");
            if(((owner.hideFlags|owner.gameObject.hideFlags)&HideFlags.NotEditable)!=0 ||
               EditorUtility.IsPersistent(owner)||PrefabUtility.IsPartOfImmutablePrefab(owner))
                throw new InvalidOperationException("Protected Logic instance.");
            Undo.RegisterCompleteObjectUndo(owner,"Detach RAPTOR blueprint");
            owner.SetBlueprintLink("",0);
            LogicDirty(owner);
            return LogicSummary(owner);
        }
    }
}
