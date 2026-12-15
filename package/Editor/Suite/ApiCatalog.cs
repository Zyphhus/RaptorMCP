using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using Raptor.EditorTools;
using UnityEditor;

namespace RaptorMcp
{
    internal static partial class Bridge
    {
        static void RegisterApiCatalog()
        {
            Add("suite_api","Search installed RAPTOR API symbols, signatures and source locations by search text, kind, assembly, offset and limit (1..100). Read only.",false,SuiteApi);
            Add("suite_shortcuts","Search RAPTOR commands and current Unity shortcut bindings. Optional search, offset and limit (1..100). Does not invoke or rebind shortcuts.",false,SuiteShortcuts);
        }

        static object SuiteShortcuts(JObject a)
        {
            int offset=a.Value<int?>("offset")??0,limit=a.Value<int?>("limit")??50;
            if(offset<0||limit<1||limit>100)throw new ArgumentException("Use offset >= 0 and limit 1..100.");
            string search=a.Value<string>("search")??"";
            var manager=UnityEditor.ShortcutManagement.ShortcutManager.instance;
            var ids=manager.GetAvailableShortcutIds().Where(id=>
                ("/"+id).IndexOf("/RAPTOR/",StringComparison.OrdinalIgnoreCase)>=0 &&
                id.IndexOf(search,StringComparison.OrdinalIgnoreCase)>=0).OrderBy(id=>id,StringComparer.Ordinal).ToArray();
            return new {total=ids.Length,offset,items=ids.Skip(offset).Take(limit)
                .Select(id=>new {id,binding=manager.GetShortcutBinding(id).ToString()}).ToArray()};
        }

        static object SuiteApi(JObject a)
        {
            var asset=RaptorPaths.Root.TrimEnd('/')+"/Documentation/api/raptor-api.json";
            var path=FileUtil.GetPhysicalPath(asset);
            if(!File.Exists(path))throw new InvalidOperationException("No RAPTOR API index installed.");
            var doc=JObject.Parse(File.ReadAllText(path));
            if(doc["symbols"] is not JArray symbols)throw new InvalidDataException("Unrecognized API index.");
            int offset=a.Value<int?>("offset")??0,limit=a.Value<int?>("limit")??30;
            if(offset<0||limit<1||limit>100)throw new ArgumentException("Use offset >= 0 and limit 1..100.");
            var search=a.Value<string>("search")??"";
            bool Match(JToken s,string key)=>a[key]==null || string.Equals((string)s[key],(string)a[key],StringComparison.OrdinalIgnoreCase);
            var rows=symbols.Where(s=>Match(s,"kind")&&Match(s,"assembly")&&
                ((string)s["id"]??"").IndexOf(search,StringComparison.OrdinalIgnoreCase)>=0).ToArray();
            var page=rows.Skip(offset).Take(limit).ToArray();
            foreach(var row in page)
            {
                // The published index uses sibling folders for Render and Logic.
                string source=(string)row["file"];
                if(source!=null && source.StartsWith("Assets/",StringComparison.Ordinal))
                {
                    var relative=source.Substring(source.StartsWith("Assets/RAPTOR/",StringComparison.Ordinal)?14:7);
                    row["file"]=RaptorPaths.Root.TrimEnd('/')+"/"+relative;
                }
            }
            return new {total=rows.Length,offset,items=page};
        }
    }
}
