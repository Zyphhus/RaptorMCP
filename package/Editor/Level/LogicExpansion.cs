using System;
using System.Linq;
using Newtonsoft.Json.Linq;
using RaptorLogic;
using UnityEngine;

namespace RaptorMcp
{
    internal static partial class Bridge
    {
        static void RegisterLogicExpansion()
        {
            Add("logic_record_remove","Remove a standalone graph record by kind (node, comment, variable or timer) and record ID. Disconnect nodes first. Referenced variables and timers are refused. Supply logicId or target.",true,RemoveGraphRecord);
            Add("logic_node_arity","Resize the repeated slots of a variable-width node. Supply logicId or target, node and integer arity. Remove connected wires and clear inline values on discarded slots first.",true,ResizeGraphNode);
            Add("logic_wire_inspect","Read endpoints, timing and ordered graph-space knots by wire ID. Supply logicId or target and wire.",false,InspectGraphWire);
            Add("logic_wire_edit","Edit an execution wire by ID. Supply logicId or target, wire and at least one of delay (seconds) or timesToFire (-1 unlimited, otherwise positive integer). Keeps any parameter.",true,EditGraphWire);
            Add("logic_wire_knot","Supply logicId or target, wire ID, action (add, move or remove) and zero-based index. Add and move require absolute x and y in graph units. Add inserts before index, or appends at knot count.",true,EditGraphKnot);
        }

        static int GraphInteger(JObject a,string key)
        {
            if(a[key]?.Type!=JTokenType.Integer)throw new ArgumentException("Provide an integer for "+key);
            return (int)a[key];
        }

        static string GraphRecordId(LogicGraphData g,JObject a,string key)
        {
            string id=LogicString(a,key);
            int count=g.nodes.Count(n=>n.id==id)+g.comments.Count(c=>c.id==id)+g.wires.Count(w=>w.id==id)+
                g.variables.Count(v=>v.id==id)+g.timers.Count(t=>t.id==id);
            if(count!=1)throw new ArgumentException("Unknown or ambiguous graph record.");
            return id;
        }

        static object RemoveGraphRecord(JObject a)=>LogicWrite(a,"Remove Logic record",g=>
        {
            string id=GraphRecordId(g,a,"record");
            switch(LogicString(a,"kind"))
            {
                case "timer":return LogicGraphEdits.DeleteTimer(g,id);
                case "variable":return LogicGraphEdits.DeleteVariable(g,id);
                case "node" when g.FindNode(id)!=null:
                    if(g.wires.Any(w=>w.fromNode==id||w.toNode==id))
                        throw new ArgumentException("Disconnect this node's wires before removal.");
                    break;
                case "comment" when g.FindComment(id)!=null:break;
                default:throw new ArgumentException("Record kind does not match.");
            }
            var result=LogicGraphEdits.Remove(g,new[]{id});
            return result.ok?LogicEditResult.Done(id):result;
        });

        static object ResizeGraphNode(JObject a)=>LogicWrite(a,"Resize Logic node",g=>
        {
            string id=GraphRecordId(g,a,"node");
            int arity=GraphInteger(a,"arity");
            var result=LogicGraphEdits.SetArity(g,id,arity);
            if(!result.ok)return result;
            var node=g.FindNode(id);
            if(!LogicCatalog.TryGet(node.kind,out var kind)||node.inline.Any(p=>!LogicPins.TryFind(kind,arity,p.pin,out _)))
                throw new ArgumentException("Clear inline values on discarded slots before resizing.");
            return LogicEditResult.Done(id);
        });

        static LogicWireRecord ResolveGraphWire(LogicGraphData g,JObject a)=>
            g.FindWire(GraphRecordId(g,a,"wire"))??throw new ArgumentException("Unknown wire.");

        static object InspectGraphWire(JObject a)
        {
            var w=ResolveGraphWire(LogicResolveGraph(a).graph,a);
            return new {w.id,w.fromNode,w.fromPin,w.toNode,w.toPin,w.delay,w.timesToFire,w.hasParam,
                knots=w.knots.Select(k=>new[]{k.x,k.y}).ToArray()};
        }

        static object EditGraphWire(JObject a)=>LogicWrite(a,"Edit Logic wire",g=>
        {
            var w=ResolveGraphWire(g,a);
            if(a["delay"]==null&&a["timesToFire"]==null)throw new ArgumentException("Provide delay or timesToFire.");
            return LogicGraphEdits.SetWireExtras(g,w.id,LogicNumber(a,"delay",w.delay),
                a["timesToFire"]==null?w.timesToFire:GraphInteger(a,"timesToFire"),w.hasParam,w.param);
        });

        static object EditGraphKnot(JObject a)=>LogicWrite(a,"Edit Logic wire knot",g=>
        {
            var w=ResolveGraphWire(g,a);
            int i=GraphInteger(a,"index");
            string action=LogicString(a,"action");
            if(action=="remove")
            {
                if(a["x"]!=null||a["y"]!=null)throw new ArgumentException("Remove takes no coordinates.");
                return LogicGraphEdits.RemoveKnot(g,w.id,i);
            }
            if(action!="add"&&action!="move")throw new ArgumentException("Choose add, move or remove.");
            var pos=new Vector2(LogicNumber(a,"x"),LogicNumber(a,"y"));
            return action=="add"?LogicGraphEdits.AddKnot(g,w.id,i,pos):LogicGraphEdits.MoveKnot(g,w.id,i,pos);
        });
    }
}
