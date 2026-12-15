using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using Raptor.EditorTools;
using UnityEngine;

namespace RaptorMcp
{
    internal static partial class Bridge
    {
        static void RegisterStructures()
        {
            Add("bridge_create","Build a horizontal deck with two solid side rails. from and to are world top-surface centreline endpoints. Clear width 3, rail height 1.1, thickness .2 by default. Optional target model, material and wallMaterial for rails.",true,a=>SpanStructure(a,false));
            Add("ramp_create","Create a solid editable wedge from low to high world surface points (from, to). Base level matches from. Optional width (3), material and target model. Returns slope in degrees.",true,a=>SpanStructure(a,true));
            Add("wall_path","Build a continuous editable wall along 2..17 level world points at the base centreline. Use right-angle bends and an open, non-crossing path. Optional height (3), thickness (.2), material and target model.",true,WallPath);
        }

        static object SpanStructure(JObject a,bool ramp)
        {
            var start=SpatialPoint(a["from"]);
            var end=SpatialPoint(a["to"]);
            var delta=end-start;
            float rise=delta.y;
            delta.y=0;
            float run=delta.magnitude;
            if(!(run>=.1f&&run<=1000))throw new ArgumentException("Use a horizontal span of .1 to 1000 metres.");
            float width=LevelNumber(a,"width",3,.1f,100);
            var rot=Quaternion.LookRotation(delta);
            var paint=GeoMaterial(a);
            if(ramp)
            {
                if(!(rise>=.01f&&rise<=100))throw new ArgumentException("The ramp must rise .01 to 100 m from start to end.");
                var model=GeoParent(a,start);
                // Local prism X runs forward, Z runs up and extrusion Y spans the width.
                var profile=new GeoPrismBuilder(new[]{Vector2.zero,new Vector2(run,0),new Vector2(run,rise)},width);
                var origin=start-rot*Vector3.right*(width*.5f);
                var wedge=GeoPlace(model,"Ramp",origin,rot*Quaternion.LookRotation(Vector3.up,Vector3.right),Vector3.one,paint,profile);
                RaptorModelEditor.Rebuild(model);
                return new {model=Id(model.gameObject),target=Id(wedge.gameObject),width,run,rise,slope=Mathf.Atan2(rise,run)*Mathf.Rad2Deg};
            }
            if(Mathf.Abs(rise)>.001f)throw new ArgumentException("The bridge endpoints must be level.");
            float t=LevelNumber(a,"thickness",.2f,.01f,5);
            float h=LevelNumber(a,"height",1.1f,.05f,20);
            var rails=a["wallMaterial"]==null?paint:GeoMaterial(new JObject{["material"]=a["wallMaterial"]});
            var parent=GeoParent(a,start);
            var centre=start+delta*.5f;
            var deck=GeoPlace(parent,"Deck",centre-Vector3.up*(t*.5f),rot,new Vector3(width+2*t,t,run),paint,null);
            var ids=new List<string>{Id(deck.gameObject)};
            foreach(int side in new[]{-1,1})
            {
                var offset=new Vector3(side*(width+t)*.5f,h*.5f,0);
                var rail=GeoPlace(parent,side<0?"Left Rail":"Right Rail",centre+rot*offset,rot,new Vector3(t,h,run),rails,null);
                ids.Add(Id(rail.gameObject));
            }
            RaptorModelEditor.Rebuild(parent);
            return new {model=Id(parent.gameObject),blocks=ids,width,length=run};
        }

        static object WallPath(JObject a)
        {
            if(a["points"] is not JArray input||input.Count<2||input.Count>17)
                throw new ArgumentException("Provide 2 to 17 wall base centreline points.");
            float height=LevelNumber(a,"height",3,.05f,100);
            float thickness=LevelNumber(a,"thickness",.2f,.01f,10);
            float half=thickness*.5f;
            var pts=new Vector3[input.Count];
            var dirs=new Vector3[input.Count-1];
            var bounds=new Rect[dirs.Length];
            for(int i=0;i<pts.Length;i++)
            {
                pts[i]=SpatialPoint(input[i]);
                if(Mathf.Abs(pts[i].y-pts[0].y)>.001f)throw new ArgumentException("Wall points must be level.");
                pts[i].y=pts[0].y;
            }
            for(int i=0;i<dirs.Length;i++)
            {
                var d=pts[i+1]-pts[i];
                if(!(d.magnitude>thickness+.01f&&d.magnitude<=1000))
                    throw new ArgumentException("Segments must exceed thickness by .01 m and be at most 1000 m.");
                dirs[i]=d.normalized;
                if(i>0&&Mathf.Abs(Vector3.Dot(dirs[i-1],dirs[i]))>.000001f)
                    throw new ArgumentException("Use right-angle bends.");
                var right=Vector3.Cross(Vector3.up,dirs[0]);
                Vector2 Project(Vector3 p)=>new Vector2(Vector3.Dot(p-pts[0],right),Vector3.Dot(p-pts[0],dirs[0]));
                var p=Project(pts[i]);
                var q=Project(pts[i+1]);
                var pad=Vector2.one*half;
                bounds[i]=new Rect(Vector2.Min(p,q)-pad,Vector2.Max(p,q)-Vector2.Min(p,q)+2*pad);
                for(int j=0;j<i-1;j++)
                    if(bounds[i].Overlaps(bounds[j]))throw new ArgumentException("Wall path overlaps itself.");
            }
            var paint=GeoMaterial(a);
            var model=GeoParent(a,pts[0]);
            var ids=new List<string>();
            for(int i=0;i<dirs.Length;i++)
            {
                // Each incoming wall owns the square at the joint.
                var start=pts[i]+dirs[i]*(i==0?0:half);
                var end=pts[i+1]+dirs[i]*(i==dirs.Length-1?0:half);
                var size=new Vector3(thickness,height,Vector3.Distance(start,end));
                var wall=GeoPlace(model,"Wall "+(i+1),(start+end+Vector3.up*height)*.5f,Quaternion.LookRotation(dirs[i]),size,paint,null);
                ids.Add(Id(wall.gameObject));
            }
            RaptorModelEditor.Rebuild(model);
            return new {model=Id(model.gameObject),blocks=ids,height,thickness};
        }
    }
}
