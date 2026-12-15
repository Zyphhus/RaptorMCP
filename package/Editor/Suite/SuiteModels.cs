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
        static object SuiteCatalog(JObject a)
        {
            string root = RaptorModelStore.ModelsRoot;
            string search = a.Value<string>("search") ?? "";
            int offset = a.Value<int?>("offset") ?? 0;
            int limit = a.Value<int?>("limit") ?? 40;
            if (offset < 0 || limit < 1 || limit > 100)
                throw new ArgumentException("Use offset >= 0 and limit between 1 and 100.");
            var list = new List<string>();
            if (!string.IsNullOrEmpty(root) && AssetDatabase.IsValidFolder(root))
            {
                foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] {root}))
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    if (path.IndexOf(search, StringComparison.OrdinalIgnoreCase) < 0) continue;
                    var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                    if (asset && asset.GetComponent<RaptorModel>()) list.Add(path);
                }
            }
            list.Sort(StringComparer.Ordinal);
            return new { root, providerOnly = RaptorModelStore.ProviderOnly, total = list.Count, offset,
                paths = list.Skip(offset).Take(limit).ToArray() };
        }

        static object SuiteModelLoad(JObject a)
        {
            if (RaptorModelStore.ProviderOnly || RaptorModelStorageSlots.Load != null)
                throw new InvalidOperationException("Project uses a custom storage provider. Use its own Load command.");
            string path = a.Value<string>("path");
            string root = RaptorModelStore.ModelsRoot;
            if (string.IsNullOrEmpty(root) || string.IsNullOrEmpty(path) ||
                !path.StartsWith(root.TrimEnd('/')+"/", StringComparison.Ordinal) ||
                !path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase) || path.Contains("\\") ||
                path.Split('/').Any(s => s == "." || s == ".." || s.Length == 0))
                throw new ArgumentException("Provide the exact prefab path from suite_catalog.");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!prefab || !prefab.GetComponent<RaptorModel>() || AssetDatabase.GetAssetPath(prefab) != path)
                throw new ArgumentException("No saved RAPTOR model at that path.");
            // Native Load selects the first same-name source root across all loaded scenes.
            // Reject ambiguous or out-of-scene matches before it changes the selection.
            var active = SceneManager.GetActiveScene();
            int matches = 0;
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var scene = SceneManager.GetSceneAt(i);
                if (!scene.isLoaded) continue;
                foreach (var sceneRoot in scene.GetRootGameObjects())
                foreach (var model in sceneRoot.GetComponentsInChildren<RaptorModel>(true))
                {
                    if (model.name != prefab.name) continue;
                    var parent = model.transform.parent;
                    if (parent && parent.GetComponentInParent<RaptorModel>(true)) continue;
                    if (scene != active || ++matches > 1)
                        throw new InvalidOperationException("Resolve the duplicate or out-of-scene model name before loading.");
                }
            }
            var go = RaptorModelStore.Load(path, out string notice);
            if (!go) throw new InvalidOperationException(notice ?? "Model load failed.");
            return new { model = SuiteObject(go), notice };
        }

        static RaptorModel SuiteModel(JObject a)
        {
            var model = a["target"] != null ? Target(a).GetComponentInParent<RaptorModel>(true) : RaptorModelTargets.Default();
            if (!model || model.gameObject.scene != SceneManager.GetActiveScene())
                throw new ArgumentException("Choose a RAPTOR model or one of its descendants in the active scene.");
            return model;
        }

        // The Inspector's four standard Output switches. Fail closed if the
        // installed RAPTOR version changed the serialized name or field type.
        static readonly string[] SuiteOutputFields =
            {"generateCollider", "mergeCoplanar", "optimizeTopology", "singleMeshBake"};

        static object SuiteModelInfo(RaptorModel model)
        {
            var options = new Dictionary<string, bool>();
            using (var so = new SerializedObject(model))
                foreach (string name in SuiteOutputFields)
                {
                    var field = so.FindProperty(name);
                    if (field != null && field.propertyType == SerializedPropertyType.Boolean)
                        options[name] = field.boolValue;
                }
            var filter = model.GetComponent<MeshFilter>();
            var mesh = filter ? filter.sharedMesh : null;
            return new
            {
                model = SuiteObject(model.gameObject),
                needsBake = RaptorSuiteApi.NeedsBake(model),
                editable = !RaptorBlockEdits.ManipulationActive && RaptorBlockEdits.CanEdit(new Component[] {model}),
                lockReason = RaptorSuiteApi.KindLockReason(model.gameObject),
                blocksInHierarchy = model.GetComponentsInChildren<RaptorMesh>(true).Length,
                collidersInHierarchy = model.GetComponentsInChildren<Collider>(true).Length,
                rootVertices = mesh ? mesh.vertexCount : 0,
                options
            };
        }

        static object SuiteModelCheck(JObject a) => SuiteModelInfo(SuiteModel(a));

        static object SuiteModelOutput(JObject a)
        {
            if (a["target"] == null || !(a["options"] is JObject edits) || edits.Count == 0)
                throw new ArgumentException("Provide target and a nonempty options object.");
            var model = SuiteModel(a);
            if (RaptorBlockEdits.ManipulationActive || !RaptorBlockEdits.CanEdit(new Component[] { model }))
                throw new InvalidOperationException("The model is protected or manipulation is in progress.");
            using (var so = new SerializedObject(model))
            {
                foreach (var pair in edits)
                {
                    if (!SuiteOutputFields.Contains(pair.Key) || pair.Value.Type != JTokenType.Boolean)
                        throw new ArgumentException("Expected a supported boolean model output field: " + pair.Key);
                    var field = so.FindProperty(pair.Key);
                    if (field == null || field.propertyType != SerializedPropertyType.Boolean)
                        throw new InvalidOperationException("Unsupported by this RAPTOR version: " + pair.Key);
                    field.boolValue = (bool)pair.Value;
                }
                if (so.hasModifiedProperties)
                {
                    var touched = model.GetComponentsInChildren<RaptorMesh>(true)
                        .Cast<UnityEngine.Object>().Append(model).ToArray();
                    RaptorBlockEdits.Transaction(touched, new[] {model}, "RAPTOR model output",
                        () => so.ApplyModifiedPropertiesWithoutUndo());
                }
            }
            return SuiteModelInfo(model);
        }

        static object SuiteFreeSpot(JObject a)
        {
            if (a["size"] == null) throw new ArgumentException("Specify size [width,height,depth].");
            var size = Vec(a, "size", Vector3.zero);
            var start = Vec(a, "position", Vector3.zero);
            var step = a.Value<float?>("step") ?? RaptorModelPlacement.SpotGrid;
            var tries = a.Value<int?>("tries") ?? 100;
            if (!(size.x > 0 && size.y > 0 && size.z > 0 && step > 0 && step <= 100000 && tries > 0 && tries <= 1000))
                throw new ArgumentException("Positive dimensions, 0 < step <= 100000, and 1 to 1000 tries required.");
            var footprint = new Rect(-size.x/2, -size.z/2, size.x, size.z);
            var occupied = RaptorModelPlacement.OccupiedFootprints();
            var spot = RaptorModelPlacement.FreeSpot(footprint, new Vector2(start.x,start.z), step, occupied, tries, out bool found);
            return new { found, position = found ? V(new Vector3(spot.x,start.y,spot.y)) : null,
                occupiedCount = occupied.Count, margin = RaptorModelPlacement.SpotMargin,
                nameRefusal = a["name"] == null ? null : RaptorModelPlacement.NameRefusal(a.Value<string>("name")) };
        }

        static object SuiteReparent(JObject a, bool apply)
        {
            var child = Target(a);
            var token = a["parent"] ?? throw new ArgumentException("Provide parent, or explicit null for scene root.");
            var parent = token.Type == JTokenType.Null ? null : Target(new JObject {["target"] = token});
            var t = parent ? parent.transform : null;
            if (child.scene != SceneManager.GetActiveScene() || (parent && parent.scene != child.scene))
                throw new ArgumentException("Reparenting is limited to the active scene.");
            string reason = RaptorSuiteApi.HierarchyDropRefusal(t, child);
            if (apply)
            {
                if (reason != null) throw new InvalidOperationException(reason.Length > 0 ? reason : "Invalid or redundant parent.");
                if (RaptorBlockEdits.ManipulationActive) throw new InvalidOperationException("Finish manipulation first.");
                if (RaptorSuiteApi.HierarchyMove(t, new[] {child}) != 1 || child.transform.parent != t)
                    throw new InvalidOperationException("RAPTOR did not complete the move.");
            }
            return new { allowed = reason == null, reason, moved = apply,
                child = SuiteObject(child), requestedParent = SuiteObject(parent) };
        }
    }
}

