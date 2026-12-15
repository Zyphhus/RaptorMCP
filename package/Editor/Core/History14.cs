using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Raptor.Components;

namespace RaptorMcp
{
    internal static partial class Bridge
    {
        static string HistoryFolder=>Path.Combine(Directory.GetParent(Application.dataPath).FullName,"UserSettings","RaptorMcpHistory");
        static readonly string[] Repeatable={"block_transform","block_duplicate","block_align","block_snap","block_rotate_to","block_align_plane","block_freeze","block_mirror","block_array","block_radial","face_uv","face_material","edge_normals","light_edit","light_settings"};
        static string repeatTool,repeatScene;
        static JObject repeatArgs;
        static void RegisterHistory14()
        {
            Add("history_list","Recent successful connector changes and named captures in UserSettings/RaptorMcpHistory. Optional limit (1..100), offset. Includes repeatable command for this session.",false,HistoryList);
            Add("history_capture","Record a labeled inventory fingerprint for the active scene across sessions. Requires name. No scene file or recovery data is written.",false,HistoryCapture);
            Add("history_compare","Compare current scene with a capture id from history_list. Tracks hierarchy, active state, transforms, component types, mesh revisions, material assignments and lights. Optional limit 1..100.",false,HistoryCompare);
            Add("history_repeat","Repeat the last eligible MCP edit on an explicitly named target in this scene. Pass the exact tool name as action and confirm=true. Not arbitrary history replay.",false,HistoryRepeat);
            Add("maintenance_plan","Preview candidate paths for obsolete-file cleanup, tiling repair and component sync. No writes. Review targets and obtain approval before running.",false,a=>Maintenance14(a,false));
            Add("maintenance_run","Pass action cleanup, tiles or sync with the current maintenance_plan token, acknowledge equal to action and confirm=true. Confine to one scene. Cleanup opens RAPTOR's own confirmation dialog. Project writes outside Undo.",false,a=>Maintenance14(a,true));
        }
        static string Digest(string s)
        {
            using var sha=SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(s))).Replace("-","");
        }
        static string HistoryScene()
        {
            var scene=SceneManager.GetActiveScene();
            return string.IsNullOrEmpty(scene.path)?SceneKey(scene):AssetDatabase.AssetPathToGUID(scene.path);
        }
        static JObject Inventory14()
        {
            var result=new JObject();
            foreach(var root in SceneManager.GetActiveScene().GetRootGameObjects())
            foreach(var t in root.GetComponentsInChildren<Transform>(true))
            {
                string path=AnimationUtility.CalculateTransformPath(t,null);
                var go=t.gameObject;
                string key=path;
                for(int i=2;result[key]!=null;i++)key=path+"#"+i;
                var light=go.GetComponent<Light>();
                var renderer=go.GetComponent<Renderer>();
                result[key]=Digest(JsonConvert.SerializeObject(new{
                    go.activeSelf,p=V(t.localPosition),r=V(t.localEulerAngles),s=V(t.localScale),
                    components=go.GetComponents<Component>().Select(c=>c?c.GetType().FullName:"missing").ToArray(),
                    revision=go.GetComponent<RaptorMesh>()?.Revision,
                    materials=renderer?renderer.sharedMaterials.Select(m=>m?AssetDatabase.GetAssetPath(m):null).ToArray():null,
                    light=light?new{light.enabled,light.intensity,light.range,light.type,color=ColorUtility.ToHtmlStringRGBA(light.color)}:null
                }));
            }
            return result;
        }

        static object RecordHistory(string tool,string label=null,JObject inventory=null)
        {
            string id=Guid.NewGuid().ToString("N");
            var entry=new{id,at=DateTime.UtcNow.ToString("O"),scene=SceneKey(SceneManager.GetActiveScene()),sceneId=HistoryScene(),tool,label,objects=inventory?.Count};
            Directory.CreateDirectory(HistoryFolder);
            if((File.GetAttributes(HistoryFolder)&FileAttributes.ReparsePoint)!=0)throw new IOException("Linked history folder.");
            if(inventory!=null)File.WriteAllText(Path.Combine(HistoryFolder,id+".json"),inventory.ToString(Formatting.None));
            var file=Path.Combine(HistoryFolder,"events.jsonl");
            if(File.Exists(file)&&(File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0)throw new IOException("Linked history file.");
            // Do not join the next event to a torn or unterminated write.
            using(var stream=new FileStream(file,FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.Read))
            {
                if(stream.Length>0)
                {
                    stream.Seek(-1,SeekOrigin.End);
                    if(stream.ReadByte()!=10)stream.WriteByte(10);
                }
                var bytes=Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(entry)+Environment.NewLine);
                stream.Write(bytes,0,bytes.Length);
            }
            return entry;
        }
        static void AfterOperation(string tool,JObject args)
        {
            if(!Tools[tool].edit && !new[]{"suite_history","suite_action","model_export","model_save_as","scene_snapshot","scene_recover","hotspot_create","hotspot_tile_build","maintenance_run","history_repeat","light_bake_start","light_bake_cancel"}.Contains(tool))return;
            if(tool!="history_repeat"){
                repeatTool=Repeatable.Contains(tool)?tool:null;
                repeatArgs=repeatTool!=null?(JObject)args.DeepClone():null;
                repeatScene=SceneKey(SceneManager.GetActiveScene());
            }
            try{RecordHistory(tool=="history_repeat"?"repeat "+repeatTool:tool);}
            catch(Exception e){Debug.LogWarning("RAPTOR history skipped: "+e.Message);}
        }
        static System.Collections.Generic.IEnumerable<JObject> HistoryRows(string captureId=null)
        {
            string file=Path.Combine(HistoryFolder,"events.jsonl");
            if(!File.Exists(file))yield break;
            if(((File.GetAttributes(HistoryFolder)|File.GetAttributes(file))&FileAttributes.ReparsePoint)!=0)
                throw new IOException("Linked history path.");
            foreach(string line in File.ReadLines(file))
            {
                if(string.IsNullOrWhiteSpace(line) || (captureId!=null && !line.Contains(captureId)))continue;
                JObject row=null;
                try
                {
                    using(var reader=new JsonTextReader(new StringReader(line)){DateParseHandling=DateParseHandling.None})
                    {
                        var parsed=JObject.Load(reader);
                        if(!reader.Read() && parsed["id"]?.Type==JTokenType.String &&
                           Guid.TryParseExact((string)parsed["id"],"N",out _) &&
                           parsed["tool"]?.Type==JTokenType.String && parsed["sceneId"]?.Type==JTokenType.String)
                            row=parsed;
                    }
                }
                catch(JsonException) { /* Report damaged rows without losing healthy records. */ }
                yield return row;
            }
        }
        static object HistoryList(JObject a)
        {
            int limit=GeoInteger(a["limit"]??new JValue(30),"limit",1,100);
            int offset=GeoInteger(a["offset"]??new JValue(0),"offset",0,int.MaxValue);
            int total=0,skipped=0;
            var page=new System.Collections.Generic.Queue<JObject>();
            foreach(var row in HistoryRows())
            {
                if(row==null){skipped++;continue;}
                total++;
                page.Enqueue(row);
                if(page.Count>(long)offset+limit)page.Dequeue();
            }
            return new{total,skipped,offset,items=page.Reverse().Skip(offset).Take(limit).ToArray(),repeat=repeatScene==SceneKey(SceneManager.GetActiveScene())?repeatTool:null};
        }
        static object HistoryCapture(JObject a)
        {
            string name=((string)a["name"]??"").Trim();
            if(name.Length<1||name.Length>100||name.Any(char.IsControl))throw new ArgumentException("Use 1..100 printable characters.");
            return RecordHistory("capture",name,Inventory14());
        }
        static object HistoryCompare(JObject a)
        {
            string id=(string)a["id"];
            if(!Guid.TryParseExact(id,"N",out _))throw new ArgumentException("Expected capture id.");
            var entry=HistoryRows(id).FirstOrDefault(e=>e!=null&&(string)e["id"]==id&&(string)e["tool"]=="capture");
            if(entry==null||(string)entry["sceneId"]!=HistoryScene())throw new ArgumentException("Choose a capture for this scene.");
            int limit=GeoInteger(a["limit"]??new JValue(50),"limit",1,100);
            var earlier=JObject.Parse(File.ReadAllText(Path.Combine(HistoryFolder,id+".json")));
            var current=Inventory14();
            var changes=earlier.Properties().Concat(current.Properties()).Select(p=>p.Name).Distinct()
                .Where(p=>!JToken.DeepEquals(earlier[p],current[p])).Select(p=>new{path=p,change=earlier[p]==null?"added":current[p]==null?"removed":"changed"}).ToArray();
            return new{id,total=changes.Length,items=changes.Take(limit).ToArray()};
        }
        static object HistoryRepeat(JObject a)
        {
            if(a.Value<bool?>("confirm")!=true || repeatTool==null || (string)a["action"]!=repeatTool || repeatScene!=SceneKey(SceneManager.GetActiveScene()))
                throw new ArgumentException("Check history_list and confirm the last repeatable operation.");
            var args=(JObject)repeatArgs.DeepClone();
            args["target"]=Id(Target(a));
            if(args["revision"]!=null && a["revision"]==null)
                throw new ArgumentException("Repeat requires the current target revision.");
            if(a["revision"]!=null)args["revision"]=a["revision"];
            return Grouped("repeat "+repeatTool,SceneManager.GetActiveScene(),()=>Tools[repeatTool].execute(args));
        }
        static object Maintenance14(JObject a,bool run)
        {
            var root=Raptor.EditorTools.RaptorPaths.Root;
            var path=FileUtil.GetPhysicalPath(root+"/Editor/Core/RaptorObsoleteFiles.json");
            var find=typeof(Raptor.EditorTools.RaptorSuiteWindow).Assembly.GetType("Raptor.EditorTools.RaptorUpgradeCleaner")?
                .GetMethod("Find",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic);
            var cleanup=File.Exists(path)&&find!=null?(System.Collections.Generic.List<string>)find.Invoke(null,
                new object[]{File.ReadAllText(path),root,new Func<string,string>(id=>AssetDatabase.GUIDToAssetPath(id))}):null;
            var tiles=AssetDatabase.FindAssets("t:RaptorHotspotAtlas").Select(id=>AssetDatabase.GUIDToAssetPath(id))
                .OrderBy(x=>x,StringComparer.Ordinal).ToArray();
            var sync=LevelFind<RaptorBlockSource>().Where(b=>!string.IsNullOrEmpty(b.sourceGuid))
                .Select(b=>new{target=Id(b.gameObject),path=AssetDatabase.GUIDToAssetPath(b.sourceGuid)})
                .OrderBy(x=>x.target,StringComparer.Ordinal).ToArray();
            var token=Digest(JsonConvert.SerializeObject(new{cleanup,tiles,sync,scene=HistoryScene()}));
            if(!run)return new{cleanup,tiles,sync,token};
            NativeConfirm(a);
            string action=(string)a["action"];
            if(token!=(string)a["token"]||action!=(string)a["acknowledge"])
                throw new ArgumentException("Stale plan or missing acknowledgment.");
            if(action=="sync"){
                if(sync.Length>0)Raptor.EditorTools.RaptorComponentSync.SyncNow();
                return new{action,candidates=sync.Length,dispatched=sync.Length>0};
            }
            string id=action switch{"cleanup"=>"Remove Old Files","tiles"=>"Repair Tiling Copies",_=>throw new ArgumentException("Unknown maintenance action.")};
            if(action=="cleanup" && cleanup==null)throw new InvalidOperationException("No compatible upgrade inventory.");
            int count=action=="cleanup"?cleanup.Count:tiles.Length;
            if(count==0)return new{action,candidates=0,dispatched=false};
            string menu="Main Menu/Tools/RAPTOR/Maintenance/"+id;
            return NativeAction(new JObject{["id"]=menu,["acknowledge"]=menu,["confirm"]=true});
        }
    }
}
