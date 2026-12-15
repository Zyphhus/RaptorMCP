using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using Newtonsoft.Json.Linq;
using Raptor.Components;
using Raptor.EditorTools;
using Adapter=Raptor.EditorTools.RaptorMeshAdapter;

namespace RaptorMcp
{
    internal static partial class Bridge
    {
        static object PropArray(JObject args)
        {
            if(args["count"]?.Type!=JTokenType.Integer || (int)args["count"]<1 || (int)args["count"]>64)
                throw new ArgumentException("Choose a count from 1 to 64.");
            int count=(int)args["count"];
            var start=LevelPosition(args);
            var advance=Vec(args,"step",Vector3.zero);
            if(count>1 && advance.sqrMagnitude<.000001f) throw new ArgumentException("Provide a nonzero step.");
            float turn=LevelNumber(args,"yawStep",0,-3600,3600);
            var angles=Vec(args,"rotation",Vector3.zero);
            var items=new List<object>();
            for(int i=0;i<count;i++)
            {
                JObject one=(JObject)args.DeepClone();
                one["position"]=JToken.FromObject(V(start+advance*i));
                if(turn!=0)one["rotation"]=JToken.FromObject(V(angles+Vector3.up*(turn*i)));
                items.Add(LevelPlaceProp(one));
            }
            return new {count,items};
        }

        static object MaterialScan(JObject args,bool apply)
        {
            var go=Target(args);
            var model=GeoModel(args);
            var block=go.GetComponent<RaptorMesh>();
            bool wholeModel=LevelFlag(args,"wholeModel");
            if(!block && go!=model.gameObject && !wholeModel)
                throw new ArgumentException("Choose a block or model, or set wholeModel to true to use this child's model.");
            var blocks=block && !wholeModel ? new[]{block} :
                model.GetComponentsInChildren<RaptorMesh>(true);
            string source=args.Value<string>("source");
            if(apply && string.IsNullOrWhiteSpace(source)) throw new ArgumentException("Pick a source key from material_usage.");
            if(apply && (source.StartsWith("Assets/",StringComparison.Ordinal) ||
                         source.StartsWith("Packages/",StringComparison.Ordinal)))
                source=Adapter.FaceMaterialFor(GeoMaterial(new JObject{["material"]=source}))?.Name??"(default)";
            var counts=new Dictionary<string,int>(StringComparer.Ordinal);
            var matches=new List<RaptorMesh>();
            foreach(var item in blocks)
            {
                if(item.GetComponentInParent<RaptorModel>(true)!=model)continue;
                var mesh=Adapter.LoadCopy(GeoBlock(new JObject{["target"]=Id(item.gameObject)},false));
                bool found=false;
                foreach(var face in mesh.FaceHandles)
                {
                    var key=mesh.GetFaceMaterial(face)?.Name??"(default)";
                    counts.TryGetValue(key,out int count);
                    counts[key]=count+1;
                    found|=key==source;
                }
                if(found)matches.Add(item);
            }
            if(!apply)return new {model=Id(model.gameObject),counts};
            if(!counts.TryGetValue(source,out int total))throw new ArgumentException("No faces match source.");
            if(args["expectedFaces"]!=null && (int)args["expectedFaces"]!=total)
                throw new InvalidOperationException("Face count changed. Query material_usage again.");
            Material replacement=GeoMaterial(args);
            if(!replacement)throw new ArgumentException("Provide replacement material asset path.");
            var paint=Adapter.FaceMaterialFor(replacement);
            // Check all matching blocks before committing the first material change.
            foreach(var item in matches)
            {
                GeoBlock(new JObject{["target"]=Id(item.gameObject)},true);
                if(((item.hideFlags|item.gameObject.hideFlags)&HideFlags.NotEditable)!=0)
                    throw new ArgumentException("A matching block is protected.");
            }
            foreach(var writable in matches)
            {
                var mesh=Adapter.LoadCopy(writable);
                foreach(var face in mesh.FaceHandles.ToArray())
                    if((mesh.GetFaceMaterial(face)?.Name??"(default)")==source)mesh.SetFaceMaterial(face,paint);
                GeoCommit(writable,mesh,"Replace face material");
            }
            RaptorModelEditor.Rebuild(model);
            return new {model=Id(model.gameObject),faces=total,blocks=matches.Count,source,replacement=paint?.Name};
        }
    }
}
