using System;
using System.Collections.Generic;
using System.Linq;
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
        static partial void RegisterLevel()
        {
            Add("level_inspect", "Inventory active scene objects including inactive ones. Optional kind (all, model, block, light, prop, spawn, camera, controller), search (path substring), offset, limit (default 100, max 500). IDs identify GameObjects.", false, LevelInspect);
            Add("level_validate", "Check active scene for missing scripts, missing model output/colliders/materials, multiple active controllers or audio listeners, duplicate markers and missing spawn support. Optional limit (max 500).", false, LevelValidate);
            Add("spawn_inspect", "Report active scene RAPTOR player references, world spawn poses and nearby ground hits. Optional maxDrop (default 3m).", false, LevelSpawnInspect);
            Add("spawn_set", "Place or move RAPTOR Player Reference. Required world position [x,y,z] at feet. Optional yaw in degrees, snapToGround (default false), maxDrop (default 3m). RAPTOR can generate its marker assets on first use.", true, LevelSpawnSet);
            Add("prop_catalog", "List available placeable prefab/model assets. Optional search (path substring), offset, limit (max 500).", false, LevelCatalog);
            Add("prop_place", "Place linked prefab or imported model. Required path (project asset), position [x,y,z]. Optional target (parent), rotation (world Euler XYZ degrees), scale (local XYZ), name, staticProp (RAPTOR marker; default false).", true, LevelPlaceProp);
            Add("light_presets", "List RAPTOR light preset asset paths and parameters. Optional search, offset and limit.", false, LevelLightPresets);
            Add("light_create", "Place a RAPTOR light through the active backend. Required position [x,y,z]. Optional target (parent), name, preset (asset path) OR type (point/spot/area), rotation (Euler degrees), intensity, color (#RRGGBB), range, coneAngle. Unity backend defaults to baked.", true, LevelLightCreate);
            Add("light_edit", "Edit an existing RAPTOR point/spot Live or Unity light by target. Optional position, rotation (world), color (#RRGGBB), intensity, range, coneAngle (spot only). Does not edit preset assets.", true, LevelLightEdit);
        }

        static T[] LevelFind<T>() where T : Component =>
            SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>(true)).ToArray();

        static string LevelPath(Transform t)
        {
            string path = "";
            for (; t; t=t.parent) path = "/" + t.name + path;
            return path;
        }

        static object LevelIdentity(GameObject go) => new {
            id = Id(go), path = LevelPath(go.transform), active = go.activeInHierarchy,
            position = V(go.transform.position), rotation = V(go.transform.eulerAngles)
        };

        static float LevelNumber(JObject a, string key, float fallback, float min, float max)
        {
            var t = a[key];
            if (t == null) return fallback;
            if (t.Type != JTokenType.Float && t.Type != JTokenType.Integer)
                throw new ArgumentException(key + " must be a number.");
            float n = t.Value<float>();
            if (!(n >= min && n <= max)) throw new ArgumentOutOfRangeException(key, $"Expected {min} to {max}.");
            return n;
        }

        static bool LevelFlag(JObject a, string key)
        {
            if (a[key] == null) return false;
            if (a[key].Type != JTokenType.Boolean) throw new ArgumentException(key + " must be boolean.");
            return a.Value<bool>(key);
        }

        static Vector3 LevelPosition(JObject a)
        {
            if (!(a["position"] is JArray point) || point.Count != 3) throw new ArgumentException("Supply position [x,y,z].");
            return Vec(a, "position", Vector3.zero);
        }

        static int LevelLimit(JObject a) => Mathf.Clamp(a.Value<int?>("limit") ?? 100,1,500);
        static int LevelOffset(JObject a) => Mathf.Max(0, a.Value<int?>("offset") ?? 0);
        static bool LevelMatch(string value, JObject a) =>
            value.IndexOf(a.Value<string>("search") ?? "", StringComparison.OrdinalIgnoreCase) >= 0;

        static bool LevelKind(GameObject go, string kind)
        {
            switch (kind)
            {
                case "all": return true;
                case "model": return go.GetComponent<RaptorModel>();
                case "block": return go.GetComponent<RaptorMesh>() || go.GetComponent<RaptorBrush>();
                case "light": return go.GetComponent<RaptorLight>() || go.GetComponent<Light>();
                case "prop": return go.GetComponent<RaptorStaticProp>() || PrefabUtility.IsAnyPrefabInstanceRoot(go);
                case "spawn": return go.GetComponent<RaptorPlayerReference>();
                case "controller": return go.GetComponent<CharacterController>();
                case "camera": return go.GetComponent<Camera>();
                default: throw new ArgumentException("Unknown inventory kind: "+kind);
            }
        }

        static object LevelInspect(JObject a)
        {
            Scene scene = SceneManager.GetActiveScene();
            string kind = (a.Value<string>("kind") ?? "all").ToLowerInvariant();
            var objects = LevelFind<Transform>().Where(t=>LevelKind(t.gameObject,kind) && LevelMatch(LevelPath(t),a)).ToArray();
            int offset = LevelOffset(a);
            var items = objects.Skip(offset).Take(LevelLimit(a)).Select(t => {
                var go = t.gameObject;
                var model = t.GetComponent<RaptorModel>();
                var mesh = t.TryGetComponent<MeshFilter>(out var filter) ? filter.sharedMesh : null;
                var light = t.GetComponent<Light>();
                return new {
                    id=Id(go), path=LevelPath(t), active=go.activeInHierarchy,
                    position=V(t.position), rotation=V(t.eulerAngles), localScale=V(t.localScale),
                    components = t.GetComponents<Component>().Select(c=>c ? c.GetType().Name : "(missing)").ToArray(),
                    model = !model ? null : new {
                        blocks=model.GetComponentsInChildren<RaptorMesh>(true).Length,
                        vertices=mesh ? mesh.vertexCount : 0, generateCollider=model.generateCollider,
                        colliderMesh=go.TryGetComponent<MeshCollider>(out var collider) && collider.sharedMesh != null
                    },
                    light = !light ? null : new {
                        type=light.type.ToString(), intensity=light.intensity, range=light.range,
                        color="#"+ColorUtility.ToHtmlStringRGB(light.color), bake=light.lightmapBakeType.ToString()
                    }
                };
            }).ToArray();
            return new {scene=scene.name, path=scene.path, dirty=scene.isDirty, kind, total=objects.Length, offset, items};
        }
    }
}


