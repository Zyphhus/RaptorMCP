using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;

namespace RaptorMcp
{
    internal static partial class Bridge
    {
        static void RegisterPlayInput()
        {
            Add("play_input","Play Mode only. Run 1..32 virtual keyboard steps in Unity. Each step has seconds (0.02..30) and keys (W,A,S,D,Space,LeftShift,LeftCtrl,E, or [] to release). Up to 30 seconds total. Drives current game bindings. Stops on scene changes or pause.",false,BeginKeyboardRun);
            Add("play_input_status","Read virtual keyboard progress and stop reason. Index is zero-based and elapsed is measured in real seconds.",false,a=>KeyboardStatus());
            Add("play_input_stop","Release and remove this bridge's Unity test keyboard immediately. Leaves physical devices alone.",false,a=>{EndKeyboardRun("stopped");return KeyboardStatus();});
        }

        sealed class KeyboardRun
        {
            internal Keyboard device,previous;
            internal Scene scene;
            internal Key[][] keys;
            internal double[] ends;
            internal double created,started=-1,elapsed;
            internal int index=-1;
            internal string reason="running";
            internal bool active,missedStep;
            internal AutoPath route;
            internal double Duration=>ends[ends.Length-1];
        }

        static KeyboardRun keyboardRun;

        static object KeyboardStatus()
        {
            var run=keyboardRun;
            return new {running=run?.active??false,reason=run?.reason??"idle",index=run?.index??-1,
                count=run?.keys.Length??0,elapsed=run?.elapsed??0,duration=run?.Duration??0};
        }

        static object BeginKeyboardRun(JObject a)
        {
            if(!Application.isPlaying || EditorApplication.isPaused || !EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Run the game and unpause first.");
            if(keyboardRun?.active==true)throw new InvalidOperationException("Stop the current sequence first.");
            if(activeCapture?.input!=null && activeCapture.reason==null)
                throw new InvalidOperationException("Wait for the combined test to finish settling or use play_cancel.");
            if(a["sequence"] is not JArray steps || steps.Count<1 || steps.Count>32)
                throw new ArgumentException("Provide 1..32 steps.");
            var keys=new Key[steps.Count][];
            var ends=new double[steps.Count];
            double total=0;
            var allowed=new[]{Key.W,Key.A,Key.S,Key.D,Key.Space,Key.LeftShift,Key.LeftCtrl,Key.E};
            for(int i=0;i<steps.Count;i++)
            {
                if(steps[i] is not JObject step || step["seconds"]==null || step["keys"] is not JArray list || list.Count>8)
                    throw new ArgumentException("Each step needs seconds and a keys array.");
                var set=new HashSet<Key>();
                foreach(var token in list)
                {
                    int at=Array.FindIndex(allowed,k=>token.Type==JTokenType.String &&
                        string.Equals(k.ToString(),(string)token,StringComparison.OrdinalIgnoreCase));
                    if(at<0 || !set.Add(allowed[at]))throw new ArgumentException("Unsupported or repeated key at step "+i);
                }
                keys[i]=new Key[set.Count];
                set.CopyTo(keys[i]);
                total+=LevelNumber(step,"seconds",0,.02f,30);
                if(total>30.00001)throw new ArgumentException("Maximum input duration is 30 seconds.");
                ends[i]=total;
            }
            var run=new KeyboardRun {keys=keys,ends=ends,previous=Keyboard.current,scene=SceneManager.GetActiveScene(),
                created=EditorApplication.timeSinceStartup,active=true};
            keyboardRun=run;
            try
            {
                run.device=InputSystem.AddDevice<Keyboard>("RaptorMcpTestKeyboard");
                if(!run.device.added || !run.device.enabled)throw new InvalidOperationException("Test keyboard unavailable.");
                InputSystem.onAfterUpdate+=DriveTestKeyboard;
                EditorApplication.update+=WatchTestKeyboard;
                EditorApplication.playModeStateChanged-=KeyboardModeChange;
                EditorApplication.playModeStateChanged+=KeyboardModeChange;
                AssemblyReloadEvents.beforeAssemblyReload+=KeyboardReload;
                return KeyboardStatus();
            }
            catch {EndKeyboardRun("initialization error");throw;}
        }

