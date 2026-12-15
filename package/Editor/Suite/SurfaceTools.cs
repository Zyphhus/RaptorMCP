using System;
using System.Linq;
using System.Reflection;
using Newtonsoft.Json.Linq;
using Raptor.EditorTools;
using UnityEditor;
using UnityEngine;
using Adapter=Raptor.EditorTools.RaptorMeshAdapter;

namespace RaptorMcp
{
    internal static partial class Bridge
    {
        static void RegisterSurfaceTools()
        {
            Add("suite_grid","Read RAPTOR requested, visual and effective grid spacing, lock state and presets in metres.",false,a=>GridReport());
            Add("suite_grid_step","Step the RAPTOR grid one preset larger or smaller. Pass action larger|smaller and confirm=true. Changes editor preferences.",false,StepGrid);
            Add("hotspot_catalog","List local RAPTOR hotspot sheets by search, offset and limit (1..100). Pass guid to list that sheet's patches.",false,SheetCatalog);
            Add("hotspot_create","Create a new regular RAPTOR hotspot sheet in Assets/RaptorSheets. Pass name, material, rows and columns (1..16), confirm=true. Refuses existing material sheets.",false,CreateSheet);
            Add("hotspot_fit","Fit one sheet patch to a face or each of faces independently using current UV bounds. Pass guid, patch (zero-based), target, face or faces and optional revision. Writes static UVs without procedural locks.",true,FitSheet);
        }

        static object GridReport()
        {
            object Value(string key)=>typeof(RaptorSuiteGeometryBridge).GetProperty(key,BindingFlags.Static|BindingFlags.NonPublic)?.GetValue(null);
            return new {requested=Value("Grid"),visual=Value("VisualGrid"),locked=Value("GridLock"),effective=RaptorSuiteGeometryBridge.EffectiveGrid,presets=Value("GridLadder")};
        }

        static object StepGrid(JObject a)
        {
            NativeConfirm(a);
            int dir=(string)a["action"] switch {"larger"=>-1,"smaller"=>1,_=>throw new ArgumentException("Use larger or smaller.")};
            var method=typeof(RaptorSuiteWindow).Assembly.GetType("Raptor.EditorTools.RaptorDrawTool")?
                .GetMethod("SuiteMeshGridStep",BindingFlags.Static|BindingFlags.NonPublic,null,new[]{typeof(int)},null);
            if(method==null)throw new InvalidOperationException("No compatible grid API.");
            var before=GridReport();
            method.Invoke(null,new object[]{dir});
            return new{before,after=GridReport()};
        }

        static RaptorHotspotAtlas SheetById(JObject a)
        {
            var path=AssetDatabase.GUIDToAssetPath((string)a["guid"]??"");
            var sheet=string.IsNullOrEmpty(path)?null:AssetDatabase.LoadAssetAtPath<RaptorHotspotAtlas>(path);
            if(!sheet)throw new ArgumentException("Select a sheet from hotspot_catalog.");
            return sheet;
        }

        static object SheetCatalog(JObject a)
        {
            int start=(int?)a["offset"]??0,limit=(int?)a["limit"]??40;
            if(start<0||limit<1||limit>100)throw new ArgumentException("Use offset >= 0 and limit 1..100.");
            if(a["guid"]!=null){
                var sheet=SheetById(a);
                return new {total=sheet.patches.Count,material=AssetDatabase.GetAssetPath(sheet.material),
                    items=sheet.patches.Select((p,i)=>new{patch=i,p.uid,rect=new[]{p.rect.x,p.rect.y,p.rect.width,p.rect.height},p.tiling,p.allowRotation}).Skip(start).Take(limit).ToArray()};
            }
            var rows=AssetDatabase.FindAssets("t:RaptorHotspotAtlas",new[]{"Assets"})
                .Select(guid=>new{guid,path=AssetDatabase.GUIDToAssetPath(guid)})
                .Where(x=>x.path.IndexOf((string)a["search"]??"",StringComparison.OrdinalIgnoreCase)>=0)
                .OrderBy(x=>x.path,StringComparer.Ordinal).ToArray();
            return new{total=rows.Length,items=rows.Skip(start).Take(limit).ToArray()};
        }

        static object CreateSheet(JObject a)
        {
            string path="Assets/RaptorSheets/"+FreshName(a)+".asset";
            RequireNewAsset(path);
            int rows=GeoInteger(a["rows"],"rows",1,16),cols=GeoInteger(a["columns"],"columns",1,16);
            var mat=GeoMaterial(a);
            if(!mat)throw new ArgumentException("Choose a material.");
            foreach(var id in AssetDatabase.FindAssets("t:RaptorHotspotAtlas"))
            {
                var existing=AssetDatabase.LoadAssetAtPath<RaptorHotspotAtlas>(AssetDatabase.GUIDToAssetPath(id));
                if(existing && existing.material==mat)throw new ArgumentException("Material already has a sheet.");
            }
            AssetFolder("Assets/RaptorSheets");
            var sheet=ScriptableObject.CreateInstance<RaptorHotspotAtlas>();
            sheet.material=mat;
            for(int j=0;j<rows;j++)for(int i=0;i<cols;i++)
                sheet.patches.Add(new RaptorHotspotAtlas.Patch{uid=++sheet.nextUid,repeatsX=1,repeatsY=1,
                    rect=new Rect((float)i/cols,(float)j/rows,1f/cols,1f/rows)});
            sheet.nextUid++;
            AssetDatabase.CreateAsset(sheet,path);
            if(!EditorUtility.IsPersistent(sheet))throw new InvalidOperationException("Sheet creation failed.");
            RaptorHotspotApi.ClearSheetCache();
            return new{path,guid=AssetDatabase.AssetPathToGUID(path),total=sheet.patches.Count};
        }

        static object FitSheet(JObject a)
        {
            var sheet=SheetById(a);
            if(!sheet.material||sheet.patches.Count==0)throw new ArgumentException("Missing material or patches.");
            int index=GeoInteger(a["patch"],"patch",0,sheet.patches.Count-1);
            var r=sheet.patches[index].rect;
            if(!(r.width>0 && r.height>0 && float.IsFinite(r.x+r.y+r.width+r.height)))throw new ArgumentException("Invalid patch.");
            var b=GeoTopologyBlock(a);
            var mesh=Adapter.LoadCopy(b);
            if((a["face"]==null)==(a["faces"]==null))throw new ArgumentException("Supply face or faces.");
            var ids=a["faces"] as JArray??new JArray(a["face"]);
            if(ids.Count<1||ids.Count>128||ids.Distinct(new JTokenEqualityComparer()).Count()!=ids.Count)
                throw new ArgumentException("Use 1..128 distinct faces.");
            foreach(var id in ids)
            {
                var face=GeoFace(mesh,new JObject{["face"]=id});
                var uv=mesh.GetFaceTextureCoords(face).Select(Adapter.ToUnityUV).ToArray();
                var min=uv.Aggregate(Vector2.Min);var size=uv.Aggregate(Vector2.Max)-min;
                if(!(size.x>1e-7f && size.y>1e-7f))throw new ArgumentException("Degenerate UV bounds.");
                mesh.SetFaceMaterial(face,Adapter.FaceMaterialFor(sheet.material));
                mesh.SetFaceTextureCoords(face,uv.Select(p=>new Sandbox.Vector2(r.x+(p.x-min.x)*r.width/size.x,-r.y-(p.y-min.y)*r.height/size.y)).ToArray());
            }
            return GeoCommit(b,mesh,"Fit RAPTOR sheet");
        }
    }
}
