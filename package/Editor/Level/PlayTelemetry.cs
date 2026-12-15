using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RaptorMcp
{
    internal static partial class Bridge
    {
        static void RegisterTelemetry()
        {
            Add("play_player","Play Mode. Inspect active CharacterController position, velocity, grounded state and last movement collisions. Optional target defaults to the sole enabled controller.",false,PlayerTelemetry);
            Add("play_record","Play Mode. Begin one controller capture in the active scene. Optional target and seconds of game time (0.25..60, default 5). Overwrites the previous completed report. Stops after 120 real seconds.",false,BeginTelemetry);
            Add("play_report","Play Mode. Read current or completed controller capture. Jumps are upward takeoffs. Blocked seconds estimate side collisions with little planar movement, not player intent. Reports up to 120 trace points.",false,a=>ReadTelemetry(false));
            Add("play_stop","Play Mode. Stop the active capture and return its report. Leaves input and gameplay unchanged.",false,a=>ReadTelemetry(true));
        }

        static void RequireTelemetryPlay()
        {
            if(!EditorApplication.isPlaying || !EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
                throw new InvalidOperationException("Requires an active Play Mode session.");
        }

        static CharacterController TelemetryTarget(JObject args)
        {
            RequireTelemetryPlay();
            var candidates=args["target"]==null?LevelFind<CharacterController>():Target(args).GetComponents<CharacterController>();
            var active=candidates.Where(c=>c && c.enabled && c.gameObject.activeInHierarchy).ToArray();
            if(active.Length!=1)throw new ArgumentException("Choose one enabled CharacterController by target. Inspect level_inspect with kind controller.");
            return active[0];
        }

        static object PlayerTelemetry(JObject args)
        {
            var body=TelemetryTarget(args);
            return new {target=Id(body.gameObject),path=LevelPath(body.transform),position=V(body.transform.position),
                rotation=V(body.transform.eulerAngles),velocity=V(body.velocity),grounded=body.isGrounded,
                collisions=body.collisionFlags.ToString(),body.radius,body.height,body.stepOffset,body.slopeLimit,
                frame=Time.frameCount,gameTime=Time.timeAsDouble,paused=EditorApplication.isPaused};
        }

        sealed class ControllerCapture
        {
            internal KeyboardRun input;
            internal CharacterController body;
            internal Scene scene;
            internal string target,reason;
            internal Vector3 start,last;
            internal bool grounded;
            internal int frame,samples,jumps,landings,ceilingHits;
            internal bool againstCeiling;
            internal double previous,begin,deadline;
            internal float duration,distance,peak,rise,drop,blocked;
            internal readonly List<object> trace=new();
            internal double traceTime;
            internal void Point()
            {
                trace.Add(new {seconds=previous-begin,position=V(last),grounded});
                traceTime=previous;
            }
            internal object Report()=>new {
                target,recording=reason==null,reason,samples,seconds=previous-begin,requestedSeconds=duration,
                start=V(start),position=V(last),grounded,jumps,landings,ceilingHits,blockedSeconds=blocked,
                horizontalDistance=distance,peakSpeed=peak,maxRise=rise,maxDrop=drop,trace=trace.ToArray()
            };
        }

        static ControllerCapture activeCapture;

        static object BeginTelemetry(JObject args)
        {
            var body=TelemetryTarget(args);
            if(EditorApplication.isPaused)throw new InvalidOperationException("Resume gameplay before recording.");
            if(activeCapture!=null && activeCapture.reason==null)
                throw new InvalidOperationException("Capture already running. Use play_report or play_stop.");
            float duration=LevelNumber(args,"seconds",5,.25f,60);
            var now=Time.timeAsDouble;
            activeCapture=new ControllerCapture {
                body=body,scene=body.gameObject.scene,target=Id(body.gameObject),duration=duration,
                start=body.transform.position,last=body.transform.position,grounded=body.isGrounded,
                previous=now,begin=now,deadline=EditorApplication.timeSinceStartup+120,frame=Time.frameCount,samples=1,
                againstCeiling=(body.collisionFlags&CollisionFlags.Above)!=0
            };
            activeCapture.Point();
            EditorApplication.playModeStateChanged-=TelemetryModeChanged;
            EditorApplication.playModeStateChanged+=TelemetryModeChanged;
            EditorApplication.update+=SampleController;
            return activeCapture.Report();
        }

        static void TelemetryModeChanged(PlayModeStateChange state)
        {
            EditorApplication.update-=SampleController;
            EditorApplication.playModeStateChanged-=TelemetryModeChanged;
            activeCapture=null;
        }

        static void EndCapture(string reason)
        {
            EditorApplication.update-=SampleController;
            activeCapture.reason=reason;
            activeCapture.body=null;
            if(activeCapture.traceTime<activeCapture.previous)activeCapture.Point();
            if(reason!="stopped" && activeCapture.input?.active==true && activeCapture.input==keyboardRun)
                EndKeyboardRun("capture ended");
        }

        static void SampleController()
        {
            var c=activeCapture;
            if(c==null || c.reason!=null)return;
            // Combined tests drive keys in real time but measure movement in game time.
            // Keep this guard active during the final settling interval as well.
            if(c.input!=null && (EditorApplication.isPaused || !Mathf.Approximately(Time.timeScale,1f)))
            {
                EndCapture(EditorApplication.isPaused?"input paused":"input time scale changed");
                return;
            }
            var body=c.body;
            if(!body || !body.enabled || !body.gameObject.activeInHierarchy ||
               body.gameObject.scene!=c.scene || SceneManager.GetActiveScene()!=c.scene)
            {
                EndCapture("controller or scene changed");
                return;
            }
            if(EditorApplication.timeSinceStartup>=c.deadline){EndCapture("time limit");return;}
            var now=Time.timeAsDouble;
            if(Time.frameCount==c.frame || now<=c.previous)return;
            var dt=(float)(now-c.previous);
            var position=body.transform.position;
            var delta=position-c.last;
            float travel=new Vector2(delta.x,delta.z).magnitude;
            float speed=travel/dt;
            bool grounded=body.isGrounded;
            var flags=body.collisionFlags;
            bool ceiling=(flags&CollisionFlags.Above)!=0;
            if(!grounded && c.grounded && delta.y/dt>.5f)c.jumps++;
            if(grounded && !c.grounded)c.landings++;
            if(ceiling && !c.againstCeiling)c.ceilingHits++;
            if((flags&CollisionFlags.Sides)!=0 && speed<.1f)c.blocked+=dt;
            c.distance+=travel;
            c.peak=Mathf.Max(c.peak,speed);
            c.rise=Mathf.Max(c.rise,position.y-c.start.y);
            c.drop=Mathf.Max(c.drop,c.start.y-position.y);
            c.grounded=grounded;
            c.againstCeiling=ceiling;
            c.last=position;
            c.previous=now;
            c.frame=Time.frameCount;
            c.samples++;
            // A combined test cannot succeed before its final input update.
            if(c.previous-c.begin>=c.duration && c.input?.active!=true)EndCapture("complete");
            else if(c.trace.Count<119 && now-c.traceTime>=c.duration/118.0)c.Point();
        }

        static object ReadTelemetry(bool stop)
        {
            RequireTelemetryPlay();
            if(activeCapture==null || activeCapture.scene!=SceneManager.GetActiveScene())
                throw new InvalidOperationException("Start a capture in this scene with play_record.");
            if(stop && activeCapture.reason==null)
            {
                SampleController();
                if(activeCapture.reason==null)EndCapture("stopped");
            }
            return activeCapture.Report();
        }
    }
}
