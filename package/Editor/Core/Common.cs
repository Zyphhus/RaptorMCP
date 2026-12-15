using System;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RaptorMcp
{
    internal static partial class Bridge
    {
        static void RegisterCommon()
        {
            Add("material_catalog","Search material paths under Assets. Optional search substring, offset, limit (default 50, max 200).",false,MaterialCatalog);
            Add("floor_probe","Probe a walkable capsule at world position [x,y,z] near feet. Optional radius, height, maxDrop. Checks floor and clearance in Edit Mode.",false,FloorProbe);
            Add("batch","Apply up to 32 scene edits under one Undo group. steps array of {tool,args}. Reference previous outputs via members, reference, target, parent or Logic IDs like $0.model, $1.target, $2.light.id. No nesting, UI or reads. Rolls back Undo-recorded edits on failure.",true,ExecuteBatch);
        }

        static object MaterialCatalog(JObject a)
        {
            string search = (string)a["search"] ?? "";
            var matches=AssetDatabase.FindAssets("t:Material",new[]{"Assets"})
                .Select(AssetDatabase.GUIDToAssetPath).Distinct()
                .Where(s=>s.IndexOf(search,StringComparison.OrdinalIgnoreCase)>=0)
                .OrderBy(s=>s,StringComparer.OrdinalIgnoreCase).ToArray();
            int offset=Math.Max(0,(int?)a["offset"]??0);
            return new {total=matches.Length,offset,paths=matches.Skip(offset).Take(Mathf.Clamp((int?)a["limit"]??50,1,200)).ToArray()};
        }

        static object FloorProbe(JObject a)
        {
            if(a["position"]==null) throw new ArgumentException("position is required");
            var p=Vec(a,"position",Vector3.zero);
            float radius=(float?)a["radius"]??.34f, height=(float?)a["height"]??1.85f, drop=(float?)a["maxDrop"]??5;
            if(!(radius>.01f && height>=radius*2 && height<=100 && drop>0 && drop<=500))
                throw new ArgumentException("Check radius, height and maxDrop.");
            var scene=SceneManager.GetActiveScene();
            Physics.SyncTransforms();
            bool Valid(Collider c)=>c.gameObject.scene==scene && !(c is CharacterController);
            var hits=Physics.RaycastAll(p+Vector3.up*.6f,Vector3.down,drop+.6f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)
                .Where(h=>Valid(h.collider)).OrderBy(h=>h.distance).ToArray();
            if(hits.Length==0) return new {ground=false,clear=false};
            var hit=hits[0];
            var overlaps=Physics.OverlapCapsule(hit.point+Vector3.up*(radius+.055f),
                hit.point+Vector3.up*(height-radius+.055f),radius,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)
                .Where(Valid).Select(c=>new {id=Id(c.gameObject),name=c.name}).ToArray();
            float slope=Vector3.Angle(hit.normal,Vector3.up);
            return new {ground=true,clear=overlaps.Length==0 && slope<=45,point=V(hit.point),slope,
                floor=Id(hit.collider.gameObject),overlaps};
        }

        static object ExecuteBatch(JObject a)
        {
            if(a["steps"] is not JArray steps || steps.Count<1 || steps.Count>32)
                throw new ArgumentException("Provide 1 to 32 steps.");
            var calls=steps.Select(step=>{
                string name=(string)step["tool"];
                if(string.IsNullOrEmpty(name)||name=="batch"||name=="blueprint_create"||!Tools.TryGetValue(name,out var op)||!op.edit)
                    throw new ArgumentException("Invalid edit in batch: "+name);
                if(step["args"]!=null && step["args"] is not JObject)
                    throw new ArgumentException("Step args must be an object.");
                return (name,op,args:(JObject)step["args"]??new JObject());
            }).ToArray();
            var outputs=new System.Collections.Generic.List<object>();
            var records=new System.Collections.Generic.List<object>();
            for(int index=0;index<calls.Length;index++)
            {
                var call=calls[index];
                try
                {
                    JToken ResolveId(JToken id)
                    {
                        if (id?.Type!=JTokenType.String) return id;
                        var value=(string)id;
                        if (!value.StartsWith("$",StringComparison.Ordinal)) return id;
                        var path=value.Substring(1).Split('.');
                        if(path.Length<2 || !int.TryParse(path[0],out int n) || n<0 || n>=index)
                            throw new ArgumentException("Invalid reference: "+value);
                        JToken token=JToken.FromObject(outputs[n]);
                        foreach(string segment in path.Skip(1))
                        {
                            token=token is JArray list && int.TryParse(segment,out int j) ?
                                list[j] : token[segment];
                            if(token==null)throw new ArgumentException("Missing result field: "+value);
                        }
                        if(token.Type!=JTokenType.String)throw new ArgumentException("Expected ID string: "+value);
                        return token.DeepClone();
                    }
                    foreach(string field in new[]{"target","parent","logicId","node","nodeTarget","fromNode","toNode","wire","record","mover","reference"})
                        if(call.args[field]!=null)call.args[field]=ResolveId(call.args[field]);
                    if(call.args["members"] is JArray members)
                        for(int m=0;m<members.Count;m++)members[m]=ResolveId(members[m]);
                    object result=call.op.execute(call.args);
                    outputs.Add(result);
                    records.Add(new {index,tool=call.name,result});
                }
                catch(Exception ex) {throw new ArgumentException($"Step {index}, {call.name}: {ex.Message}");}
            }
            return records.ToArray();
        }
    }
}
