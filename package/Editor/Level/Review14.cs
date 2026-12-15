using System;
using System.Linq;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEditor;

namespace RaptorMcp
{
    internal static partial class Bridge
    {
        static void RegisterReview14()
        {
            Add("level_cost","Estimate active scene rendering cost. Lists heaviest meshes, duplicate placements, material slots and real-time shadow lights. Optional target subtree, limit 1..50, triangleBudget, shadowBudget. Estimates, not profiler timings.",false,LevelCost);
            Add("level_review","Render four views with automatic pixel checks for blank, dark, clipped highlights and magenta. Includes missing material and mesh overlap diagnostics. Optional target, studio, width and height. Returns annotated JSON and PNG.",false,LevelReview);
            Add("level_connections","Check consecutive world feet points (2..12) for traversability. Checks a direct capsule walk then searches same-storey detours for blocked segments. Optional spacing for detours, margin, radius, height, maxStep, maxDrop and maxSlope.",false,Connections);
            Add("passage_check","Sweep the player through a doorway between two feet positions from and to, then test lateral lanes across width (0.1..6 metres). Returns first obstructions, passable lane offsets and walkable span. Uses level_walk player dimensions.",false,Passage);
        }

        static object LevelCost(JObject a)
        {
            int limit=a["limit"]==null?10:GeoInteger(a["limit"],"limit",1,50);
            int budget=a["triangleBudget"]==null?500000:GeoInteger(a["triangleBudget"],"triangleBudget",1,int.MaxValue);
            int shadows=a["shadowBudget"]==null?4:GeoInteger(a["shadowBudget"],"shadowBudget",0,10000);
            var go=a["target"]==null?null:Target(a);
            var rs=(go?go.GetComponentsInChildren<Renderer>():LevelFind<Renderer>())
                .Where(r=>r && r.enabled && r.gameObject.activeInHierarchy && (r is MeshRenderer || r is SkinnedMeshRenderer)).ToArray();
            var lights=(go?go.GetComponentsInChildren<Light>():LevelFind<Light>()).Where(l=>l.isActiveAndEnabled&&l.intensity>0&&l.lightmapBakeType!=LightmapBakeType.Baked).ToArray();
            var casters=lights.Where(l=>l.shadows!=LightShadows.None).ToArray();
            var counts=new Dictionary<Mesh,long>();
            var seen=new Dictionary<(Mesh,Matrix4x4),string>();
            var mats=new HashSet<Material>();
            var findings=new List<object>();
            long total=0;
            int slots=0;
            var rows=rs.Select(r=>{
                var mesh=r is SkinnedMeshRenderer skin?skin.sharedMesh:r.GetComponent<MeshFilter>()?.sharedMesh;
                string id=Id(r.gameObject);
                void Flag(string issue,string other=null)=>findings.Add(new{target=id,r.name,issue,other});
                var materials=r.sharedMaterials;
                slots+=materials.Length;
                if(!mesh)Flag("missing mesh");
                if(materials.Length==0 || materials.Any(m=>!m))Flag("missing material");
                if(materials.Any(m=>m&&(!m.shader||!m.shader.isSupported||m.shader.name.Contains("InternalErrorShader"))))Flag("unsupported shader");
                foreach(var m in materials)if(m)mats.Add(m);
                long tris=0;
                if(mesh){
                    if(!counts.TryGetValue(mesh,out tris)){
                        for(int j=0;j<mesh.subMeshCount;j++)
                            if(mesh.GetTopology(j)==MeshTopology.Triangles)tris+=mesh.GetIndexCount(j)/3;
                        counts[mesh]=tris;
                    }
                    if(materials.Length>mesh.subMeshCount)Flag("extra material passes");
                    var key=(mesh,r.transform.localToWorldMatrix);
                    if(seen.TryGetValue(key,out var other))Flag("same mesh and transform",other);
                    else seen[key]=id;
                }
                total+=tris;
                return new{target=id,r.name,triangles=tris,slots=materials.Length,skinned=r is SkinnedMeshRenderer};
            }).OrderByDescending(x=>x.triangles).Take(limit).ToArray();
            return new {renderers=rs.Length,triangles=total,uniqueMeshTriangles=counts.Values.Sum(),materialSlots=slots,materials=mats.Count,
                realtimeOrMixedLights=lights.Length,shadowLights=casters.Length,pointShadowLights=casters.Count(l=>l.type==LightType.Point),
                budget,shadowBudget=shadows,overTriangleBudget=total>budget,overShadowBudget=casters.Length>shadows,
                heavy=rows,shadowSources=casters.Take(limit).Select(l=>new{target=Id(l.gameObject),l.name,l.range,type=l.type.ToString()}).ToArray(),
                findingCount=findings.Count,findings=findings.Take(limit).ToArray()};
        }

