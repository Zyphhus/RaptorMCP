using System;
using System.Linq;
using Newtonsoft.Json.Linq;
using Raptor.Components;
using Raptor.EditorTools;
using Raptor.EditorTools.MeshPort;
using UnityEditor;
using UnityEngine;

namespace RaptorMcp
{
    internal static partial class Bridge
    {
        static void RegisterLinks()
        {
            Add("block_links","Inspect native instance membership of target block within its outermost RAPTOR model. An empty group has no members.",false,a=>LinkInfo(GeoBlock(a,false)));
            Add("block_linked_copy","Create a linked sibling of a standalone target block. Optional name, revision and world position or delta (default 1m right). Native RAPTOR syncs geometry. Make unique before MCP mesh edits.",true,LinkCopy);
            Add("block_make_unique","Detach target block from native linked instances. For a pair, releases both blocks to avoid orphan links. Optional revision guard.",true,LinkDetach);
        }

        static RaptorModel LinkRoot(RaptorMesh block)
        {
            // RAPTOR scopes instance synchronization to the outermost source root.
            var root=block.GetComponentsInParent<RaptorModel>(true).LastOrDefault();
            if(!root)throw new ArgumentException("Block has no owning model.");
            return root;
        }

        static RaptorMesh[] LinkMembers(RaptorMesh block) =>
            string.IsNullOrEmpty(block.InstanceGroup)?Array.Empty<RaptorMesh>():
                LinkRoot(block).GetComponentsInChildren<RaptorMesh>(true)
                    .Where(b=>b.InstanceGroup==block.InstanceGroup).ToArray();

        static object LinkInfo(RaptorMesh block)
        {
            var members=LinkMembers(block);
            return new {target=Id(block.gameObject),root=Id(LinkRoot(block).gameObject),
                revision=block.Revision,group=members.Length==0?null:block.InstanceGroup,linked=members.Length>1,count=members.Length,
                members=members.Select(b=>new {target=Id(b.gameObject),name=b.name,position=V(b.transform.position)}).ToArray()};
        }

        static RaptorModel LinkWritable(RaptorMesh block)
        {
            var model=GeoModel(new JObject{["target"]=Id(block.gameObject)});
            if(model!=LinkRoot(block) || !block.isActiveAndEnabled || PrefabUtility.IsPartOfPrefabInstance(block.gameObject)
                || ((block.hideFlags|model.hideFlags)&HideFlags.NotEditable)!=0)
                throw new ArgumentException("Choose an editable active block outside prefabs and nested models.");
            for(var t=block.transform;t;t=t.parent)
                if((t.gameObject.hideFlags&HideFlags.NotEditable)!=0 || SceneVisibilityManager.instance.IsHidden(t.gameObject)
                    || SceneVisibilityManager.instance.IsPickingDisabled(t.gameObject))
                    throw new ArgumentException("A block or its parent is hidden or protected.");
            return model;
        }

        static object LinkCopy(JObject a)
        {
            var source=GeoBlock(a,false);
            var model=LinkWritable(source);
            var t=source.transform;
            if(t.childCount!=0 || source.Modifiers.Count!=0 ||
                source.GetComponents<Component>().Any(c=>c!=source && !(c is Transform)))
                throw new ArgumentException("Only standalone, unmodified blocks can be linked.");
            if(a["position"]!=null && a["delta"]!=null)throw new ArgumentException("Use position or delta.");
            var point=Vec(a,"position",t.position+Vec(a,"delta",Vector3.right));
            CheckPatternPoint(point);
            if((point-t.position).sqrMagnitude<.000001f)throw new ArgumentException("Use a distinct copy position.");
            var name=(string)a["name"]??source.name;
            if(string.IsNullOrWhiteSpace(name)||name.Contains("/"))throw new ArgumentException("Invalid block name.");
            name=GameObjectUtility.GetUniqueNameForSibling(t.parent,name);
            var copy=UnityEngine.Object.Instantiate(source,t.parent,false);
            Undo.RegisterCreatedObjectUndo(copy.gameObject,"Create linked RAPTOR block");
            Undo.RecordObjects(new UnityEngine.Object[]{copy.gameObject,copy.transform},"Place linked RAPTOR block");
            copy.name=name;
            copy.transform.position=point;
            // Cloning preserves the native group and packed mesh. Avoid forcing a sync
            // over existing siblings, including ones intentionally hidden or locked.
            if(string.IsNullOrEmpty(source.InstanceGroup))
            {
                Undo.RecordObjects(new UnityEngine.Object[]{source,copy},"Link RAPTOR blocks");
                string group=Guid.NewGuid().ToString("N");
                source.SetInstanceGroup(group);
                copy.SetInstanceGroup(group);
            }
            if(copy.InstanceGroup!=source.InstanceGroup)throw new InvalidOperationException("Native link was not preserved.");
            RaptorModelEditor.Rebuild(model);
            return LinkInfo(copy);
        }

        static object LinkDetach(JObject a)
        {
            var source=GeoBlock(a,false);
            var members=LinkMembers(source);
            if(members.Length==0)throw new ArgumentException("Block is already unique.");
            var detach=members.Length==2?members:new[]{source};
            foreach(var block in detach)LinkWritable(block);
            Undo.RecordObjects(detach,"Make RAPTOR blocks unique");
            HammerInstances.Collapse(detach.Select(b=>RaptorMeshEditable.Get(b)).ToArray());
            if(detach.Any(b=>!string.IsNullOrEmpty(b.InstanceGroup)))
                throw new InvalidOperationException("RAPTOR could not detach every requested block.");
            return new {target=Id(source.gameObject),released=detach.Select(b=>Id(b.gameObject)).ToArray()};
        }
    }
}
