using System;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace RaptorMcp
{
    internal static partial class Bridge
    {
        static void RegisterReflectionTools()
        {
            Add("reflection_inventory","List active-scene reflection probes, including inactive objects. Optional search by path, offset and limit. Shows texture assignment and influence volume, not bake freshness.",false,ReflectionInventory);
            Add("reflection_create","Place a baked-mode reflection probe at world position [x,y,z]. Optional name, size [x,y,z] in metres, blendDistance in metres, resolution (power of two 16..2048), intensity 0..8, enabled and boxProjection. No bake or texture creation.",true,a=>ReflectionChange(a,true));
            Add("reflection_edit","Edit one active-scene probe target. Supply size, blendDistance, resolution, intensity, enabled or boxProjection. Keeps the transform, mode and texture assignment. Does not bake.",true,a=>ReflectionChange(a,false));
        }

        static object ReflectionSnapshot(ReflectionProbe probe)
        {
            var texture=probe.texture;
            return new {
                target=Id(probe.gameObject),path=LevelPath(probe.transform),active=probe.gameObject.activeInHierarchy,
                probe.enabled,position=V(probe.transform.position),center=V(probe.center),size=V(probe.size),
                mode=probe.mode.ToString(),probe.resolution,probe.intensity,probe.blendDistance,probe.boxProjection,
                hasTexture=texture!=null,texturePath=texture?AssetDatabase.GetAssetPath(texture):null
            };
        }

        static object ReflectionInventory(JObject a)
        {
            var probes=LevelFind<ReflectionProbe>().Where(p=>LevelMatch(LevelPath(p.transform),a)).ToArray();
            int offset=LevelOffset(a);
            return new {total=probes.Length,offset,items=probes.Skip(offset).Take(LevelLimit(a)).Select(ReflectionSnapshot).ToArray()};
        }

        static object ReflectionChange(JObject a,bool create)
        {
            ReflectionProbe probe=null;
            Vector3 position=Vector3.zero;
            string name=null;
            if(create)
            {
                position=LevelPosition(a);
                CheckPatternPoint(position);
                name=a["name"]==null?"Reflection Probe":a.Value<string>("name")?.Trim();
                if(string.IsNullOrEmpty(name)||name.Length>128||name.Contains("/"))
                    throw new ArgumentException("Use a short probe name without slashes.");
            }
            else
            {
                var go=Target(a);
                var probes=go.GetComponents<ReflectionProbe>();
                if(go.scene!=SceneManager.GetActiveScene() || probes.Length!=1)
                    throw new ArgumentException("Target an active-scene object with exactly one reflection probe.");
                probe=probes[0];
                if(((go.hideFlags|probe.hideFlags)&HideFlags.NotEditable)!=0 ||
                    EditorUtility.IsPersistent(probe)||PrefabUtility.IsPartOfImmutablePrefab(probe))
                    throw new InvalidOperationException("This reflection probe is protected.");
                if(!new[]{"enabled","resolution","intensity","size","blendDistance","boxProjection"}.Any(k=>a[k]!=null))
                    throw new ArgumentException("Provide at least one reflection probe setting.");
            }

            var size=Vec(a,"size",probe?probe.size:Vector3.one*10);
            float min=Mathf.Min(size.x,size.y,size.z);
            if((create||a["size"]!=null)&&(min<.01f||Mathf.Max(size.x,size.y,size.z)>10000))
                throw new ArgumentException("Choose probe dimensions from .01 to 10000 metres.");
            float blend=LevelNumber(a,"blendDistance",probe?probe.blendDistance:Mathf.Min(1,min*.5f),0,min*.5f);
            if(a["size"]!=null&&blend>min*.5f)
                throw new ArgumentException("Reduce blendDistance to half the smallest dimension or less.");
            float intensity=LevelNumber(a,"intensity",probe?probe.intensity:1,0,8);
            if(a["resolution"]!=null&&a["resolution"].Type!=JTokenType.Integer)
                throw new ArgumentException("Resolution must be an integer.");
            int resolution=(int)LevelNumber(a,"resolution",128,16,2048);
            if(!Mathf.IsPowerOfTwo(resolution))throw new ArgumentException("Resolution must be a power of two.");
            bool enabled=a["enabled"]==null||LevelFlag(a,"enabled");
            bool box=LevelFlag(a,"boxProjection");
            const string label="Configure reflection probe";
            if(create)
            {
                var go=new GameObject(GameObjectUtility.GetUniqueNameForSibling(null,name));
                Undo.RegisterCreatedObjectUndo(go,label);
                Undo.RecordObject(go.transform,label);
                go.transform.position=position;
                probe=Undo.AddComponent<ReflectionProbe>(go);
            }
            Undo.RecordObject(probe,label);
            if(create)probe.mode=ReflectionProbeMode.Baked;
            if(create||a["resolution"]!=null)probe.resolution=resolution;
            if(create||a["size"]!=null)probe.size=size;
            if(create||a["blendDistance"]!=null)probe.blendDistance=blend;
            if(create||a["intensity"]!=null)probe.intensity=intensity;
            if(create||a["boxProjection"]!=null)probe.boxProjection=box;
            if(create||a["enabled"]!=null)probe.enabled=enabled;
            if(PrefabUtility.IsPartOfPrefabInstance(probe))PrefabUtility.RecordPrefabInstancePropertyModifications(probe);
            return ReflectionSnapshot(probe);
        }
    }
}
