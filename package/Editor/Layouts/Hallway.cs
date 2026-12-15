using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEditor;
using Raptor.EditorTools;

namespace RaptorMcp
{
    internal static partial class Bridge
    {
        static void RegisterLayouts()
        {
            Add("hallway_create","Build a level corridor with editable walls and open ends. points: 2–17 world [x,y,z] positions on the floor centreline, right-angle bends on the same level. Optional target model, width, height, thickness, ceiling, material, floorMaterial, wallMaterial.",true,Hallway);
            Add("material_usage","Count faces by material on target block or entire model. Optional wholeModel true for a child.",false,a=>MaterialScan(a,false));
            Add("material_replace","Change matching faces in target block or model. source is a key from material_usage or a Unity asset path. material is the replacement asset path. Optional wholeModel, expectedFaces count guard.",true,a=>MaterialScan(a,true));
            Add("prop_array","Place count (1–64) linked prefabs along world step [x,y,z] from position. Supply path, optional rotation, yawStep degrees per item, scale, target parent, staticProp.",true,PropArray);
        }

        static object Hallway(JObject a)
        {
            if(a["points"] is not JArray points || points.Count<2 || points.Count>17)
                throw new ArgumentException("Expected 2 to 17 floor position vectors.");
            float w=LevelNumber(a,"width",3,.5f,100), h=LevelNumber(a,"height",3,.5f,100);
            float t=LevelNumber(a,"thickness",.2f,.01f,Mathf.Min(w/2,2));
            bool ceiling=(bool?)a["ceiling"]??true;
            float half=w/2;
            var path=new List<Vector3>();
            var dirs=new List<Vector3>();
            for(int i=0;i<points.Count;i++)
            {
                var p=Vec(new JObject {["v"]=points[i]},"v",default);
                if(i>0)
                {
                    if(Mathf.Abs(p.y-path[0].y)>.001f) throw new ArgumentException("Keep the path level.");
                    p.y=path[0].y;
                    var diff=p-path[i-1];
                    if(diff.magnitude<w+2*t+.01f || diff.magnitude>1000)
                        throw new ArgumentException("Each segment must exceed width plus twice the wall thickness and be at most 1000 m.");
                    if(i>1 && Mathf.Abs(Vector3.Dot(dirs[i-2],diff.normalized))>.0001f)
                        throw new ArgumentException("Bends must be 90 degrees. Remove redundant straight points.");
                    dirs.Add(diff.normalized);
                }
                path.Add(p);
            }
            // Reject self-intersections rather than sealing a crossing with walls.
            Vector3 axis=dirs[0], side=Vector3.Cross(Vector3.up,axis);
            Rect Footprint(int i)
            {
                var p=path[i]; var q=path[i+1];
                float left=Vector3.Dot(side,p), right=Vector3.Dot(side,q);
                float bottom=Vector3.Dot(axis,p), top=Vector3.Dot(axis,q);
                float pad=half+t-.001f;
                return Rect.MinMaxRect(Mathf.Min(left,right)-pad,Mathf.Min(bottom,top)-pad,
                    Mathf.Max(left,right)+pad,Mathf.Max(bottom,top)+pad);
            }
            for(int i=2;i<dirs.Count;i++)
                for(int j=0;j<i-1;j++)
                    if(Footprint(i).Overlaps(Footprint(j)))throw new ArgumentException("Non-adjacent corridor segments overlap.");
            Material fallback=GeoMaterial(a);
            Material Paint(string key)=>a[key]==null ? fallback : GeoMaterial(new JObject{["material"]=a[key]});
            var walls=Paint("wallMaterial"); var floors=Paint("floorMaterial");
            var model=GeoParent(a,path[0]);
            var ids=new List<string>();
            for(int i=0;i<dirs.Count;i++)
            {
                var f=dirs[i];var r=Vector3.Cross(Vector3.up,f);
                var rot=Quaternion.LookRotation(f);
                float length=Vector3.Distance(path[i],path[i+1]);
                float start=i==0?0:half+t, end=i==dirs.Count-1?length:length+half+t;
                void Piece(string label,float x,float y,float width,float height,float lo,float hi,Material mat)
                {
                    var centre=path[i]+r*x+Vector3.up*y+f*((lo+hi)*.5f);
                    var block=GeoPlace(model,label+" "+(i+1),centre,rot,new Vector3(width,height,hi-lo),mat,null);
                    ids.Add(Id(block.gameObject));
                }
                Piece("Floor",0,-t/2,w+2*t,t,start,end,floors);
                if(ceiling) Piece("Ceiling",0,h+t/2,w+2*t,t,start,end,fallback);
                foreach(int sign in new[]{-1,1})
                {
                    // Each incoming wall owns its outer corner, the outgoing wall starts flush against it.
                    bool insideStart=i>0 && Vector3.Dot(r*sign,-dirs[i-1])>0;
                    bool insideEnd=i<dirs.Count-1 && Vector3.Dot(r*sign,dirs[i+1])>0;
                    float lo=i==0?0:insideStart?half:-half;
                    float hi=i==dirs.Count-1?length:length+(insideEnd?-half-t:half+t);
                    Piece(sign<0?"Left":"Right",sign*(half+t/2),h/2,t,h,lo,hi,walls);
                }
            }
            RaptorModelEditor.Rebuild(model);
            return new {model=Id(model.gameObject),blocks=ids,segments=dirs.Count,width=w,height=h};
        }
    }
}
