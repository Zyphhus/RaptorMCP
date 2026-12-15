using System;
using System.Linq;
using Newtonsoft.Json.Linq;
using Raptor.Components;
using Raptor.EditorTools;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RaptorMcp
{
    internal static partial class Bridge
    {
        static object LevelLightPresets(JObject a)
        {
            var paths=LevelPaths("t:RaptorLightPreset",a);
            int offset=LevelOffset(a);
            var items=paths.Skip(offset).Take(LevelLimit(a)).Select(path=>{
                var p=LevelAsset<RaptorLightPreset>(path);
                return new { path, name=p.displayName,type=p.kind.ToString(),intensity=p.intensity,
                    color="#"+ColorUtility.ToHtmlStringRGB(p.color),range=p.kind==LightKind.Area?p.areaCutoff:p.range };
            }).ToArray();
            return new {backend=RaptorLightBackends.Active?.Id,total=paths.Length,offset,items};
        }

        static Color LevelColor(JObject a,Color fallback)
        {
            if(a["color"]==null)return fallback;
            var hex=a.Value<string>("color");
            if(hex==null || hex.Length!=7 || hex[0]!='#' || !ColorUtility.TryParseHtmlString(hex,out Color color))
                throw new ArgumentException("Expected color #RRGGBB.");
            return color;
        }

        static object LevelLightCreate(JObject a)
        {
            var backend=RaptorLightBackends.Active;
            if(backend==null || !backend.IsAvailable)throw new InvalidOperationException("No RAPTOR light backend available.");
            Vector3 pos=LevelPosition(a);
            Transform parent=LevelParent(a);
            var rotation=Quaternion.Euler(Vec(a,"rotation",new Vector3(90,0,0)));
            if(a["preset"]!=null && a["type"]!=null)throw new ArgumentException("Specify preset or type.");
            var source=a["preset"]==null ? null : LevelAsset<RaptorLightPreset>(a.Value<string>("preset"));
            var p=source ? UnityEngine.Object.Instantiate(source) : ScriptableObject.CreateInstance<RaptorLightPreset>();
            try
            {
                if(!source)
                {
                    switch((a.Value<string>("type")??"point").ToLowerInvariant())
                    {
                        case "point": p.kind=LightKind.Point; break;
                        case "spot": p.kind=LightKind.Spot; break;
                        case "area": p.kind=LightKind.Area; break;
                        default: throw new ArgumentException("Expected point, spot or area.");
                    }
                    p.displayName=p.kind+" Light";
                }
                if(a["coneAngle"]!=null && p.kind!=LightKind.Spot) throw new ArgumentException("Only spot lights have a cone angle.");
                p.coneAngle=LevelNumber(a,"coneAngle",p.coneAngle,1,179);
                p.innerAngle=Mathf.Min(p.innerAngle,p.coneAngle);
                p.intensity=LevelNumber(a,"intensity",p.intensity,0,1000000);
                if(p.kind==LightKind.Area)p.areaCutoff=LevelNumber(a,"range",p.areaCutoff,.01f,100000);
                else p.range=LevelNumber(a,"range",p.range,.01f,100000);
                p.color=LevelColor(a,p.color);
                if(a["color"]!=null)p.kelvin=0;
                string name=a.Value<string>("name")??p.displayName;
                const string title="Create RAPTOR light";
                var go=new GameObject(name);
                Undo.RegisterCreatedObjectUndo(go,title);
                if(parent)Undo.SetTransformParent(go.transform,parent,title);
                Undo.RecordObject(go.transform,title);
                go.transform.SetPositionAndRotation(pos,rotation);
                var marker=Undo.AddComponent<RaptorLight>(go);
                marker.presetGuid=source ? AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(source)) : "";
                marker.surfaceNormal=rotation*Vector3.forward;
                marker.offsetFromSurface=0;
                backend.Configure(go,p,marker.surfaceNormal,0);
                if(!backend.Owns(marker))throw new InvalidOperationException("Selected backend could not create this light.");
                go.transform.rotation=rotation;
                return new {light=LevelIdentity(go),backend=backend.Id,kind=p.kind.ToString()};
            }
            finally { UnityEngine.Object.DestroyImmediate(p); }
        }

        static object LevelLightEdit(JObject a)
        {
            var go=Target(a);
            var marker=go.GetComponent<RaptorLight>();
            var light=go.GetComponent<Light>();
            if(go.scene!=SceneManager.GetActiveScene() || !marker || !light ||
                (light.type!=LightType.Point && light.type!=LightType.Spot) ||
                (RaptorLightBackends.For(marker)?.Id!=RaptorLightBackends.UnityId && RaptorLightBackends.For(marker)?.Id!="Live"))
                throw new ArgumentException("Target must be an active-scene RAPTOR Live or Unity point or spot light.");
            if(a["coneAngle"]!=null && light.type!=LightType.Spot)throw new ArgumentException("Only spot lights have a cone angle.");
            if(!new[]{"position","rotation","range","intensity","color","coneAngle"}.Any(k=>a[k]!=null))
                throw new ArgumentException("Provide at least one light property.");
            var color=LevelColor(a,light.color);
            float intensity=LevelNumber(a,"intensity",light.intensity,0,1000000);
            float range=LevelNumber(a,"range",light.range,.01f,100000);
            float cone=LevelNumber(a,"coneAngle",light.spotAngle,1,179);
            var pos=Vec(a,"position",go.transform.position);
            var rotation=Vec(a,"rotation",go.transform.eulerAngles);
            var objects=new UnityEngine.Object[]{marker,go.transform,light};
            Undo.RecordObjects(objects,"Edit RAPTOR light");
            if(a["position"]!=null)go.transform.position=pos;
            if(a["rotation"]!=null){go.transform.rotation=Quaternion.Euler(rotation); marker.surfaceNormal=go.transform.forward;}
            if(a["coneAngle"]!=null){float ratio=light.innerSpotAngle/Mathf.Max(.01f,light.spotAngle); light.spotAngle=cone; light.innerSpotAngle=cone*ratio;}
            if(a["color"]!=null){light.color=color; light.useColorTemperature=false;}
            light.intensity=intensity;
            light.range=range;
            if(PrefabUtility.IsPartOfPrefabInstance(go))
                foreach(var o in objects) PrefabUtility.RecordPrefabInstancePropertyModifications(o);
            return new {light=LevelIdentity(go),intensity,range,color="#"+ColorUtility.ToHtmlStringRGB(light.color)};
        }
    }
}

