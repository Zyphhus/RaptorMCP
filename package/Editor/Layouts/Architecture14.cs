using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace RaptorMcp
{
    internal static partial class Bridge
    {
        static void RegisterArchitecture14()
        {
            const string options=" Ground-floor centre position, footprint L or U (default L), 1..4 above-ground storeys (default 2), optional basement and roofAccess booleans, style mixed/workshop/lounge/empty. West wings extend 8 m. Clear the basement volume before building.";
            Add("architecture_plan","Preview connected buildings with optional basement and walkable parapet roof."+options,false,a=>ArchitectureCommand(a,"plan"));
            Add("architecture_build","Create editable building using architecture_plan specification and token. Optional material, floorMaterial, wallMaterial and furnitureMaterial. Refuses occupied volumes and rolls back failed probes."+options,true,a=>ArchitectureCommand(a,"build"));
            Add("architecture_verify","Probe the original specification in Edit Mode for supported, clear stair treads, entrances, wing lanes and roof access. Does not verify rail integrity or excavate terrain."+options,false,a=>ArchitectureCommand(a,"verify"));
        }

        static object ArchitectureCommand(JObject a,string mode)
        {
            var shape=((string)a["footprint"]??"L").ToUpperInvariant();
            if(shape!="L" && shape!="U")throw new ArgumentException("Choose footprint L or U.");
            return BuildingCommand(a,false,mode,new ArchitectureSpec {
                footprint=shape, ground=LevelFlag(a,"basement")?1:0, roof=LevelFlag(a,"roofAccess"),
                above=a["storeys"]==null?2:GeoInteger(a["storeys"],"storeys",1,4)
            });
        }

        sealed class ArchitectureSpec
        {
            public int ground,above;
            public bool roof;
            public string footprint;
            public int Levels=>ground+above+(roof?1:0);
            public int[] Wings=>footprint=="U"?new[]{-1,1}:new[]{-1};

            // The core is 12.4 m square. Use separate site boxes so that a
            // clear courtyard between the two wings stays usable.
            public Vector3 WingCenter(Vector3 entry,int sign)=>entry+new Vector3(-10.2f,1.5f,4.2f*sign);
            public Vector3 WingSize=>new Vector3(8,3.4f,4);

            public void WestRooms(Vector3 entry,Action<string,Vector3,float,float,float,string> box)
            {
                void Wall(string label,float y,float height,float lo,float hi)
                    =>box(label,entry+new Vector3(-6.1f,y,(lo+hi)/2),.2f,height,hi-lo,"wall");
                Wall("West centre",1.4f,3.2f,-3,footprint=="U"?3:6);
                foreach(int sign in Wings)
                {
                    var c=entry+new Vector3(-10.2f,0,sign*4.2f);
                    Wall("West post",1.4f,3.2f,sign<0?-6:5.4f,sign<0?-5.4f:6);
                    Wall("Wing header",2.7f,.6f,sign*4.2f-1.2f,sign*4.2f+1.2f);
                    box("Threshold",c+new Vector3(4.1f,-.1f,0),.2f,.2f,2.4f,"floor");
                    box("Annex floor",c-Vector3.up*.1f,8,.2f,4,"floor");
                    box("Annex roof",c+Vector3.up*3.1f,8,.2f,4,"floor");
                    foreach(int side in new[]{-1,1})
                        box("Annex side",c+new Vector3(0,1.5f,1.9f*side),8,3,.2f,"wall");
                    box("Annex end",c+new Vector3(-3.9f,1.5f,0),.2f,3,3.6f,"wall");
                }
            }
        }
    }
}
