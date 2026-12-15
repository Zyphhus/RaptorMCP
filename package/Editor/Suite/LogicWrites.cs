using System;
using System.Linq;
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
        static partial void RegisterLogicWrites()
        {
            Add("logic_owner_create", "Create a standalone Logic brain with name and optional position [x,y,z], or add a Logic owner to an existing target. Optional displayName. Returns logicId.", true, LogicCreateOwner);
            Add("logic_node_add", "Add a native node. Provide logicId or target, kind from logic_catalog, optional graph coordinates x, y, and nodeTarget (variable/timer ID, object logicId or message). Returns id.", true, LogicAddNode);
            Add("logic_node_move", "Move one node by dx, dy in graph units. Provide logicId or target, node, dx and dy.", true, LogicMoveNode);
            Add("logic_node_target", "Change a node reference. Provide logicId or target, node and nodeTarget (message, variable/timer ID or object logicId).", true, LogicChangeTarget);
            Add("logic_connect", "Create a validated wire without replacing existing inputs. Provide logicId or target, fromNode, fromPin, toNode and toPin. Returns id.", true, LogicWire);
            Add("logic_disconnect", "Remove one wire by wire ID and keep automatic nodes. Provide logicId or target and wire.", true, LogicUnwire);
            Add("logic_set_input", "Set an unwired input/property. Provide logicId or target, node, pin, type (Number, Truth, Text, Chip, Object, Player, Team, Item), value. Use clear:true to restore its default.", true, LogicSetInput);
            Add("logic_inputs", "Inspect resolved types, default values, current overrides, choices and limits. Provide logicId or target and node.", false, LogicInputs);
            Add("logic_variable_add", "Declare a variable. Provide logicId or target, name, type (Number, Truth, Text, Object, Player, Team), optional scope (Graph/Object/Level/Player) and value. Returns id.", true, LogicVariable);
            Add("logic_timer_add", "Declare a timer. Provide logicId or target, name, length in seconds, optional direction (Up/Down). Returns id.", true, LogicTimer);
            Add("logic_comment_add", "Add graph comment. Provide logicId or target, text, optional x, y, width and height in graph units. Returns id.", true, LogicComment);
        }

        static string LogicString(JObject a, string key)
        {
            if (a[key]?.Type != JTokenType.String || string.IsNullOrWhiteSpace((string)a[key]) ||
                ((string)a[key]).Length > 2048)
                throw new ArgumentException("Supply nonblank text (max 2048 characters) for " + key);
            return (string)a[key];
        }

        static float LogicNumber(JObject a, string key, float? fallback = null)
        {
            if (a[key] == null && fallback.HasValue) return fallback.Value;
            if (a[key]?.Type != JTokenType.Integer && a[key]?.Type != JTokenType.Float)
                throw new ArgumentException("Supply a number for " + key);
            float value = (float)a[key];
            if (!float.IsFinite(value) || Math.Abs(value) > 1000000)
                throw new ArgumentException(key + " is outside the allowed range (±1000000).");
            return value;
        }

        static object LogicCreateOwner(JObject a)
        {
            if (a["logicId"] != null) throw new ArgumentException("New Logic IDs are assigned automatically.");
            bool create = a["target"] == null;
            GameObject go;
            if (create)
            {
                string name = LogicString(a,"name").Trim();
                if (name.Contains("/") || name.Length > 128) throw new ArgumentException("Use a short object name without slashes.");
                var position = Vec(a,"position",Vector3.zero);
                go = new GameObject(name);
                Undo.RegisterCreatedObjectUndo(go, "Create Logic brain");
                go.transform.position = position;
            }
            else
            {
                go = Target(a);
                if (go.GetComponent<RaptorLogicObject>()) throw new InvalidOperationException("Target already owns Logic.");
                if (!RaptorBlockEdits.CanEdit(new Component[]{go.transform}) || RaptorBlockEdits.ManipulationActive)
                    throw new InvalidOperationException("The target is protected or a manipulation is active.");
            }
            var owner = Undo.AddComponent<RaptorLogicObject>(go);
            if (!owner) throw new InvalidOperationException("Cannot add a Logic owner here.");
            Undo.RecordObject(owner, "Initialize Logic owner");
            owner.AssignLogicId(LogicIds.MintLogicId());
            owner.SetBrain(create);
            if (a["displayName"] != null) owner.SetDisplayName(LogicString(a,"displayName"));
            LogicDirty(owner);
            return LogicSummary(owner);
        }

        static void LogicDirty(RaptorLogicObject owner)
        {
            EditorUtility.SetDirty(owner);
            if (PrefabUtility.IsPartOfPrefabInstance(owner))
                PrefabUtility.RecordPrefabInstancePropertyModifications(owner);
            UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
        }

        static RaptorLogicObject LogicResolveGraph(JObject a)
        {
            var owner = (RaptorLogicObject)LogicOwner(a, LogicReader.Owners());
            if (owner.graph == null || owner.Format != RaptorLogicObject.FormatVersion)
                throw new InvalidOperationException("No current-format Logic graph.");
            return owner;
        }

        // Native edits can make multiple changes. Only commit the clone after the entire operation succeeds.
        static object LogicWrite(JObject a, string title, Func<LogicGraphData,LogicEditResult> mutate)
        {
            var owner = LogicResolveGraph(a);
            if (!string.IsNullOrEmpty(owner.BlueprintGuid))
                throw new InvalidOperationException("Linked blueprint graph. Edit its source in RAPTOR.");
            if (owner.gameObject.scene != SceneManager.GetActiveScene() || EditorUtility.IsPersistent(owner) ||
                ((owner.hideFlags | owner.gameObject.hideFlags) & HideFlags.NotEditable) != 0 || RaptorBlockEdits.ManipulationActive ||
                PrefabUtility.IsPartOfImmutablePrefab(owner))
                throw new InvalidOperationException("The Logic object is protected or busy.");
            if (!LogicIds.IsLogicId(owner.LogicId) ||
                LogicReader.Owners().Cast<RaptorLogicObject>().Count(o=>o.LogicId == owner.LogicId) != 1)
                throw new InvalidOperationException("Resolve the owner's missing or duplicate Logic ID first.");
            var copy = owner.graph.Clone();
            var result = mutate(copy);
            if (!result.ok) throw new ArgumentException(result.reason ?? "RAPTOR rejected this edit.");
            Undo.RegisterCompleteObjectUndo(owner,title);
            owner.graph = copy;
            LogicDirty(owner);
            return new { logicId = owner.LogicId, target = Id(owner.gameObject), id = result.id,
                nodes = copy.nodes.Count, wires = copy.wires.Count };
        }

        static void LogicRequireObject(string id)
        {
            if (!LogicIds.IsLogicId(id) || LogicReader.Owners().Cast<RaptorLogicObject>().Count(o=>o.LogicId == id) != 1)
                throw new ArgumentException("Supply a unique active-scene Logic ID for the object.");
        }

        static LogicEditResult LogicTargetEdit(LogicGraphData g, string nodeId, string destination)
        {
            var node = g.FindNode(nodeId);
            if (node != null && LogicCatalog.TryGet(node.kind,out var kind) && kind.target == LogicTargetKind.Object)
                LogicRequireObject(destination);
            return LogicGraphEdits.SetTarget(g,nodeId,destination);
        }

        static object LogicAddNode(JObject a) => LogicWrite(a, "Add Logic node", g =>
        {
            var pos = new Vector2(LogicNumber(a,"x",(g.nodes.Count%5)*300), LogicNumber(a,"y",(g.nodes.Count/5)*180));
            var result = LogicGraphEdits.AddNode(g,LogicString(a,"kind"),pos);
            if (result.ok && a["nodeTarget"] != null)
            {
                var bind = LogicTargetEdit(g,result.id,LogicString(a,"nodeTarget"));
                if (!bind.ok) return bind;
            }
            return result;
        });

        static object LogicMoveNode(JObject a) => LogicWrite(a,"Move Logic node",g =>
        {
            // Native Move accepts mixed selections, including comments, and ignores stale IDs.
            var id = LogicString(a,"node");
            var node = g.FindNode(id);
            if (node == null || g.FindComment(id) != null || g.FindWire(id) != null ||
                g.nodes.Count(n => n.id == id) != 1)
                throw new ArgumentException("Supply the ID of one existing node from logic_inspect.");
            var delta = new Vector2(LogicNumber(a,"dx"),LogicNumber(a,"dy"));
            if (LogicGraphEdits.Round(node.pos + delta) == node.pos)
                throw new ArgumentException("Offset does not move the node after rounding.");
            return LogicGraphEdits.Move(g,new[]{id},delta);
        });

        static object LogicChangeTarget(JObject a) => LogicWrite(a,"Change Logic target",g =>
            LogicTargetEdit(g, LogicString(a,"node"), LogicString(a,"nodeTarget")));

        static object LogicWire(JObject a) => LogicWrite(a,"Connect Logic pins",g =>
            LogicGraphEdits.Connect(g,LogicString(a,"fromNode"),LogicString(a,"fromPin"),LogicString(a,"toNode"),LogicString(a,"toPin")));

        static object LogicUnwire(JObject a) => LogicWrite(a,"Disconnect Logic pins",g =>
            LogicGraphEdits.Disconnect(g,LogicString(a,"wire"),false));

        static object LogicComment(JObject a) => LogicWrite(a,"Add Logic comment",g =>
        {
            var area = new Rect(LogicNumber(a,"x",0), LogicNumber(a,"y",0),
                LogicNumber(a,"width",320), LogicNumber(a,"height",150));
            area = LogicGraphEdits.Round(area);
            if (area.width <= 0 || area.height <= 0) throw new ArgumentException("Comment dimensions must stay positive after rounding.");
            return LogicGraphEdits.AddComment(g,area,LogicString(a,"text"));
        });
    }
}
