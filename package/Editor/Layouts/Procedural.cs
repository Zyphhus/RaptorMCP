using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using Raptor.EditorTools;

namespace RaptorMcp
{
    internal static partial class Bridge
    {
        static void RegisterProcedural()
        {
            Add("layout_plan","Preview a seeded single-floor layout at position (room 0 floor centre). style compact/branching/linear, rooms 2..20, seed, loops, roomSize, corridorLength, width, height, thickness, ceiling. Returns token, approximate solid overlaps, room IDs, links and suggested spawn. No edits.",false, a=>LayoutCommand(a,"plan"));
            Add("layout_build","Create editable rooms and corridors in a new RAPTOR model. Repeat layout_plan args and token. Optional material, floorMaterial, wallMaterial, roofMaterial. Refuses solid overlaps. Checks every passage and rolls back on failure. Does not place a player.",true,a=>LayoutCommand(a,"build"));
            Add("layout_verify","Repeat layout_plan arguments to test all expected centre-to-centre paths against active scene physics. Optional radius and playerHeight. Checks current walkability, not model identity.",false,a=>LayoutCommand(a,"verify"));
            Add("layout_route","Repeat layout_plan arguments and optional integer startRoom/endRoom to find the shortest planned route. Defaults to room 0 and the farthest room. Returns world feet points for level_walk. Does not test physics.",false,a=>LayoutCommand(a,"route"));
        }

        static int[] RoomParents(int start,int count,int[][] links,out int farthest)
        {
            var parent=Enumerable.Repeat(-1,count).ToArray();
            var queue=new Queue<int>();
            queue.Enqueue(start);
            parent[start]=start;
            farthest=start;
            while(queue.Count>0)
            {
                int current=queue.Dequeue();
                farthest=current;
                foreach(var pair in links)
                {
                    int next=pair[0]==current?pair[1]:pair[1]==current?pair[0]:-1;
                    if(next<0 || parent[next]!=-1)continue;
                    parent[next]=current;
                    queue.Enqueue(next);
                }
            }
            if(parent.Any(p=>p<0))throw new InvalidOperationException("Disconnected layout.");
            return parent;
        }

        static string[] LayoutDiagram(int[][] cells,int[][] links,int goal)
        {
            int xmin=cells.Min(p=>p[0]),zmax=cells.Max(p=>p[1]);
            var rows=Enumerable.Range(0,1+2*(zmax-cells.Min(p=>p[1])))
                .Select(i=>new string(' ',1+2*(cells.Max(p=>p[0])-xmin)).ToCharArray()).ToArray();
            for(int i=0;i<cells.Length;i++)
                rows[2*(zmax-cells[i][1])][2*(cells[i][0]-xmin)]=i==0?'S':i==goal?'G':'o';
            foreach(var edge in links)
            {
                var p=cells[edge[0]];var q=cells[edge[1]];
                rows[2*zmax-p[1]-q[1]][p[0]+q[0]-2*xmin]=p[0]==q[0]?'|':'-';
            }
            return rows.Select(r=>new string(r)).ToArray();
        }

        static object LayoutCommand(JObject a,string action)
        {
            var origin=LevelPosition(a);
            int Int(string k,int fallback,int lo,int hi)=>a[k]==null?fallback:GeoInteger(a[k],k,lo,hi);
            int count=Int("rooms",6,2,20),seed=Int("seed",1,0,2147483646),loops=Int("loops",1,0,20);
            string style=(string)a["style"]??"branching";
            if(style!="compact"&&style!="branching"&&style!="linear")throw new ArgumentException("Use compact, branching or linear.");
            float roomSize=LevelNumber(a,"roomSize",8,4,25),height=LevelNumber(a,"height",3,2.1f,12);
            float width=LevelNumber(a,"width",2.5f,1.2f,roomSize-1);
            float thickness=LevelNumber(a,"thickness",.2f,.05f,.45f);
            float gap=LevelNumber(a,"corridorLength",4,1,20);
            bool ceiling=a["ceiling"]==null||LevelFlag(a,"ceiling");
            var cells=PlanCells(seed,count,style);
            var links=PlanLinks(cells,seed,loops);
            float pitch=roomSize+gap;
            var centers=cells.Select(p=>origin+new Vector3(p[0]*pitch,0,p[1]*pitch)).ToArray();
            if(centers.Any(p=>!float.IsFinite(p.sqrMagnitude)||p.magnitude>10000))
                throw new ArgumentException("Keep generated room centres within 10 km of the origin.");
            int start=action=="route"?Int("startRoom",0,0,count-1):0;
            var parents=RoomParents(start,count,links,out int farthest);
            int end=action=="route"?Int("endRoom",farthest,0,count-1):farthest;
            var route=new List<int>{end};
            while(route.Last()!=start)route.Add(parents[route.Last()]);
            route.Reverse();
            if(action=="route")
                return new {startRoom=start,endRoom=end,rooms=route,distance=(route.Count-1)*pitch,points=route.Select(i=>V(centers[i])).ToArray()};
            if(action=="verify")
                return CheckLayoutRoutes(centers,links,LevelNumber(a,"radius",.35f,.05f,2),LevelNumber(a,"playerHeight",1.8f,.25f,5));

