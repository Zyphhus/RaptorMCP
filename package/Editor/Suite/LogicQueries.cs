using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
using static RaptorMcp.LogicReader;

namespace RaptorMcp
{
    internal static partial class Bridge
    {
        // Unity Undo serializes absent string fields as empty strings.
        static string OptionalLogicText(object item,string field)
        {
            var value=Text(item,field);
            return string.IsNullOrEmpty(value)?null:value;
        }

        static partial void RegisterLogic()
        {
            Add("logic_catalog", "Inspect optional Logic node types, including input/output port IDs. Optional kind (exact), search (substring), ports bool, offset and limit (1-100).", false, LogicCatalogQuery);
            Add("logic_list", "List active-scene RAPTOR Logic owners, including inactive objects, stable Logic IDs and graph counts. Optional offset and limit (1-100).", false, LogicList);
            Add("logic_inspect", "Read graph nodes, links, comments, variables and timers for one logicId or target. Optional offset and limit (1-100) page each list independently.", false, LogicInspect);
            Add("logic_validate", "Run RAPTOR graph validation and ID checks against active scene only. Optional logicId or target filter, offset and limit (1-100) for issues.", false, LogicValidate);
        }

        static object LogicPage<T>(JObject args, IEnumerable<T> source)
        {
            var offset = args.Value<int?>("offset") ?? 0;
            int limit = args.Value<int?>("limit") ?? 30;
            if (offset < 0 || limit < 1 || limit > 100)
                throw new ArgumentException("Use offset >= 0 and limit between 1 and 100.");
            var data = source.ToArray();
            return new { total = data.Length, offset, items = data.Skip(offset).Take(limit).ToArray() };
        }

        static object LogicCatalogQuery(JObject a)
        {
            if (!Available) return new { available = false };
            var kind = a.Value<string>("kind");
            var search = a.Value<string>("search") ?? "";
            bool ports = a.Value<bool?>("ports") ?? (kind != null);
            var query = Kinds()
                .Where(k => kind == null || kind == Text(k,"id"))
                .Where(k => (Text(k,"id")+" "+Text(k,"shortTitle")+" "+Text(k,"category"))
                    .IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0)
                .OrderBy(k => Text(k,"id"),StringComparer.Ordinal);
            return new { available = true, kinds = LogicPage(a,query.Select(k => new
            {
                id = Text(k,"id"), title = Text(k,"shortTitle"), category = Text(k,"category"),
                shape = Text(k,"shape"), help = ports ? Text(k,"help") : null,
                ports = ports ? Rows(k,"ports").Select(p => new
                {
                    id = Text(p,"id"), label = Text(p,"label"), direction = Text(p,"dir"),
                    type = Text(p,"type"), optional = Read(p,"optional")
                }).ToArray() : null
            })) };
        }

        static object LogicSummary(Component c)
        {
            var graph = Read(c,"graph");
            return new { target = Id(c.gameObject), name = c.gameObject.name, displayName = OptionalLogicText(c,"DisplayName"),
                logicId = Text(c,"LogicId"), brain = Read(c,"IsBrain"), blueprint = OptionalLogicText(c,"BlueprintGuid"),
                capabilities = Rows(c,"capabilities").Select(r => Text(r,"kind")).ToArray(),
                nodes = Rows(graph,"nodes").Count(), wires = Rows(graph,"wires").Count() };
        }

        static object LogicList(JObject a)
        {
            if (!Available) return new { available = false };
            return new { available = true, graphs = LogicPage(a,Owners().Select(LogicSummary)) };
        }

        static Component LogicOwner(JObject a, Component[] owners)
        {
            if ((a["target"] == null) == (a["logicId"] == null))
                throw new ArgumentException("Use exactly one of target and logicId.");
            var target = a["target"] == null ? null : Target(a);
            string id = a.Value<string>("logicId");
            var matches = owners.Where(c => target ? c.gameObject == target : Text(c,"LogicId") == id).ToArray();
            if (matches.Length != 1) throw new ArgumentException("Expected one active-scene Logic owner. Check logic_list.");
            return matches[0];
        }

        static object LogicInspect(JObject a)
        {
            var owner = LogicOwner(a,Owners());
            var g = Read(owner,"graph");
            return new
            {
                owner = LogicSummary(owner), version = Read(g,"version"),
                nodes = LogicPage(a,Rows(g,"nodes").Select(n => new
                {
                    id = Text(n,"id"), kind = Text(n,"kind"), target = OptionalLogicText(n,"target"),
                    arity = Read(n,"arity"), inlinePins = Rows(n,"inline").Select(v=>Text(v,"pin")).ToArray()
                })),
                wires = LogicPage(a,Rows(g,"wires").Select(w => new
                {
                    id = Text(w,"id"), fromNode = Text(w,"fromNode"), fromPin = Text(w,"fromPin"),
                    toNode = Text(w,"toNode"), toPin = Text(w,"toPin"),
                    delay = Read(w,"delay"), timesToFire = Read(w,"timesToFire")
                })),
                comments = LogicPage(a,Rows(g,"comments").Cast<RaptorLogic.LogicCommentRecord>().Select(c => new
                { c.id, c.text, c.rect.x, c.rect.y, c.rect.width, c.rect.height })),
                variables = LogicPage(a,Rows(g,"variables").Cast<RaptorLogic.LogicVariableDecl>().Select(v => new
                { v.id, v.name, type = v.type.ToString(), scope = v.scope.ToString(), v.shown, v.exposed, initial = LogicValueInfo(v.initial) })),
                timers = LogicPage(a,Rows(g,"timers").Select(t => new
                { id = Text(t,"id"), name = Text(t,"name"), length = Read(t,"length"), direction = Text(t,"direction") }))
            };
        }

        static object LogicValidate(JObject a)
        {
            var owners = Owners();
            var targets = a["target"] == null && a["logicId"] == null ? owners : new[] {LogicOwner(a,owners)};
            var ids = new HashSet<string>(StringComparer.Ordinal);
            var duplicate = new HashSet<string>(StringComparer.Ordinal);
            foreach (var owner in owners)
            {
                string id = Text(owner,"LogicId");
                if (!string.IsNullOrWhiteSpace(id) && !ids.Add(id)) duplicate.Add(id);
            }
            var issues = new List<object>();
            foreach (var owner in targets)
            {
                string logicId = Text(owner,"LogicId"), target = Id(owner.gameObject);
                if (string.IsNullOrWhiteSpace(logicId) || duplicate.Contains(logicId))
                    issues.Add(new { logicId, target, severity = "Error", message = "Missing or duplicate Logic ID." });
                foreach (var issue in LogicReader.Validate(owner,ids))
                    issues.Add(new { logicId, target, severity = Text(issue,"severity"), message = Text(issue,"message"),
                        nodeId = Text(issue,"nodeId"), wireId = Text(issue,"wireId") });
            }
            return new { checkedOwners = targets.Length, activeSceneOnly = true, issues = LogicPage(a,issues) };
        }
    }
}

