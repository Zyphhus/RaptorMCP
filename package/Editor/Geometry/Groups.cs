using System;
using System.Linq;
using Newtonsoft.Json.Linq;
using Raptor.Components;
using Raptor.EditorTools;
using UnityEditor;
using UnityEngine;

namespace RaptorMcp
{
    internal static partial class Bridge
    {
        static void RegisterGroups()
        {
            Add("group_create","Create a named RAPTOR group from members (2..64 distinct sibling block or group IDs/paths) and name. Uses hierarchy order and the first member's slot. Returns target group ID.",true,CreateGroup);
            Add("group_inspect","Read a RAPTOR group's target, model, parent, operation and direct members in hierarchy order.",false,a=>GroupReport(RequireGroup(a)));
            Add("group_ungroup","Remove an ordinary additive RAPTOR group by target group ID. Promote 1..64 sibling blocks or groups at its slot, preserving world transforms.",true,Ungroup);
        }

        static RaptorGroup RequireGroup(JObject a)
        {
            var group=Target(a).GetComponent<RaptorGroup>();
            if(!group)throw new ArgumentException("Target the group itself.");
            return group;
        }

        static object GroupReport(RaptorGroup group)
        {
            var t=group.transform;
            var model=t.GetComponentInParent<RaptorModel>(true);
            return new {target=Id(group.gameObject),name=group.name,model=model?Id(model.gameObject):null,
                parent=t.parent?Id(t.parent.gameObject):null,operation=group.operation.ToString(),group.inverted,
                members=t.Cast<Transform>().Select(c=>Id(c.gameObject)).ToArray()};
        }

        static void RequireGroupEditable(Transform t)
        {
            if(!t.gameObject.activeInHierarchy || PrefabUtility.IsPartOfPrefabInstance(t) ||
                (t.gameObject.hideFlags&HideFlags.NotEditable)!=0 ||
                t.GetComponents<Component>().Any(c=>!c || (c.hideFlags&HideFlags.NotEditable)!=0))
                throw new ArgumentException("Choose active, editable objects outside prefab instances.");
        }

        static RaptorModel GroupOwner(Transform[] items)
        {
            var parent=items[0].parent;
            if(!parent || items.Distinct().Count()!=items.Length || items.Any(t=>t.parent!=parent))
                throw new ArgumentException("Choose distinct sibling blocks or groups.");
            var model=parent.GetComponentInParent<RaptorModel>(true);
            if(!model || model.geometryKind!=RaptorGeometryKind.Mesh)
                throw new ArgumentException("Expected one RAPTOR mesh model.");
            for(var t=parent;t;t=t.parent)
            {
                RequireGroupEditable(t);
                if(t==model.transform)break;
                if(!t.GetComponent<RaptorGroup>())throw new ArgumentException("Unexpected group parent.");
            }
            foreach(var item in items)
            foreach(var t in item.GetComponentsInChildren<Transform>(true))
            {
                RequireGroupEditable(t);
                var block=t.GetComponent<RaptorMesh>();
                if(t.GetComponent<RaptorModel>() || (!block && !t.GetComponent<RaptorGroup>()) ||
                   (block && !string.IsNullOrEmpty(block.InstanceGroup)))
                    throw new ArgumentException("Expected unlinked mesh blocks or groups without unrelated children.");
            }
            return model;
        }

        static void MoveGroupItems(Transform[] items,Transform parent,int slot)
        {
            for(int i=0;i<items.Length;i++)
            {
                var t=items[i];
                var before=t.localToWorldMatrix;
                t.SetParent(parent,true);
                t.SetSiblingIndex(slot+i);
                var after=t.localToWorldMatrix;
                if(t.parent!=parent || Enumerable.Range(0,16).Any(j=>!(Mathf.Abs(before[j]-after[j])<=.0001f)))
                    throw new InvalidOperationException("Cannot preserve world transforms. Check scaling and rotation.");
            }
        }

        static object CreateGroup(JObject a)
        {
            string name=a.Value<string>("name")?.Trim();
            if(string.IsNullOrEmpty(name)||name.Length>80||name.Contains("/")||name.Any(char.IsControl))
                throw new ArgumentException("Use a 1..80 character name without slashes or controls.");
            if(a["members"] is not JArray ids || ids.Count<2 || ids.Count>64 || ids.Any(x=>x.Type!=JTokenType.String))
                throw new ArgumentException("Choose 2..64 member IDs or paths.");
            var items=ids.Select(x=>Target(new JObject{["target"]=x}).transform).OrderBy(t=>t.GetSiblingIndex()).ToArray();
            var model=GroupOwner(items);
            var parent=items[0].parent;
            if(parent.Cast<Transform>().Any(c=>c.name==name))throw new ArgumentException("Sibling name already in use.");
            var bounds=MeasurementBounds(items[0].gameObject,out _);
            foreach(var item in items.Skip(1))bounds.Encapsulate(MeasurementBounds(item.gameObject,out _));
            int slot=items[0].GetSiblingIndex();
            Undo.RegisterFullObjectHierarchyUndo(model.gameObject,"Group RAPTOR blocks");
            var go=new GameObject(name);
            go.transform.SetParent(parent,false);
            go.transform.position=bounds.center;
            var group=go.AddComponent<RaptorGroup>();
            Undo.RegisterCreatedObjectUndo(go,"Group RAPTOR blocks");
            MoveGroupItems(items,go.transform,0);
            go.transform.SetSiblingIndex(slot);
            RaptorModelEditor.Rebuild(model);
            return GroupReport(group);
        }

        static object Ungroup(JObject a)
        {
            var group=RequireGroup(a);
            var t=group.transform;
            RequireGroupEditable(t);
            if(group.inverted || group.operation!=BrushOperation.Additive || t.GetComponents<Component>().Length!=2 ||
               t.childCount<1 || t.childCount>64)
                throw new ArgumentException("Choose a plain additive group with 1..64 members and no other components.");
            var items=t.Cast<Transform>().ToArray();
            var model=GroupOwner(items);
            var parent=t.parent;
            if(!parent || (parent!=model.transform && !parent.GetComponent<RaptorGroup>()))
                throw new ArgumentException("Unexpected group parent.");
            Undo.RegisterFullObjectHierarchyUndo(model.gameObject,"Ungroup RAPTOR blocks");
            MoveGroupItems(items,parent,t.GetSiblingIndex());
            Undo.DestroyObjectImmediate(group.gameObject);
            RaptorModelEditor.Rebuild(model);
            return new {model=Id(model.gameObject),parent=Id(parent.gameObject),members=items.Select(c=>Id(c.gameObject)).ToArray()};
        }
    }
}
