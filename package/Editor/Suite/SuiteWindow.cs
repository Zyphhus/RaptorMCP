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
        static partial void RegisterSuite()
        {
            Add("suite_state", "Inspect active RAPTOR window, panels, viewport, selection and default model without opening anything.", false, SuiteState);
            Add("suite_modules", "Inspect registered RAPTOR module status, extension tools and panel diagnostics.", false, SuiteModules);
            Add("suite_open", "Open or focus the RAPTOR editor window. UI change only.", false, SuiteOpen);
            Add("suite_select", "Select a scene object in Unity and RAPTOR. Requires target. UI change only.", false, SuiteSelect);
            Add("suite_frame", "Select and frame target in the RAPTOR scene view, falling back to Unity Scene view. UI change only.", false, SuiteFrame);
            Add("suite_view", "Set editor view pivot [x,y,z], optional rotation [pitch,yaw,roll] in degrees, size in metres and orthographic bool. Prefers RAPTOR window. UI only.", false, SuiteView);
            Add("suite_pick", "Raycast visible RAPTOR surfaces from world origin [x,y,z] along direction [x,y,z]. Returns closest occluder point and distance. No GPU or pointer required.", false, SuitePick);
            Add("suite_catalog", "Find locally saved RAPTOR model prefabs in the active Models folder. Optional search text, offset, limit (1-100).", false, SuiteCatalog);
            Add("suite_model_load", "Load an editable model at origin using RAPTOR or select an already loaded model. Pass path from suite_catalog. Local storage only.", true, SuiteModelLoad);
            Add("suite_model_check", "Read owning RAPTOR model output options, bake state, geometry counts and edit eligibility for target (optional, defaults to RAPTOR placement model).", false, SuiteModelCheck);
            Add("suite_model_output", "Update target model output and rebuild with native undo. options is an object of booleans: generateCollider, mergeCoplanar, optimizeTopology, singleMeshBake.", true, SuiteModelOutput);
            Add("suite_free_spot", "Find unoccupied room center using RAPTOR footprints. size [width,height,depth], optional position [x,y,z], step, tries and proposed name.", false, SuiteFreeSpot);
            Add("suite_reparent_check", "Check RAPTOR hierarchy drop rules for target and parent. Use parent:null explicitly for scene root.", false, a => SuiteReparent(a, false));
            Add("suite_reparent", "Move target to parent preserving world pose via RAPTOR hierarchy and Undo. parent:null explicitly means scene root.", true, a => SuiteReparent(a, true));
        }

        static object SuiteObject(GameObject go) =>
            !go ? null : new { id = Id(go), go.name, scene = go.scene.name };

        static object SuiteViewInfo(SceneView view) =>
            !view ? null : new { type = view.GetType().Name, pivot = V(view.pivot),
                rotation = V(view.rotation.eulerAngles), view.size, view.orthographic };

        static object SuiteState(JObject a)
        {
            var window = RaptorSuiteApi.CurrentSuite;
            var selected = RaptorSuiteApi.SelectedModel();
            var model = RaptorModelTargets.Default();
            return new
            {
                version = RaptorBrand.VersionLabel,
                edition = RaptorBrand.EditionLabel,
                open = window != null,
                focused = window != null && EditorWindow.focusedWindow == window,
                viewport = SuiteViewInfo(window ? window : SceneView.lastActiveSceneView),
                mode = RaptorSuiteApi.GeometryMode.ToString(),
                manipulating = RaptorBlockEdits.ManipulationActive,
                activeObject = SuiteObject(Selection.activeGameObject),
                selectedModel = SuiteObject(selected ? selected.gameObject : null),
                placementModel = SuiteObject(model ? model.gameObject : null),
                selectedCount = Selection.gameObjects.Length,
                selection = Selection.gameObjects.Take(100).Select(SuiteObject).ToArray(),
                panels = RaptorSuiteRegistry.Panels.Select(p => new
                {
                    p.Id, p.Title, region = p.Region.ToString(),
                    visible = window ? (bool?)window.PanelVisible(p.Id) : null
                }).ToArray()
            };
        }

        static object SuiteModules(JObject a) => new
        {
            modules = RaptorModules.All.Select(m =>
            {
                var status = RaptorModules.StatusOf(m);
                return new { m.Id, m.Label, kind = m.Kind.ToString(), status = status.State.ToString(), status.Word };
            }).ToArray(),
            externalTools = RaptorSuiteExternalTools.All.Select(t => new { t.Id, t.Name, t.ShortcutId }).ToArray(),
            diagnostics = RaptorSuiteRegistry.Diagnostics.ToArray()
        };

        static object SuiteOpen(JObject a)
        {
            var window = RaptorSuiteApi.CurrentSuite;
            if (window) window.Focus();
            else if (!EditorApplication.ExecuteMenuItem("Tools/RAPTOR/Open Editor"))
                throw new InvalidOperationException("RAPTOR's Open Editor command is unavailable.");
            return SuiteState(a);
        }

        static object SuiteSelect(JObject a)
        {
            Selection.activeGameObject = Target(a);
            SceneView.RepaintAll();
            return SuiteObject(Selection.activeGameObject);
        }

        static SceneView SuiteViewport()
        {
            var suite = RaptorSuiteApi.CurrentSuite;
            if (suite) return suite;
            if (SceneView.lastActiveSceneView) return SceneView.lastActiveSceneView;
            throw new InvalidOperationException("Open a Scene view or call suite_open first.");
        }

        static object SuiteFrame(JObject a)
        {
            var view = SuiteViewport();
            var selection = SuiteSelect(a);
            bool framed = view.FrameSelected(false, true);
            return new { selection, framed, viewport = SuiteViewInfo(view) };
        }

        static object SuiteView(JObject a)
        {
            var view = SuiteViewport();
            var pivot = Vec(a, "pivot", view.pivot);
            var rotation = Quaternion.Euler(Vec(a, "rotation", view.rotation.eulerAngles));
            float size = a.Value<float?>("size") ?? view.size;
            if (!(size >= .001f && size <= 100000f)) throw new ArgumentException("size must be 0.001 to 100000.");
            view.LookAt(pivot, rotation, size, a.Value<bool?>("orthographic") ?? view.orthographic, true);
            view.Repaint();
            return SuiteViewInfo(view);
        }

        static object SuitePick(JObject a)
        {
            if (a["origin"] == null || a["direction"] == null)
                throw new ArgumentException("Provide origin and direction vectors.");
            var origin = Vec(a, "origin", Vector3.zero);
            var dir = Vec(a, "direction", Vector3.zero).normalized;
            if (dir == Vector3.zero) throw new ArgumentException("direction must be nonzero.");
            var ray = new Ray(origin, dir);
            float t = RaptorSuitePicking.OccluderDistance(ray);
            if (!float.IsFinite(t) || t < 0) return new { hit = false };
            return new { hit = true, distance = t, point = V(ray.GetPoint(t)) };
        }
    }
}
