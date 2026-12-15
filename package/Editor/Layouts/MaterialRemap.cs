using System;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using Newtonsoft.Json.Linq;
using UnityEngine;
using Raptor.Components;
using Adapter=Raptor.EditorTools.RaptorMeshAdapter;

namespace RaptorMcp
{
    internal static partial class Bridge
    {
        static void RegisterRemap()
        {
            Add("material_plan","Preview simultaneous material swaps for one block or model target. Supply mappings [{source,material}] with distinct source keys from material_usage or asset paths and replacement asset paths. Returns token and counts. Up to 16 rules and 64 affected blocks.",false,a=>MaterialRemap(a,false));
            Add("material_apply","Apply the exact target and mappings from material_plan with its token. Swaps use original assignments. Rejects stale plans. Rebuilds with Undo.",true,a=>MaterialRemap(a,true));
        }

        static object MaterialRemap(JObject a,bool apply)
        {
            var target=Target(a);
            var model=GeoModel(a);
            var block=target.GetComponent<RaptorMesh>();
            if(!block && target!=model.gameObject)throw new ArgumentException("Choose the model root or a block.");
            if(a["mappings"] is not JArray mappings||mappings.Count<1||mappings.Count>16)
                throw new ArgumentException("Supply 1..16 mappings.");
            var rules=new Dictionary<string,Material>(StringComparer.Ordinal);
            var counts=new Dictionary<string,int>(StringComparer.Ordinal);
            var stamp=new StringBuilder(Id(target)).Append('|').Append(Id(model.gameObject));
            foreach(var rule in mappings)
            {
                if(rule is not JObject row || row["source"]?.Type!=JTokenType.String || row["material"]?.Type!=JTokenType.String)
                    throw new ArgumentException("Supply source and material for each mapping.");
                string source=(string)row["source"];
                if(source.StartsWith("Assets/",StringComparison.Ordinal)||source.StartsWith("Packages/",StringComparison.Ordinal))
                    source=Adapter.FaceMaterialFor(GeoMaterial(new JObject{["material"]=source}))?.Name??"(default)";
                var material=GeoMaterial(row);
                var key=Adapter.FaceMaterialFor(material)?.Name??"(default)";
                if(string.IsNullOrWhiteSpace(source)||source==key||rules.ContainsKey(source))
                    throw new ArgumentException("Use distinct, nonempty sources and change each material.");
                rules.Add(source,material);
                counts.Add(source,0);
                stamp.Append('|').Append(source).Append('>').Append(key);
            }
            var blocks=block?new[]{block}:SnapshotBlocks(model);
            var affected=new List<RaptorMesh>();
            foreach(var item in blocks.OrderBy(b=>Id(b.gameObject),StringComparer.Ordinal))
            {
                var id=Id(item.gameObject);
                var args=new JObject{["target"]=id};
                var mesh=Adapter.LoadCopy(GeoBlock(args,false));
                bool found=false;
                foreach(var face in mesh.FaceHandles)
                {
                    string source=mesh.GetFaceMaterial(face)?.Name??"(default)";
                    if(!rules.ContainsKey(source))continue;
                    if(!found)
                    {
                        GeoBlock(args,true);
                        if(((item.hideFlags|item.gameObject.hideFlags)&HideFlags.NotEditable)!=0)
                            throw new ArgumentException("A matching block is protected.");
                        stamp.Append('|').Append(id).Append(':').Append(item.Revision);
                        affected.Add(item);
                        found=true;
                    }
                    counts[source]++;
                    stamp.Append(';').Append(face.Index).Append('=').Append(source);
                }
            }
            if(affected.Count>64)throw new ArgumentException("Split into smaller selections of up to 64 affected blocks.");
            if(counts.Values.Any(n=>n==0))throw new ArgumentException("Every source must match at least one face.");
            var token=Hash128.Compute(stamp.ToString()).ToString();
            if(apply)
            {
                if((string)a["token"]!=token)throw new InvalidOperationException("Plan changed. Run material_plan again.");
                foreach(var item in affected)
                {
                    var mesh=Adapter.LoadCopy(item);
                    foreach(var face in mesh.FaceHandles.ToArray())
                    {
                        var original=mesh.GetFaceMaterial(face)?.Name??"(default)";
                        if(rules.TryGetValue(original,out var material))
                            mesh.SetFaceMaterial(face,Adapter.FaceMaterialFor(material));
                    }
                    GeoCommit(item,mesh,"Apply material palette");
                }
            }
            return new {token,applied=apply,blocks=affected.Count,faces=counts.Values.Sum(),counts};
        }
    }
}
