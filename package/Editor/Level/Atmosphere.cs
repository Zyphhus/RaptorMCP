using System;
using System.Linq;
using System.Reflection;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace RaptorMcp
{
    internal static partial class Bridge
    {
        static void RegisterAtmosphere()
        {
            Add("atmosphere_inspect","Read active scene fog, ambient colors, ambient intensity, skybox material and assigned sun and effectiveSun. Colors are #RRGGBB.",false,Atmosphere);
            Add("fog_edit","Change scene fog. Optional enabled, color #RRGGBB, mode linear/exp/exp2, density 0..1, start and end distances in metres. Does not affect volumetric fog.",true,EditFog);
            Add("ambient_edit","Change ambient lighting. mode flat/trilight/skybox. Use skyColor for flat color or upper hemisphere, equatorColor and groundColor for gradient, intensity 0..8 for skybox.",true,EditAmbient);
            Add("skybox_set","Assign a Unity Skybox/ shader material by material path or clear with clear:true. No material edits or rebake.",true,SetSkybox);
            Add("sun_assign","Assign the active scene directional light target as RenderSettings sun, or clear with clear:true.",true,AssignSun);
        }

        static UnityEngine.Object SceneEnvironment()
        {
            // RenderSettings is per scene. Unity exposes setters but the backing
            // object for Undo is internal. Refuse the edit if unavailable.
            var getter=typeof(RenderSettings).GetMethod("GetRenderSettings",BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic);
            var settings=getter?.Invoke(null,null) as UnityEngine.Object;
            if(!settings)throw new InvalidOperationException("Cannot record RenderSettings Undo in this editor.");
            return settings;
        }

        static void RecordEnvironment(string label)=>Undo.RegisterCompleteObjectUndo(SceneEnvironment(),label);

        // RenderSettings.sun can report the effective directional light when
        // the scene has no explicit sun reference. Read the serialized slot.
        static Light AssignedSun()
        {
            using(var settings=new SerializedObject(SceneEnvironment()))
            {
                var slot=settings.FindProperty("m_Sun");
                if(slot==null)throw new InvalidOperationException("Missing serialized sun setting.");
                return slot.objectReferenceValue as Light;
            }
        }

        static object Atmosphere(JObject a)
        {
            string Hex(Color c)=>"#"+ColorUtility.ToHtmlStringRGB(c);
            var sun=AssignedSun();
            var effective=RenderSettings.sun;
            var sky=RenderSettings.skybox;
            return new {
                fog=new {enabled=RenderSettings.fog,color=Hex(RenderSettings.fogColor),
                    mode=RenderSettings.fogMode==FogMode.Linear?"linear":RenderSettings.fogMode==FogMode.Exponential?"exp":"exp2",
                    density=RenderSettings.fogDensity,start=RenderSettings.fogStartDistance,end=RenderSettings.fogEndDistance},
                ambient=new {mode=RenderSettings.ambientMode.ToString().ToLowerInvariant(),
                    skyColor=Hex(RenderSettings.ambientSkyColor),equatorColor=Hex(RenderSettings.ambientEquatorColor),
                    groundColor=Hex(RenderSettings.ambientGroundColor),intensity=RenderSettings.ambientIntensity},
                skybox=sky?new {name=sky.name,path=AssetDatabase.GetAssetPath(sky),shader=sky.shader?sky.shader.name:null}:null,
                effectiveSun=effective&&effective.gameObject.scene==SceneManager.GetActiveScene()?Id(effective.gameObject):null,
                sun=sun&&sun.gameObject.scene==SceneManager.GetActiveScene()?Id(sun.gameObject):null
            };
        }

        static object EditFog(JObject a)
        {
            if(!new[]{"mode","color","density","start","end","enabled"}.Any(k=>a[k]!=null))
                throw new ArgumentException("Supply a fog setting.");
            var mode=a["mode"]==null?RenderSettings.fogMode:((string)a["mode"]) switch {
                "linear"=>FogMode.Linear,"exp"=>FogMode.Exponential,"exp2"=>FogMode.ExponentialSquared,
                _=>throw new ArgumentException("Use linear, exp or exp2.")};
            float start=LevelNumber(a,"start",RenderSettings.fogStartDistance,0,1000000);
            float end=LevelNumber(a,"end",RenderSettings.fogEndDistance,0,1000000);
            if((mode==FogMode.Linear||a["start"]!=null||a["end"]!=null)&&end<=start)
                throw new ArgumentException("Fog end must be beyond start.");
            var color=LevelColor(a,RenderSettings.fogColor);
            var density=LevelNumber(a,"density",RenderSettings.fogDensity,0,1);
            bool enabled=a["enabled"]==null?RenderSettings.fog:LevelFlag(a,"enabled");
            RecordEnvironment("Edit fog");
            RenderSettings.fogMode=mode;RenderSettings.fogColor=color;RenderSettings.fogDensity=density;
            RenderSettings.fogStartDistance=start;RenderSettings.fogEndDistance=end;RenderSettings.fog=enabled;
            return Atmosphere(a);
        }

        static object EditAmbient(JObject a)
        {
            if(!new[]{"mode","skyColor","equatorColor","groundColor","intensity"}.Any(k=>a[k]!=null))
                throw new ArgumentException("Supply an ambient setting.");
            var mode=a["mode"]==null?RenderSettings.ambientMode:((string)a["mode"]) switch {
                "flat"=>AmbientMode.Flat,"trilight"=>AmbientMode.Trilight,"skybox"=>AmbientMode.Skybox,
                _=>throw new ArgumentException("Use flat, trilight or skybox.")};
            Color Read(string k,Color c)=>a[k]==null?c:LevelColor(new JObject{["color"]=a[k]},c);
            var sky=Read("skyColor",RenderSettings.ambientSkyColor);
            var mid=Read("equatorColor",RenderSettings.ambientEquatorColor);
            var ground=Read("groundColor",RenderSettings.ambientGroundColor);
            var intensity=LevelNumber(a,"intensity",RenderSettings.ambientIntensity,0,8);
            RecordEnvironment("Edit ambient light");
            RenderSettings.ambientMode=mode;
            if(a["skyColor"]!=null)RenderSettings.ambientSkyColor=sky;
            if(a["equatorColor"]!=null)RenderSettings.ambientEquatorColor=mid;
            if(a["groundColor"]!=null)RenderSettings.ambientGroundColor=ground;
            if(a["intensity"]!=null)RenderSettings.ambientIntensity=intensity;
            return Atmosphere(a);
        }

        static object SetSkybox(JObject a)
        {
            bool clear=LevelFlag(a,"clear");
            if(clear==(a["material"]!=null))throw new ArgumentException("Supply either material or clear:true.");
            var sky=clear?null:GeoMaterial(a);
            if(!clear&&(!sky||!sky.shader||!sky.shader.name.StartsWith("Skybox/",StringComparison.Ordinal)))
                throw new ArgumentException("Use a material with a Skybox/ shader.");
            RecordEnvironment("Assign skybox");
            RenderSettings.skybox=sky;
            return Atmosphere(a);
        }

        static object AssignSun(JObject a)
        {
            bool clear=LevelFlag(a,"clear");
            if(clear==(a["target"]!=null))throw new ArgumentException("Supply either target or clear:true.");
            var sun=clear?null:Target(a).GetComponent<Light>();
            if(!clear&&(!sun||sun.type!=LightType.Directional||!sun.isActiveAndEnabled))
                throw new ArgumentException("Choose an enabled directional light.");
            RecordEnvironment("Assign sun");
            RenderSettings.sun=sun;
            return Atmosphere(a);
        }
    }
}
