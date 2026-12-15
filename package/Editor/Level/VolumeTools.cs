using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace RaptorMcp
{
    internal static partial class Bridge
    {
        static void RegisterVolumeTools()
        {
            Add("volume_inventory","List active-scene render volumes, including disabled ones. Optional search by hierarchy path, offset and limit. Reports shared profile asset paths and private profile presence.",false,VolumeInventory);
            Add("volume_profile","Read a shared VolumeProfile at an Assets/ or Packages/ .asset path. Lists components, active flags and top-level overridden parameters. Complex parameter values may be null.",false,InspectVolumeProfile);
            Add("volume_create","Create a scene-global render Volume on the Default layer using an existing VolumeProfile path. Optional name, weight 0..1, priority and enabled. No profile asset edits.",true,a=>WriteVolume(a,true));
            Add("volume_edit","Edit a scene Volume by target GameObject. Supply one or more of weight 0..1, priority, enabled and path (existing shared VolumeProfile asset). Leaves profile assets unchanged.",true,a=>WriteVolume(a,false));
        }

        static VolumeProfile ResolveVolumeProfile(JObject a)
        {
            var path=a.Value<string>("path");
            if(string.IsNullOrEmpty(path) || !path.EndsWith(".asset",StringComparison.OrdinalIgnoreCase)
                || !(path.StartsWith("Assets/",StringComparison.Ordinal)||path.StartsWith("Packages/",StringComparison.Ordinal))
                || path.Contains("\\") || path.Split('/').Any(s=>s==""||s=="."||s==".."))
                throw new ArgumentException("Choose an Assets/ or Packages/ VolumeProfile .asset path.");
            var profile=AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if(!profile)throw new ArgumentException("No VolumeProfile found at this path.");
            return profile;
        }

        static object VolumeSummary(Volume volume)
        {
            var go=volume.gameObject;
            return new {target=Id(go),path=LevelPath(go.transform),active=go.activeInHierarchy,volume.enabled,
                volume.isGlobal,volume.priority,volume.weight,volume.blendDistance,go.layer,
                sharedProfile=volume.sharedProfile?AssetDatabase.GetAssetPath(volume.sharedProfile):null,
                hasPrivateProfile=volume.HasInstantiatedProfile()};
        }

        static object VolumeInventory(JObject a)
        {
            var volumes=LevelFind<Volume>().Where(v=>LevelMatch(LevelPath(v.transform),a))
                .OrderByDescending(v=>v.priority).ToArray();
            int offset=LevelOffset(a);
            return new {total=volumes.Length,offset,items=volumes.Skip(offset).Take(LevelLimit(a)).Select(VolumeSummary).ToArray()};
        }

        static object VolumeParameterValue(SerializedProperty p)
        {
            if(p==null)return null;
            switch(p.propertyType)
            {
                case SerializedPropertyType.Float: return p.doubleValue;
                case SerializedPropertyType.Boolean: return p.boolValue;
                case SerializedPropertyType.Integer:
                case SerializedPropertyType.Enum: return p.intValue;
                case SerializedPropertyType.String: return p.stringValue;
                case SerializedPropertyType.ObjectReference: return p.objectReferenceValue ? AssetDatabase.GetAssetPath(p.objectReferenceValue) : null;
                case SerializedPropertyType.Color: var c=p.colorValue; return new[]{c.r,c.g,c.b,c.a};
                case SerializedPropertyType.Vector2: var v=p.vector2Value; return new[]{v.x,v.y};
                case SerializedPropertyType.Vector3: return V(p.vector3Value);
                case SerializedPropertyType.Vector4: var u=p.vector4Value; return new[]{u.x,u.y,u.z,u.w};
                default: return null;
            }
        }

        static object InspectVolumeProfile(JObject a)
        {
            var profile=ResolveVolumeProfile(a);
            var items=new List<object>();
            foreach(var component in profile.components)
            {
                if(!component)continue;
                var overrides=new List<object>();
                using var serialized=new SerializedObject(component);
                using var p=serialized.GetIterator();
                bool enter=true;
                while(p.Next(enter))
                {
                    enter=false;
                    if(p.propertyType!=SerializedPropertyType.Generic || p.isArray)continue;
                    var flag=p.FindPropertyRelative("m_OverrideState");
                    if(flag==null||flag.propertyType!=SerializedPropertyType.Boolean||!flag.boolValue)continue;
                    overrides.Add(new {name=p.name,value=VolumeParameterValue(p.FindPropertyRelative("m_Value"))});
                }
                items.Add(new {type=component.GetType().Name,component.active,overrides});
            }
            return new {path=AssetDatabase.GetAssetPath(profile),profile.name,items,missing=profile.components.Count-items.Count};
        }

        static object WriteVolume(JObject a,bool create)
        {
            Volume volume=null;
            if(!create)
            {
                var choices=Target(a).GetComponents<Volume>();
                if(choices.Length!=1)throw new ArgumentException("Target must contain exactly one Volume.");
                volume=choices[0];
                if(EditorUtility.IsPersistent(volume)||PrefabUtility.IsPartOfImmutablePrefab(volume)
                    ||((volume.hideFlags|volume.gameObject.hideFlags)&HideFlags.NotEditable)!=0)
                    throw new InvalidOperationException("This Volume is protected.");
                if(a["path"]!=null&&volume.HasInstantiatedProfile())
                    throw new InvalidOperationException("Cannot swap shared profile while a private profile is active.");
                if(a["path"]==null&&a["weight"]==null&&a["priority"]==null&&a["enabled"]==null)
                    throw new ArgumentException("Supply at least one Volume edit.");
            }
            var profile=create||a["path"]!=null?ResolveVolumeProfile(a):volume.sharedProfile;
            float weight=LevelNumber(a,"weight",create?1:volume.weight,0,1);
            float priority=LevelNumber(a,"priority",create?0:volume.priority,-1000000,1000000);
            bool enabled=a["enabled"]!=null?LevelFlag(a,"enabled"):create||volume.enabled;
            if(create)
            {
                string name=a.Value<string>("name")??"Global Volume";
                if(string.IsNullOrWhiteSpace(name)||name.Length>128||name.Contains("/"))
                    throw new ArgumentException("Choose a short Volume name without slashes.");
                var go=new GameObject(GameObjectUtility.GetUniqueNameForSibling(null,name.Trim()));
                Undo.RegisterCreatedObjectUndo(go,"Create Global Volume");
                volume=Undo.AddComponent<Volume>(go);
            }
            Undo.RegisterCompleteObjectUndo(volume,"Configure Volume");
            if(create)volume.isGlobal=true;
            if(create||a["path"]!=null)volume.sharedProfile=profile;
            volume.weight=weight;
            volume.priority=priority;
            volume.enabled=enabled;
            PrefabUtility.RecordPrefabInstancePropertyModifications(volume);
            EditorUtility.SetDirty(volume);
            return VolumeSummary(volume);
        }
    }
}