        static object LevelReview(JObject a)
        {
            var report=JObject.FromObject(LevelViews(a));
            var texture=new Texture2D(2,2,TextureFormat.RGBA32,false);
            try{
                if(!texture.LoadImage(Convert.FromBase64String((string)report["pngBase64"])))throw new InvalidOperationException("Cannot decode views.");
                var flags=new JArray();
                int w=texture.width/2,h=texture.height/2;
                var pixels=texture.GetPixels32();
                foreach(JObject panel in report["panels"]){
                    int left=(int)panel["left"],bottom=texture.height-h-(int)panel["top"];
                    int n=0,magenta=0,dark=0,bright=0;
                    double sum=0,squares=0;
                    for(int y=2;y<h-2;y++)for(int x=2;x<w-2;x++){
                        Color32 p=pixels[(bottom+y)*texture.width+left+x];
                        if(p.r>200&&p.b>200&&p.g<45)magenta++;
                        double l=.2126*p.r+.7152*p.g+.0722*p.b;
                        if(l<12)dark++;if(l>248)bright++;
                        sum+=l;squares+=l*l;n++;
                    }
                    double avg=sum/n,sd=Math.Sqrt(Math.Max(0,squares/n-avg*avg));
                    panel["meanLuma"]=Math.Round(avg,2);
                    panel["contrast"]=Math.Round(sd,2);
                    panel["magentaPixels"]=magenta;
                    void Flag(string issue)=>flags.Add(new JObject{["view"]=panel["view"],["issue"]=issue});
                    if(sd<1.5)Flag("low contrast or empty");
                    if(magenta>n*.003)Flag("possible shader error or magenta material");
                    if(dark>n*.92)Flag("mostly black");
                    if(bright>n*.92)Flag("mostly white");
                }
                report["warnings"]=flags;
                report["cost"]=JObject.FromObject(LevelCost(a));
                return report;
            }
            finally{UnityEngine.Object.DestroyImmediate(texture);}
        }

        static JObject CheckWalk(JObject a,Vector3 x,Vector3 y)
        {
            var q=(JObject)a.DeepClone();
            q["points"]=JArray.FromObject(new[]{V(x),V(y)});
            q["spacing"]=.15;
            return JObject.FromObject(LevelWalk(q));
        }

        static object Connections(JObject a)
        {
            if(a["points"] is not JArray pts||pts.Count<2||pts.Count>12)throw new ArgumentException("Use 2..12 points.");
            var legs=new JArray();
            int blocked=0,detours=0;
            for(int i=1;i<pts.Count;i++){
                var x=SpatialPoint(pts[i-1]);var y=SpatialPoint(pts[i]);
                var direct=CheckWalk(a,x,y);
                bool clear=(bool)direct["clear"];
                var leg=new JObject{["index"]=i-1,["direct"]=direct};
                if(!clear && Mathf.Abs(x.y-y.y)<.001f){
                    var q=(JObject)a.DeepClone();q["from"]=pts[i-1];q["to"]=pts[i];
                    var route=JObject.FromObject(LevelRoute(q));
                    clear=(bool)route["found"];
                    if(clear)detours++;
                    leg["detour"]=route;
                }
                if(!clear)blocked++;
                leg["reachable"]=clear;legs.Add(leg);
            }
            return new{connected=blocked==0,blocked,detours,legs};
        }

        static object Passage(JObject a)
        {
            var from=SpatialPoint(a["from"]);var to=SpatialPoint(a["to"]);
            var axis=Vector3.Cross(Vector3.up,to-from);
            if(axis.magnitude<.05f||Vector3.Distance(from,to)>12)throw new ArgumentException("Use a crossing of 0.05..12 metres with horizontal travel.");
            float width=LevelNumber(a,"width",2,.1f,6);
            axis.Normalize();
            int steps=Mathf.CeilToInt(width/.2f);
            float increment=width/(2*steps);
            var lanes=new List<object>();
            int run=0,best=0,pass=0;
            bool center=false;
            for(int i=-steps;i<=steps;i++){
                float offset=i*increment;
                var q=CheckWalk(a,from+axis*offset,to+axis*offset);
                bool clear=(bool)q["clear"];
                if(i==0)center=clear;
                if(clear){run++;pass++;best=Math.Max(best,run);}else run=0;
                lanes.Add(new{offset,clear,reason=(string)q["reason"],position=q["position"]});
            }
            return new{centerClear=center,passable=pass>0,clearLanes=pass,widestCenterSpan=Math.Max(best-1,0)*increment,increment,lanes};
        }
    }
}
