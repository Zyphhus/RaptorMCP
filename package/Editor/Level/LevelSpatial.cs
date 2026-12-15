using System;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RaptorMcp
{
    internal static partial class Bridge
    {
        static Vector3 SpatialPoint(JToken t)
        {
            if(t is not JArray point) throw new ArgumentException("Supply world points as [x,y,z].");
            var v=Vec(new JObject {["point"]=point},"point",Vector3.zero);
            if(!float.IsFinite(v.sqrMagnitude)) throw new ArgumentException("Point magnitude too large.");
            return v;
        }

        // Physics scenes can include other loaded scenes. Filter those and
        // fail explicitly instead of reporting a clear route if results truncate.
        class SpatialProbe
        {
            readonly Scene scene=SceneManager.GetActiveScene();
            readonly Collider[] overlaps=new Collider[256];
            readonly RaycastHit[] hits=new RaycastHit[256];
            readonly bool includeControllers;
            const int Mask=Physics.DefaultRaycastLayers;
            const QueryTriggerInteraction Solid=QueryTriggerInteraction.Ignore;

            internal SpatialProbe(JObject a)
            {
                includeControllers=LevelFlag(a,"includeControllers");
                Physics.SyncTransforms();
            }

            bool Accept(Collider c) => c && c.gameObject.scene==scene && (includeControllers || !(c is CharacterController));

            internal object Sweep(Vector3 start, Vector3 end, float radius, Vector3 span, out float travelled)
            {
                var physics=scene.GetPhysicsScene();
                bool capsule=span.sqrMagnitude>0;
                travelled=0;
                if(radius>0)
                {
                    int n=capsule ? physics.OverlapCapsule(start,start+span,radius,overlaps,Mask,Solid) :
                        physics.OverlapSphere(start,radius,overlaps,Mask,Solid);
                    if(n==overlaps.Length)throw new InvalidOperationException("Too many overlapping colliders.");
                    for(int i=0;i<n;i++)
                        if(Accept(overlaps[i]))
                            return new {collider=LevelIdentity(overlaps[i].gameObject),initialOverlap=true,distance=0f};
                }
                Vector3 delta=end-start;
                float length=delta.magnitude;
                if(!float.IsFinite(length)||length<.0001f)throw new ArgumentException("Consecutive points must be distinct.");
                Vector3 dir=delta/length;
                int count=capsule ? physics.CapsuleCast(start,start+span,radius,dir,hits,length,Mask,Solid) :
                    radius>0 ? physics.SphereCast(start,radius,dir,hits,length,Mask,Solid) :
                    physics.Raycast(start,dir,hits,length,Mask,Solid);
                if(count==hits.Length)throw new InvalidOperationException("Too many hits. Split into shorter segments.");
                int first=-1;
                for(int i=0;i<count;i++)
                    if(Accept(hits[i].collider) && (first<0 || hits[i].distance<hits[first].distance))first=i;
                if(first<0){ travelled=length; return null; }
                var hit=hits[first];
                travelled=hit.distance;
                return new { collider=LevelIdentity(hit.collider.gameObject),initialOverlap=false,
                    distance=hit.distance,point=V(hit.point),normal=V(hit.normal) };
            }
        }

        static object LevelTrace(JObject a)
        {
            var from=SpatialPoint(a["from"]);
            var to=SpatialPoint(a["to"]);
            float radius=LevelNumber(a,"radius",0,0,100);
            object hit=new SpatialProbe(a).Sweep(from,to,radius,Vector3.zero,out float travelled);
            return new {clear=hit==null,hit,travelled,radius};
        }

        static object LevelClearance(JObject a)
        {
            if(a["points"] is not JArray list || list.Count<2 || list.Count>128)
                throw new ArgumentException("points must contain 2 to 128 feet positions.");
            var points=new Vector3[list.Count];
            for(int i=0;i<list.Count;i++)points[i]=SpatialPoint(list[i]);
            float radius=LevelNumber(a,"radius",.35f,.01f,100);
            float height=LevelNumber(a,"height",1.8f,.02f,1000);
            if(height<radius*2)throw new ArgumentException("Height must cover at least two radii.");
            float skin=LevelNumber(a,"skin",Mathf.Min(.02f,radius*.25f),0,radius*.9f);
            Vector3 lift=Vector3.up*radius;
            Vector3 span=Vector3.up*(height-2*radius);
            var probe=new SpatialProbe(a);
            float travelled=0;
            for(int i=1;i<points.Length;i++)
            {
                var hit=probe.Sweep(points[i-1]+lift,points[i]+lift,radius-skin,span,out float part);
                travelled+=part;
                if(hit!=null)return new {clear=false,segment=i-1,blocker=hit,travelled,radius,height,skin};
            }
            return new {clear=true,segment=-1,blocker=(object)null,travelled,radius,height,skin};
        }
    }
}
