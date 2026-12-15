using System;
using System.Linq;
using Newtonsoft.Json.Linq;
using Raptor.Components;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RaptorMcp
{
    internal static partial class Bridge
    {
        static void RegisterSunTools()
        {
            Add("sun_inventory","Read active-scene directional lights, including inactive objects. Reports world ray direction, editable state and whether explicitly assigned as the environment sun. Optional search, offset, limit.",false,SunInventory);
            Add("sun_create","Create a native realtime directional light. Optional name, world rotation in degrees (default [50,-30,0]), color #RRGGBB, intensity (1), enabled, shadows none/hard/soft (soft), strength 0..1. Does not assign the environment sun or bake.",true,a=>WriteSun(a,true));
            Add("sun_edit","Edit one native directional light by target. Supply rotation in world degrees, color #RRGGBB, intensity, enabled, shadows none/hard/soft or strength 0..1. Preserves bake mode and color temperature.",true,a=>WriteSun(a,false));
        }

        static bool SunEditable(Light l)
        {
            var go=l.gameObject;
            return go.scene==SceneManager.GetActiveScene() && l.type==LightType.Directional &&
                go.GetComponents<Light>().Length==1 && !go.GetComponent<RaptorLight>() &&
                ((l.hideFlags|go.hideFlags|go.transform.hideFlags)&HideFlags.NotEditable)==0 &&
                !EditorUtility.IsPersistent(go) && !PrefabUtility.IsPartOfImmutablePrefab(go);
        }

        static object SunSnapshot(Light l)=>new {
            light=LevelIdentity(l.gameObject), editable=SunEditable(l), assignedSun=AssignedSun()==l,effectiveSun=RenderSettings.sun==l,
            direction=V(l.transform.forward), enabled=l.enabled, mode=l.lightmapBakeType.ToString(),
            color="#"+ColorUtility.ToHtmlStringRGB(l.color), intensity=l.intensity,
            useColorTemperature=l.useColorTemperature, kelvin=l.colorTemperature,
            shadows=l.shadows.ToString().ToLowerInvariant(), strength=l.shadowStrength
        };

        static object SunInventory(JObject a)
        {
            var lights=LevelFind<Light>().Where(l=>l.type==LightType.Directional && LevelMatch(LevelPath(l.transform),a)).ToArray();
            int offset=LevelOffset(a);
            return new { total=lights.Length,offset,items=lights.Skip(offset).Take(LevelLimit(a)).Select(SunSnapshot).ToArray() };
        }

        static object WriteSun(JObject a,bool create)
        {
            if(!create&&!new[]{"rotation","color","intensity","enabled","shadows","strength"}.Any(k=>a[k]!=null))
                throw new ArgumentException("Supply one or more directional light properties.");
            string name=(a.Value<string>("name")??"Directional Light").Trim();
            if(name.Length<1 || name.Length>128 || name.Contains("/"))
                throw new ArgumentException("Choose a name of 1..128 characters without slashes.");
            var rotation=Vec(a,"rotation",new Vector3(50,-30,0));
            if(!float.IsFinite(rotation.sqrMagnitude) || rotation.sqrMagnitude>1e12f)
                throw new ArgumentException("Use finite Euler angles within a million degrees.");
            var color=LevelColor(a,Color.white);
            float intensity=LevelNumber(a,"intensity",1,0,1000000);
            float strength=LevelNumber(a,"strength",1,0,1);
            bool enabled=a["enabled"]==null || LevelFlag(a,"enabled");
            var shadows=(a.Value<string>("shadows")??"soft") switch {
                "none"=>LightShadows.None, "hard"=>LightShadows.Hard, "soft"=>LightShadows.Soft,
                _=>throw new ArgumentException("Expected shadows none, hard or soft.")
            };

            Light light;
            const string title="Configure directional light";
            if(create)
            {
                var go=new GameObject(GameObjectUtility.GetUniqueNameForSibling(null,name));
                Undo.RegisterCreatedObjectUndo(go,title);
                light=Undo.AddComponent<Light>(go);
                light.type=LightType.Directional;
                light.lightmapBakeType=LightmapBakeType.Realtime;
            }
            else
            {
                light=Target(a).GetComponent<Light>();
                if(!light || !SunEditable(light))
                    throw new ArgumentException("Choose a single editable native directional light in the active scene.");
            }
            Undo.RecordObject(light,title);
            if(create || a["rotation"]!=null)
            {
                Undo.RecordObject(light.transform,title);
                light.transform.rotation=Quaternion.Euler(rotation);
                if(PrefabUtility.IsPartOfPrefabInstance(light.transform))
                    PrefabUtility.RecordPrefabInstancePropertyModifications(light.transform);
            }
            if(create || a["color"]!=null)light.color=color;
            if(create || a["intensity"]!=null)light.intensity=intensity;
            if(create || a["enabled"]!=null)light.enabled=enabled;
            if(create || a["shadows"]!=null)light.shadows=shadows;
            if(create || a["strength"]!=null)light.shadowStrength=strength;
            if(PrefabUtility.IsPartOfPrefabInstance(light))PrefabUtility.RecordPrefabInstancePropertyModifications(light);
            return SunSnapshot(light);
        }
    }
}
