using System;
using Newtonsoft.Json.Linq;
using Raptor.EditorTools;
using UnityEditor;
using UnityEngine.SceneManagement;

namespace RaptorMcp
{
    internal static partial class Bridge
    {
        static void RegisterBakeCommands()
        {
            Add("light_bake_start","Start RAPTOR's Unity lightmapper on one clean saved scene. Writes lighting assets outside Undo. Only on explicit request with confirm=true. Poll light_backends for progress. No Bakery or automatic scene saving.",false,a=>BakeCommand(a,false));
            Add("light_bake_cancel","Cancel the current RAPTOR Unity bake, including one started manually. Requires confirm=true and a single loaded scene. Does not restore previous baked files.",false,a=>BakeCommand(a,true));
        }

        static object BakeCommand(JObject a,bool cancel)
        {
            if(a["confirm"]?.Type!=JTokenType.Boolean || !(bool)a["confirm"])
                throw new ArgumentException("Explicit confirm=true required.");
            var scene=SceneManager.GetActiveScene();
            if(SceneManager.sceneCount!=1 || string.IsNullOrEmpty(scene.path))
                throw new InvalidOperationException("Requires one saved scene.");
            var b=RaptorBakeBackends.Active;
            if(!b.IsAvailable || b.Id!="Unity")
                throw new InvalidOperationException("Select RAPTOR's Unity baking backend first.");
            if(cancel)
            {
                if(!b.Running || b is not IRaptorBakeCancel stop || (b.Caps & RaptorBakeCaps.Cancel)==0)
                    throw new InvalidOperationException("No cancellable Unity bake.");
                stop.Cancel();
            }
            else
            {
                if(b.Running || Lightmapping.isRunning)throw new InvalidOperationException("Bake already running.");
                if(scene.isDirty)throw new InvalidOperationException("Scene has unsaved changes.");
                var reason=b.BlockReason();
                if(reason!=null)throw new InvalidOperationException(reason);
                b.Start();
                if(!b.Running)throw new InvalidOperationException("Bake did not start. Check the Unity Console.");
            }
            return new {backend=b.Id,running=b.Running,cancelRequested=cancel,summary=b.Summary(null)};
        }
    }
}
