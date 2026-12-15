using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using RaptorLogic;
using UnityEngine;

namespace RaptorMcp
{
    internal static partial class Bridge
    {
        static void RegisterLogicRecordEdits()
        {
            Add("logic_node_duplicate", "Copy a node with its target and inline values, without wires. Supply logicId or target, node ID and optional graph offset dx, dy (default 300, 0). Returns new id.", true, LogicDuplicate);
            Add("logic_comment_edit", "Edit a comment by record ID. Supply logicId or target and one or more of text, x, y, width, height in graph units.", true, LogicEditComment);
            Add("logic_timer_edit", "Edit timer by record ID. Supply logicId or target and one or more of name, length in seconds, direction (Up/Down). References retain their IDs.", true, LogicEditTimer);
            Add("logic_variable_edit", "Edit variable by record ID. Supply logicId or target and one or more of name, value (initial value of existing type), shown, exposed. References retain their IDs.", true, LogicEditVariable);
        }

        static object LogicDuplicate(JObject a) => LogicWrite(a, "Duplicate Logic node", g =>
        {
            var source = g.FindNode(LogicString(a,"node"));
            if (source == null || !LogicCatalog.TryGet(source.kind,out _))
                throw new ArgumentException("Cannot resolve source node.");
            var offset = new Vector2(LogicNumber(a,"dx",300),LogicNumber(a,"dy",0));
            if (LogicGraphEdits.Round(source.pos + offset) == source.pos)
                throw new ArgumentException("Choose an offset that moves the copy.");
            // Paste into the same graph so references retain their original IDs.
            var clip = new LogicGraphData();
            var copy = source.Clone();
            copy.autoPlaced = false;
            clip.nodes.Add(copy);
            var ids = new List<string>();
            var result = LogicGraphEdits.Paste(g,clip,offset,null,null,ids);
            if (!result.ok) return result;
            return LogicEditResult.Done(ids[0]);
        });

        static object LogicEditComment(JObject a) => LogicWrite(a,"Edit Logic comment",g =>
        {
            string id = LogicString(a,"record");
            var comment = g.FindComment(id) ?? throw new ArgumentException("Unknown comment.");
            if (a["text"] != null)
            {
                var result = LogicGraphEdits.SetCommentText(g,id,LogicString(a,"text"));
                if (!result.ok) return result;
            }
            if (a["x"] == null && a["y"] == null && a["width"] == null && a["height"] == null)
            {
                if (a["text"] == null) throw new ArgumentException("Supply comment text or dimensions.");
                return LogicEditResult.Done(id);
            }
            var r = comment.rect;
            var area = LogicGraphEdits.Round(new Rect(LogicNumber(a,"x",r.x),LogicNumber(a,"y",r.y),
                LogicNumber(a,"width",r.width),LogicNumber(a,"height",r.height)));
            return LogicGraphEdits.SetCommentRect(g,id,area);
        });

        static object LogicEditTimer(JObject a) => LogicWrite(a,"Edit Logic timer",g =>
        {
            string id = LogicString(a,"record");
            int index = g.FindTimer(id);
            if (index < 0) throw new ArgumentException("Unknown timer.");
            var timer = g.timers[index];
            if (a["name"] != null)
            {
                var result = LogicGraphEdits.RenameTimer(g,id,LogicString(a,"name"));
                if (!result.ok || (a["length"] == null && a["direction"] == null)) return result;
            }
            else if (a["length"] == null && a["direction"] == null)
                throw new ArgumentException("Supply name, length or direction.");
            return LogicGraphEdits.SetTimer(g,id,a["length"] == null ? timer.length : LogicNumber(a,"length"),
                a["direction"] == null ? timer.direction : LogicEnum<TimerDirection>(a,"direction"));
        });

        static bool LogicFlag(JObject a, string key, bool fallback)
        {
            if (a[key] == null) return fallback;
            if (a[key].Type != JTokenType.Boolean) throw new ArgumentException(key + " must be a Boolean.");
            return (bool)a[key];
        }

        static object LogicEditVariable(JObject a) => LogicWrite(a,"Edit Logic variable",g =>
        {
            string id = LogicString(a,"record");
            int index = g.FindVariable(id);
            if (index < 0) throw new ArgumentException("Unknown variable.");
            var variable = g.variables[index];
            bool options = a["value"] != null || a["shown"] != null || a["exposed"] != null;
            if (a["name"] != null)
            {
                var result = LogicGraphEdits.RenameVariable(g,id,LogicString(a,"name"));
                if (!result.ok || !options) return result;
            }
            else if (!options) throw new ArgumentException("Supply name, value, shown or exposed.");
            return LogicGraphEdits.SetVariableOptions(g,id,
                a["value"] == null ? variable.initial : LogicValueFrom(a,variable.type),
                LogicFlag(a,"shown",variable.shown), LogicFlag(a,"exposed",variable.exposed));
        });
    }
}