        static void KeyboardReload()=>EndKeyboardRun("reload");
        static void KeyboardModeChange(PlayModeStateChange change)
        {
            if(change==PlayModeStateChange.ExitingPlayMode || change==PlayModeStateChange.EnteredEditMode)
            {
                EditorApplication.playModeStateChanged-=KeyboardModeChange;
                EndKeyboardRun("play ended");
                keyboardRun=null;
            }
        }

        static void WatchTestKeyboard()
        {
            var run=keyboardRun;
            if(run?.active!=true)return;
            if(!Application.isPlaying || !EditorApplication.isPlayingOrWillChangePlaymode)EndKeyboardRun("play ended");
            else if(EditorApplication.isPaused)EndKeyboardRun("paused");
            else if(activeCapture?.input==run && !Mathf.Approximately(Time.timeScale,1f))
                EndKeyboardRun("time scale changed");
            else if(run.scene!=SceneManager.GetActiveScene())EndKeyboardRun("scene changed");
            else if(!run.device.added || !run.device.enabled)EndKeyboardRun("device unavailable");
            else if(run.route?.result!=null)EndKeyboardRun(run.route.result);
            else if(run.index==run.keys.Length)EndKeyboardRun(run.missedStep?"missed input step":"completed");
            else if(EditorApplication.timeSinceStartup-run.created>run.Duration+5)EndKeyboardRun("input update timeout");
        }

        static void DriveTestKeyboard()
        {
            var run=keyboardRun;
            if(run?.active!=true || run.index==run.keys.Length || !Application.isPlaying ||
               EditorApplication.isPaused || run.scene!=SceneManager.GetActiveScene() || !run.device.added)return;
            var type=InputState.currentUpdateType;
            if(type!=InputUpdateType.Dynamic && type!=InputUpdateType.Fixed && type!=InputUpdateType.Manual)return;
            double now=EditorApplication.timeSinceStartup;
            if(run.started<0)run.started=now;
            run.elapsed=Math.Min(run.Duration,Math.Max(0,now-run.started));
            if(run.route!=null)
            {
                if(run.route.result!=null)return;
                run.index=0;
                run.device.MakeCurrent();
                try{InputState.Change(run.device,SteerPath(run));}
                catch(Exception e)
                {
                    run.route.result="input error: "+e.GetBaseException().Message;
                    InputState.Change(run.device,new KeyboardState());
                }
                return;
            }
            int next=0;
            while(next<run.keys.Length && run.elapsed>=run.ends[next])next++;
            if(next>run.index+1)run.missedStep=true;
            run.index=next;
            run.device.MakeCurrent();
            // Apply only to this virtual keyboard in the game update. Queued events can be routed to the editor when unfocused.
            InputState.Change(run.device,next==run.keys.Length?new KeyboardState():new KeyboardState(run.keys[next]));
        }

        static void EndKeyboardRun(string reason)
        {
            var run=keyboardRun;
            if(run?.active!=true)return;
            run.active=false;
            run.reason=reason;
            if(activeCapture?.input==run && activeCapture.reason==null)
            {
                if(reason!="completed")EndCapture(reason=="cancelled"?reason:"input "+reason);
                else if(run.route!=null)EndCapture("complete");
            }
            InputSystem.onAfterUpdate-=DriveTestKeyboard;
            EditorApplication.update-=WatchTestKeyboard;
            AssemblyReloadEvents.beforeAssemblyReload-=KeyboardReload;
            var device=run.device;
            var previous=run.previous;
            run.device=null;
            run.previous=null;
            bool restore=Keyboard.current==device || Keyboard.current==null;
            try
            {
                if(device?.added==true)InputSystem.RemoveDevice(device);
            }
            finally
            {
                if(restore && previous?.added==true)previous.MakeCurrent();
            }
        }
    }
}

