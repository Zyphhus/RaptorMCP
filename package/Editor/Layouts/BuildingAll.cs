using System;
using System.Linq;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using Raptor.EditorTools;

namespace RaptorMcp
{
    internal static partial class Bridge
    {
        static void RegisterBuildingAll()
        {
            Add("building_plan","Preview a 12.4 m square building at position (ground-floor centre). 2..5 storeys at 3.2 m intervals. style mixed, workshop, lounge or empty. Entrance faces -Z. Suggests a spawn only.",false,a=>BuildingCommand(a,false,"plan"));
            Add("building_build","Build one editable model. Supply building_plan specification and token. Optional material, floorMaterial, wallMaterial and furnitureMaterial. Reject occupied sites and roll back failed route or stair probes.",true,a=>BuildingCommand(a,false,"build"));
            Add("building_verify","Repeat building_plan specification to check walk lanes, landing support and stair clearance in current scene. Edit-time estimates for a 1.8 m tall, .35 m radius player with .2 m steps.",false,a=>BuildingCommand(a,false,"verify"));
            Add("furnish_plan","Preview editable block furniture for a vacant 5 x 6 m floor zone centred on position. Style workshop (default) or lounge. Reserves a central path along Z. Checks support and obstacles.",false,a=>BuildingCommand(a,true,"plan"));
            Add("furnish_build","Repeat furnish_plan specification and token. Optional material. Places furniture in its own editable model and checks the centre aisle.",true,a=>BuildingCommand(a,true,"build"));
        }

