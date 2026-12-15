using System;
using Newtonsoft.Json.Linq;
using Raptor.EditorTools;
using UnityEngine;

namespace RaptorMcp
{
    internal static partial class Bridge
    {
        static void RegisterCurves()
        {
            Add("curved_wall","Build an arc of editable wall sections. position is the world base centre of the circle. Centreline radius 4, thickness .2, height 3 metres. yaw starts at +Z, positive sweep turns toward +X (default 90 degrees, maximum one turn). segments 1..64, at most 45 degrees each.",true,a=>BuildArc(a,false));
            Add("spiral_stairs","Build rising solid wedge steps anchored to the base floor. position is the world circle centre. Centreline radius 3, width 1.5 and total height 3 metres. yaw starts at +Z. Signed sweep defaults to 270 degrees, maximum one turn. steps 2..64. No rails. Check rise and tread before play.",true,a=>BuildArc(a,true));
        }

        static object BuildArc(JObject a,bool stairs)
        {
            var centre=SpatialPoint(a["position"]);
            float radius=LevelNumber(a,"radius",stairs?3:4,.1f,200);
            float width=stairs?LevelNumber(a,"width",1.5f,.1f,50):LevelNumber(a,"thickness",.2f,.02f,20);
            float height=LevelNumber(a,"height",3,.05f,100);
            float start=LevelNumber(a,"yaw",0,-3600,3600)%360;
            float sweep=LevelNumber(a,"sweep",stairs?270:90,-360,360);
            float inner=radius-width*.5f, outer=radius+width*.5f;
            if(inner<.05f) throw new ArgumentException("Leave at least .05 m between the inner edge and the circle centre.");
            string key=stairs?"steps":"segments";
            int count=a[key]==null?(stairs?18:Mathf.Max(1,Mathf.CeilToInt(Mathf.Abs(sweep)/10))):
                GeoInteger(a[key],key,stairs?2:1,64);
            float sector=Mathf.Abs(sweep)/count;
            if(sector<.1f||sector>45)
                throw new ArgumentException("Adjust the count or sweep to keep each section between 0.1 and 45 degrees.");
            float chord=2*Mathf.Sin(sector*.5f*Mathf.Deg2Rad);
            if(inner*chord<.005f)throw new ArgumentException("The inner edge of a section must be at least 5 mm.");
            float rise=stairs?height/count:0;
            if(stairs&&rise<.005f)throw new ArgumentException("Each step must rise at least 5 mm.");

            // Shared radial endpoints prevent floating-point cracks at section joins.
            var directions=new Vector2[count+1];
            for(int i=0;i<=count;i++)
            {
                float angle=(start+sweep*i/count)*Mathf.Deg2Rad;
                directions[i]=new Vector2(Mathf.Sin(angle),Mathf.Cos(angle));
            }
            if(Mathf.Abs(sweep)==360)directions[count]=directions[0];
            var material=GeoMaterial(a);
            var model=GeoParent(a,centre);
            var blocks=new string[count];
            for(int i=0;i<count;i++)
            {
                var left=directions[i];var right=directions[i+1];
                var loop=new[]{inner*left,inner*right,outer*right,outer*left};
                if(sweep<0)Array.Reverse(loop);
                float top=stairs?height*(i+1)/count:height;
                var builder=new GeoPrismBuilder(loop,top);
                var block=GeoPlace(model,(stairs?"Spiral Step ":"Curved Wall ")+(i+1),
                    centre,Quaternion.identity,Vector3.one,material,builder);
                blocks[i]=Id(block.gameObject);
            }
            RaptorModelEditor.Rebuild(model);
            return new {model=Id(model.gameObject),blocks,radius,width,height,yaw=start,sweep,rise,
                centreChord=radius*chord,innerChord=inner*chord};
        }
    }
}
