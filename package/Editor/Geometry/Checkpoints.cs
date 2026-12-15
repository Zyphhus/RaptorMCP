using System;
using System.Linq;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using Raptor.Components;
using Raptor.EditorTools;
using UnityEngine;
using UnityEditor;

namespace RaptorMcp
{
    internal static partial class Bridge
    {
        static void RegisterCheckpoints()
        {
            Add("checkpoint_create","Capture a mesh model's editable blocks in memory. Supply target model or block. Keeps up to 8 checkpoints until reload. No scene file is saved. Excludes modified, linked and legacy blocks.",false,SaveCheckpoint);
            Add("checkpoint_list","List temporary checkpoints in this active scene.",false,a=>Checkpoints.Where(c=>c.model && c.model.gameObject.scene==UnityEngine.SceneManagement.SceneManager.GetActiveScene()).Select(c=>c.Info()).ToArray());
            Add("checkpoint_diff","Compare a model to a checkpoint by target and checkpoint ID. Reports added, missing and changed blocks.",false,DiffCheckpoint);
            Add("checkpoint_restore","Restore existing blocks from checkpoint on target model. Preserves later additions. Rejects missing or reparented blocks. Does not restore Logic, props, model transform or assets. Rebuilds with Undo.",true,RestoreCheckpoint);
        }

        // Retain immutable data and original object identities. Never recreate a missing
        // object by guessing its name or accepting a serialized payload from a client.
        sealed class BlockSnapshot
        {
            internal readonly RaptorMesh block;
            internal readonly Transform parent;
            internal readonly string id;
            readonly Vector3 position,scale;
            readonly Quaternion rotation;
            readonly string packed;
            readonly int version,subdivision,rules,sheets;
            readonly float smoothing;
            readonly int[] hidden,locks;
            readonly RaptorMeshMaterialBinding[] materials;
            internal BlockSnapshot(RaptorMesh b)
            {
                block=b; id=Id(b.gameObject);
                var t=b.transform;parent=t.parent;position=t.localPosition;rotation=t.localRotation;scale=t.localScale;
                packed=b.Packed;version=b.PackVersion;subdivision=b.SubdivisionLevel;smoothing=b.SmoothingAngle;
                hidden=b.HiddenFaces.ToArray();locks=b.HotspotLocks.ToArray();
                rules=b.HotspotRules;sheets=b.HotspotSheets;materials=b.materials.ToArray();
            }
            internal bool Changed()
            {
                var t=block.transform;
                return t.parent!=parent || t.localPosition!=position || t.localRotation!=rotation || t.localScale!=scale ||
                    packed!=block.Packed || version!=block.PackVersion || subdivision!=block.SubdivisionLevel ||
                    smoothing!=block.SmoothingAngle || rules!=block.HotspotRules || sheets!=block.HotspotSheets ||
                    !hidden.SequenceEqual(block.HiddenFaces) || !locks.SequenceEqual(block.HotspotLocks) ||
                    !materials.SequenceEqual(block.materials);
            }
            internal void Restore()
            {
                var t=block.transform;
                Undo.RegisterCompleteObjectUndo(new UnityEngine.Object[]{t,block},"Restore RAPTOR checkpoint");
                t.SetLocalPositionAndRotation(position,rotation);t.localScale=scale;
                block.materials=materials.ToList();
                block.SetPacked(packed,version);block.SetSubdivisionLevel(subdivision);block.SetSmoothingAngle(smoothing);
                block.SetHiddenFaces(hidden.ToArray());block.SetHotspotLocks(locks.ToArray());
                block.SetHotspotRules(rules);block.SetHotspotSheets(sheets);
                PrefabUtility.RecordPrefabInstancePropertyModifications(t);
                PrefabUtility.RecordPrefabInstancePropertyModifications(block);
                EditorUtility.SetDirty(block);
            }
        }

        sealed class ModelSnapshot
        {
            internal string key=Guid.NewGuid().ToString("N");
            internal RaptorModel model;
            internal BlockSnapshot[] blocks;
            internal object Info()=>new {checkpoint=key,target=Id(model.gameObject),model.name,count=blocks.Length};
        }
        static readonly List<ModelSnapshot> Checkpoints=new();
        static RaptorMesh[] SnapshotBlocks(RaptorModel m)=>m.GetComponentsInChildren<RaptorMesh>(true)
            .Where(b=>b.GetComponentInParent<RaptorModel>(true)==m).ToArray();
        static void CheckSnapshotBlock(RaptorMesh b)
        {
            if(!b || !b.isActiveAndEnabled || b.Modifiers.Count!=0 || !string.IsNullOrEmpty(b.InstanceGroup) ||
               b.PackVersion!=RaptorMeshAdapter.PackVersion || b.surfaces?.Count>0 ||
               PrefabUtility.IsPartOfImmutablePrefab(b) || ((b.hideFlags|b.gameObject.hideFlags)&HideFlags.NotEditable)!=0)
                throw new ArgumentException("Requires active, editable, unlinked mesh blocks without modifiers.");
        }
        static object SaveCheckpoint(JObject a)
        {
            var model=GeoModel(a);
            var blocks=SnapshotBlocks(model);
            if(blocks.Length<1||blocks.Length>512||blocks.Sum(b=>(long)(b.Packed?.Length??0))>8000000)
                throw new ArgumentException("Checkpoint requires 1..512 blocks and at most 8M packed characters.");
            foreach(var b in blocks)CheckSnapshotBlock(b);
            var item=new ModelSnapshot{model=model,blocks=blocks.Select(b=>new BlockSnapshot(b)).ToArray()};
            Checkpoints.RemoveAll(c=>!c.model);
            if(Checkpoints.Count>=8)Checkpoints.RemoveAt(0);
            Checkpoints.Add(item);
            return item.Info();
        }
        static ModelSnapshot ResolveSnapshot(JObject a)
        {
            var model=GeoModel(a);
            return Checkpoints.FirstOrDefault(c=>c.model==model&&c.key==(string)a["checkpoint"])
                ??throw new ArgumentException("Unknown checkpoint for this model. Check checkpoint_list.");
        }
        static object DiffCheckpoint(JObject a)
        {
            var c=ResolveSnapshot(a);
            var current=SnapshotBlocks(c.model).ToHashSet();
            var saved=c.blocks.Select(x=>x.block).ToHashSet();
            return new {checkpoint=c.key,added=current.Where(b=>!saved.Contains(b)).Select(b=>Id(b.gameObject)).ToArray(),
                missing=c.blocks.Where(x=>!x.block||!current.Contains(x.block)).Select(x=>x.id).ToArray(),
                changed=c.blocks.Where(x=>x.block&&current.Contains(x.block)&&x.Changed()).Select(x=>x.id).ToArray()};
        }
        static object RestoreCheckpoint(JObject a)
        {
            var c=ResolveSnapshot(a);
            foreach(var x in c.blocks)
            {
                CheckSnapshotBlock(x.block);
                if(x.block.transform.parent!=x.parent||x.block.GetComponentInParent<RaptorModel>()!=c.model)
                    throw new ArgumentException("Checkpoint hierarchy changed.");
            }
            var changed=c.blocks.Where(x=>x.Changed()).ToArray();
            foreach(var x in changed)x.Restore();
            if(changed.Length>0)RaptorModelEditor.Rebuild(c.model);
            return new {checkpoint=c.key,restored=changed.Length,model=Id(c.model.gameObject)};
        }
    }
}
