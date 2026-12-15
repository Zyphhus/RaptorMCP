using System;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RaptorMcp
{
    internal static partial class Bridge
    {
        static bool BuildingSupport(Vector3 p)
        {
            var scene=SceneManager.GetActiveScene();
            return Physics.RaycastAll(p+.065f*Vector3.up,Vector3.down,.13f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)
                .Any(h=>h.collider.gameObject.scene==scene && !(h.collider is CharacterController)
                    && h.normal.y>.99f && Mathf.Abs(h.point.y-p.y)<.015f);
        }

        static object BuildingCheck(Vector3 p,int n,bool furnish,ArchitectureSpec extension=null)
        {
            int lanes=0,treads=0;
            var scene=SceneManager.GetActiveScene();
            for(int i=0;i<n;i++)
            {
                var c=p+Vector3.up*(3.2f*i);
                JObject Walk(params Vector3[] offsets)
                {
                    lanes++;
                    return JObject.FromObject(LevelWalk(new JObject {
                        ["points"]=JArray.FromObject(offsets.Select(v=>V(c+v)).ToArray()),
                        ["spacing"]=.2f,["height"]=1.8f,["radius"]=.35f
                    }));
                }
                var hall=furnish?Walk(Vector3.back*2.9f,Vector3.forward*2.9f):Walk(
                    new Vector3(4.5f,0,-4.6f),new Vector3(-2,0,-4.6f),new Vector3(-2,0,4.6f),
                    new Vector3(4.5f,0,4.6f),new Vector3(1.6f,0,4.6f),new Vector3(1.6f,0,-4.6f));
                if(!(bool)hall["clear"])return new {clear=false,level=i+1,hall};
                if(i==(extension?.ground??0)&&!furnish)
                {
                    var entrance=Walk(Vector3.back*5.9f,Vector3.back*4.6f);
                    if(!(bool)entrance["clear"])return new {clear=false,level=i+1,entrance};
                }
                if(extension!=null && i==extension.ground)
                {
                    foreach(int sign in extension.Wings)
                    {
                        var wing=Walk(new Vector3(-2,0,sign*4.6f),new Vector3(-5,0,sign*4.2f),new Vector3(-13,0,sign*4.2f));
                        if(!(bool)wing["clear"])return new {clear=false,level=i+1,sign,wing};
                    }
                }
                if(i+1>=n)continue;
                // A walking sphere would clip the next riser on each tread.
                // Check support at every tread and lift by one step for the body's sweep.
                for(int j=-1;j<=16;j++)
                {
                    var foot=c+new Vector3(4.5f,.2f*Math.Min(16,j+1),-3+j*.4f);
                    if(!BuildingSupport(foot))return new {clear=false,level=i+1,tread=j,reason="Missing tread",point=V(foot)};
                    var low=foot+Vector3.up*.56f;
                    var high=foot+Vector3.up*1.66f;
                    if(Physics.OverlapCapsule(low,high,.345f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)
                        .Any(h=>h.gameObject.scene==scene && !(h is CharacterController)))
                        return new {clear=false,level=i+1,tread=j,reason="Stair obstruction",point=V(foot)};
                    if(j>=0 && j<16)treads++;
                }
            }
            if(extension!=null)return new {clear=true,lanes,treads,storeys=extension.above,wings=extension.Wings.Length,
                basement=extension.ground==1,roofAccess=extension.roof,rise=.2f,run=.4f};
            return new {clear=true,lanes,treads,storeys=n,rise=.2f,run=.4f};
        }
    }
}
