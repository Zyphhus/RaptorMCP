using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace RaptorMcp
{
    internal static partial class Bridge
    {
        // Test both directions. A blocked corridor is still a failure even if
        // another route through the layout reaches the same room.
        static object CheckLayoutRoutes(Vector3[] centers,int[][] links,float radius,float playerHeight)
        {
            if(centers==null || centers.Length<2 || links==null)
                throw new ArgumentException("A layout needs at least two room centers and a link list.");
            if(!(radius>=.02f && radius<=10 && playerHeight>=2*radius && playerHeight<=50))
                throw new ArgumentException("Use radius 0.02..10 and a player height of at least two radii, up to 50 m.");

            var neighbors=centers.Select(_=>new List<int>()).ToArray();
            var failures=new List<object>();
            float totalDistance=0;
            int samples=0;
            for(int i=0;i<links.Length;i++)
            {
                var pair=links[i];
                if(pair==null || pair.Length!=2 || pair[0]==pair[1] ||
                   pair.Any(index=>index<0 || index>=centers.Length))
                    throw new ArgumentException("Invalid room indices at link "+i);
                int a=pair[0],b=pair[1];
                float distance=Vector3.Distance(centers[a],centers[b]);
                totalDistance+=distance;
                JObject Walk(int from,int to)
                {
                    var report=JObject.FromObject(LevelWalk(new JObject {
                        ["points"]=JArray.FromObject(new[]{V(centers[from]),V(centers[to])}),
                        ["height"]=playerHeight,["radius"]=radius,["spacing"]=.25f
                    }));
                    samples+=(int)report["samples"];
                    return (bool)report["clear"]?null:report;
                }
                var forward=Walk(a,b);
                var reverse=Walk(b,a);
                if(forward!=null || reverse!=null)
                {
                    failures.Add(new {link=i,from=a,to=b,distance,forward,reverse});
                    continue;
                }
                neighbors[a].Add(b);
                neighbors[b].Add(a);
            }

            var reached=new HashSet<int>{0};
            var queue=new Queue<int>();
            queue.Enqueue(0);
            while(queue.Count>0)
                foreach(var next in neighbors[queue.Dequeue()])
                    if(reached.Add(next))queue.Enqueue(next);
            var unreachable=Enumerable.Range(0,centers.Length).Where(i=>!reached.Contains(i)).ToArray();
            return new {
                clear=failures.Count==0 && unreachable.Length==0,
                checkedLinks=links.Length,failures,connected=unreachable.Length==0,
                reachableRooms=reached.Count,unreachable,totalDistance,samples,radius,playerHeight
            };
        }
    }
}
