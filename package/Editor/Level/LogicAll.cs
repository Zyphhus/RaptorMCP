using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Newtonsoft.Json.Linq;
using Raptor.Logic;
using RaptorLogic;
using RaptorLogic.Models.Blueprints;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RaptorMcp
{
    internal static partial class Bridge
    {
        static void RegisterLogicAll()
        {
            Add("blueprint_place","Create a new linked Logic instance by guid at world position. Optional name. Copies portable Logic and capabilities, not meshes or external host components.",true,PlacePortableBlueprint);
            Add("logic_capability_catalog","Search capability kinds, placement, prerequisites, typed scalar properties, ranges and choices. Optional kind, search, offset and limit.",false,CapabilityCatalog);
            Add("logic_capabilities","Inspect all capability values, defaults and exposed per-object variable overrides by target or logicId.",false,a=>CapabilityReport(LogicResolveGraph(a)));
            Add("logic_capability_create","Create an empty gameplay owner with one capability by kind and world position. Optional name. Native adapter restrictions apply. Does not supply missing host components.",true,a=>InstallCapability(a,true));
            Add("logic_capability_add","Install kind through native RAPTOR on an existing unlinked non-brain owner by target or logicId. Native adapter restrictions apply.",true,a=>InstallCapability(a,false));
            Add("logic_capability_edit","Change one scalar property of an unlinked owner by target or logicId, capability kind and pin ID. Supply typed value or clear:true to restore the default.",true,a=>EditLogicProperty(a,false));
            Add("logic_exposed_edit","Override one exposed Object-scope variable per instance, including linked copies. Supply target or logicId, variable record ID and typed value or clear:true. Leaves the source graph unchanged.",true,a=>EditLogicProperty(a,true));
        }

        static void KeepFreshContainerIds(GameObject container)
        {
            // RAPTOR's creation watcher walks each newly registered hierarchy. If
            // both a container and its child are new, that visits the same Logic
            // owner twice. Ignore the wrapper event only, preserving the child's
            // normal duplicate check and the project's existing policy.
            var previous=RaptorLogicIdPolicy.KeepIds;
            Func<GameObject,bool> scoped=go=>go==container || (previous?.Invoke(go)??false);
            RaptorLogicIdPolicy.KeepIds=scoped;
            void Release(ref ObjectChangeEventStream stream)
            {
                if(RaptorLogicIdPolicy.KeepIds==scoped)RaptorLogicIdPolicy.KeepIds=previous;
                ObjectChangeEvents.changesPublished-=Release;
            }
            ObjectChangeEvents.changesPublished+=Release;
        }

        static RaptorLogicObject FreshGameplayOwner(JObject a,string fallback,bool brain)
        {
            var pos=Vec(a,"position",Vector3.zero);
            if(a["position"]==null)throw new ArgumentException("Supply position.");
            CheckPatternPoint(pos);
            string name=(a["name"]==null ? fallback : LogicString(a,"name")).Trim();
            if(string.IsNullOrEmpty(name)||name.Length>128||name.Contains("/"))
                throw new ArgumentException("Provide a short name without slashes.");
            var scene=SceneManager.GetActiveScene();
            bool hadContainer=scene.GetRootGameObjects().Any(root=>root.name=="RAPTOR Logic");
            var parent=LogicPlacement.ResolveContainer(null,scene);
            if(!parent || parent.gameObject.scene!=scene || !parent.gameObject.activeInHierarchy ||
                (parent.gameObject.hideFlags & HideFlags.NotEditable)!=0 || PrefabUtility.IsPartOfPrefabInstance(parent))
                throw new InvalidOperationException("No editable active-scene gameplay container.");
            if(!hadContainer)KeepFreshContainerIds(parent.gameObject);
            var go=new GameObject(GameObjectUtility.GetUniqueNameForSibling(parent,name));
            Undo.RegisterCreatedObjectUndo(go,"Place RAPTOR Logic");
            Undo.SetTransformParent(go.transform,parent,"Place RAPTOR Logic");
            go.transform.position=pos;
            var owner=Undo.AddComponent<RaptorLogicObject>(go);
            Undo.RecordObject(owner,"Initialize RAPTOR Logic");
            owner.AssignLogicId(LogicIds.MintLogicId());
            owner.SetBrain(brain);
            LogicDirty(owner);
            return owner;
        }

        static object PlacePortableBlueprint(JObject a)
        {
            var guid=BlueprintGuidArg(a);
            var bp=LoadBlueprint(guid);
            if(!bp||bp.formatVersion!=RaptorLogicBlueprint.FormatVersion||bp.graph==null)
                throw new ArgumentException("Choose a current RAPTOR blueprint.");
            CheckPortableReferences(bp.graph,bp.capabilities);
            var owner=FreshGameplayOwner(a,string.IsNullOrWhiteSpace(bp.title)?bp.name:bp.title,bp.isBrain);
            return ApplyLogicBlueprint(new JObject{["target"]=Id(owner.gameObject),["guid"]=guid});
        }

        static object CapabilityCatalog(JObject a)
        {
            string search=(string)a["search"]??"",kind=(string)a["kind"];
            return LogicPage(a,LogicCatalog.Capabilities
                .Where(c=>(kind==null||c.id==kind)&&(c.id+" "+c.title+" "+c.system).IndexOf(search,StringComparison.OrdinalIgnoreCase)>=0)
                .OrderBy(c=>c.id,StringComparer.Ordinal)
                .Select(c=>new {kind=c.id,c.title,c.system,c.module,c.requires,placement=c.placement.ToString(),
                    properties=(c.properties??Array.Empty<LogicPortDesc>()).Select(p=>new {
                        pin=p.id,p.label,type=p.type.ToString(),p.choices,p.unit,p.step,p.capability,
                        min=double.IsFinite(p.min)?(double?)p.min:null,max=double.IsFinite(p.max)?(double?)p.max:null,
                        defaultValue=LogicValueInfo(p.def)
                    }).ToArray()}));
        }

        static object CapabilityReport(RaptorLogicObject o)
        {
            return new {target=Id(o.gameObject),logicId=o.LogicId,brain=o.IsBrain,blueprint=o.BlueprintGuid,
                capabilities=o.capabilities.Select(c=>{
                    bool known=LogicCatalog.TryGetCapability(c.kind,out var d);
                    return new {c.kind,known,properties=(d?.properties??Array.Empty<LogicPortDesc>()).Select(p=>
                        new {pin=p.id,type=p.type.ToString(),current=LogicValueInfo(LogicProperties.Get(c.props,p)),
                            defaultValue=LogicValueInfo(p.def),overridden=LogicProperties.TryGet(c.props,p.id,out _) }).ToArray(),
                        stored=c.props?.Select(p=>new {p.port,value=LogicValueInfo(p.value)}).ToArray()};
                }).ToArray(),
                exposed=o.graph.variables.Where(v=>v.exposed && v.scope==VarScope.Object).Select(v=>{
                    bool overridden=LogicProperties.TryGet(o.properties,v.id,out var current);
                    return new {record=v.id,v.name,type=v.type.ToString(),overridden,current=LogicValueInfo(overridden?current:v.initial)};
                }).ToArray()};
        }

        static RaptorLogicObject CapabilityOwner(JObject a,bool exposed)
        {
            var owner=LogicResolveGraph(a);
            if(!exposed && (owner.IsBrain || !string.IsNullOrEmpty(owner.BlueprintGuid)))
                throw new InvalidOperationException("Choose an unlinked, non-brain owner.");
            if(owner.gameObject.scene!=SceneManager.GetActiveScene() || EditorUtility.IsPersistent(owner) ||
                (owner.hideFlags & HideFlags.NotEditable)!=0 || PrefabUtility.IsPartOfImmutablePrefab(owner))
                throw new InvalidOperationException("Protected Logic owner.");
            for(var t=owner.transform;t;t=t.parent)
                if((t.gameObject.hideFlags & HideFlags.NotEditable)!=0)throw new InvalidOperationException("Protected hierarchy.");
            LogicRequireObject(owner.LogicId);
            return owner;
        }

        static object InstallCapability(JObject a,bool create)
        {
            string kind=LogicString(a,"kind");
            if(!LogicCatalog.TryGetCapability(kind,out var d))throw new ArgumentException("Unknown capability.");
            var o=create?FreshGameplayOwner(a,d.title??kind,false):CapabilityOwner(a,false);
            if(o.HasCapability(kind))throw new ArgumentException("Capability already installed.");
            // Internal native adapter hook. Bind only this signature and preserve its refusal message.
            var add=typeof(LogicPlacement).GetMethod("AddCapability",BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public,
                null,new[]{typeof(GameObject),typeof(string),typeof(string).MakeByRefType()},null);
            if(add?.ReturnType!=typeof(bool))throw new InvalidOperationException("No compatible native capability editor.");
            object[] args={o.gameObject,kind,null};
            if(!(bool)add.Invoke(null,args) || !o || !o.HasCapability(kind))
                throw new InvalidOperationException(args[2] as string??"RAPTOR could not install the capability on that owner.");
            LogicDirty(o);
            return CapabilityReport(o);
        }

        static object EditLogicProperty(JObject a,bool exposed)
        {
            var o=CapabilityOwner(a,exposed);
            bool clear=LevelFlag(a,"clear");
            if(clear==(a["value"]!=null))throw new ArgumentException("Supply value or clear:true.");
            List<LogicPropertyValue> props;
            LogicType type;
            string key;
            LogicPortDesc p=null;
            if(exposed)
            {
                key=LogicString(a,"record");
                var vars=o.graph.variables.Where(v=>v.id==key && v.exposed && v.scope==VarScope.Object).ToArray();
                if(vars.Length!=1)throw new ArgumentException("Expected one exposed per-object variable.");
                type=vars[0].type;
                props=o.properties;
            }
            else
            {
                string kind=LogicString(a,"kind");
                key=LogicString(a,"pin");
                var cap=o.capabilities.SingleOrDefault(c=>c.kind==kind);
                if(cap==null || !LogicCatalog.TryGetCapability(kind,out var d))throw new ArgumentException("Capability missing.");
                p=d.properties?.SingleOrDefault(x=>x.id==key);
                if(p==null||p.repeats)throw new ArgumentException("Choose a scalar capability property.");
                props=cap.props;
                type=p.type;
            }
            if(props==null||props.Count(x=>x.port==key)>1)throw new ArgumentException("Malformed property data.");
            LogicValue value=default;
            if(!clear)
            {
                value=LogicValueFrom(a,type);
                if(type==LogicType.Number && (!float.IsFinite((float)value.number) || (p!=null && (value.number<p.min||value.number>p.max))))
                    throw new ArgumentException("Number outside property range.");
                if(type==LogicType.Chip && p?.choices?.Length>0 && !p.AcceptsChoice(value.text))
                    throw new ArgumentException("Invalid choice.");
                if(type==LogicType.Object && !string.IsNullOrEmpty(p?.capability) && value.text!=LogicValue.NobodyToken)
                {
                    var dest=value.text==LogicValue.ThisToken?o:LogicResolveGraph(new JObject{["logicId"]=value.text});
                    if(!dest.HasCapability(p.capability))throw new ArgumentException("Object lacks required capability.");
                }
            }
            Undo.RegisterCompleteObjectUndo(o,"Edit RAPTOR Logic properties");
            if(clear)LogicProperties.Clear(props,key);
            else LogicProperties.Set(props,key,value);
            LogicDirty(o);
            return CapabilityReport(o);
        }
    }
}
