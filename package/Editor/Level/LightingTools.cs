using System;
using System.Linq;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using Raptor.Components;
using Raptor.EditorTools;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RaptorMcp
{
    internal static partial class Bridge
    {
        static void RegisterLightingTools()
        {
            Add("light_inventory", "Inspect active-scene Unity Light components, including inactive objects, backend, bake mode and shadow settings. Optional search (path substring), offset, limit. editable indicates support for light_settings.", false, LightInventory);
            Add("light_settings", "Adjust a RAPTOR Live or Unity point/spot light by target. Supply at least one of enabled, shadows (none/hard/soft), strength (shadow strength 0..1), bounce (0..8), innerAngle (spot only, degrees up to outer cone). Use batch for multiple lights. Does not bake or change presets.", true, LightSettings);
            Add("light_bake_check", "Inspect active-scene Unity lights and static GI contributors. Returns potential issues for direct light baking. Does not check UVs, third-party bakers or other loaded scenes. Does not start a bake.", false, LightBakeCheck);
        }

        static string LightBackendId(Light light)
        {
            var marker=light.GetComponent<RaptorLight>();
            return marker ? RaptorLightBackends.For(marker)?.Id : null;
        }

        static bool SupportsLightSettings(Light light, string backend)
            => (backend==RaptorLightBackends.UnityId || backend=="Live") &&
               (light.type==LightType.Point || light.type==LightType.Spot) &&
               light.gameObject.GetComponents<Light>().Length==1;

        static object LightSnapshot(Light light)
        {
            string backend=LightBackendId(light);
            bool spot=light.type==LightType.Spot;
            return new {
                light=LevelIdentity(light.gameObject), backend, editable=SupportsLightSettings(light,backend),
                type=light.type.ToString(), mode=light.lightmapBakeType.ToString(), enabled=light.enabled,
                intensity=light.intensity, range=light.range, color="#"+ColorUtility.ToHtmlStringRGB(light.color),
                coneAngle=spot?(float?)light.spotAngle:null, innerAngle=spot?(float?)light.innerSpotAngle:null,
                shadows=light.shadows.ToString().ToLowerInvariant(), strength=light.shadowStrength,
                bounce=light.bounceIntensity
            };
        }

        static object LightInventory(JObject args)
        {
            var lights=LevelFind<Light>().Where(l=>LevelMatch(LevelPath(l.transform),args)).ToArray();
            int offset=LevelOffset(args);
            return new {total=lights.Length,offset,items=lights.Skip(offset).Take(LevelLimit(args)).Select(LightSnapshot).ToArray()};
        }

        static object LightSettings(JObject args)
        {
            var go=Target(args);
            var light=go.GetComponent<Light>();
            if(go.scene!=SceneManager.GetActiveScene() || !light || !SupportsLightSettings(light,LightBackendId(light)))
                throw new ArgumentException("Expected a single active-scene RAPTOR Unity or Live point or spot light.");
            if(!new[]{"enabled","shadows","strength","innerAngle","bounce"}.Any(k=>args[k]!=null))
                throw new ArgumentException("Supply one or more light settings.");
            if(args["innerAngle"]!=null && light.type!=LightType.Spot)
                throw new ArgumentException("Only spot lights have an inner angle.");

            var shadows=light.shadows;
            if(args["shadows"]!=null)
                shadows=args.Value<string>("shadows") switch {
                    "none"=>LightShadows.None, "hard"=>LightShadows.Hard, "soft"=>LightShadows.Soft,
                    _=>throw new ArgumentException("Expected shadows none, hard or soft.")
                };
            bool enabled=LevelFlag(args,"enabled");
            float strength=LevelNumber(args,"strength",light.shadowStrength,0,1);
            float bounce=LevelNumber(args,"bounce",light.bounceIntensity,0,8);
            float inner=LevelNumber(args,"innerAngle",0,0,light.spotAngle);

            Undo.RecordObject(light,"Adjust RAPTOR light settings");
            if(args["shadows"]!=null)light.shadows=shadows;
            if(args["strength"]!=null)light.shadowStrength=strength;
            if(args["bounce"]!=null)light.bounceIntensity=bounce;
            if(args["innerAngle"]!=null)light.innerSpotAngle=inner;
            if(args["enabled"]!=null)light.enabled=enabled;
            if(PrefabUtility.IsPartOfPrefabInstance(light))PrefabUtility.RecordPrefabInstancePropertyModifications(light);
            return LightSnapshot(light);
        }

        static object LightBakeCheck(JObject args)
        {
            var scene=SceneManager.GetActiveScene();
            var lights=LevelFind<Light>().Where(l=>l.isActiveAndEnabled).ToArray();
            var sources=lights.Where(l=>l.lightmapBakeType!=LightmapBakeType.Realtime && l.intensity>0).ToArray();
            int meshes=LevelFind<MeshRenderer>().Count(r=>r.enabled && r.gameObject.activeInHierarchy &&
                GameObjectUtility.AnyStaticEditorFlagsSet(r.gameObject,StaticEditorFlags.ContributeGI) &&
                r.TryGetComponent<MeshFilter>(out var filter) && filter.sharedMesh);
            int terrains=LevelFind<Terrain>().Count(t=>t.isActiveAndEnabled && t.terrainData &&
                GameObjectUtility.AnyStaticEditorFlagsSet(t.gameObject,StaticEditorFlags.ContributeGI));
            bool sceneSaved=!string.IsNullOrEmpty(scene.path);
            var warnings=new List<string>();
            if(!sceneSaved)warnings.Add("Scene has no saved path for baked output.");
            if(sources.Length==0)warnings.Add("No enabled mixed or baked lights with positive intensity.");
            if(meshes+terrains==0)warnings.Add("No active meshes or terrains marked Contribute GI.");
            if(SceneManager.sceneCount>1)warnings.Add("Additional scenes are loaded. Counts cover the active scene only.");
            return new {sceneSaved,dirty=scene.isDirty,bakeRunning=Lightmapping.isRunning,activeLights=lights.Length,
                bakeSources=sources.Length,contributingMeshes=meshes,contributingTerrains=terrains,warnings};
        }
    }
}

