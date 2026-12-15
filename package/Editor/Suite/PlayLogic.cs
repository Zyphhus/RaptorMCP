using System;
using System.Linq;
using Newtonsoft.Json.Linq;
using Raptor.Logic;
using RaptorLogic;
using UnityEditor;
using UnityEngine;

namespace RaptorMcp
{
    internal static partial class Bridge
    {
        static void RegisterPlayLogic()
        {
            Add("play_logic","Play Mode only. Read RAPTOR local host status and active-scene Logic objects with world poses. isOn, occupied and moving are null when the corresponding live capability is absent. Optional offset and limit 1..100.",false,PlayLogicSnapshot);
            Add("play_use","Play Mode only. Tap the local RAPTOR host use button once for the control in the player's view. Requires a running, unpaused local host. No hold duration or target override. Read play_logic afterward for state.",false,PlayLogicTap);
        }

        static object PlayLogicSnapshot(JObject a)
        {
            if(!EditorApplication.isPlaying || !Application.isPlaying)
                throw new InvalidOperationException("Enter Play Mode to inspect live Logic.");
            var host=RaptorLogicLocalHost.Instance;
            var world=host?host.World:null;
            var owners=LogicReader.Owners().Cast<RaptorLogicObject>().Select(o=>{
                int index=o.runtimeIndex;
                var bound=index>=0 && o.isActiveAndEnabled && world!=null;
                var mover=bound?world.Capability<ILogicMover>(index):null;
                var control=bound?world.Capability<ILogicUsable>(index):null;
                var volume=bound?world.Capability<ILogicVolume>(index):null;
                return new {
                    target=Id(o.gameObject), o.name, logicId=o.LogicId, active=o.isActiveAndEnabled,
                    position=V(o.transform.position), rotation=V(o.transform.eulerAngles),
                    capabilities=o.capabilities?.Where(c=>c!=null).Select(c=>c.kind).ToArray()??Array.Empty<string>(),
                    moving=mover?.IsMoving, isOn=control?.IsOn, occupied=volume?.IsAnyone
                };
            });
            return new {
                frame=Time.frameCount, paused=EditorApplication.isPaused,
                host=RaptorLogicHosts.Owner, localReady=host && host.isActiveAndEnabled && world!=null,
                steps=host?host.Steps:0, bindings=host?host.BindingCount:0,
                objects=LogicPage(a,owners)
            };
        }

        static object PlayLogicTap(JObject a)
        {
            var host=RaptorLogicLocalHost.Instance;
            if(!EditorApplication.isPlaying || !Application.isPlaying || EditorApplication.isPaused ||
               Time.timeScale<=0 || !host || !host.isActiveAndEnabled || host.World==null)
                throw new InvalidOperationException("A running, unpaused RAPTOR local Logic host is required. Check play_logic.");
            bool used;
            try {used=RaptorLogicLocalHost.Press();}
            finally {RaptorLogicLocalHost.Release();}
            return new {used,frame=Time.frameCount,steps=host.Steps};
        }
    }
}

