using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;
using RaptorLogic;
using RaptorLogic.Models.Blueprints;
using UnityEditor;
using UnityEngine;

namespace RaptorMcp
{
    internal static partial class Bridge
    {
        static void RegisterBlueprintWrites()
        {
            Add("blueprint_create","Export standalone Logic by target or logicId into a new .asset under an existing Assets folder. Use simple names. Leaves the source unlinked. Native self references become portable. External scene references are rejected. File creation persists outside Undo and cannot be batched.",true,CreateLogicBlueprint);
            Add("blueprint_apply","Copy a current blueprint by guid to a completely empty standalone owner by target or logicId. Brain type must match. Links the new copy, preserving its Logic ID. Does not replace existing content.",true,ApplyLogicBlueprint);
        }

        static RaptorLogicObject StandaloneBlueprintOwner(JObject args)
        {
            var owner=LogicResolveGraph(args);
            if(!string.IsNullOrEmpty(owner.BlueprintGuid) || EditorUtility.IsPersistent(owner))
                throw new ArgumentException("Choose an unlinked scene Logic owner.");
            LogicRequireObject(owner.LogicId);
            return owner;
        }

        static void CheckPortableReferences(LogicGraphData graph,List<LogicCapabilityRecord> caps)
        {
            void Check(LogicValue v)
            {
                if(v.type==LogicType.Object && LogicIds.IsLogicId(v.text))
                    throw new ArgumentException("Remove direct scene object references before reusing this graph.");
            }
            foreach(var node in graph.nodes)
            {
                if(LogicCatalog.TryGet(node.kind,out var kind) && kind.target==LogicTargetKind.Object && LogicIds.IsLogicId(node.target))
                    throw new ArgumentException("Replace direct object targets with portable references.");
                foreach(var pin in node.inline)Check(pin.value);
            }
            foreach(var wire in graph.wires)if(wire.hasParam)Check(wire.param);
            foreach(var variable in graph.variables)Check(variable.initial);
            if(caps!=null)foreach(var cap in caps)if(cap.props!=null)foreach(var property in cap.props)Check(property.value);
        }

        static string NewLogicBlueprintPath(JObject args)
        {
            var path=LogicString(args,"path");
            var parts=path.Split('/');
            if(path.Length>220 || parts.Length<2 || parts[0]!="Assets" || !path.EndsWith(".asset",StringComparison.Ordinal))
                throw new ArgumentException("Supply a new Assets/.../Name.asset path.");
            string folder="Assets";
            for(int i=1;i<parts.Length;i++)
            {
                bool file=i==parts.Length-1;
                string stem=file?Path.GetFileNameWithoutExtension(parts[i]):parts[i];
                if(!Regex.IsMatch(stem,@"\A[A-Za-z0-9_-][A-Za-z0-9 _-]{0,95}\z") || stem!=stem.Trim() ||
                    Regex.IsMatch(stem,@"\A(CON|PRN|AUX|NUL|COM[0-9]|LPT[0-9])\z",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant))
                    throw new ArgumentException("Use simple letters, numbers, spaces, hyphens or underscores in each path segment.");
                if(!file)
                {
                    folder+="/"+parts[i];
                    if(!AssetDatabase.IsValidFolder(folder)||(File.GetAttributes(folder)&FileAttributes.ReparsePoint)!=0)
                        throw new ArgumentException("Choose an existing, non-linked Assets directory.");
                }
            }
            if(File.Exists(path)||Directory.Exists(path)||File.Exists(path+".meta")||
                AssetDatabase.GenerateUniqueAssetPath(path)!=path)
                throw new InvalidOperationException("Asset path is occupied. Choose another name.");
            return path;
        }

        static object CreateLogicBlueprint(JObject args)
        {
            var owner=StandaloneBlueprintOwner(args);
            var graph=LogicBlueprintLink.Portable(owner.graph,owner.LogicId);
            var caps=owner.IsBrain?new List<LogicCapabilityRecord>():LogicBlueprintLink.CloneCapabilities(owner.capabilities,owner.LogicId);
            CheckPortableReferences(graph,caps);
            var path=NewLogicBlueprintPath(args);
            var asset=ScriptableObject.CreateInstance<RaptorLogicBlueprint>();
            try
            {
                asset.title=asset.name=Path.GetFileNameWithoutExtension(path);
                asset.isBrain=owner.IsBrain;
                asset.graph=graph;
                asset.capabilities=caps;
                AssetDatabase.CreateAsset(asset,path);
                var guid=AssetDatabase.AssetPathToGUID(path);
                if(string.IsNullOrEmpty(guid) || LoadBlueprint(guid)!=asset)
                    throw new InvalidOperationException("Cannot verify saved blueprint. Inspect "+path+" before retrying.");
                return new {guid,path,asset.title,asset.isBrain,nodes=graph.nodes.Count,wires=graph.wires.Count};
            }
            finally
            {
                if(asset && !EditorUtility.IsPersistent(asset))UnityEngine.Object.DestroyImmediate(asset);
            }
        }

        static object ApplyLogicBlueprint(JObject args)
        {
            var owner=StandaloneBlueprintOwner(args);
            var guid=BlueprintGuidArg(args);
            var bp=LoadBlueprint(guid);
            if(!bp||bp.formatVersion!=RaptorLogicBlueprint.FormatVersion||bp.graph==null||bp.isBrain!=owner.IsBrain)
                throw new ArgumentException("Choose a current blueprint matching the owner's brain type.");
            if(((owner.hideFlags|owner.gameObject.hideFlags)&HideFlags.NotEditable)!=0 || PrefabUtility.IsPartOfImmutablePrefab(owner))
                throw new InvalidOperationException("Protected Logic owner.");
            var g=owner.graph;
            if(g.nodes.Any()||g.wires.Any()||g.timers.Any()||g.variables.Any()||g.comments.Any()||
               owner.capabilities?.Count>0||owner.properties?.Count>0)
                throw new InvalidOperationException("Target must have no graph records, capabilities or properties.");
            CheckPortableReferences(bp.graph,bp.capabilities);
            var copy=bp.graph.Clone();
            var caps=LogicBlueprintLink.CloneCapabilities(bp.capabilities);
            var hash=LogicBlueprintLink.Capture(bp.graph,bp.capabilities,bp.isBrain);
            if(LogicBlueprintLink.Capture(copy,caps,bp.isBrain)!=hash)
                throw new InvalidOperationException("Blueprint cannot be copied losslessly.");
            Undo.RegisterCompleteObjectUndo(owner,"Apply RAPTOR Logic blueprint");
            owner.graph=copy;
            owner.capabilities=caps;
            owner.SetBlueprintLink(guid,hash);
            LogicDirty(owner);
            return new {guid,logicId=owner.LogicId,target=Id(owner.gameObject),nodes=copy.nodes.Count,wires=copy.wires.Count};
        }
    }
}