        static object BuildingCommand(JObject a,bool furnish,string mode,ArchitectureSpec extension=null)
        {
            var entry=LevelPosition(a);
            int ground=extension?.ground??0;
            bool roof=extension?.roof??false;
            var p=entry-Vector3.up*(3.2f*ground);
            if(p.magnitude>9900)throw new ArgumentException("Keep the site within 9.9 km of world origin.");
            int n=extension!=null?extension.Levels:furnish?1:a["storeys"]==null?2:GeoInteger(a["storeys"],"storeys",2,5);
            string style=(string)a["style"]??(furnish?"workshop":"mixed");
            if(style!="workshop" && style!="lounge" && (furnish || (style!="mixed" && style!="empty")))
                throw new ArgumentException("Unsupported furniture style.");
            var scene=SceneManager.GetActiveScene();
            object spec=extension!=null?(object)new {position=V(entry),storeys=extension.above,style,extension.footprint,basement=ground==1,roofAccess=roof}:furnish?(object)new {position=V(p),style}:new {position=V(p),storeys=n,style};
            string token=Hash128.Compute(JsonConvert.SerializeObject(new {spec,furnish,scene=SceneKey(scene),handle=scene.handle.ToString()})).ToString();
            Physics.SyncTransforms();
            if(mode=="verify")return BuildingCheck(p,n,furnish,extension);
            var boxes=new List<(string name,Vector3 position,Vector3 size,string role)>();
            void Box(string name,Vector3 center,float x,float y,float z,string role="wall")
                =>boxes.Add((name,center,new Vector3(x,y,z),role));
            for(int i=0;i<n;i++)
            {
                Vector3 c=p+Vector3.up*(3.2f*i);
                bool terrace=roof&&i==n-1;
                if(!furnish)
                {
                    float wallHeight=terrace?1.4f:3.2f;
                    float wallY=terrace?.5f:1.4f;
                    string floor="Level "+(i+1)+" ";
                    Box(floor+"Hall",c+new Vector3(-1.5f,-.1f,0),9,.2f,12,"floor");
                    foreach(int sign in new[]{-1,1})
                    {
                        Box(floor+"Landing",c+new Vector3(4.5f,-.1f,sign*4.6f),3,.2f,2.8f,"floor");
                        if(sign<0 && extension!=null && i==ground)extension.WestRooms(c,Box);
                        else Box(floor+"Side",c+new Vector3(6.1f*sign,wallY,0),.2f,wallHeight,12);
                        if(i==ground)Box("Entrance",c+new Vector3(3.7f*sign,1.4f,-6.1f),5,3.2f,.2f);
                    }
                    Box(floor+"North",c+new Vector3(0,wallY,6.1f),12.4f,wallHeight,.2f);
                    if(i!=ground)Box(floor+"South",c+new Vector3(0,wallY,-6.1f),12.4f,wallHeight,.2f);
                    else Box("Door header",c+new Vector3(0,2.7f,-6.1f),2.4f,.6f,.2f);
                    if(i+1<n)
                        for(int j=0;j<16;j++)
                            Box(floor+"Tread "+(j+1),c+new Vector3(4.6f,.2f*j+.075f,-3+j*.4f),2.8f,.25f,.4f,"floor");
                }
                if(terrace)continue;
                string use=style=="mixed"?(i%2==0?"workshop":"lounge"):style;
                if(use=="empty")continue;
                var zone=furnish?c:c-Vector3.right*2;
                void Item(string label,float x,float y,float z,float w,float h,float d)
                    =>Box(label,zone+new Vector3(x,y,z),w,h,d,"furniture");
                if(use=="workshop")
                {
                    Item("Workbench",-1.8f,.85f,0,1,.12f,3.6f);
                    foreach(int sign in new[]{-1,1})
                    {
                        Item("Pedestal",-1.8f,.395f,1.25f*sign,.85f,.79f,.8f);
                        Item("Storage rack",1.9f,.95f,1.3f*sign,.85f,1.9f,1.8f);
                    }
                    Item("Tool chest",-1.8f,1.11f,0,.6f,.4f,.85f);
                }
                else
                {
                    foreach(int sign in new[]{-1,1})
                    {
                        Item("Bench",sign*1.8f,.22f,0,.9f,.44f,2.6f);
                        Item("Backrest",sign*2.16f,.76f,0,.18f,.64f,2.6f);
                        Item("End table",sign*1.8f,.3f,sign*1.94f,.68f,.6f,.68f);
                    }
                }
            }
            if(!furnish)
            {
                float enclosure=n*3.2f-(roof?2f:.2f);
                if(n==1)Box("Hall extension",p+new Vector3(4.5f,-.1f,0),3,.2f,6.4f,"floor");
                else Box("Stair enclosure",p+new Vector3(3.1f,enclosure*.5f,0),.2f,enclosure,6.4f);
                if(n>1)Box("Upper guard",p+new Vector3(4.5f,(n-1)*3.2f+.6f,-3.3f),3,1.2f,.2f);
                if(n>1)Box("Lower guard",p+new Vector3(4.5f,.6f,3.3f),3,1.2f,.2f);
                if(!roof)Box("Roof",p+Vector3.up*(n*3.2f-.1f),12.4f,.2f,12.4f,"floor");
            }
            var size=furnish?new Vector3(5,2.1f,6):new Vector3(12.4f,n*3.2f+.2f,12.4f);
            var center=p+Vector3.up*(size.y*.5f-(furnish?0:.2f));
            var sites=new List<(Vector3 center,Vector3 size)>{(center,size)};
            if(extension!=null)foreach(var sign in extension.Wings)sites.Add((extension.WingCenter(entry,sign),extension.WingSize));
            var overlaps=sites.SelectMany(site=>Physics.OverlapBox(site.center,site.size*.5f-Vector3.one*.005f,Quaternion.identity,~0,QueryTriggerInteraction.Ignore))
                .Where(c=>c.gameObject.scene==scene).Select(c=>Id(c.gameObject)).Distinct().ToArray();
            var unsupported=new List<object>();
            if(furnish)
                foreach(var b in boxes.Where(x=>x.position.y-x.size.y*.5f<=p.y+.001f))
                    foreach(int dx in new[]{-1,1})foreach(int dz in new[]{-1,1})
                    {
                        var foot=new Vector3(b.position.x+dx*b.size.x*.46f,p.y,b.position.z+dz*b.size.z*.46f);
                        if(!BuildingSupport(foot))unsupported.Add(V(foot));
                    }
            bool clear=overlaps.Length==0 && unsupported.Count==0;
            int furniture=boxes.Count(b=>b.role=="furniture");
            if(mode=="plan")return new {specification=spec,token,clear,overlaps=overlaps.Take(20).ToArray(),unsupported,
                size=V(extension==null?size:size+Vector3.right*8),expectedBlocks=boxes.Count,furniture,spawn=furnish?null:V(entry-Vector3.forward*4.6f),
                pieces=boxes.Select(b=>new {b.name,b.role,position=V(b.position),size=V(b.size)}).ToArray()};
            if((string)a["token"]!=token)throw new ArgumentException("Scene or plan changed. Preview again.");
            if(!clear)throw new InvalidOperationException("Occupied or unsupported site. Preview again.");
            var fallback=GeoMaterial(a);
            Material Mat(string key)=>a[key]==null?fallback:GeoMaterial(new JObject{["material"]=a[key]});
            var materials=new Dictionary<string,Material>{{"floor",Mat("floorMaterial")},{"wall",Mat("wallMaterial")},{"furniture",Mat("furnitureMaterial")}};
            var model=GeoParent(new JObject(),p);
            var ids=boxes.Select(b=>Id(GeoPlace(model,b.name,b.position,Quaternion.identity,b.size,materials[b.role],null).gameObject)).ToArray();
            RaptorModelEditor.Rebuild(model);
            Physics.SyncTransforms();
            var check=JObject.FromObject(BuildingCheck(p,n,furnish,extension));
            if(!(bool)check["clear"])throw new InvalidOperationException("Blocked route: "+check.ToString(Formatting.None));
            return new {model=Id(model.gameObject),blocks=ids,furniture,check};
        }
    }
}

