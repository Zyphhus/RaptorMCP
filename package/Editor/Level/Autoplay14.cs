using System;
using System.Linq;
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
        static void RegisterAutoplay14()
        {
            Add("play_route","In unpaused Play Mode, follow 2..128 world feet points using live CharacterController feedback and virtual WASD. Starts at current position. Optional target, seconds (1..30 default 15), tolerance (.15..1 m default .45), stuckSeconds (.4..5 default 1.2), jumpAt (zero-based destination index for a required jump), autoJump (one recovery attempt per stalled leg). Assumes standard controls and player-relative movement. Use play_route_status, play_report or play_cancel.",false,BeginPath);
            Add("play_route_status","Inspect current or latest autonomous route on the bridge keyboard. Reports passed, reason, last position, current destination and progress, jump attempts and measured jumps. Starting another keyboard run replaces it.",false,a=>PathStatus());
        }

        sealed class AutoPath
        {
            internal CharacterController body;
            internal ControllerCapture capture;
            internal Vector3[] points;
            internal Vector3 position;
            internal int index,jumpAt,attempts,jumpsBefore;
            internal float tolerance,stuckSeconds,best=float.PositiveInfinity;
            internal double advanced,settled=-1,pressUntil=-1;
            internal bool automatic,retried,requested;
            internal string result;
        }

        static object BeginPath(JObject a)
        {
            if(EditorApplication.isPaused || !Mathf.Approximately(Time.timeScale,1))
                throw new InvalidOperationException("Resume at normal speed first.");
            var body=TelemetryTarget(a);
            if(a["points"] is not JArray points || points.Count<2 || points.Count>128)
                throw new ArgumentException("Supply 2..128 feet points.");
            var path=new AutoPath{
                body=body,position=body.transform.position,points=points.Select(SpatialPoint).ToArray(),
                tolerance=LevelNumber(a,"tolerance",.45f,.15f,1f),
                stuckSeconds=LevelNumber(a,"stuckSeconds",1.2f,.4f,5f),
                automatic=LevelFlag(a,"autoJump"),
                jumpAt=a["jumpAt"]==null?-1:GeoInteger(a["jumpAt"],"jumpAt",0,points.Count-1)
            };
            foreach(var p in path.points)CheckPatternPoint(p);
            var seconds=LevelNumber(a,"seconds",15,1,30);
            StartPlayTest(new JObject{
                ["target"]=Id(body.gameObject),["settle"]=0,
                ["sequence"]=new JArray(new JObject{["seconds"]=seconds,["keys"]=new JArray()})
            });
            path.capture=activeCapture;
            keyboardRun.route=path;
            return PathStatus();
        }

        static object PathStatus()
        {
            var run=keyboardRun;
            var p=run?.route;
            if(p==null || run.scene!=SceneManager.GetActiveScene())
                throw new InvalidOperationException("Start play_route in this scene first.");
            var next=p.points[Math.Min(p.index,p.points.Length-1)];
            return new{
                target=p.capture.target,running=run.active,passed=run.reason=="completed" && p.capture.reason=="complete",
                reason=run.reason,elapsed=run.elapsed,total=p.points.Length,reached=p.index,
                position=V(p.position),destination=V(next),distance=Vector3.Distance(p.position,next),
                jumpAttempts=p.attempts,jumps=p.capture.jumps,landings=p.capture.landings,
                stalledSeconds=run.elapsed-p.advanced
            };
        }

        static KeyboardState SteerPath(KeyboardRun run)
        {
            var p=run.route;
            var body=p.body;
            KeyboardState Finish(string reason){p.result=reason;return new KeyboardState();}
            if(!body || !body.enabled || !body.gameObject.activeInHierarchy || body.gameObject.scene!=run.scene || p.capture.reason!=null)
                return Finish("controller or capture stopped");
            if(!Mathf.Approximately(Time.timeScale,1))return Finish("time scale changed");
            p.position=body.transform.position;
            if(run.elapsed>=run.Duration)return Finish("timeout");
            Vector3 delta;
            float distance;
            bool grounded=body.isGrounded;
            while(true)
            {
                delta=p.points[p.index]-p.position;
                distance=delta.magnitude;
                bool required=p.index==p.jumpAt;
                if(required && !p.requested && grounded)
                {
                    p.jumpsBefore=p.capture.jumps;
                    p.requested=true;
                    p.attempts++;
                    p.pressUntil=run.elapsed+.09;
                    p.advanced=run.elapsed;
                }
                if(distance>p.tolerance || !grounded || (required && (!p.requested || p.capture.jumps<=p.jumpsBefore)))
                    break;
                if(p.index==p.points.Length-1)
                {
                    if(p.settled<0)p.settled=run.elapsed;
                    if(run.elapsed-p.settled<.2)return new KeyboardState();
                    p.index++;
                    return Finish("completed");
                }
                p.index++;
                p.best=float.PositiveInfinity;
                p.advanced=run.elapsed;
                p.retried=false;
            }
            p.settled=-1;
            if(distance<p.best-.035f)
            {
                p.best=distance;
                p.advanced=run.elapsed;
            }
            if(run.elapsed-p.advanced>=p.stuckSeconds)
            {
                if(p.automatic && grounded && !p.retried)
                {
                    p.attempts++;
                    p.retried=true;
                    p.pressUntil=run.elapsed+.09;
                    p.advanced=run.elapsed;
                }
                else if(grounded || run.elapsed-p.advanced>=p.stuckSeconds+1.5)
                    return Finish(p.index==p.jumpAt && p.capture.jumps<=p.jumpsBefore?"jump failed":"stuck");
            }
            // Brake near the destination, especially while airborne. Heading is
            // recomputed on every input update without rotating the player.
            var heading=Quaternion.Inverse(Quaternion.Euler(0,body.transform.eulerAngles.y,0));
            var local=heading*(delta-body.velocity*(grounded?.07f:.12f));
            float dead=p.tolerance*.45f;
            var keys=new KeyboardState();
            if(local.x>dead)keys.Set(Key.D,true);
            if(local.x< -dead)keys.Set(Key.A,true);
            if(local.z>dead)keys.Set(Key.W,true);
            if(local.z< -dead)keys.Set(Key.S,true);
            if(run.elapsed<p.pressUntil)keys.Set(Key.Space,true);
            return keys;
        }
    }
}

