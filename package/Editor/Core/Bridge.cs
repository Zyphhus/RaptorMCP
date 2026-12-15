using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Unity.Pipeline.Commands;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace RaptorMcp
{
    // Only immutable command metadata and handlers live here, never scene objects.
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    internal static partial class Bridge
    {
        sealed class Entry
        {
            internal string description;
            internal bool edit;
            internal Func<JObject,object> execute;
        }
        static readonly SortedDictionary<string,Entry> Tools = new(StringComparer.Ordinal);
        static readonly HashSet<string> UI = new() {"maintenance_run", "hotspot_tile_build", "play_route", "history_capture", "history_repeat","suite_grid_step", "hotspot_create", "suite_action", "suite_history", "model_export", "scene_snapshot", "scene_recover", "model_save_as","light_bake_start","light_bake_cancel","suite_open","suite_select","suite_frame","suite_view","checkpoint_create","play_record","play_stop","play_use","play_input","play_input_stop","play_test","play_cancel"};
        static partial void RegisterAdvancedGeometry();
        static partial void RegisterVisuals();
        static partial void RegisterLogicWrites();
        static partial void RegisterMoreGeometry();
        static partial void RegisterLogic();
        static partial void RegisterGeometry();
        static partial void RegisterLevel();
        static partial void RegisterSuite();

        static Bridge()
        {
            RegisterGeometry();
            RegisterMoreGeometry();
            RegisterLogic();
            RegisterLevel();
            RegisterSuite();
            RegisterCommon();
            RegisterAdvancedGeometry();
            RegisterVisuals();
            RegisterLogicWrites();
            RegisterLayouts();
            RegisterStructures();
            RegisterMeasurements();
            RegisterBlueprints();
            RegisterRoutes();
            RegisterViews();
            RegisterCurves();
            RegisterCheckpoints();
            RegisterPalette();
            RegisterProcedural();
            RegisterPlayTests();
            RegisterAtmosphere();
            RegisterSunTools();
            RegisterVolumeTools();
            RegisterReflectionTools();
            RegisterBlueprintWrites();
            RegisterMovers();
            RegisterInteractions();
            RegisterDiagnostics();
            RegisterRemap();
            RegisterWorldUV();
            RegisterSurfacePaint();
            Add("query_batch","Run 1..12 read-only steps {tool,args} in order on the same active scene. No previews, edits, UI or nesting.",false,QueryBatch);
            RegisterWalkability();
            RegisterPatterns();
            RegisterLightingTools();
            RegisterLogicRecordEdits();
            RegisterMeshExpansion();
            RegisterExtraPrimitives();
            RegisterGroups();
            RegisterLinks();
            RegisterTopology12();
            RegisterSnapping();
            RegisterSuiteExpansion();
            RegisterLogicExpansion();
            RegisterBakeCommands();
            RegisterApiCatalog();
            RegisterNativeActions();
            RegisterPhysicsTools();
            RegisterMeshAll();
            RegisterLogicAll();
            RegisterBuildingAll();
            RegisterAlignmentAll();
            RegisterMirrorAll();
            RegisterSurfaceTools();
            RegisterExtractAll();
            RegisterArchAll();
            RegisterOriginAll();
            RegisterExports();
            RegisterArchitecture14();
            RegisterProps14();
            RegisterAutoplay14();
            RegisterReview14();
            RegisterProviders14();
            RegisterDisplace14();
            RegisterHistory14();
        }
        static void Add(string name, string description, bool edit, Func<JObject,object> handler)
            => Tools.Add(name, new Entry { description=description, edit=edit, execute=handler });

        static string SceneKey(Scene scene) => string.IsNullOrEmpty(scene.path)
            ? "unsaved-"+scene.handle : scene.path;

        static object Context()
        {
            Scene s=SceneManager.GetActiveScene();
            return new {
                version="1.4.1", project=Directory.GetParent(Application.dataPath).FullName,
                scene=SceneKey(s), dirty=s.isDirty, playing=Application.isPlaying,
                unity=Application.unityVersion, toolCount=Tools.Count
            };
        }

        [CliGroupCommand("raptor","List tools and the current scene key.",Effect=CommandEffect.ReadOnly)]
        internal static ExitCode Catalog(CommandContext cmd)
        {
            cmd.Result.Write(new { context=Context(), tools=Tools.Select(pair=>new {
                name=pair.Key,description=pair.Value.description,edit=pair.Value.edit,ui=UI.Contains(pair.Key)
            }).ToArray()});
            return ExitCode.Success;
        }

        [CliGroupCommand("raptor","Query RAPTOR state. See raptor catalog.",Effect=CommandEffect.ReadOnly)]
        internal static ExitCode Query(CommandContext cmd,
            [CliArg("tool","RAPTOR operation",Required=true)] string tool,
            [CliArg("payload","JSON object")] string payload="{}")
            => Dispatch(cmd,tool,payload,false,null);

        [CliGroupCommand("raptor","Run a RAPTOR edit or editor action in the named active scene.",Effect=CommandEffect.Destructive)]
        internal static ExitCode Edit(CommandContext cmd,
            [CliArg("tool","RAPTOR operation",Required=true)] string tool,
            [CliArg("scene","Active scene key returned by catalog",Required=true)] string scene,
            [CliArg("payload","JSON object")] string payload="{}")
            => Dispatch(cmd,tool,payload,true,scene);

        static ExitCode Dispatch(CommandContext cmd,string tool,string payload,bool write,string expected)
        {
            try
            {
                if (!Tools.TryGetValue(tool,out var entry)) throw new ArgumentException("Unknown operation: "+tool);
                if (write != (entry.edit||UI.Contains(tool))) throw new ArgumentException("Wrong command mode. Check raptor catalog.");
                Scene scene=SceneManager.GetActiveScene();
                bool runtime=tool.StartsWith("play_",StringComparison.Ordinal);
                if(runtime)
                {
                    if(!Application.isPlaying||!EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling||EditorApplication.isUpdating)
                        throw new InvalidOperationException("Requires an active Play Mode session.");
                    if(write && SceneKey(scene)!=expected)throw new ArgumentException("Active scene changed. Read catalog again.");
                }
                else if (write)
                {
                    if (SceneKey(scene)!=expected) throw new ArgumentException("Active scene changed. Read catalog again.");
                    if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling ||
                        EditorApplication.isUpdating || Raptor.EditorTools.RaptorBlockEdits.ManipulationActive || PrefabStageUtility.GetCurrentPrefabStage()!=null)
                        throw new InvalidOperationException("Finish any manipulation and return to scene Edit Mode before editing.");
                }
                if (payload.Length>200000) throw new ArgumentException("Payload too large");
                var args=JObject.Parse(payload);
                var result=entry.edit && tool!="blueprint_create" ? Grouped(tool,scene,()=>entry.execute(args)) : entry.execute(args);
                AfterOperation(tool,args);
                cmd.Result.Write(new {context=Context(), result});
                return ExitCode.Success;
            }
            catch(Exception ex)
            {
                cmd.Log.Error(tool+": "+ex.GetBaseException().Message);
                return ExitCode.Failed;
            }
        }

        static object Grouped(string name,Scene scene,Func<object> action)
        {
            // Unity's rollback fires global Undo callbacks even for an empty group.
            // RAPTOR can regenerate serialized meshes in other loaded scenes.
            for(int i=0;i<SceneManager.sceneCount;i++)
            {
                var other=SceneManager.GetSceneAt(i);
                if(other==scene || !other.isLoaded)continue;
                if(other.GetRootGameObjects().Any(root=>root.GetComponentInChildren<Raptor.Components.RaptorModel>(true)))
                    throw new InvalidOperationException("Another loaded scene contains RAPTOR models ("+
                        SceneKey(other)+"). Unload that scene before editing to prevent cross-scene mesh changes during Undo.");
            }
            Undo.IncrementCurrentGroup();
            int group=Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("RAPTOR MCP: "+name);
            try
            {
                object result=action();
                Undo.FlushUndoRecordObjects();
                Undo.CollapseUndoOperations(group);
                EditorSceneManager.MarkSceneDirty(scene);
                SceneView.RepaintAll();
                return result;
            }
            catch
            {
                Undo.FlushUndoRecordObjects();
                Undo.RevertAllDownToGroup(group);
                throw;
            }
            finally { Undo.IncrementCurrentGroup(); }
        }

        static string Id(Object o) => o ? o.GetEntityId().ToString() : null;
        static object V(Vector3 v) => new[]{v.x,v.y,v.z};
        static Vector3 Vec(JObject a,string key,Vector3 fallback)
        {
            if(a[key]==null) return fallback;
            if(a[key] is not JArray ar || ar.Count!=3 || ar.Any(x=>
                (x.Type!=JTokenType.Integer && x.Type!=JTokenType.Float) || !float.IsFinite((float)x)))
                throw new ArgumentException(key+" must contain three finite numbers");
            return new Vector3((float)ar[0],(float)ar[1],(float)ar[2]);
        }
        static GameObject Target(JObject args)
        {
            string key=(string)args["target"];
            if(string.IsNullOrWhiteSpace(key)) throw new ArgumentException("Supply target as a scene path or instance ID string.");
            bool path=key.Contains("/");
            var matches=SceneManager.GetActiveScene().GetRootGameObjects()
                .SelectMany(root=>root.GetComponentsInChildren<Transform>(true))
                .Where(t=>path ? AnimationUtility.CalculateTransformPath(t,null)==key.TrimStart('/') :
                    t.name==key || Id(t.gameObject)==key || Id(t)==key)
                .Take(2).ToArray();
            if(matches.Length!=1) throw new ArgumentException("Expected one active-scene target for "+key+"; use its current GameObject ID.");
            return matches[0].gameObject;
        }
    }
}




