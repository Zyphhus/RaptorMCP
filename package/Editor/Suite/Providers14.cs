using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Newtonsoft.Json.Linq;
using Raptor.EditorTools;
using UnityEditor;
using UnityEngine;

namespace RaptorMcp
{
    internal static partial class Bridge
    {
        static void RegisterProviders14()
        {
            Add("render_preview_state","Inspect installed RAPTOR preview provider, viewport preview status and current post-processing toggles without creating a renderer.",false,PreviewProvider14);
            Add("hotspot_tile_plan","Preview native tiling for one rectangular sheet patch using guid, zero-based patch and fresh name. Output uses a new isolated master sheet and material in Assets/RaptorTiles.",false,a=>Tile14(a,false));
            Add("hotspot_tile_build","Repeat hotspot_tile_plan fields with token and confirm=true. Creates new sheet, material and native tiled companion assets outside Undo. No replacement or source sheet edits. Failed writes may leave partial files.",false,a=>Tile14(a,true));
        }

        static object PreviewProvider14(JObject a)
        {
            const string prefix="Raptor.Render.EditorTools.";
            var asm=Type.GetType(prefix+"RaptorRtViewportPreview, RaptorRender.Editor",false)?.Assembly;
            var preview=asm?.GetType(prefix+"RaptorRtViewportPreview");
            var post=asm?.GetType(prefix+"RaptorRtPostToggles");
            const BindingFlags flags=BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic;
            object Read(Type t,string key)=>t?.GetProperty(key,flags)?.GetValue(null);
            var scope=Read(post,"Current");
            var list=post?.GetMethod("Visible",flags,null,Type.EmptyTypes,null)?.Invoke(null,null) as Array;
            var rows=list?.Cast<object>().Select(element=>new {
                id=element.ToString(),
                enabled=scope==null?null:post.GetMethod("IsOn",flags,null,new[]{scope.GetType(),element.GetType()},null)?.Invoke(null,new[]{scope,element})
            }).ToArray();
            return new {installed=preview!=null,enabled=Read(preview,"Enabled"),lookOnly=Read(preview,"LookOnly"),
                unavailable=Read(asm?.GetType(prefix+"RaptorRtPaneHeader"),"UnavailableNote"),
                scope=scope?.ToString(),rows};
        }

        static object Tile14(JObject a,bool write)
        {
            var name=FreshName(new JObject{["name"]=a["name"],["confirm"]=true});
            var source=SheetById(a);
            if(source.patches==null||source.patches.Count==0||!source.material||!source.BaseTexture)
                throw new ArgumentException("Choose a populated sheet with a base texture.");
            int index=GeoInteger(a["patch"],"patch",0,source.patches.Count-1);
            var patch=source.patches[index];
            var r=patch.rect;
            string texPath=AssetDatabase.GetAssetPath(source.BaseTexture);
            if(!texPath.StartsWith("Assets/",StringComparison.Ordinal) ||
               !new[]{".png",".jpg",".jpeg"}.Contains(Path.GetExtension(texPath).ToLowerInvariant()))
                throw new ArgumentException("Use a local PNG or JPEG base texture.");
            if(!(r.x>=0 && r.y>=0 && r.width>0 && r.height>0 && r.xMax<=1.00001f && r.yMax<=1.00001f))
                throw new ArgumentException("Choose a valid normalized patch rectangle.");
            int Repeat(float size)
            {
                int n=Mathf.RoundToInt(1f/size);
                if(n<1||n>32||Mathf.Abs(n*size-1)>.0199f)
                    throw new ArgumentException("Patch size must divide the sheet into 1..32 repeats per axis.");
                return n;
            }
            int nx=Repeat(r.width),ny=Repeat(r.height);
            if(nx==1&&ny==1)throw new ArgumentException("This patch already covers the sheet.");
            string folder="Assets/RaptorTiles/"+name;
            RequireNewAsset(folder);
            var spec=new {guid=(string)a["guid"],patch=index,name};
            string token=Hash128.Compute(Newtonsoft.Json.JsonConvert.SerializeObject(new {spec,
                hash=AssetDatabase.GetAssetDependencyHash(AssetDatabase.GetAssetPath(source)).ToString(),
                texPath,nx,ny,rect=new[]{r.x,r.y,r.width,r.height}})).ToString();
            if(!write)return new{specification=spec,token,folder,texPath,nx,ny};
            if(a["confirm"]?.Type!=JTokenType.Boolean||!(bool)a["confirm"]||(string)a["token"]!=token)
                throw new ArgumentException("Pass confirm=true and the current preview token.");
            AssetFolder(folder);
            var material=new Material(source.material);
            AssetDatabase.CreateAsset(material,folder+"/"+name+".mat");
            var master=ScriptableObject.CreateInstance<RaptorHotspotAtlas>();
            master.material=material;
            master.texelDensity=source.texelDensity;
            master.snapDivs=source.snapDivs;
            master.patches.Add(patch);
            master.nextUid=source.nextUid;
            var path=folder+"/"+name+".asset";
            AssetDatabase.CreateAsset(master,path);
            if(!EditorUtility.IsPersistent(master)||!EditorUtility.IsPersistent(material))
                throw new IOException("Cannot save master assets in "+folder);
            int made=RaptorHotspotApi.ExtractCompanions(master,r,master);
            if(made!=1 || master.companions.Count!=1 || !master.companions[0].BaseTexture)
                throw new IOException("Native extraction failed. Inspect "+folder+" for partial assets.");
            var companion=master.companions[0];
            return new{path,folder,guid=AssetDatabase.AssetPathToGUID(path),made,
                companion=AssetDatabase.GetAssetPath(companion),material=AssetDatabase.GetAssetPath(companion.material),
                texture=AssetDatabase.GetAssetPath(companion.BaseTexture),nx,ny};
        }
    }
}

