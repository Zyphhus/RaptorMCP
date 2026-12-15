using System;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RaptorMcp
{
    internal static partial class Bridge
    {
        static void RegisterWalkability()
        {
            Add("level_walk","Sample 2..128 world feet points along a path. Checks floor support, slope, step height and capsule clearance. Returns first failure. Defaults spacing .25, maxStep .35, maxDrop .5, maxSlope 45 degrees, height 1.8, radius .35. Up to 2048 samples. Edit-time estimate.",false,LevelWalk);
            Add("level_grid","Map standing clearance around position [x,y,z] in rows toward +Z, columns toward +X. Odd side 1..41 (default 11), spacing .5. Same floor settings as level_walk. No connectivity test.",false,LevelGrid);
        }

        sealed class WalkProbe
        {
            readonly Scene scene=SceneManager.GetActiveScene();
            readonly RaycastHit[] hits=new RaycastHit[128];
            readonly Collider[] overlaps=new Collider[128];
            readonly float radius,height,drop,slope;
            internal readonly float step;
            internal readonly SpatialProbe sweep;
            internal Vector3 Lift => Vector3.up*radius;
            internal Vector3 Span => Vector3.up*(height-2*radius);
            internal float Radius => radius*.95f;

            internal WalkProbe(JObject a)
            {
                step=LevelNumber(a,"maxStep",.35f,0,5);
                drop=LevelNumber(a,"maxDrop",.5f,0,50);
                slope=LevelNumber(a,"maxSlope",45,0,89);
                radius=LevelNumber(a,"radius",.35f,.02f,10);
                height=LevelNumber(a,"height",1.8f,2*radius,50);
                if(height<2*radius)throw new ArgumentException("height must cover two radii");
                sweep=new SpatialProbe(a);
            }
            bool Solid(Collider c)=>c && c.gameObject.scene==scene && !(c is CharacterController);

            internal char Check(Vector3 p,out Vector3 feet)
            {
                feet=p;
                var physics=scene.GetPhysicsScene();
                int n=physics.Raycast(p+Vector3.up*(step+.002f),Vector3.down,hits,step+drop+.004f,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
                if(n==hits.Length)throw new InvalidOperationException("Too many ground hits.");
                int first=-1;
                for(int i=0;i<n;i++)
                    if(Solid(hits[i].collider)&&(first<0||hits[i].distance<hits[first].distance))first=i;
                if(first<0)return 'G';
                feet=hits[first].point;
                if(Vector3.Angle(hits[first].normal,Vector3.up)>slope)return 'S';
                // On an incline the bottom sphere's tangent point lies uphill
                // of the centre ray. Lift the capsule enough to touch the plane.
                float cosine=Vector3.Dot(hits[first].normal,Vector3.up);
                float extra=radius*(1f/Mathf.Max(.001f,cosine)-1f);
                if(extra>step+.002f)return 'S';
                feet+=Vector3.up*extra;
                n=physics.OverlapCapsule(feet+Lift,feet+Lift+Span,Radius,overlaps,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
                if(n==overlaps.Length)throw new InvalidOperationException("Too many capsule overlaps.");
                for(int i=0;i<n;i++)if(Solid(overlaps[i]))return 'X';
                return '.';
            }
        }

        static string WalkReason(char c)=>c switch
        {
            'G'=>"missing ground",'S'=>"steep slope",'X'=>"blocked capsule",
            'H'=>"step too high",_=>"clear"
        };

        static object LevelGrid(JObject a)
        {
            var center=SpatialPoint(a["position"]);
            float spacing=LevelNumber(a,"spacing",.5f,.05f,10);
            float requested=LevelNumber(a,"side",11,1,41);
            int side=(int)requested;
            if(side%2==0||side!=requested)throw new ArgumentException("side must be odd.");
            var probe=new WalkProbe(a);
            var rows=new string[side];
            int clear=0;
            for(int z=0;z<side;z++)
            {
                var row=new char[side];
                for(int x=0;x<side;x++)
                {
                    var p=center+new Vector3(x-side/2,0,z-side/2)*spacing;
                    row[x]=probe.Check(p,out _);
                    if(row[x]=='.')clear++;
                }
                rows[z]=new string(row);
            }
            return new {center=V(center),spacing,side,clear,rows,legend=". clear, G missing ground, S steep slope, X blocked capsule"};
        }

        static object LevelWalk(JObject a)
        {
            if(a["points"] is not JArray list||list.Count<2||list.Count>128)
                throw new ArgumentException("Provide 2..128 feet positions.");
            float spacing=LevelNumber(a,"spacing",.25f,.05f,2);
            var probe=new WalkProbe(a);
            int samples=0;
            var prev=Vector3.zero;
            for(int i=1;i<list.Count;i++)
            {
                var start=SpatialPoint(list[i-1]);
                var end=SpatialPoint(list[i]);
                float length=Vector3.Distance(start,end);
                if(!(length>=.001f&&length<=spacing*2048))throw new ArgumentException("Invalid segment length.");
                int count=Mathf.CeilToInt(length/spacing);
                if(samples+count+(i==1?1:0)>2048)throw new ArgumentException("Limit 2048 samples. Split route or increase spacing.");
                for(int j=i==1?0:1;j<=count;j++)
                {
                    var p=Vector3.Lerp(start,end,(float)j/count);
                    char state=probe.Check(p,out var feet);
                    samples++;
                    object hit=null;
                    if(state=='.'&&samples>1)
                    {
                        if(Mathf.Abs(feet.y-prev.y)>probe.step+.002f)state='H';
                        else if((feet-prev).sqrMagnitude>1e-7f)
                        {
                            hit=probe.sweep.Sweep(prev+probe.Lift,feet+probe.Lift,probe.Radius,probe.Span,out _);
                            if(hit!=null)state='X';
                        }
                    }
                    if(state!='.')return new {clear=false,samples,segment=i-1,position=V(p),reason=WalkReason(state),hit};
                    prev=feet;
                }
            }
            return new {clear=true,samples,spacing};
        }
    }
}
