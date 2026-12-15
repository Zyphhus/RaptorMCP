using System;
using System.Linq;
using Newtonsoft.Json.Linq;
using Sandbox.Primitives;
using UnityEngine;
using Adapter = Raptor.EditorTools.RaptorMeshAdapter;

namespace RaptorMcp
{
    internal static partial class Bridge
    {
        static object GeoPrism(JObject a)
        {
            if(a["points"] is not JArray values || values.Count<3 || values.Count>64)
                throw new ArgumentException("points must be an ordered array of 3..64 [x,z] pairs.");
            var points=values.Select(v=>GeoPair(v,"point")).ToArray();
            // Every non-edge vertex must lie strictly on the same side of each
            // edge. This rejects crossings, concavity, repeats and collinearity.
            int winding=0;
            for(int i=0;i<points.Length;i++)
            {
                int j=(i+1)%points.Length;
                Vector2 edge=points[j]-points[i];
                if(edge.magnitude<.001f)throw new ArgumentException("Edges must be at least 1 mm.");
                for(int k=0;k<points.Length;k++)
                {
                    if(k==i||k==j)continue;
                    var d=points[k]-points[i];
                    float cross=edge.x*d.y-edge.y*d.x;
                    if(winding==0)winding=Math.Sign(cross);
                    if(cross*winding<.00001f*edge.magnitude)
                        throw new ArgumentException("Use a strictly convex loop with no repeated or collinear vertices.");
                }
            }
            if(winding<0)Array.Reverse(points);
            float h=GeoLength((float?)a["height"]??1f,"height");
            var pos=Vec(a,"position",Vector3.zero);
            var rot=Quaternion.Euler(Vec(a,"rotation",Vector3.zero));
            var material=GeoMaterial(a);
            var model=GeoParent(a,pos);
            var builder=new GeoPrismBuilder(points,h);
            var block=GeoPlace(model,(string)a["name"]??"Prism",pos,rot,Vector3.one,material,builder);
            return new {model=Id(model.gameObject),target=Id(block.gameObject),name=block.name,sides=points.Length};
        }

        // Use RAPTOR's primitive pipeline so seams share vertices and the
        // texture grid follows the same convention as built-in blocks.
        sealed class GeoPrismBuilder : PrimitiveBuilder
        {
            readonly Vector2[] loop;
            readonly float height;
            internal GeoPrismBuilder(Vector2[] points,float h) {loop=points; height=h;}
            public override void SetFromBox(Sandbox.BBox box) { }
            public override void Build(PrimitiveBuilder.PolygonMesh mesh)
            {
                var bottom=loop.Select(p=>Adapter.UnityToSource(new Vector3(p.x,0,p.y))).ToArray();
                var top=loop.Select(p=>Adapter.UnityToSource(new Vector3(p.x,height,p.y))).ToArray();
                mesh.AddFace(top);
                mesh.AddFace(bottom.Reverse().ToArray());
                for(int i=0;i<loop.Length;i++)
                {
                    int j=(i+1)%loop.Length;
                    mesh.AddFace(bottom[i],bottom[j],top[j],top[i]);
                }
            }
        }
    }
}
