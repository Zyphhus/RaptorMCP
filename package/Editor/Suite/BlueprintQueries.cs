using System;
using System.Linq;
using Newtonsoft.Json.Linq;
using RaptorLogic;
using RaptorLogic.Models.Blueprints;
using UnityEditor;
using static RaptorMcp.LogicReader;

namespace RaptorMcp
{
    internal static partial class Bridge
    {
        static void RegisterBlueprints()
        {
            Add("blueprint_catalog", "List RAPTOR Logic blueprint assets and active-scene copy counts. Optional search by title or path, offset and limit (1..100).", false, BlueprintCatalog);
            Add("blueprint_inspect", "Read one RAPTOR Logic blueprint asset by guid from blueprint_catalog. Optional offset and limit (1..100) apply to each graph list.", false, BlueprintInspect);
            Add("blueprint_instances", "Classify active-scene Logic objects, including inactive objects, as Linked, Modified, Missing or OneOff. behind flags stale linked copies. Optional guid filter, logicId or target, offset and limit.", false, BlueprintInstances);
        }

        static string BlueprintGuidArg(JObject a)
        {
            var guid = (string)a["guid"];
            if (!Guid.TryParseExact(guid, "N", out var id)) throw new ArgumentException("Use the 32-digit asset guid from blueprint_catalog.");
            return id.ToString("N");
        }

        static RaptorLogicBlueprint LoadBlueprint(string guid)
        {
            if (!Guid.TryParseExact(guid,"N",out _)) return null;
            var path = AssetDatabase.GUIDToAssetPath(guid);
            return string.IsNullOrEmpty(path) ? null : AssetDatabase.LoadAssetAtPath<RaptorLogicBlueprint>(path);
        }

        static object BlueprintCatalog(JObject a)
        {
            var copies = Owners().Cast<RaptorLogicObject>().Where(o=>!string.IsNullOrEmpty(o.BlueprintGuid))
                .ToLookup(o=>o.BlueprintGuid, StringComparer.OrdinalIgnoreCase);
            string search = (string)a["search"] ?? "";
            var assets = AssetDatabase.FindAssets("t:RaptorLogicBlueprint")
                .Distinct().Select(guid=>new {guid, asset=LoadBlueprint(guid), path=AssetDatabase.GUIDToAssetPath(guid)})
                .Where(x=>x.asset && (x.path+" "+x.asset.title).IndexOf(search,StringComparison.OrdinalIgnoreCase)>=0)
                .OrderBy(x=>x.path,StringComparer.Ordinal)
                .Select(x=>new { x.guid, x.path, x.asset.title, x.asset.isBrain, x.asset.formatVersion,
                    instances=copies[x.guid].Count(), nodes=Rows(x.asset.graph,"nodes").Count(), wires=Rows(x.asset.graph,"wires").Count() });
            return LogicPage(a,assets);
        }

        static object BlueprintInspect(JObject a)
        {
            var guid=BlueprintGuidArg(a);
            var asset=LoadBlueprint(guid);
            if (!asset) throw new ArgumentException("No RAPTOR Logic blueprint found for that guid.");
            var graph=asset.graph;
            if (graph==null) throw new InvalidOperationException("The blueprint has no graph.");
            return new {
                guid, path=AssetDatabase.GetAssetPath(asset), asset.title, asset.description, asset.formatVersion, asset.isBrain,
                capabilities=LogicPage(a,Rows(asset,"capabilities").Select(c=>Text(c,"kind"))),
                nodes=LogicPage(a,Rows(graph,"nodes").Select(n=>new {
                    id=Text(n,"id"),kind=Text(n,"kind"),target=Text(n,"target"),
                    inlinePins=Rows(n,"inline").Select(v=>Text(v,"pin")).ToArray()
                })),
                wires=LogicPage(a,Rows(graph,"wires").Select(w=>new {
                    id=Text(w,"id"),fromNode=Text(w,"fromNode"),fromPin=Text(w,"fromPin"),
                    toNode=Text(w,"toNode"),toPin=Text(w,"toPin")
                })),
                comments=LogicPage(a,Rows(graph,"comments").Select(c=>new { id=Text(c,"id"), text=Text(c,"text") })),
                variables=LogicPage(a,Rows(graph,"variables").Cast<LogicVariableDecl>().Select(v=>new {
                    v.id,v.name,type=v.type.ToString(),scope=v.scope.ToString(),v.shown,v.exposed,initial=LogicValueInfo(v.initial)
                })),
                timers=LogicPage(a,Rows(graph,"timers").Select(t=>new {
                    id=Text(t,"id"),name=Text(t,"name"),length=Read(t,"length"),direction=Text(t,"direction")
                }))
            };
        }

        static object BlueprintInstances(JObject a)
        {
            var owners=Owners();
            if (a["target"]!=null || a["logicId"]!=null) owners=new[]{LogicOwner(a,owners)};
            string guid=a["guid"]==null ? null : BlueprintGuidArg(a);
            var matches=owners.Cast<RaptorLogicObject>().Where(o=>guid==null ||
                string.Equals(o.BlueprintGuid,guid,StringComparison.OrdinalIgnoreCase));
            return LogicPage(a,matches.Select(o=>{
                bool bound=!string.IsNullOrEmpty(o.BlueprintGuid);
                var asset=bound ? LoadBlueprint(o.BlueprintGuid) : null;
                bool loaded=asset!=null;
                ulong current=loaded ? LogicBlueprintLink.Capture(o.graph,o.capabilities,o.IsBrain) : 0UL;
                ulong source=loaded ? LogicBlueprintLink.Capture(asset.graph,asset.capabilities,asset.isBrain) : 0UL;
                var state=LogicBlueprintLink.Classify(bound,loaded,current,source,o.BlueprintSyncHash);
                return new {
                    target=Id(o.gameObject),o.name,logicId=o.LogicId,guid=o.BlueprintGuid,
                    title=loaded ? asset.title : null,state=state.ToString(),
                    behind=LogicBlueprintLink.IsBehind(bound,loaded,current,source,o.BlueprintSyncHash)
                };
            }));
        }
    }
}