            var scene=SceneManager.GetActiveScene();
            var specification=new {seed,style,rooms=count,loops,position=V(origin),roomSize,corridorLength=gap,width,height,thickness,ceiling};
            var token=Hash128.Compute(JsonConvert.SerializeObject(new {specification,cells,links,scene=SceneKey(scene),handle=scene.handle.ToString()})).ToString();
            var boxes=new List<Bounds>();
            float bottom=origin.y-thickness,top=origin.y+height+(ceiling?thickness:0);
            void Box(Vector3 p,float x,float z)
            {
                p.y=(bottom+top)*.5f;
                boxes.Add(new Bounds(p,new Vector3(x,top-bottom,z)-Vector3.one*.002f));
            }
            foreach(var center in centers)Box(center,roomSize+2*thickness,roomSize+2*thickness);
            foreach(var pair in links)
            {
                var p=centers[pair[0]];var q=centers[pair[1]];
                bool alongX=Mathf.Abs(p.x-q.x)>.01f;
                Box((p+q)*.5f,alongX?gap:width+2*thickness,alongX?width+2*thickness:gap);
            }
            Physics.SyncTransforms();
            var conflicts=LevelFind<Collider>().Where(c=>c.enabled&&c.gameObject.activeInHierarchy&&!c.isTrigger&&
                boxes.Any(box=>box.Intersects(c.bounds))).Select(c=>Id(c.gameObject)).Distinct().ToArray();
            var yaw=Quaternion.LookRotation(centers[route[1]]-origin).eulerAngles.y;
            var spawn=new {position=V(origin),yaw};
            if(action=="plan")return new {token,specification,links,rooms=centers.Select((p,i)=>new {id=i,center=V(p)}).ToArray(),
                spawn,goal=farthest,diagram=LayoutDiagram(cells,links,farthest),legend="S spawn, G goal, o room, +Z up",
                expectedBlocks=(count+links.Length)*(ceiling?6:5),clear=conflicts.Length==0,overlapCount=conflicts.Length,overlaps=conflicts.Take(20).ToArray()};
            if(token!=(string)a["token"])throw new ArgumentException("Layout or scene changed. Run layout_plan again.");
            if(conflicts.Length>0)throw new InvalidOperationException("Solid collider bounds intersect the layout. Choose another position.");
            var fallback=GeoMaterial(a);
            Material Mat(string key)=>a[key]==null?fallback:GeoMaterial(new JObject{["material"]=a[key]});
            var floor=Mat("floorMaterial");var wall=Mat("wallMaterial");var roof=Mat("roofMaterial");
            var model=GeoParent(new JObject(),origin);
            var ids=BuildLayoutGeometry(model,centers,links,roomSize,gap,width,height,thickness,ceiling,floor,wall,roof);
            RaptorModelEditor.Rebuild(model);
            Physics.SyncTransforms();
            var check=JObject.FromObject(CheckLayoutRoutes(centers,links,.35f,1.8f));
            if(check.Value<bool?>("clear")!=true)throw new InvalidOperationException("Generated passage blocked. "+check.ToString(Formatting.None).Substring(0,Math.Min(350,check.ToString(Formatting.None).Length)));
            return new {model=Id(model.gameObject),blocks=ids,rooms=count,links,spawn,goal=farthest,check};
        }
    }
}
