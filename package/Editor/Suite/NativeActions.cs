using System;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using Raptor.EditorTools;
using UnityEditor;
using UnityEditor.ShortcutManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RaptorMcp
{
    internal static partial class Bridge
    {
        static void RegisterNativeActions()
        {
            Add("suite_actions","List audited native RAPTOR command IDs and dispatch modes. Optional search. Interactive actions use current editor selection, tool, pane and pointer.",false,NativeActions);
            Add("suite_action","Dispatch one exact id from suite_actions with confirm=true. Native command may open dialogs, modify assets, or await input. Maintenance requires matching acknowledge=id. Requires one loaded scene. Verify outcome separately.",false,NativeAction);
            Add("suite_history","Perform one global Unity undo or redo, action undo|redo and confirm=true. Affects the most recent editor change regardless of origin. Requires one loaded scene.",false,History);
            Add("skip_light_volume","Set enabled=true to add the RAPTOR Skip Light Volume marker to target, false to remove it.",true,SkipVolume);
        }

        static readonly string[] KnownActions={
            "Main Menu/Component/RAPTOR/Block",
            "Main Menu/Component/RAPTOR/Group",
            "Main Menu/Component/RAPTOR/Model",
            "Main Menu/Component/RAPTOR/Skip Light Volume",
            "Main Menu/Tools/RAPTOR/Build Selected Model",
            "Main Menu/Tools/RAPTOR/Hotspot/Edit Sheet",
            "Main Menu/Tools/RAPTOR/Hotspot/Make Sheet from Selection",
            "Main Menu/Tools/RAPTOR/Hotspot/Make Tiling Copies",
            "Main Menu/Tools/RAPTOR/Hotspot/Patches",
            "Main Menu/Tools/RAPTOR/Maintenance/Rebuild Player Reference",
            "Main Menu/Tools/RAPTOR/Maintenance/Remove Old Files",
            "Main Menu/Tools/RAPTOR/Maintenance/Repair Tiling Copies",
            "Main Menu/Tools/RAPTOR/Maintenance/Sync Components Now",
            "Main Menu/Tools/RAPTOR/Open Editor",
            "Main Menu/Tools/RAPTOR/Render/Preview Settings",
            "RAPTOR/Apply Material",
            "RAPTOR/Blockout 1",
            "RAPTOR/Blockout 2",
            "RAPTOR/Blockout 3",
            "RAPTOR/Blockout 4",
            "RAPTOR/Blockout 5",
            "RAPTOR/Hide UI",
            "RAPTOR/Logic Comment",
            "RAPTOR/Logic Copy",
            "RAPTOR/Logic Cut",
            "RAPTOR/Logic Delete",
            "RAPTOR/Logic Duplicate",
            "RAPTOR/Logic Find",
            "RAPTOR/Logic Frame All",
            "RAPTOR/Logic Frame Selection",
            "RAPTOR/Logic Hold 2",
            "RAPTOR/Logic Hold Ctrl Num0",
            "RAPTOR/Logic Hold Ctrl Num2",
            "RAPTOR/Logic Hold E",
            "RAPTOR/Logic Hold G",
            "RAPTOR/Logic Hold H",
            "RAPTOR/Logic Hold L",
            "RAPTOR/Logic Hold Q",
            "RAPTOR/Logic Hold R",
            "RAPTOR/Logic Hold T",
            "RAPTOR/Logic Hold V",
            "RAPTOR/Logic Hold W",
            "RAPTOR/Logic Hold Y",
            "RAPTOR/Logic Nudge Down",
            "RAPTOR/Logic Nudge Left",
            "RAPTOR/Logic Nudge Right",
            "RAPTOR/Logic Nudge Up",
            "RAPTOR/Logic Paste",
            "RAPTOR/Logic Quick Add",
            "RAPTOR/Logic Select All",
            "RAPTOR/Materials",
            "RAPTOR/Measure Tool",
            "RAPTOR/Mesh Align Objects To Workplane",
            "RAPTOR/Mesh Align To Target",
            "RAPTOR/Mesh Align Workplane To Object",
            "RAPTOR/Mesh Bevel",
            "RAPTOR/Mesh Bevel Tool",
            "RAPTOR/Mesh Block Tool",
            "RAPTOR/Mesh Bridge Tool",
            "RAPTOR/Mesh Center Origin",
            "RAPTOR/Mesh Clear Rotation Scale",
            "RAPTOR/Mesh Clip Caps",
            "RAPTOR/Mesh Clipping Tool",
            "RAPTOR/Mesh Collapse",
            "RAPTOR/Mesh Connect",
            "RAPTOR/Mesh Cycle Selection Mode",
            "RAPTOR/Mesh Default Normals",
            "RAPTOR/Mesh Displacement Tool",
            "RAPTOR/Mesh Dissolve Combine",
            "RAPTOR/Mesh Edge Arch Tool",
            "RAPTOR/Mesh Edge Mode",
            "RAPTOR/Mesh Extend Detach",
            "RAPTOR/Mesh Face Mode",
            "RAPTOR/Mesh Fill Hole",
            "RAPTOR/Mesh Frame Selection",
            "RAPTOR/Mesh Grid Larger",
            "RAPTOR/Mesh Grid Smaller",
            "RAPTOR/Mesh Grow Selection",
            "RAPTOR/Mesh Hard Normals Hide",
            "RAPTOR/Mesh Hotspot",
            "RAPTOR/Mesh Hotspot Each Face",
            "RAPTOR/Mesh Inset",
            "RAPTOR/Mesh Invert Selection",
            "RAPTOR/Mesh Knife Tool",
            "RAPTOR/Mesh Lift Material",
            "RAPTOR/Mesh Maximize View",
            "RAPTOR/Mesh Merge",
            "RAPTOR/Mesh Mirror Tool",
            "RAPTOR/Mesh Move Path Trace Down",
            "RAPTOR/Mesh Move Tool",
            "RAPTOR/Mesh Nudge Down",
            "RAPTOR/Mesh Nudge Left",
            "RAPTOR/Mesh Nudge Right",
            "RAPTOR/Mesh Nudge Up",
            "RAPTOR/Mesh Object Mode",
            "RAPTOR/Mesh Path Extrude",
            "RAPTOR/Mesh Pick Workplane",
            "RAPTOR/Mesh Pivot",
            "RAPTOR/Mesh Polygon Tool",
            "RAPTOR/Mesh Redo",
            "RAPTOR/Mesh Redo (Shift)",
            "RAPTOR/Mesh Repeat Last",
            "RAPTOR/Mesh Resize",
            "RAPTOR/Mesh Rotate To Target",
            "RAPTOR/Mesh Scale",
            "RAPTOR/Mesh Select Gizmo",
            "RAPTOR/Mesh Select Loop",
            "RAPTOR/Mesh Select Ribs",
            "RAPTOR/Mesh Select Ring Thicken",
            "RAPTOR/Mesh Set Origin To Target",
            "RAPTOR/Mesh Shrink Selection",
            "RAPTOR/Mesh Snap Edge To Edge",
            "RAPTOR/Mesh Snap To Grid",
            "RAPTOR/Mesh Snap To Vertex Bridge",
            "RAPTOR/Mesh Soft Normals",
            "RAPTOR/Mesh Split Extract Separate",
            "RAPTOR/Mesh Texture Rotate Left",
            "RAPTOR/Mesh Texture Rotate Right",
            "RAPTOR/Mesh Texture Scale Down",
            "RAPTOR/Mesh Texture Scale Up",
            "RAPTOR/Mesh Texture Shift Down",
            "RAPTOR/Mesh Texture Shift Left",
            "RAPTOR/Mesh Texture Shift Right",
            "RAPTOR/Mesh Texture Shift Up",
            "RAPTOR/Mesh Undo",
            "RAPTOR/Mesh Unhide Faces",
            "RAPTOR/Mesh Vertex Mode",
            "RAPTOR/Mesh Weld UVs",
            "RAPTOR/Rotate Tool",
            "RAPTOR/Select Tool"
        };

        static void NativeConfirm(JObject a)
        {
            if(a["confirm"]?.Type!=JTokenType.Boolean || !(bool)a["confirm"])
                throw new ArgumentException("Require explicit confirm=true.");
            if(SceneManager.sceneCount!=1)throw new InvalidOperationException("Requires one loaded scene.");
        }

        static object History(JObject a)
        {
            NativeConfirm(a);
            string action=(string)a["action"];
            if(action=="undo")Undo.PerformUndo();
            else if(action=="redo")Undo.PerformRedo();
            else throw new ArgumentException("Use undo or redo.");
            return new{dispatched=action};
        }

        static object SkipVolume(JObject a)
        {
            var go=Target(a);
            if((go.hideFlags&HideFlags.NotEditable)!=0 || PrefabUtility.IsPartOfPrefabInstance(go))throw new ArgumentException("Choose editable non-prefab object.");
            var type=TypeCache.GetTypesDerivedFrom<MonoBehaviour>().SingleOrDefault(t=>t.Name=="RaptorSkipLightVolume" && t.Assembly.GetName().Name=="RaptorRender.Runtime");
            if(type==null)throw new InvalidOperationException("RAPTOR Render unavailable.");
            bool enabled=(bool)a["enabled"];
            var component=go.GetComponent(type);
            if(enabled && !component)Undo.AddComponent(go,type);
            else if(!enabled && component)Undo.DestroyObjectImmediate(component);
            return new{target=Id(go),enabled=go.GetComponent(type)!=null};
        }

        static Dictionary<string,MethodInfo> NativeHandlers()
        {
            var result=new Dictionary<string,MethodInfo>(StringComparer.Ordinal);
            foreach(var m in TypeCache.GetMethodsWithAttribute<ShortcutAttribute>())
            {
                string assembly=m.DeclaringType.Assembly.GetName().Name;
                if(assembly!="Raptor.Editor" && assembly!="Raptor.Logic.Editor" && assembly!="RaptorRender.Editor")continue;
                var p=m.GetParameters();
                if(!m.IsStatic || p.Length>1 || (p.Length==1 && p[0].ParameterType!=typeof(ShortcutArguments)))continue;
                foreach(var att in m.CustomAttributes.Where(t=>typeof(ShortcutAttribute).IsAssignableFrom(t.AttributeType)))
                    if(att.ConstructorArguments.Count>0 && att.ConstructorArguments[0].Value is string id && KnownActions.Contains(id))
                        result[id]=m;
            }
            return result;
        }

        static string NativeMode(string id,Dictionary<string,MethodInfo> handlers)
        {
            if(id.StartsWith("Main Menu/Tools/RAPTOR/",StringComparison.Ordinal))return "menu";
            if(id.StartsWith("Main Menu/Component/",StringComparison.Ordinal))return "component";
            return handlers.ContainsKey(id)?"shortcut":"manual";
        }

        static object NativeActions(JObject a)
        {
            string search=(string)a["search"]??"";
            var handlers=NativeHandlers();
            var available=ShortcutManager.instance.GetAvailableShortcutIds().ToHashSet();
            var items=KnownActions.Where(id=>id.IndexOf(search,StringComparison.OrdinalIgnoreCase)>=0)
                .Select(id=>new{id,mode=NativeMode(id,handlers),registered=available.Contains(id),maintenance=id.Contains("/Maintenance/")}).ToArray();
            return new{total=items.Length,items};
        }

        static object NativeAction(JObject a)
        {
            NativeConfirm(a);
            var id=(string)a["id"];
            if(!KnownActions.Contains(id)||!ShortcutManager.instance.GetAvailableShortcutIds().Contains(id))
                throw new ArgumentException("Unknown or unavailable command.");
            if(id.Contains("/Maintenance/") && (string)a["acknowledge"]!=id)
                throw new ArgumentException("Maintenance can change or delete project assets. Explicitly acknowledge the exact command ID.");
            var handlers=NativeHandlers();
            var mode=NativeMode(id,handlers);
            if(mode=="menu" || mode=="component")
            {
                if(!EditorApplication.ExecuteMenuItem(id.Substring("Main Menu/".Length)))
                    throw new InvalidOperationException("Menu unavailable in this context.");
            }
            else if(mode=="shortcut")
            {
                var window=RaptorSuiteApi.CurrentSuite;
                if(!window || EditorWindow.focusedWindow!=window)
                    throw new InvalidOperationException("Focus RAPTOR with suite_open and prepare the tool and selection first.");
                var method=handlers[id];
                if(method.GetParameters().Length==0)method.Invoke(null,null);
                else
                {
                    var args=new ShortcutArguments{context=window,stage=ShortcutStage.End};
                    if(method.IsDefined(typeof(ClutchShortcutAttribute),false))
                    {
                        args.stage=ShortcutStage.Begin;
                        try{method.Invoke(null,new object[]{args});}
                        finally{args.stage=ShortcutStage.End;method.Invoke(null,new object[]{args});}
                    }
                    else method.Invoke(null,new object[]{args});
                }
            }
            else throw new InvalidOperationException("This binding requires interactive input.");
            return new{id,mode,dispatched=true,verified=false};
        }
    }
}
