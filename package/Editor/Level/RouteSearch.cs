using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace RaptorMcp
{
    internal static partial class Bridge
    {
        static void RegisterRoutes()
        {
            Add("level_route","Find a four-direction walking route around obstacles between from and to feet positions on one floor. Samples ground and sweeps a capsule. spacing .5 m, margin 3 m, max 4096 cells. Returns world points and a local map. Bounded estimate, no jumping.",false,LevelRoute);
        }

        // Subdivide each axis so the requested endpoints land on exact grid nodes.
        static object LevelRoute(JObject a)
        {
            var from=SpatialPoint(a["from"]);
            var to=SpatialPoint(a["to"]);
            float spacing=LevelNumber(a,"spacing",.5f,.1f,1);
            float margin=LevelNumber(a,"margin",3,0,20);
            if(Mathf.Abs(from.y-to.y)>.001f || Vector3.Distance(from,to)>100 ||
               new Vector2(from.x-to.x,from.z-to.z).magnitude<.01f)
                throw new ArgumentException("Supply distinct feet positions at the same elevation, within 100 m.");
            var probe=new WalkProbe(a);
            int pad=Mathf.CeilToInt(margin/spacing);
            float[] Axis(float start,float end)
            {
                float low=Mathf.Min(start,end), high=Mathf.Max(start,end);
                int n=Mathf.CeilToInt((high-low)/spacing);
                var values=new float[n+1+2*pad];
                for(int i=-pad;i<=n+pad;i++)
                    values[pad+i]=i<0?low+i*spacing:i>=n?high+(i-n)*spacing:Mathf.Lerp(low,high,(float)i/n);
                return values;
            }
            var xs=Axis(from.x,to.x);
            var zs=Axis(from.z,to.z);
            int w=xs.Length,h=zs.Length;
            if(w*h>4096)throw new ArgumentException("Search exceeds 4096 cells. Increase spacing or reduce margin.");
            int Cell(Vector3 v)=>Array.IndexOf(xs,v.x)+w*Array.IndexOf(zs,v.z);
            int start=Cell(from),goal=Cell(to);
            var ground=new Vector3[w*h];
            var marks=new char[w*h];
            var parent=Enumerable.Repeat(-1,w*h).ToArray();
            var queue=new Queue<int>();
            for(int i=0;i<marks.Length;i++)
                marks[i]=probe.Check(new Vector3(xs[i%w],from.y,zs[i/w]),out ground[i]);
            if(marks[start]=='.'&&marks[goal]=='.')
            {
                queue.Enqueue(start);
                parent[start]=start;
            }
            int visited=0;
            while(queue.Count>0 && parent[goal]<0)
            {
                int i=queue.Dequeue();
                visited++;
                void Visit(int j)
                {
                    if(parent[j]>=0||marks[j]!='.')return;
                    var p=ground[i];var q=ground[j];
                    if(Mathf.Abs(p.y-q.y)>probe.step+.002f)return;
                    // Tiny differences on the minor axis are below the cast tolerance.
                    // Both endpoints already passed the standing overlap test.
                    if((p-q).sqrMagnitude<1e-8f)
                    {
                        parent[j]=i;
                        queue.Enqueue(j);
                        return;
                    }
                    // A midpoint sample catches gaps between adjacent standing cells.
                    if(probe.Check((p+q)*.5f,out var mid)!='.'||
                        Mathf.Max(Mathf.Abs(mid.y-p.y),Mathf.Abs(mid.y-q.y))>probe.step+.002f)return;
                    if(probe.sweep.Sweep(p+probe.Lift,q+probe.Lift,probe.Radius,probe.Span,out _)!=null)return;
                    parent[j]=i;
                    queue.Enqueue(j);
                }
                if(i%w>0)Visit(i-1);
                if(i%w<w-1)Visit(i+1);
                if(i>=w)Visit(i-w);
                if(i+w<w*h)Visit(i+w);
            }
            bool found=parent[goal]>=0;
            string reason=found?"clear":marks[start]!='.'?"start "+WalkReason(marks[start]):
                marks[goal]!='.'?"end "+WalkReason(marks[goal]):"no route within sampled grid";
            var points=new List<object>();
            float distance=0;
            if(found)
            {
                var last=ground[goal];
                // Keep the full sampled path for short routes. For longer ones
                // omit redundant flat interior nodes so level_walk can replay
                // a long straight corridor within its 128-point limit.
                int count=1;
                for(int i=goal;i!=start;i=parent[i])count++;
                int next=goal;
                for(int i=goal;;i=parent[i])
                {
                    marks[i]='*';
                    bool redundant=count>128 && i!=goal && i!=start &&
                        next-i==i-parent[i] && ground[next].y==ground[i].y && ground[i].y==ground[parent[i]].y;
                    if(!redundant && (i==goal || (ground[i]-last).sqrMagnitude>=1e-6f))
                    {
                        points.Add(V(ground[i]));
                        last=ground[i];
                    }
                    else if(i==start)points[points.Count-1]=V(ground[i]);
                    if(i==start)break;
                    distance+=Vector3.Distance(ground[i],ground[parent[i]]);
                    next=i;
                }
                points.Reverse();
            }
            marks[start]='A';marks[goal]='B';
            var rows=Enumerable.Range(0,h).Select(z=>new string(marks,z*w,w)).ToArray();
            return new {found,reason,distance,points,visited,rows,legend="A start, B goal, * path, . clear, G gap, X blocked, S slope. Rows +Z, columns +X."};
        }
    }
}
