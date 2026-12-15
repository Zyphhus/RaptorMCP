using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEditor;

namespace RaptorMcp
{
    internal static partial class Bridge
    {
        static void RegisterPlayTests()
        {
            RegisterTelemetry();
            RegisterPlayInput();
            RegisterPlayLogic();
            Add("play_test","Start a movement recording and Unity virtual keyboard sequence together in unpaused Play Mode at normal time scale. Optional target controller and settle (0..5 seconds after input, default .4). Use play_report then play_check.",false,StartPlayTest);
            Add("play_check","Evaluate a completed movement recording. Supply any of minDistance, maxDistance (horizontal path), minRise, maxDrop (metres), minJumps, minLandings, maxBlocked (seconds), grounded (final). Returns observed values and failures.",false,CheckPlayTest);
            Add("play_cancel","Stop both the current controller recording and virtual keyboard sequence. Does not rewind gameplay.",false,a=>{
                EndKeyboardRun("cancelled");
                if(activeCapture?.reason==null && activeCapture!=null)EndCapture("cancelled");
                return KeyboardStatus();
            });
        }

        static object StartPlayTest(JObject a)
        {
            if(EditorApplication.isPaused||!Mathf.Approximately(Time.timeScale,1))
                throw new InvalidOperationException("Resume at normal speed before a combined test.");
            var body=TelemetryTarget(a);
            if(activeCapture!=null&&activeCapture.reason==null)throw new InvalidOperationException("Recording in progress.");
            var settle=LevelNumber(a,"settle",.4f,0,5);
            var input=BeginKeyboardRun(a);
            try
            {
                var seconds=Math.Max(.25,keyboardRun.Duration+settle);
                BeginTelemetry(new JObject{["target"]=Id(body.gameObject),["seconds"]=seconds});
                activeCapture.input=keyboardRun;
                return new {target=Id(body.gameObject),input,seconds};
            }
            catch {EndKeyboardRun("capture unavailable");throw;}
        }

        static object CheckPlayTest(JObject a)
        {
            ReadTelemetry(false);
            var c=activeCapture;
            if(c.reason==null)throw new InvalidOperationException("Recording still in progress.");
            var failures=new List<string>();
            var observed=new Dictionary<string,object>();
            void Check(string k,float v,bool min)
            {
                if(a[k]==null)return;
                float threshold=LevelNumber(a,k,0,0,1000000);
                observed.Add(k,v);
                if(min?v<threshold:v>threshold)failures.Add(k);
            }
            Check("minDistance",c.distance,true);Check("maxDistance",c.distance,false);
            Check("minRise",c.rise,true);Check("maxDrop",c.drop,false);
            Check("minJumps",c.jumps,true);Check("minLandings",c.landings,true);
            Check("maxBlocked",c.blocked,false);
            if(a["grounded"]!=null)
            {
                observed.Add("grounded",c.grounded);
                if(LevelFlag(a,"grounded")!=c.grounded)failures.Add("grounded");
            }
            if(observed.Count==0)throw new ArgumentException("Supply at least one check.");
            // Manual captures may be deliberately stopped. Combined tests need the whole sequence.
            if(c.samples<2 || (c.reason!="complete" && (c.reason!="stopped" || c.input!=null)))
                failures.Add("incomplete");
            return new {passed=failures.Count==0,failures,observed,c.reason,c.samples};
        }
    }
}
