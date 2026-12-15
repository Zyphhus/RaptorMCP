using System;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace RaptorMcp
{
    internal static partial class Bridge
    {
        static object QueryBatch(JObject a)
        {
            if(a["steps"] is not JArray steps||steps.Count<1||steps.Count>12)
                throw new ArgumentException("Provide 1..12 read operations.");
            var checks=steps.Select((s,index)=>{
                string tool=(string)s["tool"];
                if(string.IsNullOrEmpty(tool)||(tool.StartsWith("play_",StringComparison.Ordinal)&&!UnityEngine.Application.isPlaying)||tool=="query_batch"||tool=="level_preview"||tool=="level_views"||tool=="level_review"||
                   !Tools.TryGetValue(tool,out var op)||op.edit||UI.Contains(tool))
                    throw new ArgumentException($"Unsupported query at {index}: {tool}");
                var args=s["args"]==null?new JObject():s["args"] as JObject;
                if(args==null)throw new ArgumentException("Expected object arguments.");
                return (index,tool,op,args);
            }).ToArray();
            return checks.Select(c=>{
                try{return new {c.index,c.tool,result=c.op.execute(c.args)};}
                catch(Exception e){throw new ArgumentException($"Query {c.index} ({c.tool}): {e.Message}");}
            }).ToArray();
        }
    }
}
