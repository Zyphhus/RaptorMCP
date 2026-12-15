using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Raptor.Components;
using Adapter = Raptor.EditorTools.RaptorMeshAdapter;

namespace RaptorMcp
{
    internal static partial class Bridge
    {
        static void RegisterPalette()
        {
            Add("material_inspect","Read a Unity material asset by material path under Assets/ or Packages/. Reports shader, raw RGBA color properties, texture paths, dimensions, tiling and offsets.",false,InspectPaletteMaterial);
            Add("material_palette","Read RAPTOR material keys, bindings and face counts for a model or block target. Optional wholeModel, offset and limit (1..100). Missing faces count non-default keys without a bound material. Use material_inspect on an item path for shader properties.",false,ModelPalette);
        }

        static object InspectPaletteMaterial(JObject a)
        {
            var material=GeoMaterial(a);
            if(!material)throw new ArgumentException("Provide a material asset path.");
            var shader=material.shader;
            var colors=new List<object>();
            var textures=new List<object>();
            if(shader)
            {
                for(int i=0;i<shader.GetPropertyCount();i++)
                {
                    string key=shader.GetPropertyName(i);
                    if(!material.HasProperty(key))continue;
                    switch(shader.GetPropertyType(i))
                    {
                        case ShaderPropertyType.Color:
                            var c=material.GetColor(key);
                            colors.Add(new {property=key,rgba=new[]{c.r,c.g,c.b,c.a}});
                            break;
                        case ShaderPropertyType.Texture:
                            var tex=material.GetTexture(key);
                            var scale=material.GetTextureScale(key);
                            var shift=material.GetTextureOffset(key);
                            textures.Add(new {property=key,assigned=tex!=null,name=tex?tex.name:null,
                                path=tex?AssetDatabase.GetAssetPath(tex):null,width=tex?tex.width:0,height=tex?tex.height:0,
                                scale=new[]{scale.x,scale.y},offset=new[]{shift.x,shift.y}});
                            break;
                    }
                }
            }
            string path=AssetDatabase.GetAssetPath(material);
            return new {material.name,path,guid=AssetDatabase.AssetPathToGUID(path),shader=shader?shader.name:null,
                material.renderQueue,material.enableInstancing,colors,textures};
        }

        sealed class PaletteRow
        {
            internal int faces,blocks;
        }

        static object ModelPalette(JObject a)
        {
            var go=Target(a);
            var model=GeoModel(a);
            var block=go.GetComponent<RaptorMesh>();
            bool whole=LevelFlag(a,"wholeModel");
            if(!block && go!=model.gameObject && !whole)
                throw new ArgumentException("Choose a block or model, or set wholeModel to true.");
            var blocks=block&&!whole?new[]{block}:model.GetComponentsInChildren<RaptorMesh>(true)
                .Where(b=>b.GetComponentInParent<RaptorModel>(true)==model).ToArray();
            int offset=(int?)a["offset"]??0,limit=(int?)a["limit"]??50;
            if(offset<0||limit<1||limit>100)throw new ArgumentException("Use offset >= 0 and limit 1..100.");
            // Distinct bindings of the same mesh key can exist on different blocks.
            var counts=new Dictionary<(string key,Material material),PaletteRow>();
            int faces=0,missingFaces=0;
            foreach(var b in blocks)
            {
                if(b.PackVersion!=Adapter.PackVersion||b.surfaces?.Count>0)
                    throw new ArgumentException("Upgrade legacy blocks in RAPTOR before reading the palette.");
                var bindings=new Dictionary<string,Material>(StringComparer.Ordinal);
                if(b.materials!=null)
                    foreach(var binding in b.materials)
                        if(!string.IsNullOrEmpty(binding.key)&&!bindings.ContainsKey(binding.key))
                            bindings[binding.key]=binding.material;
                var mesh=Adapter.LoadCopy(b);
                var seen=new HashSet<PaletteRow>();
                foreach(var face in mesh.FaceHandles)
                {
                    string key=mesh.GetFaceMaterial(face)?.Name??"(default)";
                    bindings.TryGetValue(key,out var mat);
                    if(!mat)mat=null;
                    if(!counts.TryGetValue((key,mat),out var row))
                        counts.Add((key,mat),row=new PaletteRow());
                    row.faces++;
                    faces++;
                    if(seen.Add(row))row.blocks++;
                    if(!mat&&key!="(default)")missingFaces++;
                }
            }
            var items=counts.OrderByDescending(p=>p.Value.faces).ThenBy(p=>p.Key.key,StringComparer.Ordinal)
                .Skip(offset).Take(limit).Select(p=>{
                    var mat=p.Key.material;
                    string path=mat?AssetDatabase.GetAssetPath(mat):null;
                    return new {p.Key.key,p.Value.faces,p.Value.blocks,path,
                        guid=string.IsNullOrEmpty(path)?null:AssetDatabase.AssetPathToGUID(path),
                        name=mat?mat.name:null,shader=mat&&mat.shader?mat.shader.name:null,
                        missing=!mat&&p.Key.key!="(default)"};
                }).ToArray();
            return new {model=Id(model.gameObject),blocks=blocks.Length,faces,missingFaces,total=counts.Count,offset,items};
        }
    }
}
